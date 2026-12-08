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
    public class LevelEditorWindow : EditorWindow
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
        private static readonly string[] DifficultyNames = { "Dễ", "Vừa", "Khó" };
        private static readonly int[] DifficultyTray = { 0, 2, 3 };   // số ô khay mục tiêu

        [SerializeField] private LevelData _level;
        [SerializeField] private PieceShape _newShape = PieceShape.Box;
        [SerializeField] private Vector3 _newSize = new Vector3(2f, 2f, 0.2f);
        [SerializeField] private int _newColor;
        [SerializeField] private bool _newCore;
        [SerializeField] private bool _placeMode;
        [SerializeField] private ScrewColor _brush = ScrewColor.Red;
        [SerializeField] private bool _showBlocked = true;
        [SerializeField] private int _difficulty = 1;
        [SerializeField] private string _report = "";
        [SerializeField] private MessageType _reportType = MessageType.Info;
        private Vector2 _scroll;

        [MenuItem("Tools/Nut Away/Level Editor")]
        private static void Open() => GetWindow<LevelEditorWindow>("Level Editor");

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            Undo.undoRedoPerformed += Repaint;
            Selection.selectionChanged += Repaint;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            Undo.undoRedoPerformed -= Repaint;
            Selection.selectionChanged -= Repaint;
            Tools.hidden = false;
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
            DrawLevelSection();
            if (_level != null)
            {
                Separator(); DrawPieceSection();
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
                    if (GUILayout.Button("Lưu")) SaveFromScene();
                    if (GUILayout.Button("Test Play")) TestPlay();
                }
            }
            if (_level != null && HasUnsavedChanges())
                EditorGUILayout.HelpBox("Scene có thay đổi chưa lưu vào file level.", MessageType.None);
        }

        private void DrawPieceSection()
        {
            EditorGUILayout.LabelField("Mảnh", EditorStyles.boldLabel);
            _newShape = (PieceShape)EditorGUILayout.EnumPopup("Hình", _newShape);
            _newSize = EditorGUILayout.Vector3Field(_newShape == PieceShape.Cylinder ? "Kích thước (đường kính, cao, —)" : "Kích thước", _newSize);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Mẫu nhanh");
                if (GUILayout.Button("Tấm 2x2")) { _newShape = PieceShape.Box; _newSize = new Vector3(2, 2, 0.2f); }
                if (GUILayout.Button("Thanh")) { _newShape = PieceShape.Box; _newSize = new Vector3(2.4f, 0.3f, 0.3f); }
                if (GUILayout.Button("Khối")) { _newShape = PieceShape.Box; _newSize = Vector3.one; }
                if (GUILayout.Button("Trụ")) { _newShape = PieceShape.Cylinder; _newSize = new Vector3(0.8f, 1.2f, 0.8f); }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Màu");
                for (int i = 0; i < Palette.Length; i++)
                    if (ColorButton(Palette[i], i == _newColor)) _newColor = i;
            }
            _newCore = EditorGUILayout.Toggle(new GUIContent("Là lõi", "Lõi: khung giữ cố định, không có ốc, không bao giờ rơi."), _newCore);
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
            EditorGUILayout.HelpBox("Di chuyển/xoay mảnh bằng gizmo của Unity (phím W / E). Giữ Alt + kéo chuột trái để xoay góc nhìn.", MessageType.None);
        }

        private void DrawSelectedPiece(Piece p)
        {
            EditorGUI.BeginChangeCheck();
            var shape = (PieceShape)EditorGUILayout.EnumPopup("Hình", p.Shape);
            var size = EditorGUILayout.Vector3Field("Kích thước", p.Size);
            Color color = p.Color;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Màu");
                for (int i = 0; i < Palette.Length; i++)
                    if (ColorButton(Palette[i], Palette[i] == p.Color)) color = Palette[i];
            }
            bool core = EditorGUILayout.Toggle("Là lõi", p.IsCore);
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

        private void DrawScrewSection()
        {
            EditorGUILayout.LabelField("Ốc", EditorStyles.boldLabel);
            bool place = GUILayout.Toggle(_placeMode, _placeMode ? "Đang đặt ốc (bấm để tắt)" : "Bật chế độ đặt ốc", "Button", GUILayout.Height(24));
            if (place != _placeMode) { _placeMode = place; SceneView.RepaintAll(); }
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
                    "Shift + Click lên ốc để xoá. Alt + kéo để xoay góc nhìn.\n" +
                    $"Ốc cách nhau ≥ {MinScrewSpacing} và nằm trọn trong mặt mảnh (đặt sát mép sẽ tự lùi vào).",
                    MessageType.None);
            bool show = EditorGUILayout.Toggle("Đánh dấu ốc bị che", _showBlocked);
            if (show != _showBlocked) { _showBlocked = show; SceneView.RepaintAll(); }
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

        /// <summary>Tạo file level trống (chỉ có một mảnh lõi) và thêm vào cuối LevelDatabase.</summary>
        internal void CreateLevelAsset(string path)
        {
            var lv = CreateInstance<LevelData>();
            lv.pieces.Add(new PieceData { name = "Core", size = Vector3.one * 1.6f, color = Palette[7], isCore = true });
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
            Undo.RecordObject(_level, "Lưu level");
            _level.pieces = ScenePieces().Select(p => LevelLoader.ToData(p, Puzzle.transform)).ToList();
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
                sb.Append(p.name).Append(p.shape).Append(V(p.position)).Append(A(p.rotation)).Append(V(p.size))
                  .Append(ColorUtility.ToHtmlStringRGB(p.color)).Append(p.isCore).Append('|');
                foreach (var s in p.screws) sb.Append(V(s.localPosition)).Append(V(s.localDirection)).Append(s.color).Append('/');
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
        private List<string> FindProblems()
        {
            var list = new List<string>();
            var pieces = ScenePieces();
            if (!pieces.Any(p => p.IsCore)) list.Add("Chưa có mảnh lõi: không có gì giữ vật thể khi mọi mảnh đã rơi.");
            foreach (var p in pieces)
            {
                int n = p.GetComponentsInChildren<Screw>().Length;
                if (p.IsCore && n > 0) list.Add($"{p.name} là lõi nhưng có {n} ốc (lõi không bao giờ rơi, ốc trên lõi vẫn tháo được nhưng vô nghĩa).");
                if (!p.IsCore && n == 0) list.Add($"{p.name} không có ốc: sẽ rơi ngay khi vào game.");
                if (!p.IsCore && n == 1) list.Add($"{p.name} chỉ có 1 ốc: sẽ lủng lẳng ngay từ đầu.");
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
                var r = LevelAnalysis.Evaluate(g, temp.boxOrder, 20);
                if (!r.won)
                {
                    SetReport($"KHÔNG giải được với thứ tự hộp hiện tại (kẹt sau {r.moves}/{g.ScrewCount} nước).\n" +
                              "Thử \"Tự sinh thứ tự hộp\", hoặc kiểm tra có ốc nào bị lõi chặn vĩnh viễn không.", MessageType.Error);
                    return;
                }
                string diff = r.maxTray <= 1 ? "Dễ" : r.maxTray == 2 ? "Vừa" : "Khó";
                SetReport($"Giải được. Cần tối đa {r.maxTray}/{LevelAnalysis.TrayCapacity} ô khay → độ khó: {diff}.\n" +
                          $"Ốc bị che lúc đầu: {blocked}/{g.ScrewCount}. Số hộp: {temp.boxOrder.Count}.", MessageType.Info);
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
                var order = LevelAnalysis.GenerateBoxOrder(g, target, System.Environment.TickCount, out var r);
                if (order == null) { SetReport("Không tìm được thứ tự hộp nào giải được. Kiểm tra có ốc bị lõi chặn vĩnh viễn không.", MessageType.Error); return; }

                Undo.RecordObject(_level, "Tự sinh thứ tự hộp");
                _level.boxOrder = order;
                EditorUtility.SetDirty(_level);
                SetReport($"Đã sinh {order.Count} hộp. Mô phỏng: cần tối đa {r.maxTray} ô khay (mục tiêu {target})." +
                          (r.maxTray != target ? "\nKhông đạt đúng mục tiêu: hình dạng level này không cho phép, thử sửa vị trí ốc/màu ốc." : ""),
                          MessageType.Info);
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

            Tools.hidden = _placeMode;   // ẩn gizmo Move/Rotate để click không bị nó "nuốt"
            if (!_placeMode) return;

            view.wantsMouseMove = true;
            // Giữ quyền điều khiển chuột trong Scene view: click không chọn object khác.
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            if (e.type == EventType.MouseMove || e.type == EventType.KeyDown || e.type == EventType.KeyUp) view.Repaint();

            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if (e.type == EventType.Repaint)
            {
                if (e.shift) DrawDeletePreview(ray);
                else DrawPlacePreview(EvaluatePlacement(ray));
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
                    var p = EvaluatePlacement(ray);
                    if (p.valid) PlaceScrew(p);
                    else if (!string.IsNullOrEmpty(p.message)) view.ShowNotification(new GUIContent(p.message), 1.5f);
                }
                e.Use();
                Repaint();
            }
        }

        private static void DrawBlockedMarkers()
        {
            Physics.SyncTransforms();
            Handles.color = new Color(1f, 0.25f, 0.25f, 0.95f);
            foreach (var s in SceneScrews())
            {
                if (!s.IsBlocked()) continue;
                Vector3 c = s.transform.position + s.Outward * (Screw.SurfaceDepth + 0.06f);
                float r = 0.27f;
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
            public Vector3 localPosition;   // gốc ốc (toạ độ local của mảnh)
            public Vector3 localDirection;  // hướng rút (local của mảnh)
            public Vector3 surface;         // điểm trên mặt mảnh (thế giới)
            public Vector3 normal;          // hướng rút (thế giới)
            public string message;
        }

        /// <summary>
        /// Tia chuột chạm mảnh nào, mặt nào; tính vị trí ốc đã snap và kiểm tra các luật đặt ốc.
        /// </summary>
        internal static Placement EvaluatePlacement(Ray ray)
        {
            var result = new Placement();
            var puzzle = Puzzle;
            Physics.SyncTransforms();
            var hit = Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Ignore)
                .OrderBy(h => h.distance)
                .FirstOrDefault(h => { var pc = h.collider.GetComponentInParent<Piece>(); return pc != null && pc.transform.parent == puzzle.transform; });
            if (hit.collider == null) return result;

            var piece = hit.collider.GetComponentInParent<Piece>();
            var t = piece.transform;
            result.piece = piece;
            Vector3 lp = t.InverseTransformPoint(hit.point);
            Vector3 ln = t.InverseTransformDirection(hit.normal);
            Vector3 n;
            Vector3 half = piece.Size * 0.5f;

            if (piece.Shape == PieceShape.Box)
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
            result.valid = true;
            return result;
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

            string text = !p.valid ? p.message : p.blocked ? "Đặt được (ốc này đang bị che)" : "Đặt được";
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
