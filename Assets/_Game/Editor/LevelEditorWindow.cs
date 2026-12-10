using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Công cụ thiết kế level 3D: Tools > Nut Away > Level Editor.
    ///
    /// Cách làm việc: level được dựng vào PuzzleObject trong scene Game.unity để sửa trực tiếp,
    /// bấm Lưu thì đọc ngược các mảnh/ốc trong scene ghi vào file LevelData.
    ///   - Mảnh: thêm Box/Cylinder, di chuyển và xoay bằng gizmo Move/Rotate có sẵn của Unity (W/E).
    ///   - Ốc: bật chế độ đặt ốc rồi click lên mặt bất kỳ của mảnh; ốc tự dựng vuông góc với mặt đó.
    ///   - Hộp + Kiểm tra: dùng LevelAnalysis để chạy Solver và tự sinh thứ tự hộp.
    /// Mọi thao tác đều có Undo (Ctrl+Z).
    /// </summary>
    public partial class LevelEditorWindow : EditorWindow
    {
        private const float PieceSnap = 0.25f;     // lưới vị trí mảnh
        private const float AngleSnap = 15f;       // bước góc xoay mảnh
        private const float FaceSnap = 0.05f;      // lưới vị trí ốc trên mặt mảnh
        private const float MinScrewSpacing = 0.5f;
        private const float MinCornerSpacing = 0.35f;   // hai ốc trên hai mặt vuông góc (ở góc cạnh) được phép gần hơn
        private const float HeadRadius = 0.25f;    // bán kính đầu ốc: ốc phải nằm trọn trong mặt mảnh

        private static readonly Color[] Palette =
        {
            new Color(0.93f, 0.85f, 0.68f), new Color(0.86f, 0.32f, 0.38f), new Color(0.30f, 0.55f, 0.85f),
            new Color(0.55f, 0.78f, 0.55f), new Color(0.98f, 0.83f, 0.30f), new Color(0.95f, 0.60f, 0.30f),
            new Color(0.60f, 0.50f, 0.80f), new Color(0.55f, 0.57f, 0.62f),
        };
        private static readonly string[] DifficultyNames = { "Dễ", "Vừa", "Khó", "Rất khó", "Cực khó" };
        private static readonly int[] DifficultyTray = { 0, 1, 2, 3, 4 };   // khay tối thiểu khi chơi hoàn hảo (LevelSolver)

        [SerializeField] private LevelData _level;
        [SerializeField] private PieceShape _newShape = PieceShape.Box;
        [SerializeField] private Vector3 _newSize = new Vector3(2f, 2f, 0.2f);
        [SerializeField] private int _newColor;
        [SerializeField] private bool _newCore;
        [SerializeField] private bool _placeMode;
        [SerializeField] private bool _voxelMode;      // chế độ vẽ voxel: click thêm ô, Shift + click xoá ô
        [SerializeField] private bool _mirrorX = true; // vẽ đối xứng qua mặt x = 0 (local của mảnh)
        [SerializeField] private ScrewColor _brush = ScrewColor.Red;
        [SerializeField] private bool _showBlocked = true;
        [SerializeField] private int _difficulty = 1;
        [SerializeField] private string _report = "";
        [SerializeField] private MessageType _reportType = MessageType.Info;
        [SerializeField] private bool _showSolution = true;
        [SerializeField] private bool _showHolds = true;
        private int[] _solutionStep;   // bước tháo (1, 2, ...) của từng ốc theo thứ tự SceneScrews(); null = chưa có
        private Vector2 _scroll;

        [MenuItem("Tools/Nut Away/Level Editor")]
        private static void Open() => GetWindow<LevelEditorWindow>("Level Editor");

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            Undo.undoRedoPerformed += OnUndoRedo;
            Selection.selectionChanged += Repaint;
            RegisterShortcuts();
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            Undo.undoRedoPerformed -= OnUndoRedo;
            Selection.selectionChanged -= Repaint;
            UnregisterShortcuts();
            Tools.hidden = false;
        }

        /// <summary>Undo/Redo trả lại danh sách ô nhưng không dựng lại mesh: dựng lại mọi mảnh voxel cho khớp.</summary>
        private void OnUndoRedo()
        {
            if (!EditorApplication.isPlaying && Puzzle != null)
                foreach (var p in ScenePieces())
                    if (p.Shape == PieceShape.Voxel) p.SetCells(p.Cells.ToList());
            Repaint();
            SceneView.RepaintAll();
        }

        // ====================================================================
        //  Tìm các thành phần trong scene
        // ====================================================================
        private static PuzzleObject Puzzle => FindFirstObjectByType<PuzzleObject>();
        private static LevelLoader Loader => FindFirstObjectByType<LevelLoader>();

        /// <summary>Các mảnh là con trực tiếp của PuzzleObject.</summary>
        private static List<Piece> ScenePieces()
        {
            var puzzle = Puzzle;
            if (puzzle == null) return new List<Piece>();
            return puzzle.GetComponentsInChildren<Piece>().Where(p => p.transform.parent == puzzle.transform).ToList();
        }

        private static List<Screw> SceneScrews() => ScenePieces().SelectMany(p => p.GetComponentsInChildren<Screw>()).ToList();

        private static LevelDatabase FindDatabase()
        {
            var guid = AssetDatabase.FindAssets("t:LevelDatabase").FirstOrDefault();
            return guid == null ? null : AssetDatabase.LoadAssetAtPath<LevelDatabase>(AssetDatabase.GUIDToAssetPath(guid));
        }

        // ====================================================================
        //  Giao diện cửa sổ
        // ====================================================================
        private void OnGUI()
        {
            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Đang Play. Dừng Play để sửa level.", MessageType.Info);
                return;
            }
            if (Puzzle == null || Loader == null)
            {
                EditorGUILayout.HelpBox("Hãy mở scene Assets/_Game/Scenes/Game.unity (cần có PuzzleObject và LevelLoader).", MessageType.Warning);
                if (GUILayout.Button("Mở Game.unity")) EditorSceneManager.OpenScene("Assets/_Game/Scenes/Game.unity");
                return;
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawLevelList();
            Separator();
            DrawLevelSection();
            if (_level != null)
            {
                Separator(); DrawPieceSection();
                Separator(); DrawVoxelSection();
                Separator(); DrawScrewSection();
                Separator(); DrawBoxSection();
                Separator(); DrawCheckSection();
            }
            EditorGUILayout.EndScrollView();
        }

        private static void Separator()
        {
            EditorGUILayout.Space(6);
            var r = EditorGUILayout.GetControlRect(false, 1);
            EditorGUI.DrawRect(r, new Color(0.5f, 0.5f, 0.5f, 0.5f));
            EditorGUILayout.Space(4);
        }

        private void DrawLevelSection()
        {
            EditorGUILayout.LabelField("Level", EditorStyles.boldLabel);

            var picked = (LevelData)EditorGUILayout.ObjectField("File level", _level, typeof(LevelData), false);
            if (picked != _level && ConfirmLeave()) { _level = picked; if (_level != null) LoadIntoScene(); }

            var db = FindDatabase();
            if (db != null && db.levels.Count > 0)
            {
                int index = _level != null ? db.levels.IndexOf(_level) : -1;
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(index <= 0))
                        if (GUILayout.Button("◀", GUILayout.Width(30)) && ConfirmLeave()) { _level = db.levels[index - 1]; LoadIntoScene(); }
                    GUILayout.Label(index >= 0 ? $"Level {index + 1} / {db.levels.Count} trong LevelDatabase" : "(chưa có trong LevelDatabase)",
                                    EditorStyles.centeredGreyMiniLabel, GUILayout.ExpandWidth(true));
                    using (new EditorGUI.DisabledScope(index < 0 || index >= db.levels.Count - 1))
                        if (GUILayout.Button("▶", GUILayout.Width(30)) && ConfirmLeave()) { _level = db.levels[index + 1]; LoadIntoScene(); }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Tạo level mới") && ConfirmLeave()) CreateNewLevel();
                using (new EditorGUI.DisabledScope(_level == null))
                {
                    if (GUILayout.Button("Nạp lại từ file") && ConfirmLeave(false)) LoadIntoScene();
                    if (GUILayout.Button(new GUIContent("Lưu", "Phím tắt Ctrl+S"))) SaveFromScene();
                    if (GUILayout.Button("Test Play")) TestPlay();
                }
            }
            DrawLevelManageButtons();
            if (_level != null && HasUnsavedChanges())
                EditorGUILayout.HelpBox("Scene có thay đổi chưa lưu vào file level.", MessageType.None);
        }

        private void DrawPieceSection()
        {
            EditorGUILayout.LabelField("Mảnh", EditorStyles.boldLabel);
            _newShape = (PieceShape)EditorGUILayout.EnumPopup("Hình", _newShape);
            _newSize = EditorGUILayout.Vector3Field(SizeLabel(_newShape), _newSize);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Mẫu nhanh");
                if (GUILayout.Button("Tấm 2x2")) { _newShape = PieceShape.Box; _newSize = new Vector3(2, 2, 0.2f); }
                if (GUILayout.Button("Thanh")) { _newShape = PieceShape.Box; _newSize = new Vector3(2.4f, 0.3f, 0.3f); }
                if (GUILayout.Button("Khối")) { _newShape = PieceShape.Box; _newSize = Vector3.one; }
                if (GUILayout.Button("Trụ")) { _newShape = PieceShape.Cylinder; _newSize = new Vector3(0.8f, 1.2f, 0.8f); }
            }
            // Khối dày: lăng trụ đùn theo Y (độ dày = Size.y), ốc đặt trên mặt đỉnh. Xoay mảnh để úp vào mặt khác.
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Khối dày");
                if (GUILayout.Button("Vuông")) { _newShape = PieceShape.Box; _newSize = new Vector3(1.2f, 0.5f, 1.2f); }
                if (GUILayout.Button("Chữ nhật")) { _newShape = PieceShape.Box; _newSize = new Vector3(2.0f, 0.5f, 1.0f); }
                if (GUILayout.Button("Tam giác")) { _newShape = PieceShape.Prism3; _newSize = new Vector3(1.6f, 0.5f, 1.4f); }
                if (GUILayout.Button("Lục giác")) { _newShape = PieceShape.Hex; _newSize = new Vector3(1.4f, 0.5f, 1.21f); }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(" ");
                if (GUILayout.Button("Chữ L")) { _newShape = PieceShape.LShape; _newSize = new Vector3(1.6f, 0.5f, 1.6f); }
                if (GUILayout.Button("Chữ T")) { _newShape = PieceShape.Tee; _newSize = new Vector3(1.8f, 0.5f, 1.8f); }
                if (GUILayout.Button("Chữ thập")) { _newShape = PieceShape.Cross; _newSize = new Vector3(1.8f, 0.5f, 1.8f); }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Màu");
                for (int i = 0; i < Palette.Length; i++)
                    if (ColorButton(Palette[i], i == _newColor)) _newColor = i;
            }
            _newCore = EditorGUILayout.Toggle(new GUIContent("Là lõi (màn cũ)", "Chỉ dùng cho màn cũ. Màn mới ghép từ nhiều mảnh, ốc xuyên qua các mảnh chồng nhau, không cần lõi."), _newCore);
            if (GUILayout.Button("Thêm mảnh (tại tâm Scene view)")) AddPiece();

            // ----- Mảnh đang chọn -----
            var selected = Selection.gameObjects.Select(g => g.GetComponentInParent<Piece>()).Where(p => p != null).Distinct().ToList();
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField($"Mảnh đang chọn: {selected.Count}", EditorStyles.miniBoldLabel);
            if (selected.Count == 1) DrawSelectedPiece(selected[0]);
            using (new EditorGUI.DisabledScope(selected.Count == 0))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Snap", $"Vị trí theo lưới {PieceSnap}, góc theo bước {AngleSnap}°"))) SnapPieces(selected);
                if (GUILayout.Button("Nhân bản")) DuplicatePieces(selected);
                if (GUILayout.Button("Xoá")) DeletePieces(selected);
            }
            DrawPieceTransformButtons(selected);
            EditorGUILayout.HelpBox("Di chuyển/xoay mảnh bằng gizmo của Unity (phím W / E). Giữ Alt + kéo chuột trái để xoay góc nhìn.", MessageType.None);
        }

        /// <summary>Nhãn ô kích thước theo hình: trụ và lăng trụ dùng Y làm chiều cao / độ dày.</summary>
        private static string SizeLabel(PieceShape s) =>
            s == PieceShape.Box ? "Kích thước" :
            s == PieceShape.Cylinder ? "Kích thước (đường kính, cao, —)" :
            s == PieceShape.Voxel ? "Khung bao (tự tính theo ô)" :
            "Kích thước (rộng, dày, sâu)";

        private void DrawSelectedPiece(Piece p)
        {
            EditorGUI.BeginChangeCheck();
            var shape = (PieceShape)EditorGUILayout.EnumPopup("Hình", p.Shape);
            Vector3 size;
            using (new EditorGUI.DisabledScope(shape == PieceShape.Voxel))   // voxel: kích thước do các ô quyết định
                size = EditorGUILayout.Vector3Field(SizeLabel(shape), p.Size);
            if (p.Shape == PieceShape.Voxel) EditorGUILayout.LabelField("Số ô voxel", p.Cells.Count.ToString());
            Color color = p.Color;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Màu");
                for (int i = 0; i < Palette.Length; i++)
                    if (ColorButton(Palette[i], Palette[i] == p.Color)) color = Palette[i];
            }
            bool core = EditorGUILayout.Toggle(new GUIContent("Là lõi (màn cũ)", "Chỉ dùng cho màn cũ: lõi không bao giờ rơi."), p.IsCore);
            if (EditorGUI.EndChangeCheck())
            {
                // Piece.Setup đổi cả field của Piece lẫn scale/collider của Body, nên phải ghi Undo cho cả hai.
                Undo.RecordObject(p, "Sửa mảnh");
                var body = p.transform.Find("Body");
                if (body != null)
                {
                    Undo.RecordObject(body, "Sửa mảnh");
                    foreach (var c in body.GetComponents<Component>()) Undo.RecordObject(c, "Sửa mảnh");
                }
                p.Setup(shape, Vector3.Max(size, Vector3.one * 0.1f), color, core);
                EditorUtility.SetDirty(p);
                MarkSceneDirty();
            }
            if (p.GetComponentsInChildren<Screw>().Length > 0)
                EditorGUILayout.HelpBox("Đổi kích thước/hình dạng không di chuyển các ốc đã đặt. Kiểm tra lại vị trí ốc sau khi sửa.", MessageType.None);
        }

        // ====================================================================
        //  Vẽ voxel
        // ====================================================================
        private void DrawVoxelSection()
        {
            EditorGUILayout.LabelField("Vẽ voxel", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Màu mảnh mới");
                for (int i = 0; i < Palette.Length; i++)
                    if (ColorButton(Palette[i], i == _newColor)) _newColor = i;
            }
            DrawModelLoader();
            if (GUILayout.Button("Mảnh voxel mới (1 ô tại tâm Scene view)")) AddVoxelPiece();

            bool on = GUILayout.Toggle(_voxelMode, _voxelMode ? "Đang vẽ voxel (bấm để tắt) — phím B" : "Bật chế độ vẽ voxel — phím B", "Button", GUILayout.Height(24));
            if (on != _voxelMode) { _voxelMode = on; if (on) _placeMode = false; SceneView.RepaintAll(); }
            if (_voxelMode) DrawVoxelToolbar();
            bool mirror = EditorGUILayout.Toggle(new GUIContent("Đối xứng X", "Vẽ một bên, ô đối xứng qua mặt x = 0 (local của mảnh) tự thêm/xoá theo."), _mirrorX);
            if (mirror != _mirrorX) { _mirrorX = mirror; SceneView.RepaintAll(); }

            if (_voxelMode && _voxelTool == VoxelTool.Edit)
            {
                var target = VoxelTarget();
                EditorGUILayout.HelpBox(target == null
                    ? "Chọn một mảnh hình Voxel trong Hierarchy (hoặc bấm \"Mảnh voxel mới\") để vẽ."
                    : $"Đang vẽ: {target.name} ({target.Cells.Count} ô, mỗi ô {Piece.CellSize}).\n" +
                      "Click lên mặt khối để thêm một ô sát mặt đó. Shift + Click lên ô của mảnh này để xoá.\n" +
                      "Click lên mảnh khác thì ô mới vẫn thuộc mảnh đang vẽ (để dựng mảnh này áp vào mảnh kia).\n" +
                      "Đặt mảnh ở x = 0 để \"Đối xứng X\" đối xứng cả vật. Alt + kéo để xoay góc nhìn.",
                    target == null ? MessageType.Warning : MessageType.None);
            }
        }

        /// <summary>Mảnh voxel đang chọn (con trực tiếp của PuzzleObject), null nếu không có.</summary>
        private static Piece VoxelTarget()
        {
            var go = Selection.activeGameObject;
            var p = go != null ? go.GetComponentInParent<Piece>() : null;
            var puzzle = Puzzle;
            return p != null && p.Shape == PieceShape.Voxel && puzzle != null && p.transform.parent == puzzle.transform ? p : null;
        }

        /// <summary>Tạo mảnh voxel 1 ô tại tâm Scene view, vị trí theo lưới ô để các mảnh voxel khớp nhau.</summary>
        internal Piece AddVoxelPiece()
        {
            var puzzle = Puzzle;
            var loader = Loader;
            Vector3 pivot = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : puzzle.transform.position;
            Vector3 local = puzzle.transform.InverseTransformPoint(pivot);
            var pd = new PieceData
            {
                name = $"Voxel_{ScenePieces().Count + 1}",
                shape = PieceShape.Voxel,
                position = new Vector3(Snap(local.x, Piece.CellSize), Snap(local.y, Piece.CellSize), Snap(local.z, Piece.CellSize)),
                color = Palette[_newColor],
                cells = new List<Vector3Int> { Vector3Int.zero },
            };
            var piece = LevelLoader.CreatePiece(pd, loader.PiecePrefab, loader.ScrewPrefab, puzzle.transform);
            Undo.RegisterCreatedObjectUndo(piece.gameObject, "Thêm mảnh voxel");
            Selection.activeGameObject = piece.gameObject;
            _voxelMode = true;
            _placeMode = false;
            MarkSceneDirty();
            Repaint();
            return piece;
        }

        internal struct VoxelEdit
        {
            public bool valid;
            public Vector3Int cell;     // ô sẽ thêm / xoá (local của mảnh đang vẽ)
            public string message;
        }

        /// <summary>Tia chuột trúng đâu → ô nào sẽ được thêm (ô sát mặt bị trúng) hoặc xoá (ô bị trúng).</summary>
        internal static VoxelEdit EvaluateVoxel(Ray ray, Piece target, bool remove)
        {
            var r = new VoxelEdit();
            var puzzle = Puzzle;
            Physics.SyncTransforms();
            var hit = Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Ignore)
                .OrderBy(h => h.distance)
                .FirstOrDefault(h => { var pc = h.collider.GetComponentInParent<Piece>(); return pc != null && pc.transform.parent == puzzle.transform; });
            if (hit.collider == null) { r.message = "Trỏ chuột vào một khối"; return r; }

            var t = target.transform;
            float cs = Piece.CellSize;
            if (remove)
            {
                if (hit.collider.GetComponentInParent<Piece>() != target) { r.message = "Shift + Click lên ô của mảnh đang vẽ để xoá"; return r; }
                // Lùi vào trong mặt một chút để chắc chắn rơi vào ô bị trúng.
                r.cell = Vector3Int.RoundToInt(t.InverseTransformPoint(hit.point - hit.normal * cs * 0.25f) / cs);
                if (!target.Cells.Contains(r.cell)) { r.message = "Không có ô ở đây"; return r; }
                if (target.Cells.Count <= 1) { r.message = "Mảnh phải còn ít nhất 1 ô (muốn bỏ hẳn thì bấm Xoá mảnh)"; return r; }
            }
            else
            {
                // Tâm ô mới cách mặt bị trúng nửa ô theo pháp tuyến.
                r.cell = Vector3Int.RoundToInt(t.InverseTransformPoint(hit.point + hit.normal * cs * 0.5f) / cs);
                if (target.Cells.Contains(r.cell)) { r.message = "Ô này đã có"; return r; }
            }
            r.valid = true;
            return r;
        }

        /// <summary>Các ô chịu tác động của một lần click (kèm ô đối xứng nếu bật Đối xứng X).</summary>
        private List<Vector3Int> AffectedCells(Vector3Int cell)
        {
            var list = new List<Vector3Int> { cell };
            if (_mirrorX && cell.x != 0) list.Add(new Vector3Int(-cell.x, cell.y, cell.z));
            return list;
        }

        private void ApplyVoxelEdit(Piece target, VoxelEdit edit, bool remove)
        {
            var cells = new HashSet<Vector3Int>(target.Cells);
            foreach (var c in AffectedCells(edit.cell))
                if (remove) cells.Remove(c); else cells.Add(c);
            if (cells.Count == 0) return;

            // SetCells đổi cả field của Piece lẫn mesh/collider của Body: ghi Undo cho cả hai.
            Undo.RecordObject(target, remove ? "Xoá ô voxel" : "Thêm ô voxel");
            var body = target.transform.Find("Body");
            if (body != null)
            {
                Undo.RecordObject(body, "Vẽ voxel");
                foreach (var c in body.GetComponents<Component>()) Undo.RecordObject(c, "Vẽ voxel");
            }
            target.SetCells(cells);
            EditorUtility.SetDirty(target);
            MarkSceneDirty();
            _solutionStep = null;   // hình đổi thì lời giải cũ không còn đúng
        }

        private void HandleVoxelScene(SceneView view, Event e)
        {
            if (HandleShiftKeys(e)) return;
            if (_voxelTool == VoxelTool.Paint) { HandlePaintScene(view, e); return; }
            if (_voxelTool == VoxelTool.Select) { HandleSelectScene(view, e); return; }
            var target = VoxelTarget();
            if (target == null) return;

            view.wantsMouseMove = true;
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            if (e.type == EventType.MouseMove || e.type == EventType.KeyDown || e.type == EventType.KeyUp) view.Repaint();

            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if (e.type == EventType.Repaint)
                DrawVoxelPreview(target, EvaluateVoxel(ray, target, e.shift), e.shift);

            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
            {
                var edit = EvaluateVoxel(ray, target, e.shift);
                if (edit.valid) ApplyVoxelEdit(target, edit, e.shift);
                else if (!string.IsNullOrEmpty(edit.message)) view.ShowNotification(new GUIContent(edit.message), 1.2f);
                e.Use();
                Repaint();
            }
        }

        /// <summary>Khung ô sẽ thêm (xanh) / xoá (đỏ), ô đối xứng vẽ mờ hơn; thêm khung bao mảnh đang vẽ.</summary>
        private void DrawVoxelPreview(Piece target, VoxelEdit edit, bool remove)
        {
            float cs = Piece.CellSize;
            var old = Handles.matrix;
            Handles.matrix = target.transform.localToWorldMatrix;

            var bounds = ShapeMeshes.VoxelBounds(target.Cells, cs);
            Handles.color = new Color(1f, 1f, 1f, 0.25f);
            Handles.DrawWireCube(bounds.center, bounds.size + Vector3.one * 0.02f);
            if (_mirrorX)
            {
                // Mặt đối xứng x = 0 (vạch chữ thập mờ trên khung bao).
                Handles.color = new Color(0.4f, 0.8f, 1f, 0.35f);
                Vector3 c = new Vector3(0, bounds.center.y, bounds.center.z);
                Vector3 hy = Vector3.up * (bounds.size.y * 0.5f + cs), hz = Vector3.forward * (bounds.size.z * 0.5f + cs);
                Handles.DrawLine(c - hy, c + hy);
                Handles.DrawLine(c - hz, c + hz);
            }

            if (edit.valid)
            {
                var col = remove ? new Color(1f, 0.3f, 0.3f) : new Color(0.3f, 1f, 0.4f);
                var cells = AffectedCells(edit.cell);
                for (int i = 0; i < cells.Count; i++)
                {
                    Handles.color = i == 0 ? col : new Color(col.r, col.g, col.b, 0.5f);
                    Handles.DrawWireCube((Vector3)cells[i] * cs, Vector3.one * cs * 1.04f);
                }
            }
            Handles.matrix = old;

            if (!edit.valid && !string.IsNullOrEmpty(edit.message))
            {
                var style = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = new Color(1f, 0.6f, 0.3f) }, fontSize = 12 };
                Handles.Label(target.transform.TransformPoint(bounds.center + Vector3.up * (bounds.size.y * 0.5f + 0.3f)), edit.message, style);
            }
        }

        private void DrawScrewSection()
        {
            EditorGUILayout.LabelField("Ốc", EditorStyles.boldLabel);
            DrawAutoScrews();
            bool place = GUILayout.Toggle(_placeMode, _placeMode ? "Đang đặt ốc (bấm để tắt) — phím N" : "Bật chế độ đặt ốc — phím N", "Button", GUILayout.Height(24));
            if (place != _placeMode) { _placeMode = place; if (place) _voxelMode = false; SceneView.RepaintAll(); }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Màu ốc");
                foreach (ScrewColor c in System.Enum.GetValues(typeof(ScrewColor)))
                    if (ColorButton(c.ToColor(), c == _brush)) _brush = c;
            }
            if (_placeMode)
                EditorGUILayout.HelpBox(
                    "Click lên mặt mảnh trong Scene view để đặt ốc; ốc tự dựng vuông góc với mặt.\n" +
                    "Vòng xanh = đặt được, vòng đỏ = không (có ghi lý do). Vạch thẳng là đường rút ốc: đỏ nghĩa là đang bị mảnh khác chặn.\n" +
                    "Shift + Click lên ốc để xoá. Ctrl + Click: xuyên qua mảnh trên cùng để đặt ốc ẩn bên dưới (chỉ thấy khi nhìn xuyên). Alt + kéo để xoay góc nhìn.\n" +
                    $"Ốc cách nhau ≥ {MinScrewSpacing} và nằm trọn trong mặt mảnh (đặt sát mép sẽ tự lùi vào).",
                    MessageType.None);
            bool show = EditorGUILayout.Toggle(new GUIContent("Đánh dấu ốc bị che", "X đỏ = bị che (có khe); vòng tím = ốc ẩn bị mảnh khác đè sát"), _showBlocked);
            if (show != _showBlocked) { _showBlocked = show; SceneView.RepaintAll(); }
            bool holds = EditorGUILayout.Toggle(new GUIContent("Hiện số ốc giữ mỗi mảnh",
                "Ốc giữ = ốc nằm trên mảnh + ốc của mảnh khác xuyên qua (thân ốc xuyên hết mảnh dày ≤ " + Screw.MaxPierceThickness + " rồi thò ra " + Screw.ShaftBeyond +
                "; khối dày hơn thì thân dài " + Screw.ShaftLength + "). Dưới 2 (màu đỏ) là mảnh sẽ lủng lẳng/rơi ngay."), _showHolds);
            if (holds != _showHolds) { _showHolds = holds; SceneView.RepaintAll(); }
        }

        private void DrawBoxSection()
        {
            EditorGUILayout.LabelField("Hộp", EditorStyles.boldLabel);
            // SerializedObject: hiện list boxOrder của asset với sẵn kéo thả đổi thứ tự và Undo.
            var so = new SerializedObject(_level);
            EditorGUILayout.PropertyField(so.FindProperty("boxOrder"), new GUIContent("Thứ tự hộp"), true);
            so.ApplyModifiedProperties();
            using (new EditorGUILayout.HorizontalScope())
            {
                _difficulty = EditorGUILayout.Popup("Độ khó mong muốn", _difficulty, DifficultyNames);
                if (GUILayout.Button("Tự sinh thứ tự hộp")) GenerateBoxOrder();
            }
            if (GUILayout.Button(new GUIContent("Tự tô màu + thứ tự hộp (theo lời giải)",
                    "Giữ hình và vị trí ốc, tô lại màu mọi ốc và xếp lại hộp để khay tối thiểu khi chơi hoàn hảo đúng độ khó mong muốn.")))
                DesignColors();
        }

        private void DrawCheckSection()
        {
            EditorGUILayout.LabelField("Kiểm tra", EditorStyles.boldLabel);
            var temp = CaptureScene();
            var counts = temp.CountScrews();
            EditorGUILayout.LabelField("Số ốc", counts.Count == 0 ? "(chưa có ốc)" :
                string.Join("   ", counts.OrderBy(k => k.Key).Select(k => $"{k.Key}: {k.Value}")));

            var problems = FindProblems();
            if (problems.Count > 0) EditorGUILayout.HelpBox(string.Join("\n", problems), MessageType.Warning);

            if (temp.Validate(out var msg)) EditorGUILayout.HelpBox("Số ốc và số hộp khớp nhau.", MessageType.Info);
            else EditorGUILayout.HelpBox(msg.TrimEnd(), MessageType.Error);
            DestroyImmediate(temp);

            if (GUILayout.Button("Chạy Solver")) RunSolver();
            if (!string.IsNullOrEmpty(_report)) EditorGUILayout.HelpBox(_report, _reportType);
            if (_solutionStep != null)
            {
                bool show = EditorGUILayout.Toggle(new GUIContent("Xem lời giải", "Ghi số thứ tự tháo (đường tối ưu của Solver) cạnh từng ốc trong Scene view."), _showSolution);
                if (show != _showSolution) { _showSolution = show; SceneView.RepaintAll(); }
            }
        }

        private static bool ColorButton(Color c, bool selected)
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = c;
            bool clicked = GUILayout.Button(selected ? "●" : "", GUILayout.Width(24), GUILayout.Height(20));
            GUI.backgroundColor = old;
            return clicked;
        }

        // ====================================================================
        //  Tạo / nạp / lưu level
        // ====================================================================
        private void CreateNewLevel()
        {
            var db = FindDatabase();
            string defName = $"Level_{(db != null ? db.levels.Count + 1 : 1):00}";
            string path = EditorUtility.SaveFilePanelInProject("Tạo level mới", defName, "asset", "Chọn nơi lưu level", "Assets/_Game/Levels");
            if (string.IsNullOrEmpty(path)) return;
            CreateLevelAsset(path);
        }

        /// <summary>Tạo file level trống (chỉ có một tấm) và thêm vào cuối LevelDatabase.</summary>
        internal void CreateLevelAsset(string path)
        {
            var lv = CreateInstance<LevelData>();
            lv.pieces.Add(new PieceData { name = "Tấm", size = new Vector3(2f, 2f, 0.2f), color = Palette[0] });   // màn mới: không lõi, ghép từ nhiều mảnh
            AssetDatabase.CreateAsset(lv, path);
            var db = FindDatabase();
            if (db != null)
            {
                Undo.RecordObject(db, "Thêm level vào database");
                db.levels.Add(lv);
                EditorUtility.SetDirty(db);
            }
            AssetDatabase.SaveAssets();
            _level = lv;
            LoadIntoScene();
        }

        /// <summary>Xoá vật thể trong scene rồi dựng lại từ file level (có Undo).</summary>
        internal void LoadIntoScene()
        {
            var puzzle = Puzzle;
            var loader = Loader;
            Undo.RecordObject(puzzle.transform, "Nạp level");
            puzzle.transform.rotation = Quaternion.identity;
            for (int i = puzzle.transform.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(puzzle.transform.GetChild(i).gameObject);
            foreach (var pd in _level.pieces)
            {
                var piece = LevelLoader.CreatePiece(pd, loader.PiecePrefab, loader.ScrewPrefab, puzzle.transform);
                Undo.RegisterCreatedObjectUndo(piece.gameObject, "Nạp level");
            }
            _report = "";
            _solutionStep = null;
            MarkSceneDirty();
        }

        /// <summary>Đọc vật thể trong scene thành một LevelData tạm (không ghi ra file).</summary>
        private LevelData CaptureScene()
        {
            var temp = CreateInstance<LevelData>();
            temp.hideFlags = HideFlags.HideAndDontSave;
            temp.pieces = ScenePieces().Select(p => LevelLoader.ToData(p, Puzzle.transform)).ToList();
            temp.boxOrder = _level != null ? new List<ScrewColor>(_level.boxOrder) : new List<ScrewColor>();
            return temp;
        }

        internal void SaveFromScene()
        {
            bool shapeChanged = HasUnsavedChanges();
            Undo.RecordObject(_level, "Lưu level");
            _level.pieces = ScenePieces().Select(p => LevelLoader.ToData(p, Puzzle.transform)).ToList();
            // Lời giải cho booster Gợi ý: vừa chạy Solver (cho đúng scene này) thì ghi lại; hình đổi mà chưa chạy thì xoá lời giải cũ.
            if (_solutionStep != null)
                _level.solution = Enumerable.Range(0, _solutionStep.Length).Where(i => _solutionStep[i] > 0).OrderBy(i => _solutionStep[i]).ToList();
            else if (shapeChanged)
                _level.solution = new List<int>();
            EditorUtility.SetDirty(_level);
            AssetDatabase.SaveAssets();
            ShowNotification(new GUIContent($"Đã lưu {_level.name}"));
        }

        private void TestPlay()
        {
            SaveFromScene();
            SessionState.SetString(LevelProgress.TestLevelSessionKey, AssetDatabase.GetAssetPath(_level));
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// So sánh vật thể trong scene với file level. Làm tròn tới 0.001 trước khi so,
        /// vì số thực đọc từ scene có thể lệch rất nhỏ so với số trong file.
        /// </summary>
        internal bool HasUnsavedChanges()
        {
            if (_level == null || Puzzle == null) return false;
            var scene = ScenePieces().Select(p => LevelLoader.ToData(p, Puzzle.transform));
            return Fingerprint(scene) != Fingerprint(_level.pieces);
        }

        private static string Fingerprint(IEnumerable<PieceData> pieces)
        {
            string V(Vector3 v) => $"{v.x:F2},{v.y:F2},{v.z:F2};";
            string A(Vector3 e) { var q = Quaternion.Euler(e); return $"{q.x:F3},{q.y:F3},{q.z:F3},{q.w:F3};"; }
            var sb = new StringBuilder();
            foreach (var p in pieces)
            {
                // Voxel: Size tự tính theo ô nên không so (danh sách ô được so ở dưới).
                sb.Append(p.name).Append(p.shape).Append(V(p.position)).Append(A(p.rotation)).Append(p.shape == PieceShape.Voxel ? "" : V(p.size))
                  .Append(ColorUtility.ToHtmlStringRGB(p.color)).Append(p.isCore).Append('|');
                foreach (var s in p.screws) sb.Append(V(s.localPosition)).Append(V(s.localDirection)).Append(s.color).Append('/');
                if (p.shape == PieceShape.Voxel)
                    foreach (var c in p.cells.OrderBy(c => c.z).ThenBy(c => c.y).ThenBy(c => c.x)) sb.Append(c.x).Append(',').Append(c.y).Append(',').Append(c.z).Append(';');
                sb.Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Hỏi có lưu thay đổi không trước khi chuyển/nạp level. Trả về false nếu người dùng huỷ.</summary>
        private bool ConfirmLeave(bool offerSave = true)
        {
            if (!HasUnsavedChanges()) return true;
            int choice = EditorUtility.DisplayDialogComplex("Thay đổi chưa lưu",
                $"Level {_level.name} trong scene có thay đổi chưa lưu.", offerSave ? "Lưu" : "Bỏ thay đổi", "Huỷ", offerSave ? "Bỏ thay đổi" : "");
            if (choice == 1) return false;
            if (choice == 0 && offerSave) SaveFromScene();
            return true;
        }

        private static void MarkSceneDirty() => EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        // ====================================================================
        //  Mảnh
        // ====================================================================
        internal Piece AddPiece()
        {
            var puzzle = Puzzle;
            var loader = Loader;
            Vector3 pivot = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : puzzle.transform.position;
            Vector3 local = puzzle.transform.InverseTransformPoint(pivot);
            int n = ScenePieces().Count + 1;
            var pd = new PieceData
            {
                name = $"{(_newCore ? "Core" : "Piece")}_{n}",
                shape = _newShape,
                position = new Vector3(Snap(local.x, PieceSnap), Snap(local.y, PieceSnap), Snap(local.z, PieceSnap)),
                size = Vector3.Max(_newSize, Vector3.one * 0.1f),
                color = Palette[_newColor],
                isCore = _newCore,
            };
            var piece = LevelLoader.CreatePiece(pd, loader.PiecePrefab, loader.ScrewPrefab, puzzle.transform);
            Undo.RegisterCreatedObjectUndo(piece.gameObject, "Thêm mảnh");
            Selection.activeGameObject = piece.gameObject;
            _newColor = (_newColor + 1) % (Palette.Length - 1);   // mảnh sau khác màu cho dễ phân biệt (bỏ qua màu xám của lõi)
            MarkSceneDirty();
            return piece;
        }

        private static void SnapPieces(List<Piece> pieces)
        {
            foreach (var p in pieces)
            {
                Undo.RecordObject(p.transform, "Snap mảnh");
                var t = p.transform;
                var lp = t.localPosition;
                t.localPosition = new Vector3(Snap(lp.x, PieceSnap), Snap(lp.y, PieceSnap), Snap(lp.z, PieceSnap));
                var e = t.localEulerAngles;
                t.localEulerAngles = new Vector3(Snap(e.x, AngleSnap), Snap(e.y, AngleSnap), Snap(e.z, AngleSnap));
                t.localScale = Vector3.one;   // gốc mảnh không được scale (sẽ làm méo ốc); đổi kích thước bằng ô Kích thước
            }
            MarkSceneDirty();
        }

        private static void DuplicatePieces(List<Piece> pieces)
        {
            var created = new List<GameObject>();
            foreach (var p in pieces)
            {
                var copy = Instantiate(p.gameObject, p.transform.parent);
                copy.name = p.name + "_copy";
                copy.transform.localPosition = p.transform.localPosition + Vector3.right * 0.5f;
                Undo.RegisterCreatedObjectUndo(copy, "Nhân bản mảnh");
                created.Add(copy);
            }
            Selection.objects = created.ToArray();
            MarkSceneDirty();
        }

        private static void DeletePieces(List<Piece> pieces)
        {
            foreach (var p in pieces) Undo.DestroyObjectImmediate(p.gameObject);
            MarkSceneDirty();
        }

        private static float Snap(float v, float step) => Mathf.Round(v / step) * step;

        // ====================================================================
        //  Kiểm tra, Solver, tự sinh thứ tự hộp
        // ====================================================================
        /// <summary>
        /// Số ốc giữ mỗi mảnh trong scene: ốc nằm trên mảnh + ốc của mảnh khác có thân xuyên qua mảnh
        /// (giống LevelLoader.LinkPins lúc chơi).
        /// </summary>
        private static Dictionary<Piece, int> HoldCounts()
        {
            Physics.SyncTransforms();
            var d = new Dictionary<Piece, int>();
            var tmp = new List<Piece>();
            foreach (var s in SceneScrews())
            {
                var own = s.GetComponentInParent<Piece>();
                if (own != null) d[own] = (d.TryGetValue(own, out int a) ? a : 0) + 1;
                s.FindPinned(tmp);
                foreach (var p in tmp) d[p] = (d.TryGetValue(p, out int b) ? b : 0) + 1;
            }
            return d;
        }

        /// <summary>Ghi số ốc giữ ở giữa từng mảnh (đỏ: dưới 2 ốc, mảnh sẽ lủng lẳng/rơi ngay).</summary>
        private static void DrawHoldCounts()
        {
            var holds = HoldCounts();
            foreach (var p in ScenePieces())
            {
                if (p.IsCore) continue;
                int n = holds.TryGetValue(p, out int h) ? h : 0;
                var r = p.GetComponentInChildren<Renderer>();
                Vector3 c = r != null ? r.bounds.center : p.transform.position;
                var style = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
                style.normal.textColor = n < 2 ? new Color(1f, 0.35f, 0.35f) : new Color(1f, 0.92f, 0.4f);
                Handles.BeginGUI();
                Vector2 gp = HandleUtility.WorldToGUIPoint(c);
                var rect = new Rect(gp.x - 16, gp.y - 10, 32, 20);
                EditorGUI.DrawRect(rect, new Color(0.1f, 0.1f, 0.1f, 0.75f));
                GUI.Label(rect, n.ToString(), style);
                Handles.EndGUI();
            }
        }

        private List<string> FindProblems()
        {
            var list = new List<string>();
            var pieces = ScenePieces();
            var holds = HoldCounts();
            foreach (var p in pieces)
            {
                int own = p.GetComponentsInChildren<Screw>().Length;
                int n = holds.TryGetValue(p, out int h) ? h : 0;   // ốc giữ = ốc trên mảnh + ốc mảnh khác xuyên qua
                if (p.IsCore && own > 0) list.Add($"{p.name} là lõi nhưng có {own} ốc (lõi không bao giờ rơi, ốc trên lõi vẫn tháo được nhưng vô nghĩa).");
                if (!p.IsCore && n == 0) list.Add($"{p.name} không có ốc nào giữ (kể cả ốc xuyên qua): sẽ rơi ngay khi vào game.");
                if (!p.IsCore && n == 1) list.Add($"{p.name} chỉ có 1 ốc giữ: sẽ lủng lẳng ngay từ đầu.");
                if ((p.transform.localScale - Vector3.one).sqrMagnitude > 1e-4f) list.Add($"{p.name} bị scale ở gốc: hãy đổi kích thước bằng ô Kích thước rồi bấm Snap.");
            }
            var screws = SceneScrews();
            for (int i = 0; i < screws.Count; i++)
                for (int j = i + 1; j < screws.Count; j++)
                    if (TooClose(HeadPoint(screws[i]), screws[i].Outward, HeadPoint(screws[j]), screws[j].Outward))
                        list.Add($"Hai ốc quá gần nhau trên {screws[i].transform.parent.name} / {screws[j].transform.parent.name}.");
            return list;
        }

        private static Vector3 HeadPoint(Screw s) => s.transform.position + s.Outward * Screw.SurfaceDepth;

        /// <summary>
        /// Hai đầu ốc có chồng lên nhau không?
        ///  - Cùng hướng, cùng lớp (lệch sâu &lt; 0.08): phải cách nhau ≥ 0.5 theo mặt (đường kính đầu ốc).
        ///  - Cùng hướng nhưng khác lớp: ốc dưới bị mảnh trên che, đó là thiết kế "ốc bị che" bình thường.
        ///  - Khác hướng (hai mặt vuông góc ở góc cạnh): chỉ cần cách ≥ 0.35.
        /// </summary>
        private static bool TooClose(Vector3 pa, Vector3 na, Vector3 pb, Vector3 nb)
        {
            Vector3 d = pb - pa;
            if (Vector3.Dot(na, nb) > 0.5f)
                return Mathf.Abs(Vector3.Dot(d, na)) < 0.08f && Vector3.ProjectOnPlane(d, na).magnitude < MinScrewSpacing - 0.01f;
            return d.magnitude < MinCornerSpacing - 0.01f;
        }

        internal void RunSolver()
        {
            var loader = Loader;
            var temp = CaptureScene();
            try
            {
                if (!temp.Validate(out var msg)) { SetReport("Level chưa hợp lệ, sửa trước khi chạy Solver:\n" + msg.TrimEnd(), MessageType.Error); return; }
                var g = LevelAnalysis.Analyze(temp, loader.PiecePrefab, loader.ScrewPrefab);
                int blocked = Enumerable.Range(0, g.ScrewCount).Count(s => g.blockers[s].Count > 0);
                // Solver chính xác: khay tối thiểu khi chơi hoàn hảo + bẫy + đường tối ưu.
                var m = LevelSolver.Measure(g, temp.boxOrder);
                if (!HasUnsavedChanges()) StoreStat(_level, m);   // scene trùng file → cập nhật luôn cột Khay/Thua của danh sách màn
                _solutionStep = null;
                if (m.minTray < 0)
                {
                    SetReport(m.Summary() + $" với thứ tự hộp hiện tại.\n" +
                              "Thử \"Tự sinh thứ tự hộp\", bớt ốc trên mảnh che (cổng), hoặc kiểm tra có ốc nào bị lõi chặn vĩnh viễn không.",
                              m.certain ? MessageType.Error : MessageType.Warning);
                    return;
                }
                _solutionStep = new int[g.ScrewCount];
                for (int i = 0; i < m.solution.Count; i++) _solutionStep[m.solution[i]] = i + 1;
                // Scene trùng file → ghi lời giải cho booster Gợi ý luôn (có thay đổi chưa lưu thì đợi bấm Lưu).
                if (!HasUnsavedChanges())
                {
                    Undo.RecordObject(_level, "Ghi lời giải Gợi ý");
                    _level.solution = new List<int>(m.solution);
                    EditorUtility.SetDirty(_level);
                }
                SceneView.RepaintAll();
                string diff = m.minTray <= 0 ? "Dễ" : m.minTray == 1 ? "Vừa" : m.minTray == 2 ? "Khó" : "Rất khó";
                SetReport($"Giải được → độ khó: {diff}.\n{m.Summary()}\n" +
                          $"Ốc bị che lúc đầu: {blocked}/{g.ScrewCount} (ẩn dưới mảnh khác: {LevelBuilder.HiddenScrews(temp).Count}). Số hộp: {temp.boxOrder.Count}. ({m.ms / 1000:0.0}s)", MessageType.Info);
            }
            finally { DestroyImmediate(temp); }
        }

        internal void GenerateBoxOrder()
        {
            var loader = Loader;
            var temp = CaptureScene();
            try
            {
                var counts = temp.CountScrews();
                var bad = counts.Where(k => k.Value % PuzzleObject.BoxCapacity != 0).ToList();
                if (bad.Count > 0) { SetReport("Số ốc mỗi màu phải chia hết cho 3:\n" + string.Join(", ", bad.Select(k => $"{k.Key}: {k.Value}")), MessageType.Error); return; }

                var g = LevelAnalysis.Analyze(temp, loader.PiecePrefab, loader.ScrewPrefab);
                int target = DifficultyTray[_difficulty];
                var order = LevelDesigner.FindBoxOrder(g, target, System.Environment.TickCount, out int minTray, 200, greedyMustWin: target == 0);
                if (order == null) { SetReport("Không tìm được thứ tự hộp nào giải được. Kiểm tra có ốc bị lõi chặn vĩnh viễn không.", MessageType.Error); return; }

                Undo.RecordObject(_level, "Tự sinh thứ tự hộp");
                _level.boxOrder = order;
                _level.solution = new List<int>();   // thứ tự hộp đổi thì lời giải cũ hết đúng
                EditorUtility.SetDirty(_level);
                _solutionStep = null;
                SetReport($"Đã sinh {order.Count} hộp. Chơi hoàn hảo cần {minTray} ô khay (mục tiêu {target})." +
                          (minTray != target ? "\nKhông đạt đúng mục tiêu chỉ bằng đổi thứ tự hộp: thử \"Tự tô màu + thứ tự hộp (theo lời giải)\", hoặc sửa vị trí ốc." : ""),
                          MessageType.Info);
            }
            finally { DestroyImmediate(temp); }
        }

        /// <summary>Tô lại màu mọi ốc trong scene + thứ tự hộp bằng LevelDesigner (dựng theo lời giải, vá đường tắt).</summary>
        internal void DesignColors()
        {
            var loader = Loader;
            var temp = CaptureScene();
            try
            {
                int n = temp.ScrewCount;
                if (n == 0 || n % PuzzleObject.BoxCapacity != 0) { SetReport($"Tổng số ốc ({n}) phải chia hết cho 3.", MessageType.Error); return; }
                if (!EditorUtility.DisplayDialog("Tô màu theo lời giải",
                        "Màu của mọi ốc và thứ tự hộp sẽ bị thay. Có thể hoàn tác bằng Ctrl+Z.", "Tô lại", "Huỷ")) return;

                var g = LevelAnalysis.Analyze(temp, loader.PiecePrefab, loader.ScrewPrefab);
                if (Enumerable.Range(0, n).Any(s => g.blockers[s].Any(p => g.pieceCore[p])))
                { SetReport("Có ốc bị lõi chặn vĩnh viễn, sửa trước khi tô màu.", MessageType.Error); return; }

                int used = temp.CountScrews().Count;
                var spec = new LevelDesigner.Spec
                {
                    colors = used >= 3 ? used : Mathf.Clamp(n / 6, 3, 8),
                    target = DifficultyTray[_difficulty],
                    emphasizeTraps = _difficulty >= 3,
                };
                var r = LevelDesigner.Design(g, spec, System.Environment.TickCount);
                if (r == null) { SetReport("Không dựng được: có ốc không bao giờ tháo được.", MessageType.Error); return; }

                var screws = SceneScrews();
                for (int i = 0; i < screws.Count; i++)
                {
                    Undo.RecordObject(screws[i], "Tô màu theo lời giải");
                    screws[i].Setup(r.colors[i]);
                    EditorUtility.SetDirty(screws[i]);
                }
                Undo.RecordObject(_level, "Tô màu theo lời giải");
                _level.boxOrder = r.order;
                _level.solution = new List<int>();
                EditorUtility.SetDirty(_level);
                MarkSceneDirty();
                _solutionStep = null;
                SetReport($"Đã tô {n} ốc, {spec.colors} màu, {r.order.Count} hộp. Chơi hoàn hảo cần {r.minTray} ô khay (mục tiêu {spec.target})" +
                          $"{(r.certain ? "" : ", chưa chắc chắn")}; người chơi tham lam thua {r.greedyLoss:P0} số ván.\n" +
                          "Bấm \"Chạy Solver\" để xem chỉ số đầy đủ, rồi \"Lưu\".",
                          r.OnTarget(spec.target) ? MessageType.Info : MessageType.Warning);
            }
            finally { DestroyImmediate(temp); }
        }

        private void SetReport(string text, MessageType type)
        {
            _report = text;
            _reportType = type;
            Repaint();
        }

        // ====================================================================
        //  Scene view: đánh dấu ốc bị che, đặt / xoá ốc
        // ====================================================================
        private void OnSceneGUI(SceneView view)
        {
            if (_level == null || EditorApplication.isPlaying || Puzzle == null) { Tools.hidden = false; return; }
            var e = Event.current;
            if (e.type == EventType.Repaint && _showBlocked) DrawBlockedMarkers();
            if (e.type == EventType.Repaint && _showSolution && _solutionStep != null) DrawSolution();
            if (e.type == EventType.Repaint && _showHolds) DrawHoldCounts();

            Tools.hidden = _placeMode || (_voxelMode && (_voxelTool != VoxelTool.Edit || VoxelTarget() != null));   // ẩn gizmo Move/Rotate để click không bị nó "nuốt"
            if (_voxelMode) { HandleVoxelScene(view, e); return; }
            if (!_placeMode) return;

            view.wantsMouseMove = true;
            // Giữ quyền điều khiển chuột trong Scene view: click không chọn object khác.
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            if (e.type == EventType.MouseMove || e.type == EventType.KeyDown || e.type == EventType.KeyUp) view.Repaint();

            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if (e.type == EventType.Repaint)
            {
                if (e.shift) DrawDeletePreview(ray);
                else DrawPlacePreview(EvaluatePlacement(ray, e.control));
            }

            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
            {
                if (e.shift)
                {
                    var target = FindScrewAt(ray);
                    if (target != null) { Undo.DestroyObjectImmediate(target.gameObject); MarkSceneDirty(); }
                }
                else
                {
                    var p = EvaluatePlacement(ray, e.control);
                    if (p.valid) PlaceScrew(p);
                    else if (!string.IsNullOrEmpty(p.message)) view.ShowNotification(new GUIContent(p.message), 1.5f);
                }
                e.Use();
                Repaint();
            }
        }

        /// <summary>Ghi số thứ tự tháo của đường tối ưu cạnh từng ốc. Scene đổi số ốc thì bỏ (lời giải đã cũ).</summary>
        private void DrawSolution()
        {
            var screws = SceneScrews();
            if (screws.Count != _solutionStep.Length) return;
            var style = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = Color.white;
            var bg = new Color(0.1f, 0.1f, 0.1f, 0.85f);
            for (int i = 0; i < screws.Count; i++)
            {
                if (_solutionStep[i] <= 0) continue;
                var s = screws[i];
                Vector3 p = s.transform.position + s.Outward * (Screw.SurfaceDepth + 0.35f);
                Handles.BeginGUI();
                Vector2 gp = HandleUtility.WorldToGUIPoint(p);
                var rect = new Rect(gp.x - 13, gp.y - 10, 26, 20);
                EditorGUI.DrawRect(rect, bg);
                GUI.Label(rect, _solutionStep[i].ToString(), style);
                Handles.EndGUI();
            }
        }

        private static void DrawBlockedMarkers()
        {
            Physics.SyncTransforms();
            foreach (var s in SceneScrews())
            {
                if (!s.IsBlocked()) continue;
                Vector3 c = s.transform.position + s.Outward * (Screw.SurfaceDepth + 0.06f);
                float r = 0.27f;
                // Ốc ẩn (bị mảnh khác đè sát): vòng tím + chấm, vẽ đè lên trên nên vẫn thấy qua mảnh che.
                if (BuriedUnder(c - s.Outward * 0.06f, s.Outward, s.GetComponentInParent<Piece>()) != null)
                {
                    Handles.color = new Color(0.75f, 0.35f, 1f, 0.95f);
                    Handles.DrawWireDisc(c, s.Outward, r, 3f);
                    Handles.DrawSolidDisc(c, s.Outward, r * 0.35f);
                    continue;
                }
                Handles.color = new Color(1f, 0.25f, 0.25f, 0.95f);
                Handles.DrawWireDisc(c, s.Outward, r, 3f);
                Vector3 a = s.transform.right * r * 0.7f, b = s.transform.up * r * 0.7f;
                Handles.DrawLine(c - a - b, c + a + b, 3f);
                Handles.DrawLine(c - a + b, c + a - b, 3f);
            }
        }

        internal struct Placement
        {
            public bool valid;
            public bool blocked;
            public Piece piece;
            public Piece cover;             // mảnh đè sát lên chỗ đặt (ốc ẩn), null nếu không có
            public Piece pierced;           // Ctrl: mảnh trên cùng mà tia chuột xuyên qua
            public Vector3 localPosition;   // gốc ốc (toạ độ local của mảnh)
            public Vector3 localDirection;  // hướng rút (local của mảnh)
            public Vector3 surface;         // điểm trên mặt mảnh (thế giới)
            public Vector3 normal;          // hướng rút (thế giới)
            public string message;
        }

        /// <summary>
        /// Tia chuột chạm mảnh nào, mặt nào; tính vị trí ốc đã snap và kiểm tra các luật đặt ốc.
        /// </summary>
        internal static Placement EvaluatePlacement(Ray ray, bool pierce = false)
        {
            var result = new Placement();
            var puzzle = Puzzle;
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Ignore)
                .OrderBy(h => h.distance)
                .Where(h => { var pc = h.collider.GetComponentInParent<Piece>(); return pc != null && pc.transform.parent == puzzle.transform; })
                .ToList();
            if (hits.Count == 0) return result;
            var hit = hits[0];
            if (pierce)
            {
                // Ctrl: bỏ qua mảnh trên cùng, đặt lên mặt mảnh nằm ngay bên dưới nó (ốc ẩn).
                var top = hit.collider.GetComponentInParent<Piece>();
                result.pierced = top;
                hit = hits.FirstOrDefault(h => h.collider.GetComponentInParent<Piece>() != top);
                if (hit.collider == null) { result.piece = top; result.message = "Phía sau " + top.name + " không có mảnh nào."; return result; }
            }

            var piece = hit.collider.GetComponentInParent<Piece>();
            var t = piece.transform;
            result.piece = piece;
            Vector3 lp = t.InverseTransformPoint(hit.point);
            Vector3 ln = t.InverseTransformDirection(hit.normal);
            Vector3 n;
            Vector3 half = piece.Size * 0.5f;

            if (piece.Shape == PieceShape.Voxel)
            {
                // Voxel: mặt ô theo trục có thành phần pháp tuyến lớn nhất. Ốc snap theo lưới nửa ô
                // (giữa mặt ô, hoặc giữa 2 / 4 ô liền nhau), không vừa thì lùi về giữa mặt ô bị trúng.
                float cs = Piece.CellSize;
                int axis = Mathf.Abs(ln.x) > Mathf.Abs(ln.y) ? (Mathf.Abs(ln.x) > Mathf.Abs(ln.z) ? 0 : 2) : (Mathf.Abs(ln.y) > Mathf.Abs(ln.z) ? 1 : 2);
                float sign = Mathf.Sign(ln[axis]);
                n = Vector3.zero; n[axis] = sign;
                var cell = Vector3Int.RoundToInt((lp - n * cs * 0.25f) / cs);
                Vector3 center = (Vector3)cell * cs + n * cs * 0.5f;
                lp[axis] = center[axis];
                for (int a = 0; a < 3; a++)
                    if (a != axis) lp[a] = Snap(lp[a], cs * 0.5f);
                if (!HeadFits(piece, lp, n))
                {
                    if (!HeadFits(piece, center, n)) { result.message = "Đầu ốc phải nằm trọn trên mặt phẳng của khối (mặt này bị ô khác chắn)."; return result; }
                    lp = center;
                }
            }
            else if (piece.Shape == PieceShape.Box)
            {
                // Mặt hộp = trục có thành phần pháp tuyến lớn nhất.
                int axis = Mathf.Abs(ln.x) > Mathf.Abs(ln.y) ? (Mathf.Abs(ln.x) > Mathf.Abs(ln.z) ? 0 : 2) : (Mathf.Abs(ln.y) > Mathf.Abs(ln.z) ? 1 : 2);
                float sign = Mathf.Sign(ln[axis]);
                n = Vector3.zero; n[axis] = sign;
                lp[axis] = sign * half[axis];
                for (int a = 0; a < 3; a++)
                {
                    if (a == axis) continue;
                    float lim = half[a] - HeadRadius;
                    if (lim < -1e-4f) { result.message = "Mặt này quá hẹp để đặt ốc (cần rộng ≥ 0.5)."; return result; }
                    lp[a] = Mathf.Clamp(Snap(lp[a], FaceSnap), -Mathf.Max(lim, 0f), Mathf.Max(lim, 0f));
                }
            }
            else if (piece.Shape != PieceShape.Cylinder)
            {
                // Lăng trụ (tam giác, lục giác, L, T, chữ thập): mặt đỉnh/đáy (pháp tuyến ±Y) hoặc một mặt bên phẳng.
                Vector3 raw = lp;
                if (Mathf.Abs(ln.y) > 0.7f)
                {
                    float sign = Mathf.Sign(ln.y);
                    n = new Vector3(0, sign, 0);
                    lp = new Vector3(Snap(lp.x, FaceSnap), sign * half.y, Snap(lp.z, FaceSnap));
                    raw.y = lp.y;
                }
                else
                {
                    n = new Vector3(ln.x, 0, ln.z).normalized;
                    float lim = half.y - HeadRadius;
                    if (lim < -1e-4f) { result.message = "Khối quá mỏng để đặt ốc ở mặt bên (dày cần ≥ 0.5)."; return result; }
                    lp.y = Mathf.Clamp(Snap(lp.y, FaceSnap), -Mathf.Max(lim, 0f), Mathf.Max(lim, 0f));
                    raw.y = lp.y;
                }
                // Mặt không phải hình chữ nhật nên không kẹp toạ độ được: thử điểm đã snap, không vừa thì thử điểm chạm gốc.
                if (!HeadFits(piece, lp, n))
                {
                    if (!HeadFits(piece, raw, n)) { result.message = "Đầu ốc phải nằm trọn trong mặt mảnh (đưa chuột vào xa mép hơn)."; return result; }
                    lp = raw;
                }
            }
            else
            {
                float r = half.x, h = half.y;
                if (Mathf.Abs(ln.y) > 0.7f)
                {
                    // Nắp trụ
                    float sign = Mathf.Sign(ln.y);
                    n = new Vector3(0, sign, 0);
                    var radial = new Vector2(Snap(lp.x, FaceSnap), Snap(lp.z, FaceSnap));
                    float lim = r - HeadRadius;
                    if (lim < -1e-4f) { result.message = "Nắp trụ quá nhỏ để đặt ốc (đường kính cần ≥ 0.5)."; return result; }
                    if (radial.magnitude > lim) radial = radial.normalized * Mathf.Max(lim, 0f);
                    lp = new Vector3(radial.x, sign * h, radial.y);
                }
                else
                {
                    // Thân trụ: góc quanh trục Y snap theo 15°, độ cao snap theo lưới.
                    float deg = Snap(Mathf.Atan2(lp.z, lp.x) * Mathf.Rad2Deg, 15f) * Mathf.Deg2Rad;
                    n = new Vector3(Mathf.Cos(deg), 0, Mathf.Sin(deg));
                    float lim = h - HeadRadius;
                    if (lim < -1e-4f) { result.message = "Trụ quá thấp để đặt ốc ở thân (cao cần ≥ 0.5)."; return result; }
                    lp = n * r + Vector3.up * Mathf.Clamp(Snap(lp.y, FaceSnap), -Mathf.Max(lim, 0f), Mathf.Max(lim, 0f));
                }
            }

            result.localDirection = n;
            result.localPosition = lp - n * Screw.SurfaceDepth;
            result.surface = t.TransformPoint(lp);
            result.normal = t.TransformDirection(n);

            if (piece.IsCore) { result.message = "Không đặt ốc lên lõi (lõi không bao giờ rơi)."; return result; }
            foreach (var s in SceneScrews())
                if (TooClose(HeadPoint(s), s.Outward, result.surface, result.normal))
                { result.message = $"Quá gần ốc khác (cần cách ≥ {MinScrewSpacing})."; return result; }

            result.blocked = Screw.ScanPath(result.surface, result.normal, piece, null);
            result.cover = BuriedUnder(result.surface, result.normal, piece);
            if (result.cover != null && result.cover.IsCore) { result.message = "Bị lõi đè lên: ốc không bao giờ tháo được."; return result; }
            result.valid = true;
            return result;
        }

        /// <summary>
        /// Đầu ốc (bán kính <see cref="HeadRadius"/>) tại điểm lp, pháp tuyến n (toạ độ local của mảnh) có nằm trọn trên mặt phẳng đó không:
        /// bắn tia từ ngoài vào ở tâm và 8 điểm quanh vành, mọi tia phải chạm chính mảnh này ở cùng độ cao mặt.
        /// </summary>
        /// <summary>
        /// Mảnh KHÁC đang đè sát lên mặt tại điểm <paramref name="surface"/> (ốc đặt ở đây là ốc ẩn, chỉ thấy khi nhìn xuyên).
        /// Dò một khối cầu nhỏ ngay phía ngoài mặt; null nếu phía ngoài là khoảng trống.
        /// </summary>
        internal static Piece BuriedUnder(Vector3 surface, Vector3 normal, Piece own)
        {
            foreach (var col in Physics.OverlapSphere(surface + normal * 0.1f, 0.05f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (col.GetComponentInParent<Screw>() != null) continue;
                var p = col.GetComponentInParent<Piece>();
                if (p != null && p != own) return p;
            }
            return null;
        }

        internal static bool HeadFits(Piece piece, Vector3 lp, Vector3 n)
        {
            var t = piece.transform;
            Vector3 wn = t.TransformDirection(n).normalized;
            Vector3 center = t.TransformPoint(lp);
            Vector3 a = Vector3.Cross(wn, Mathf.Abs(wn.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 b = Vector3.Cross(wn, a);
            var cols = piece.GetComponentsInChildren<Collider>().Where(c => c.enabled && c.GetComponentInParent<Screw>() == null).ToArray();
            const float lift = 0.2f;
            for (int i = 0; i <= 8; i++)
            {
                Vector3 p = center;
                if (i > 0)
                {
                    float ang = (i - 1) * Mathf.PI / 4f;
                    p += (a * Mathf.Cos(ang) + b * Mathf.Sin(ang)) * HeadRadius * 0.95f;
                }
                var ray = new Ray(p + wn * lift, -wn);
                bool onFace = false;
                foreach (var c in cols)
                    if (c.Raycast(ray, out var hit, lift + 0.05f) && Mathf.Abs(hit.distance - lift) < 0.02f) { onFace = true; break; }
                if (!onFace) return false;
            }
            return true;
        }

        internal Screw PlaceScrew(Placement p)
        {
            var loader = Loader;
            // InstantiatePrefab để ốc vẫn liên kết với prefab Screw.
            var go = (GameObject)PrefabUtility.InstantiatePrefab(loader.ScrewPrefab.gameObject, p.piece.transform);
            go.transform.localPosition = p.localPosition;
            go.transform.localRotation = LevelLoader.ScrewRotation(p.localDirection);
            go.name = $"Screw_{_brush}";
            var screw = go.GetComponent<Screw>();
            screw.Setup(_brush);
            // Ghi màu vào dữ liệu được serialize (Setup chỉ đổi màu hiển thị lúc này).
            var so = new SerializedObject(screw);
            so.FindProperty("color").enumValueIndex = (int)_brush;
            so.ApplyModifiedPropertiesWithoutUndo();
            Undo.RegisterCreatedObjectUndo(go, "Đặt ốc");
            MarkSceneDirty();
            return screw;
        }

        private static void DrawPlacePreview(Placement p)
        {
            if (p.piece == null) return;
            var col = p.valid ? new Color(0.3f, 1f, 0.4f) : new Color(1f, 0.3f, 0.3f);
            Vector3 c = p.surface + p.normal * 0.03f;
            Handles.color = new Color(col.r, col.g, col.b, 0.35f);
            Handles.DrawSolidDisc(c, p.normal, HeadRadius);
            Handles.color = col;
            Handles.DrawWireDisc(c, p.normal, HeadRadius, 2f);

            // Đường rút ốc: đỏ nếu có mảnh chặn.
            Handles.color = p.blocked ? new Color(1f, 0.3f, 0.3f) : Color.white;
            Handles.DrawDottedLine(c, c + p.normal * 2f, 4f);

            // Ctrl: khung tím quanh mảnh bị xuyên qua.
            if (p.pierced != null)
            {
                var b = new Bounds(p.pierced.transform.position, Vector3.zero);
                foreach (var r in p.pierced.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                Handles.color = new Color(0.75f, 0.35f, 1f);
                Handles.DrawWireCube(b.center, b.size);
            }
            string text = !p.valid ? p.message
                : p.cover != null ? $"Đặt được (ốc ẩn dưới {p.cover.name})"
                : p.blocked ? "Đặt được (ốc này đang bị che)" : "Đặt được";
            if (p.pierced != null) text = $"Xuyên qua: {p.pierced.name}\n" + text;
            if (p.valid)
            {
                // Thân ốc xuyên qua những mảnh nào: các mảnh đó cũng được ốc này giữ.
                var pins = new List<Piece>();
                Screw.FindPinnedAt(p.surface, p.normal, p.piece, pins);
                if (pins.Count > 0) text += "\nGhim thêm: " + string.Join(", ", pins.Select(x => x.name));
            }
            var style = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = col }, fontSize = 12 };
            Handles.Label(c + p.normal * 0.4f, text, style);
        }

        /// <summary>Ốc gần tia chuột nhất (trong bán kính 0.3 quanh đầu ốc), ưu tiên ốc gần camera.</summary>
        private static Screw FindScrewAt(Ray ray)
        {
            return SceneScrews()
                .Select(s => (s, d: HandleUtility.DistancePointLine(HeadPoint(s), ray.origin, ray.origin + ray.direction * 500f),
                              z: Vector3.Dot(HeadPoint(s) - ray.origin, ray.direction)))
                .Where(x => x.d < 0.3f && Vector3.Dot(x.s.Outward, -ray.direction) > 0f)   // chỉ ốc quay mặt về phía mình
                .OrderBy(x => x.z)
                .Select(x => x.s)
                .FirstOrDefault();
        }

        private static void DrawDeletePreview(Ray ray)
        {
            var target = FindScrewAt(ray);
            var red = new Color(1f, 0.30f, 0.30f);
            var style = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = red }, fontSize = 12 };
            if (target == null) return;
            Vector3 c = HeadPoint(target) + target.Outward * 0.05f;
            Handles.color = red;
            Handles.DrawWireDisc(c, target.Outward, 0.3f, 3f);
            Handles.Label(c + target.Outward * 0.4f, "Click để xoá", style);
        }
    }
}
