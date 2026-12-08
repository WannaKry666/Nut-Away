using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Cửa sổ thiết kế level: menu Tools > Nut Away > Level Editor.
    ///
    /// Cách làm việc:
    ///   1. Chọn một LevelData rồi bấm "Nạp vào scene". Level được dựng dưới object "Level" của scene Game.
    ///   2. Chỉnh trực tiếp trong Scene view:
    ///      - Ván: kéo bằng công cụ Move/Rotate có sẵn của Unity; sửa Size/Color trong Inspector của Plate.
    ///      - Ốc: bật "Đặt ốc", click lên ván để thêm, Shift + click để xoá.
    ///   3. Bấm "Lưu" để ghi scene trở lại file LevelData.
    ///
    /// Mọi thao tác đều có Undo (Ctrl+Z) vì đi qua các hàm Undo.* của Unity.
    ///
    /// Code nằm trong thư mục Editor nên Unity không đưa nó vào bản build game.
    /// </summary>
    public class LevelEditorWindow : EditorWindow
    {
        private enum TargetDifficulty { Dễ, Khó }

        private static readonly Color[] PlatePalette =
        {
            new Color(0.90f, 0.72f, 0.48f), new Color(0.55f, 0.78f, 0.62f), new Color(0.62f, 0.70f, 0.92f),
            new Color(0.92f, 0.62f, 0.66f), new Color(0.76f, 0.66f, 0.90f), new Color(0.95f, 0.85f, 0.55f),
        };

        private const float ScrewSnap = 0.05f;
        private const float PlateSnap = 0.25f;

        private LevelData _level;
        private Vector2 _scroll;

        // Ván mới
        private Vector2 _newSize = new Vector2(3f, 1f);
        private int _newLayer;
        private int _newColorIndex;

        // Ốc
        private bool _placeMode;
        private ScrewColor _brush = ScrewColor.Red;
        private int _placeLayer = -1;   // -1 = ván trên cùng dưới con trỏ; >= 0 = chỉ đặt vào ván ở lớp này
        private bool _showBlocked = true;

        // Solver
        private string _report = "";
        private MessageType _reportType = MessageType.None;
        private TargetDifficulty _target = TargetDifficulty.Khó;

        [MenuItem("Tools/Nut Away/Level Editor")]
        public static void Open() => GetWindow<LevelEditorWindow>("Level Editor");

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            Undo.undoRedoPerformed += Repaint;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            SetToolsHidden(false);   // đóng cửa sổ thì trả lại gizmo Move/Rotate
            Undo.undoRedoPerformed -= Repaint;
        }

        // Inspector/Hierarchy thay đổi → vẽ lại cửa sổ để số liệu luôn đúng.
        private void OnHierarchyChange() => Repaint();
        private void OnSelectionChange() => Repaint();

        // ====================================================================
        //  Tìm các thành phần trong scene đang mở
        // ====================================================================
        private static LevelLoader FindLoader() => FindFirstObjectByType<LevelLoader>();

        private static List<Plate> ScenePlates()
        {
            var loader = FindLoader();
            if (loader == null || loader.LevelRoot == null) return new List<Plate>();
            return loader.LevelRoot.GetComponentsInChildren<Plate>().ToList();
        }

        // ====================================================================
        //  Giao diện cửa sổ
        // ====================================================================
        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            var loader = FindLoader();
            if (loader == null)
            {
                EditorGUILayout.HelpBox("Hãy mở scene Assets/_Game/Scenes/Game.unity (cần có LevelLoader).", MessageType.Warning);
                if (GUILayout.Button("Mở scene Game"))
                    EditorSceneManager.OpenScene("Assets/_Game/Scenes/Game.unity");
                EditorGUILayout.EndScrollView();
                return;
            }
            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Đang ở Play mode. Thoát Play mode để chỉnh level.", MessageType.Info);
                EditorGUILayout.EndScrollView();
                return;
            }

            DrawLevelSection(loader);
            if (_level == null) { EditorGUILayout.EndScrollView(); return; }

            EditorGUILayout.Space(8);
            DrawPlateSection(loader);
            EditorGUILayout.Space(8);
            DrawScrewSection();
            EditorGUILayout.Space(8);
            DrawBoxSection();
            EditorGUILayout.Space(8);
            DrawCheckSection();

            EditorGUILayout.EndScrollView();
        }

        private void DrawLevelSection(LevelLoader loader)
        {
            EditorGUILayout.LabelField("Level", EditorStyles.boldLabel);
            _level = (LevelData)EditorGUILayout.ObjectField("Level Data", _level, typeof(LevelData), false);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Tạo level mới")) CreateNewLevel(loader);
                using (new EditorGUI.DisabledScope(_level == null))
                {
                    if (GUILayout.Button("Nạp vào scene")) LoadIntoScene(loader);
                    if (GUILayout.Button("Lưu")) SaveFromScene();
                }
            }
            if (_level != null && GUILayout.Button("▶  Test Play", GUILayout.Height(28))) TestPlay();
        }

        private void DrawPlateSection(LevelLoader loader)
        {
            EditorGUILayout.LabelField("Ván", EditorStyles.boldLabel);
            _newSize = EditorGUILayout.Vector2Field("Kích thước", _newSize);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("3x1")) _newSize = new Vector2(3, 1);
                if (GUILayout.Button("1x3")) _newSize = new Vector2(1, 3);
                if (GUILayout.Button("2x2")) _newSize = new Vector2(2, 2);
                if (GUILayout.Button("4x1")) _newSize = new Vector2(4, 1);
            }
            _newLayer = EditorGUILayout.IntSlider("Lớp", _newLayer, 0, 9);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Màu ván");
                for (int i = 0; i < PlatePalette.Length; i++)
                    if (ColorButton(PlatePalette[i], i == _newColorIndex)) _newColorIndex = i;
            }

            if (GUILayout.Button("Thêm ván (giữa Scene view)")) AddPlate(loader);

            var selected = Selection.gameObjects.Select(g => g.GetComponentInParent<Plate>()).Where(p => p != null).Distinct().ToList();
            using (new EditorGUI.DisabledScope(selected.Count == 0))
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel($"Ván đang chọn ({selected.Count})");
                if (GUILayout.Button("Lớp +1")) ChangeLayer(selected, +1);
                if (GUILayout.Button("Lớp -1")) ChangeLayer(selected, -1);
                if (GUILayout.Button("Snap")) SnapPlates(selected);
            }
        }

        private void DrawScrewSection()
        {
            EditorGUILayout.LabelField("Ốc", EditorStyles.boldLabel);
            _placeMode = GUILayout.Toggle(_placeMode, _placeMode ? "Đang đặt ốc (bấm để tắt)" : "Bật chế độ đặt ốc", "Button", GUILayout.Height(24));
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Màu ốc");
                foreach (ScrewColor c in System.Enum.GetValues(typeof(ScrewColor)))
                    if (ColorButton(c.ToColor(), c == _brush)) _brush = c;
            }
            var layerOptions = new[] { "Trên cùng" }.Concat(Enumerable.Range(0, 10).Select(i => $"Lớp {i}")).ToArray();
            _placeLayer = EditorGUILayout.Popup("Đặt vào", _placeLayer + 1, layerOptions) - 1;
            if (_placeMode)
                EditorGUILayout.HelpBox("Click lên ván trong Scene view để đặt ốc. Vòng xanh = đặt được, vòng đỏ = không (có ghi lý do).\n" +
                                        "Shift + Click lên ốc để xoá.\n" +
                                        $"Các ốc cách nhau ≥ {MinScrewSpacing}; ốc đặt sát mép sẽ tự lùi vào trong ván.\n" +
                                        "Muốn đặt ốc vào ván đang bị ván khác che: chọn đúng lớp ở mục \"Đặt vào\".\n" +
                                        "Gizmo Move/Rotate tạm ẩn trong lúc đặt ốc.", MessageType.None);
            _showBlocked = EditorGUILayout.Toggle("Đánh dấu ốc bị che", _showBlocked);
        }

        private void DrawBoxSection()
        {
            EditorGUILayout.LabelField("Hộp", EditorStyles.boldLabel);

            // Hiển thị và chỉnh trực tiếp list boxOrder của asset bằng SerializedObject
            // (tự có kéo thả để đổi thứ tự, có Undo).
            var so = new SerializedObject(_level);
            EditorGUILayout.PropertyField(so.FindProperty("boxOrder"), new GUIContent("Thứ tự hộp"), true);
            so.ApplyModifiedProperties();

            using (new EditorGUILayout.HorizontalScope())
            {
                _target = (TargetDifficulty)EditorGUILayout.EnumPopup("Muốn level", _target);
                if (GUILayout.Button("Tự sinh thứ tự hộp")) GenerateBoxOrder();
            }
        }

        private void DrawCheckSection()
        {
            EditorGUILayout.LabelField("Kiểm tra", EditorStyles.boldLabel);

            // Lỗi sắp đặt ván: xoay nghiêng 3D, lệch lớp, hai ván cùng lớp đè lên nhau.
            var plates = ScenePlates();
            var issues = FindPlateIssues(plates, out bool autoFixable);
            if (issues.Count > 0)
            {
                EditorGUILayout.HelpBox(string.Join("\n", issues), MessageType.Warning);
                if (autoFixable && GUILayout.Button("Sửa tự động (xoay nghiêng / lệch lớp)")) FixPlates(plates);
            }

            var temp = CaptureScene();
            var counts = temp.CountScrews();
            string countText = counts.Count == 0 ? "(chưa có ốc)" :
                string.Join("   ", counts.OrderBy(k => k.Key).Select(k => $"{k.Key}: {k.Value}"));
            EditorGUILayout.LabelField("Số ốc", countText);

            if (temp.Validate(out var msg))
                EditorGUILayout.HelpBox("Số ốc và số hộp khớp nhau.", MessageType.Info);
            else
                EditorGUILayout.HelpBox(msg.TrimEnd(), MessageType.Error);
            DestroyImmediate(temp);

            if (GUILayout.Button("Chạy Solver")) RunSolver();
            if (!string.IsNullOrEmpty(_report))
                EditorGUILayout.HelpBox(_report, _reportType);
        }

        private static bool ColorButton(Color c, bool selected)
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = c;
            bool clicked = GUILayout.Button(selected ? "●" : "", GUILayout.Width(26), GUILayout.Height(20));
            GUI.backgroundColor = old;
            return clicked;
        }

        // ====================================================================
        //  Tạo / nạp / lưu
        // ====================================================================
        private void CreateNewLevel(LevelLoader loader)
        {
            string path = EditorUtility.SaveFilePanelInProject("Tạo level mới", NextLevelName(), "asset",
                                                               "Chọn nơi lưu level", "Assets/_Game/Levels");
            if (string.IsNullOrEmpty(path)) return;

            var lv = CreateInstance<LevelData>();
            AssetDatabase.CreateAsset(lv, path);

            // Thêm vào cuối LevelDatabase để level xuất hiện trong game.
            var db = FindDatabase();
            if (db != null)
            {
                Undo.RecordObject(db, "Thêm level vào database");
                db.levels.Add(lv);
                EditorUtility.SetDirty(db);
            }
            AssetDatabase.SaveAssets();

            _level = lv;
            LoadIntoScene(loader);
        }

        private static string NextLevelName()
        {
            int n = AssetDatabase.FindAssets("t:LevelData", new[] { "Assets/_Game/Levels" }).Length + 1;
            return $"Level_{n:00}";
        }

        private static LevelDatabase FindDatabase()
        {
            var guid = AssetDatabase.FindAssets("t:LevelDatabase").FirstOrDefault();
            return guid == null ? null : AssetDatabase.LoadAssetAtPath<LevelDatabase>(AssetDatabase.GUIDToAssetPath(guid));
        }

        private void LoadIntoScene(LevelLoader loader)
        {
            // Xoá các ván cũ (có Undo), rồi dựng lại từ LevelData.
            for (int i = loader.LevelRoot.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(loader.LevelRoot.GetChild(i).gameObject);

            foreach (var pd in _level.plates)
            {
                var plate = LevelLoader.CreatePlate(pd, loader.PlatePrefab, loader.ScrewPrefab, loader.LevelRoot);
                Undo.RegisterCreatedObjectUndo(plate.gameObject, "Nạp level");
            }
            _report = "";
            MarkSceneDirty();
        }

        /// <summary>Đọc các ván/ốc đang có trong scene thành một LevelData tạm (không lưu ra file).</summary>
        private LevelData CaptureScene()
        {
            var temp = CreateInstance<LevelData>();
            temp.hideFlags = HideFlags.HideAndDontSave;
            temp.plates = ScenePlates().Select(ToData).ToList();
            temp.boxOrder = _level != null ? new List<ScrewColor>(_level.boxOrder) : new List<ScrewColor>();
            return temp;
        }

        private static PlateData ToData(Plate plate)
        {
            var t = plate.transform;
            var pd = new PlateData
            {
                position = Round(t.position, 0.01f),
                rotation = Mathf.Round(Mathf.Repeat(VisibleAngle(t), 360f) * 10f) / 10f,
                layer = plate.Layer,
                size = plate.Size,
                color = plate.Color,
            };
            foreach (var s in plate.GetComponentsInChildren<Screw>())
                pd.screws.Add(new ScrewData { localPosition = Round(s.transform.localPosition, 0.01f), color = s.Color });
            return pd;
        }

        private static Vector2 Round(Vector3 v, float step)
            => new Vector2(Mathf.Round(v.x / step) * step, Mathf.Round(v.y / step) * step);

        private void SaveFromScene()
        {
            Undo.RecordObject(_level, "Lưu level");
            _level.plates = ScenePlates().Select(ToData).ToList();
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

        private static void MarkSceneDirty() => EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        // ====================================================================
        //  Ván
        // ====================================================================
        private void AddPlate(LevelLoader loader)
        {
            Vector3 center = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
            var pd = new PlateData
            {
                position = new Vector2(Snap(center.x, PlateSnap), Snap(center.y, PlateSnap)),
                layer = _newLayer,
                size = _newSize,
                color = PlatePalette[_newColorIndex],
            };
            var plate = LevelLoader.CreatePlate(pd, loader.PlatePrefab, loader.ScrewPrefab, loader.LevelRoot);
            Undo.RegisterCreatedObjectUndo(plate.gameObject, "Thêm ván");
            Selection.activeGameObject = plate.gameObject;

            // Đổi màu cho ván kế tiếp để các ván cạnh nhau dễ phân biệt.
            _newColorIndex = (_newColorIndex + 1) % PlatePalette.Length;
        }

        private static void ChangeLayer(List<Plate> plates, int delta)
        {
            foreach (var p in plates)
            {
                Undo.RecordObject(p.transform, "Đổi lớp ván");
                int layer = Mathf.Max(0, p.Layer + delta);
                var pos = p.transform.position;
                p.transform.position = new Vector3(pos.x, pos.y, -layer * Plate.LayerSpacing);
            }
            MarkSceneDirty();
        }

        private static void SnapPlates(List<Plate> plates)
        {
            foreach (var p in plates)
            {
                Undo.RecordObject(p.transform, "Snap ván");
                var pos = p.transform.position;
                p.transform.position = new Vector3(Snap(pos.x, PlateSnap), Snap(pos.y, PlateSnap), -p.Layer * Plate.LayerSpacing);
                p.transform.eulerAngles = new Vector3(0, 0, Snap(VisibleAngle(p.transform), 5f));
            }
            MarkSceneDirty();
        }

        private static float Snap(float v, float step) => Mathf.Round(v / step) * step;

        /// <summary>Góc xoay 2D (quanh Z) mà người chơi nhìn thấy, kể cả khi ván lỡ bị xoay nghiêng 3D.</summary>
        private static float VisibleAngle(Transform t)
        {
            var r = t.right;
            return Mathf.Atan2(r.y, r.x) * Mathf.Rad2Deg;
        }

        private static bool IsTilted(Plate p) => Vector3.Angle(p.transform.forward, Vector3.forward) > 0.5f;
        private static bool IsOffLayer(Plate p) => Mathf.Abs(p.transform.position.z + p.Layer * Plate.LayerSpacing) > 0.01f;

        private static List<string> FindPlateIssues(List<Plate> plates, out bool autoFixable)
        {
            var issues = new List<string>();
            autoFixable = false;
            for (int i = 0; i < plates.Count; i++)
            {
                var p = plates[i];
                string name = $"Ván #{i + 1} (lớp {p.Layer})";
                if (IsTilted(p)) { issues.Add($"{name} bị xoay nghiêng 3D: game chỉ dùng xoay quanh trục Z."); autoFixable = true; }
                if (IsOffLayer(p)) { issues.Add($"{name} lệch khỏi vị trí Z của lớp."); autoFixable = true; }
                for (int j = i + 1; j < plates.Count; j++)
                    if (plates[j].Layer == p.Layer && Overlap(p, plates[j]))
                        issues.Add($"Ván #{i + 1} và #{j + 1} cùng lớp {p.Layer} mà đè lên nhau: ván phía trên phải ở lớp cao hơn (chọn ván rồi bấm \"Lớp +1\").");
            }
            return issues;
        }

        private static void FixPlates(List<Plate> plates)
        {
            foreach (var p in plates)
            {
                if (!IsTilted(p) && !IsOffLayer(p)) continue;
                Undo.RecordObject(p.transform, "Sửa ván");
                int layer = p.Layer;
                float angle = VisibleAngle(p.transform);
                var pos = p.transform.position;
                p.transform.SetPositionAndRotation(new Vector3(pos.x, pos.y, -layer * Plate.LayerSpacing),
                                                   Quaternion.Euler(0, 0, Mathf.Round(angle * 10f) / 10f));
            }
            MarkSceneDirty();
        }

        /// <summary>Hai ván (hình chữ nhật xoay trong mặt XY) có chồng lên nhau không. Dùng định lý trục tách (SAT).</summary>
        private static bool Overlap(Plate a, Plate b)
        {
            var ca = Corners(a);
            var cb = Corners(b);
            foreach (var axis in new[] { ca[1] - ca[0], ca[3] - ca[0], cb[1] - cb[0], cb[3] - cb[0] })
            {
                var n = axis.normalized;
                float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
                foreach (var c in ca) { float d = Vector2.Dot(c, n); minA = Mathf.Min(minA, d); maxA = Mathf.Max(maxA, d); }
                foreach (var c in cb) { float d = Vector2.Dot(c, n); minB = Mathf.Min(minB, d); maxB = Mathf.Max(maxB, d); }
                if (maxA <= minB || maxB <= minA) return false; // có khe hở trên trục này -> không chồng
            }
            return true;
        }

        private static Vector2[] Corners(Plate p)
        {
            // Thu nhỏ 2% để hai ván chỉ chạm mép không bị tính là đè.
            var h = p.Size * 0.49f;
            var rot = Quaternion.Euler(0, 0, VisibleAngle(p.transform));
            Vector2 c = p.transform.position;
            return new[] { new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), new Vector2(h.x, h.y), new Vector2(-h.x, h.y) }
                .Select(v => c + (Vector2)(rot * v)).ToArray();
        }

        // ====================================================================
        //  Scene view: nhãn lớp, đánh dấu ốc bị che, đặt/xoá ốc
        // ====================================================================
        private void OnSceneGUI(SceneView view)
        {
            if (_level == null || EditorApplication.isPlaying) { SetToolsHidden(false); return; }
            var plates = ScenePlates();
            var e = Event.current;

            if (e.type == EventType.Repaint) DrawOverlays(plates);

            if (!_placeMode) { SetToolsHidden(false); return; }

            // Ẩn gizmo Move/Rotate để click không bị mũi tên của chúng "cướp".
            SetToolsHidden(true);

            // Chiếm quyền click chuột trái để Unity không chọn object khác khi ta đặt ốc.
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);

            // Scene view mặc định không vẽ lại khi chỉ di chuột; bật để vòng xem trước chạy theo con trỏ.
            view.wantsMouseMove = true;
            Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);

            switch (e.type)
            {
                case EventType.MouseMove:
                case EventType.KeyDown when e.keyCode == KeyCode.LeftShift || e.keyCode == KeyCode.RightShift:
                case EventType.KeyUp when e.keyCode == KeyCode.LeftShift || e.keyCode == KeyCode.RightShift:
                    view.Repaint();
                    break;

                case EventType.Repaint:
                    if (e.shift) DrawDeletePreview(ray, plates);
                    else DrawPlacePreview(EvaluatePlacement(ray, plates));
                    break;

                case EventType.MouseDown when e.button == 0 && !e.alt:
                    if (e.shift)
                    {
                        var target = FindScrewToDelete(ray, plates);
                        if (target != null)
                        {
                            Undo.DestroyObjectImmediate(target.gameObject);
                            MarkSceneDirty();
                        }
                    }
                    else
                    {
                        var p = EvaluatePlacement(ray, plates);
                        if (p.valid) PlaceScrew(p);
                        else view.ShowNotification(new GUIContent(p.message), 1.5f);
                    }
                    e.Use();
                    break;
            }
        }

        // Unity có cờ Tools.hidden để ẩn gizmo Move/Rotate/Scale. Chỉ trả lại khi chính tool này đã ẩn nó.
        private bool _toolsHiddenByUs;
        private void SetToolsHidden(bool hide)
        {
            if (hide == _toolsHiddenByUs) return;
            Tools.hidden = hide;
            _toolsHiddenByUs = hide;
        }

        private void DrawOverlays(List<Plate> plates)
        {
            // Nhãn "L0, L1..." ở góc mỗi ván.
            var style = new GUIStyle(EditorStyles.whiteBoldLabel) { fontSize = 11 };
            foreach (var p in plates)
            {
                var corner = p.transform.TransformPoint(new Vector3(-p.Size.x * 0.5f + 0.15f, p.Size.y * 0.5f - 0.1f, -Plate.Thickness));
                Handles.Label(corner, $"L{p.Layer}", style);
            }

            if (!_showBlocked) return;

            // Vòng đỏ quanh ốc đang bị che (ở trạng thái ban đầu), tính bằng chính hình học của solver.
            var temp = CaptureScene();
            var solver = new LevelSolver(temp);
            Handles.color = new Color(1f, 0.2f, 0.2f, 0.9f);
            for (int i = 0; i < solver.ScrewCount; i++)
                if (solver.IsBlocked(i, 0))
                {
                    var w = solver.ScrewWorldPositions[i];
                    Handles.DrawWireDisc(new Vector3(w.x, w.y, -5f), Vector3.forward, 0.3f, 3f);
                }
            DestroyImmediate(temp);
        }

        // ====================================================================
        //  Luật đặt ốc
        // ====================================================================

        /// <summary>Hai tâm ốc phải cách nhau ít nhất chừng này (đường kính đầu ốc là 0.5).</summary>
        private const float MinScrewSpacing = 0.5f;

        /// <summary>Tâm ốc phải cách mép ván ít nhất chừng này, để đầu ốc không thò ra ngoài ván.</summary>
        private const float EdgeMargin = 0.2f;

        /// <summary>Kết quả kiểm tra một vị trí đặt ốc.</summary>
        private struct Placement
        {
            public bool valid;
            public Plate plate;
            public Vector3 local;     // vị trí trên ván (đã snap và kẹp vào trong ván)
            public Vector3 world;     // vị trí trong thế giới, dùng để vẽ xem trước
            public string message;    // lý do không đặt được, hoặc tên ván sẽ nhận ốc
        }

        /// <summary>
        /// Kiểm tra xem click tại tia <paramref name="ray"/> có đặt được ốc không.
        /// Cả vòng xem trước lẫn lúc click đều dùng hàm này, nên hai bên luôn khớp nhau.
        /// </summary>
        private Placement EvaluatePlacement(Ray ray, List<Plate> plates)
        {
            var r = new Placement();

            if (!PickPlate(ray, plates, _placeLayer, out var plate, out var local))
            {
                r.world = PointOnZ0(ray);
                if (_placeLayer >= 0 && PickPlate(ray, plates, -1, out var other, out _))
                    r.message = $"Ván ở đây thuộc lớp {other.Layer}, nhưng \"Đặt vào\" đang là Lớp {_placeLayer}";
                else
                    r.message = _placeLayer >= 0 ? $"Không có ván lớp {_placeLayer} ở đây" : "Không có ván ở đây";
                return r;
            }

            // Snap theo lưới rồi kẹp vào trong ván (cách mép EdgeMargin).
            float hx = Mathf.Max(0f, plate.Size.x * 0.5f - EdgeMargin);
            float hy = Mathf.Max(0f, plate.Size.y * 0.5f - EdgeMargin);
            local = new Vector3(Mathf.Clamp(Snap(local.x, ScrewSnap), -hx, hx),
                                Mathf.Clamp(Snap(local.y, ScrewSnap), -hy, hy), 0f);

            r.plate = plate;
            r.local = local;
            r.world = plate.transform.TransformPoint(local);

            // Không cho chồng lên ốc khác (xét mọi ván, vì nhìn từ camera chúng sẽ đè lên nhau).
            foreach (var pl in plates)
                foreach (var s in pl.GetComponentsInChildren<Screw>())
                {
                    float d = Vector2.Distance(s.transform.position, r.world);
                    if (d < MinScrewSpacing)
                    {
                        r.message = $"Quá sát ốc {s.Color} ở lớp {pl.Layer} ({d:0.00} < {MinScrewSpacing})";
                        return r;
                    }
                }

            r.valid = true;
            r.message = $"Lớp {plate.Layer} · {plate.Size.x:0.##}x{plate.Size.y:0.##}";
            return r;
        }

        private static Vector3 PointOnZ0(Ray ray)
            => new Plane(Vector3.forward, Vector3.zero).Raycast(ray, out float d) ? ray.GetPoint(d) : ray.origin;

        private void DrawPlacePreview(Placement p)
        {
            var at = new Vector3(p.world.x, p.world.y, -5f);   // vẽ phía trước mọi ván
            var main = p.valid ? new Color(0.30f, 1f, 0.45f) : new Color(1f, 0.30f, 0.30f);

            Handles.color = new Color(main.r, main.g, main.b, 0.25f);
            Handles.DrawSolidDisc(at, Vector3.forward, 0.25f);
            Handles.color = main;
            Handles.DrawWireDisc(at, Vector3.forward, 0.25f, 2.5f);
            if (p.valid)
            {
                // Chấm giữa mang màu ốc sắp đặt.
                Handles.color = _brush.ToColor();
                Handles.DrawSolidDisc(at, Vector3.forward, 0.12f);
            }

            var style = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = main }, fontSize = 12 };
            Handles.Label(at + Vector3.up * 0.55f, p.message, style);
        }

        // ====================================================================
        //  Đặt / xoá ốc
        // ====================================================================

        /// <summary>
        /// Tìm ván trước nhất (lớp cao nhất) nằm dưới con trỏ, trả về toạ độ local trên ván đó.
        /// <paramref name="onlyLayer"/> >= 0 thì chỉ xét ván ở lớp đó.
        /// </summary>
        private static bool PickPlate(Ray ray, List<Plate> plates, int onlyLayer, out Plate hitPlate, out Vector3 local)
        {
            // Cùng lớp thì ưu tiên ván thêm sau (nằm dưới cùng trong Hierarchy), vì thường đó là ván người dùng vừa đặt đè lên.
            foreach (var p in plates.OrderByDescending(p => p.Layer).ThenByDescending(p => p.transform.GetSiblingIndex()))
            {
                if (onlyLayer >= 0 && p.Layer != onlyLayer) continue;
                // Giao tia với mặt trước của ván.
                var plane = new Plane(p.transform.forward, p.transform.position - p.transform.forward * Plate.Thickness * 0.5f);
                if (!plane.Raycast(ray, out float d)) continue;
                var lp = p.transform.InverseTransformPoint(ray.GetPoint(d));
                if (Mathf.Abs(lp.x) <= p.Size.x * 0.5f && Mathf.Abs(lp.y) <= p.Size.y * 0.5f)
                {
                    hitPlate = p;
                    local = lp;
                    return true;
                }
            }
            hitPlate = null;
            local = default;
            return false;
        }

        private void PlaceScrew(Placement p)
        {
            var loader = FindLoader();

            // Dùng InstantiatePrefab để ốc vẫn liên kết với prefab Screw.
            var go = (GameObject)PrefabUtility.InstantiatePrefab(loader.ScrewPrefab.gameObject, p.plate.transform);
            go.transform.localPosition = p.local;
            go.transform.localRotation = Quaternion.identity;
            go.name = $"Screw_{_brush}";
            go.GetComponent<Screw>().Setup(_brush);
            // Ghi màu vào dữ liệu được serialize (Setup chỉ đổi màu hiển thị lúc này).
            var so = new SerializedObject(go.GetComponent<Screw>());
            so.FindProperty("color").enumValueIndex = (int)_brush;
            so.ApplyModifiedPropertiesWithoutUndo();

            Undo.RegisterCreatedObjectUndo(go, "Đặt ốc");
            MarkSceneDirty();
        }

        /// <summary>Ốc gần con trỏ nhất (trong bán kính 0.3), ưu tiên ốc ở lớp trên.</summary>
        private static Screw FindScrewToDelete(Ray ray, List<Plate> plates)
        {
            Vector2 p = PointOnZ0(ray);
            return plates.SelectMany(pl => pl.GetComponentsInChildren<Screw>().Select(s => (s, pl.Layer)))
                .Where(x => Vector2.Distance(x.s.transform.position, p) < 0.3f)
                .OrderByDescending(x => x.Layer)
                .Select(x => x.s)
                .FirstOrDefault();
        }

        private static void DrawDeletePreview(Ray ray, List<Plate> plates)
        {
            var target = FindScrewToDelete(ray, plates);
            var red = new Color(1f, 0.30f, 0.30f);
            var style = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = red }, fontSize = 12 };
            if (target == null)
            {
                Handles.Label(PointOnZ0(ray) + Vector3.up * 0.4f, "Không có ốc để xoá", style);
                return;
            }
            var at = new Vector3(target.transform.position.x, target.transform.position.y, -5f);
            Handles.color = red;
            Handles.DrawWireDisc(at, Vector3.forward, 0.32f, 3f);
            Handles.DrawLine(at + new Vector3(-0.2f, -0.2f), at + new Vector3(0.2f, 0.2f), 3f);
            Handles.DrawLine(at + new Vector3(-0.2f, 0.2f), at + new Vector3(0.2f, -0.2f), 3f);
            Handles.Label(at + Vector3.up * 0.55f, $"Xoá ốc {target.Color}", style);
        }

        // ====================================================================
        //  Solver và tự sinh thứ tự hộp
        // ====================================================================
        private void RunSolver()
        {
            var temp = CaptureScene();
            try
            {
                if (!temp.Validate(out var msg))
                {
                    _report = "Sửa lỗi số ốc / số hộp trước đã:\n" + msg.TrimEnd();
                    _reportType = MessageType.Error;
                    return;
                }

                var solver = new LevelSolver(temp);
                var r = solver.Analyze();

                if (r.aborted && !r.solvable)
                {
                    _report = $"Level quá lớn: đã duyệt {r.nodes:N0} trạng thái mà chưa kết luận được.";
                    _reportType = MessageType.Warning;
                }
                else if (!r.solvable)
                {
                    _report = $"KHÔNG giải được (đã duyệt {r.nodes:N0} trạng thái).\nThử đổi thứ tự hộp hoặc bấm \"Tự sinh thứ tự hộp\".";
                    _reportType = MessageType.Error;
                }
                else
                {
                    _report = $"Giải được.\n" +
                              $"Độ khó: {r.Difficulty} (bấm ngẫu nhiên thắng {r.randomWinRate:P0})\n" +
                              $"Khay cần dùng tối đa: {r.minTray} ô khi chơi tối ưu\n" +
                              $"Đã duyệt {r.nodes:N0} trạng thái.";
                    _reportType = MessageType.Info;
                    LogSolution(temp, r.solution);
                }
            }
            finally
            {
                DestroyImmediate(temp);
            }
        }

        // In lời giải ra Console: "1. Red (L1)  2. Blue (L0) ..."
        private static void LogSolution(LevelData level, List<int> solution)
        {
            var names = new List<string>();
            foreach (var p in level.plates)
                foreach (var s in p.screws)
                    names.Add($"{s.color} (L{p.layer}, {LevelSolver.LocalToWorld(p, s.localPosition)})");
            Debug.Log("[Solver] Lời giải: " + string.Join("  →  ", solution.Select((i, k) => $"{k + 1}. {names[i]}")));
        }

        private void GenerateBoxOrder()
        {
            var temp = CaptureScene();
            try
            {
                // Danh sách hộp cần có: mỗi màu (số ốc / 3) hộp.
                var needed = new List<ScrewColor>();
                foreach (var kv in temp.CountScrews())
                {
                    if (kv.Value % LevelData.BoxCapacity != 0)
                    {
                        _report = $"Màu {kv.Key} có {kv.Value} ốc, không chia hết cho 3.";
                        _reportType = MessageType.Error;
                        return;
                    }
                    for (int i = 0; i < kv.Value / LevelData.BoxCapacity; i++) needed.Add(kv.Key);
                }
                if (needed.Count == 0) return;

                // Thử nhiều cách xáo ngẫu nhiên, giữ lại cách giải được và gần với độ khó mong muốn nhất.
                var rng = new System.Random();
                List<ScrewColor> best = null;
                float bestScore = float.MaxValue;
                int tried = 0, solvable = 0;
                var seen = new HashSet<string>();

                for (int attempt = 0; attempt < 300 && tried < 80; attempt++)
                {
                    var order = needed.OrderBy(_ => rng.Next()).ToList();
                    if (!seen.Add(string.Join(",", order))) continue;
                    tried++;

                    temp.boxOrder = order;
                    var solver = new LevelSolver(temp);
                    if (!solver.TrySolve(LevelSolver.DefaultTrayCapacity, 100000, out _, out _, out _)) continue;
                    solvable++;

                    float win = solver.RandomWinRate(100);
                    float score = _target == TargetDifficulty.Dễ ? -win : win;   // Dễ: thắng nhiều; Khó: thắng ít
                    if (score < bestScore) { bestScore = score; best = order; }
                }

                if (best == null)
                {
                    _report = $"Đã thử {tried} thứ tự hộp, không cái nào giải được. Hãy sửa lại cách xếp ván/ốc.";
                    _reportType = MessageType.Error;
                    return;
                }

                Undo.RecordObject(_level, "Tự sinh thứ tự hộp");
                _level.boxOrder = best;
                EditorUtility.SetDirty(_level);
                _report = $"Đã thử {tried} thứ tự, {solvable} thứ tự giải được.\n" +
                          $"Chọn: {string.Join(", ", best)} (bấm ngẫu nhiên thắng {(_target == TargetDifficulty.Dễ ? -bestScore : bestScore):P0}).";
                _reportType = MessageType.Info;
            }
            finally
            {
                DestroyImmediate(temp);
            }
        }
    }
}
