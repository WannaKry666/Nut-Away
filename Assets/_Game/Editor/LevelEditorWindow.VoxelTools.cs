using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Level Editor — công cụ dựng hình nhanh:
    ///  - Nạp mô hình có sẵn từ VoxelLibrary.
    ///  - Công cụ voxel: Thêm/Xoá ô (file chính), Tô mảnh, Chọn ô → Tách thành mảnh mới.
    ///  - Gộp mảnh, dịch 1 ô, xoay 90° các mảnh đang chọn.
    ///  - Tự đặt ốc (dùng chung thuật toán với LevelBuilder).
    /// Các thao tác đổi cấu trúc (tách, gộp, nạp, tự đặt ốc) dựng lại toàn bộ mảnh từ dữ liệu, nên chỉ cần một bước Undo.
    /// </summary>
    public partial class LevelEditorWindow
    {
        internal enum VoxelTool { Edit, Paint, Select }

        [SerializeField] private VoxelTool _voxelTool = VoxelTool.Edit;
        [SerializeField] private int _modelIndex = 2;        // mặc định: Gà con (mô hình số 3)
        [SerializeField] private int _autoScrewCount;        // 0 = tự chọn theo số mảnh
        [SerializeField] private int _autoHiddenPercent = 20; // % ốc tối đa nằm hẳn dưới mảnh khác (ốc ẩn)
        private readonly HashSet<Vector3Int> _selCells = new HashSet<Vector3Int>();
        private Piece _selPiece;
        private static string[] _modelNames;

        private static readonly GUIContent[] VoxelToolLabels =
        {
            new GUIContent("Thêm/Xoá ô", "Click thêm ô sát mặt, Shift + Click xoá ô"),
            new GUIContent("Tô mảnh", "Click lên mảnh để tô màu \"Màu mảnh mới\""),
            new GUIContent("Chọn ô", "Click chọn/bỏ chọn ô để tách thành mảnh mới"),
        };

        // ====================================================================
        //  Dữ liệu ↔ scene
        // ====================================================================
        private static List<PieceData> CaptureScenePieces() =>
            ScenePieces().Select(p => LevelLoader.ToData(p, Puzzle.transform)).ToList();

        /// <summary>Thay mọi mảnh trong scene bằng <paramref name="pieces"/> (một bước Undo). Chọn các mảnh có tên trong <paramref name="select"/>.</summary>
        internal void ReplaceScenePieces(List<PieceData> pieces, string undoName, ICollection<string> select = null)
        {
            var puzzle = Puzzle;
            var loader = Loader;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            for (int i = puzzle.transform.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(puzzle.transform.GetChild(i).gameObject);
            var picked = new List<Object>();
            foreach (var pd in pieces)
            {
                var piece = LevelLoader.CreatePiece(pd, loader.PiecePrefab, loader.ScrewPrefab, puzzle.transform);
                Undo.RegisterCreatedObjectUndo(piece.gameObject, undoName);
                if (select != null && select.Contains(pd.name)) picked.Add(piece.gameObject);
            }
            Undo.SetCurrentGroupName(undoName);
            Undo.CollapseUndoOperations(group);
            Selection.objects = picked.ToArray();
            _selPiece = null;
            _selCells.Clear();
            _solutionStep = null;
            _report = "";
            MarkSceneDirty();
            Repaint();
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Đổi ô và ốc của <paramref name="src"/> sang khung (vị trí, góc xoay) khác. Thất bại nếu mảnh lệch lưới
        /// (góc xoay không phải bội 90° hoặc vị trí lệch nửa ô) so với khung đích.
        /// </summary>
        private static string MapToFrame(PieceData src, Vector3 dstPos, Quaternion dstRot, out List<Vector3Int> cells, out List<ScrewData> screws)
        {
            float cs = Piece.CellSize;
            cells = new List<Vector3Int>();
            screws = new List<ScrewData>();
            var rel = Quaternion.Inverse(dstRot) * Quaternion.Euler(src.rotation);
            foreach (var axis in new[] { Vector3.right, Vector3.up, Vector3.forward })
            {
                var v = rel * axis;
                if (Mathf.Abs(Mathf.Abs(v.x) + Mathf.Abs(v.y) + Mathf.Abs(v.z) - 1f) > 0.01f)
                    return $"{src.name} xoay lệch (không phải bội 90°) so với mảnh khác";
            }
            var srcRot = Quaternion.Euler(src.rotation);
            foreach (var c in src.cells)
            {
                Vector3 q = Quaternion.Inverse(dstRot) * (src.position + srcRot * ((Vector3)c * cs) - dstPos) / cs;
                var r = Vector3Int.RoundToInt(q);
                if ((q - (Vector3)r).sqrMagnitude > 0.02f * 0.02f) return $"{src.name} lệch lưới ô so với mảnh khác (dời mảnh theo bước {cs})";
                cells.Add(r);
            }
            foreach (var s in src.screws)
                screws.Add(new ScrewData
                {
                    localPosition = Quaternion.Inverse(dstRot) * (src.position + srcRot * s.localPosition - dstPos),
                    localDirection = rel * s.localDirection,
                    color = s.color,
                });
            return null;
        }

        /// <summary>Đưa mọi mảnh voxel về chung một khung (vị trí mảnh đầu, không xoay) — dạng mà thuật toán tự đặt ốc cần.</summary>
        private static List<PieceData> ToCommonGrid(List<PieceData> pieces, out string error)
        {
            error = null;
            var bad = pieces.Where(p => p.shape != PieceShape.Voxel).Select(p => p.name).ToList();
            if (bad.Count > 0) { error = "Tự đặt ốc chỉ dùng cho màn toàn mảnh Voxel. Mảnh khác hình: " + string.Join(", ", bad.Take(5)); return null; }
            Vector3 origin = pieces[0].position;
            var list = new List<PieceData>();
            foreach (var p in pieces)
            {
                error = MapToFrame(p, origin, Quaternion.identity, out var cells, out var screws);
                if (error != null) return null;
                var np = LevelBuilder.ClonePiece(p);
                np.position = origin;
                np.rotation = Vector3.zero;
                np.cells = cells;
                np.screws = screws;
                np.size = ShapeMeshes.VoxelBounds(cells, Piece.CellSize).size;
                list.Add(np);
            }
            return list;
        }

        private static string UniqueName(IEnumerable<PieceData> pieces, string baseName)
        {
            var names = new HashSet<string>(pieces.Select(p => p.name));
            if (!names.Contains(baseName)) return baseName;
            for (int i = 2; ; i++) if (!names.Contains($"{baseName}_{i}")) return $"{baseName}_{i}";
        }

        /// <summary>Ghi Undo cho mảnh và Body (Setup/SetCells đổi cả mesh, collider của Body).</summary>
        private static void RecordPiece(Piece p, string undoName)
        {
            Undo.RecordObject(p, undoName);
            var body = p.transform.Find("Body");
            if (body == null) return;
            Undo.RecordObject(body, undoName);
            foreach (var c in body.GetComponents<Component>()) Undo.RecordObject(c, undoName);
        }

        private static List<Piece> SelectedPieces()
        {
            var puzzle = Puzzle;
            return Selection.gameObjects.Select(g => g.GetComponentInParent<Piece>())
                .Where(p => p != null && puzzle != null && p.transform.parent == puzzle.transform).Distinct().ToList();
        }

        // ====================================================================
        //  5. Nạp mô hình từ VoxelLibrary
        // ====================================================================
        private static string[] ModelNames =>
            _modelNames ??= Enumerable.Range(1, VoxelLibrary.Count).Select(i => $"{i:00}. {VoxelLibrary.Get(i).name}").ToArray();

        private void DrawModelLoader()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                _modelIndex = EditorGUILayout.Popup("Mô hình có sẵn", Mathf.Clamp(_modelIndex, 0, VoxelLibrary.Count - 1), ModelNames);
                if (GUILayout.Button(new GUIContent("Nạp", "Thay vật thể trong scene bằng mô hình này (chưa có ốc)"), GUILayout.Width(50)))
                { LoadModel(_modelIndex + 1); GUIUtility.ExitGUI(); }
            }
        }

        internal void LoadModel(int number, bool ask = true)
        {
            if (ask && ScenePieces().Count > 0 &&
                !EditorUtility.DisplayDialog("Nạp mô hình", $"Thay toàn bộ vật thể trong scene bằng \"{VoxelLibrary.Get(number).name}\"? (Ctrl+Z để hoàn tác)", "Nạp", "Huỷ"))
                return;
            ReplaceScenePieces(VoxelLibrary.Get(number).ToPieces(), "Nạp mô hình");
            SetReport($"Đã nạp \"{VoxelLibrary.Get(number).name}\". Bước tiếp: \"Tự đặt ốc\" ở mục Ốc.", MessageType.Info);
        }

        // ====================================================================
        //  4. Công cụ voxel: thanh chọn + Tách
        // ====================================================================
        private void DrawVoxelToolbar()
        {
            var tool = (VoxelTool)GUILayout.Toolbar((int)_voxelTool, VoxelToolLabels);
            if (tool != _voxelTool) { _voxelTool = tool; SceneView.RepaintAll(); }
            if (_voxelTool == VoxelTool.Paint)
                EditorGUILayout.HelpBox("Click lên mảnh bất kỳ để tô \"Màu mảnh mới\" (ở trên).", MessageType.None);
            if (_voxelTool == VoxelTool.Select)
            {
                if (_selPiece == null) _selCells.Clear();
                EditorGUILayout.HelpBox(_selPiece == null
                    ? "Click lên ô của một mảnh voxel để chọn (click lại để bỏ chọn). Ô được chọn có viền vàng."
                    : $"Đã chọn {_selCells.Count}/{_selPiece.Cells.Count} ô của {_selPiece.name}.", MessageType.None);
                using (new EditorGUILayout.HorizontalScope())
                using (new EditorGUI.DisabledScope(_selPiece == null || _selCells.Count == 0))
                {
                    if (GUILayout.Button("Tách ô đã chọn thành mảnh mới")) { SplitSelection(); GUIUtility.ExitGUI(); }
                    if (GUILayout.Button("Bỏ chọn", GUILayout.Width(70))) { _selCells.Clear(); SceneView.RepaintAll(); }
                }
            }
        }

        /// <summary>Tách các ô đang chọn thành mảnh voxel mới (cùng vị trí, góc xoay); ốc nằm trên các ô đó đi theo.</summary>
        internal void SplitSelection()
        {
            if (_selPiece == null || _selCells.Count == 0) return;
            if (_selCells.Count >= _selPiece.Cells.Count) { SetReport("Đã chọn hết ô của mảnh: không có gì để tách.", MessageType.Warning); return; }
            var all = CaptureScenePieces();
            int idx = ScenePieces().IndexOf(_selPiece);
            var src = all[idx];
            var sel = new HashSet<Vector3Int>(_selCells);
            float cs = Piece.CellSize;

            var np = LevelBuilder.ClonePiece(src);
            np.name = UniqueName(all, src.name + "_tach");
            np.color = Palette[_newColor];
            np.cells = src.cells.Where(sel.Contains).ToList();
            src.cells = src.cells.Where(c => !sel.Contains(c)).ToList();
            // Gốc ốc nằm sâu SurfaceDepth (0.1) dưới mặt, tức là trong ô chứa nó.
            np.screws = src.screws.Where(s => sel.Contains(Vector3Int.RoundToInt(s.localPosition / cs))).ToList();
            src.screws = src.screws.Except(np.screws).ToList();
            src.size = ShapeMeshes.VoxelBounds(src.cells, cs).size;
            np.size = ShapeMeshes.VoxelBounds(np.cells, cs).size;
            all.Insert(idx + 1, np);
            ReplaceScenePieces(all, "Tách mảnh", new[] { np.name });
            SetReport($"Đã tách {np.cells.Count} ô thành {np.name} ({np.screws.Count} ốc đi theo).", MessageType.Info);
        }

        /// <summary>Gộp các mảnh voxel đang chọn vào mảnh đầu tiên (ô và ốc giữ nguyên vị trí trong thế giới).</summary>
        internal void MergePieces(List<Piece> selected)
        {
            var scene = ScenePieces();
            var idx = selected.Select(p => scene.IndexOf(p)).OrderBy(i => i).ToList();
            var all = CaptureScenePieces();
            var dst = all[idx[0]];
            if (idx.Any(i => all[i].shape != PieceShape.Voxel)) { SetReport("Chỉ gộp được các mảnh hình Voxel.", MessageType.Warning); return; }
            var cells = new HashSet<Vector3Int>(dst.cells);
            var dstRot = Quaternion.Euler(dst.rotation);
            foreach (int i in idx.Skip(1))
            {
                string err = MapToFrame(all[i], dst.position, dstRot, out var c, out var s);
                if (err != null) { SetReport("Không gộp được: " + err, MessageType.Warning); return; }
                cells.UnionWith(c);
                dst.screws.AddRange(s);
            }
            dst.cells = cells.ToList();
            dst.size = ShapeMeshes.VoxelBounds(dst.cells, Piece.CellSize).size;
            var drop = new HashSet<int>(idx.Skip(1));
            ReplaceScenePieces(all.Where((p, i) => !drop.Contains(i)).ToList(), "Gộp mảnh", new[] { dst.name });
            SetReport($"Đã gộp {idx.Count} mảnh vào {dst.name}.", MessageType.Info);
        }

        // ====================================================================
        //  Dịch 1 ô / xoay 90°
        // ====================================================================
        private void DrawPieceTransformButtons(List<Piece> selected)
        {
            if (selected.Count == 0) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent("Dịch 1 ô", "Khi đang vẽ voxel: phím mũi tên (X, Y), PageUp/PageDown (Z)"));
                if (GUILayout.Button("X−")) ShiftPieces(selected, Vector3Int.left);
                if (GUILayout.Button("X+")) ShiftPieces(selected, Vector3Int.right);
                if (GUILayout.Button("Y−")) ShiftPieces(selected, Vector3Int.down);
                if (GUILayout.Button("Y+")) ShiftPieces(selected, Vector3Int.up);
                if (GUILayout.Button("Z−")) ShiftPieces(selected, new Vector3Int(0, 0, -1));
                if (GUILayout.Button("Z+")) ShiftPieces(selected, new Vector3Int(0, 0, 1));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel(new GUIContent("Xoay 90°", "Xoay quanh ô giữa của mảnh đầu tiên được chọn (cả nhóm xoay cùng nhau)"));
                if (GUILayout.Button("Quanh X")) RotatePieces(selected, Vector3.right);
                if (GUILayout.Button("Quanh Y")) RotatePieces(selected, Vector3.up);
                if (GUILayout.Button("Quanh Z")) RotatePieces(selected, Vector3.forward);
            }
            if (selected.Count >= 2 && selected.All(p => p.Shape == PieceShape.Voxel))
                if (GUILayout.Button(new GUIContent($"Gộp {selected.Count} mảnh", "Gộp ô và ốc vào mảnh đứng trước trong Hierarchy")))
                { MergePieces(selected); GUIUtility.ExitGUI(); }
        }

        internal static void ShiftPieces(List<Piece> pieces, Vector3Int d)
        {
            foreach (var p in pieces)
            {
                Undo.RecordObject(p.transform, "Dịch mảnh");
                p.transform.localPosition = RoundPos(p.transform.localPosition + (Vector3)d * Piece.CellSize);
            }
            MarkSceneDirty();
        }

        /// <summary>
        /// Xoay 90° quanh trục (toạ độ của PuzzleObject). Tâm xoay là tâm một ô của mảnh đầu, nên tâm các ô
        /// vẫn nằm trên lưới cũ (không lệch nửa ô), các mảnh voxel vẫn khớp nhau để tự đặt ốc.
        /// </summary>
        internal static void RotatePieces(List<Piece> pieces, Vector3 axis)
        {
            var first = pieces[0];
            Vector3 pivot;
            if (first.Shape == PieceShape.Voxel)
            {
                var b = ShapeMeshes.VoxelBounds(first.Cells, Piece.CellSize);
                var cell = first.Cells.OrderBy(c => ((Vector3)c * Piece.CellSize - b.center).sqrMagnitude).First();
                pivot = first.transform.localPosition + first.transform.localRotation * ((Vector3)cell * Piece.CellSize);
            }
            else pivot = first.transform.localPosition;

            var q = Quaternion.AngleAxis(90f, axis);
            foreach (var p in pieces)
            {
                var t = p.transform;
                Undo.RecordObject(t, "Xoay mảnh");
                t.localPosition = RoundPos(pivot + q * (t.localPosition - pivot));
                var e = (q * t.localRotation).eulerAngles;
                t.localRotation = Quaternion.Euler(Snap(e.x, 90f), Snap(e.y, 90f), Snap(e.z, 90f));
            }
            MarkSceneDirty();
        }

        private static Vector3 RoundPos(Vector3 v) => new Vector3(Mathf.Round(v.x * 1000f) / 1000f, Mathf.Round(v.y * 1000f) / 1000f, Mathf.Round(v.z * 1000f) / 1000f);

        // ====================================================================
        //  Scene view: Tô mảnh, Chọn ô, phím dịch
        // ====================================================================
        private static Piece PieceUnder(Ray ray, out RaycastHit hit)
        {
            var puzzle = Puzzle;
            Physics.SyncTransforms();
            hit = Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Ignore)
                .OrderBy(h => h.distance)
                .FirstOrDefault(h => { var pc = h.collider.GetComponentInParent<Piece>(); return pc != null && pc.transform.parent == puzzle.transform; });
            return hit.collider != null ? hit.collider.GetComponentInParent<Piece>() : null;
        }

        private void HandlePaintScene(SceneView view, Event e)
        {
            view.wantsMouseMove = true;
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            if (e.type == EventType.MouseMove) view.Repaint();
            var piece = PieceUnder(HandleUtility.GUIPointToWorldRay(e.mousePosition), out _);
            if (e.type == EventType.Repaint && piece != null)
            {
                var r = piece.GetComponentInChildren<Renderer>();
                if (r != null) { Handles.color = Palette[_newColor]; Handles.DrawWireCube(r.bounds.center, r.bounds.size + Vector3.one * 0.05f); }
            }
            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
            {
                if (piece != null)
                {
                    RecordPiece(piece, "Tô mảnh");
                    piece.Setup(piece.Shape, piece.Size, Palette[_newColor], piece.IsCore);
                    EditorUtility.SetDirty(piece);
                    MarkSceneDirty();
                }
                e.Use();
                Repaint();
            }
        }

        private void HandleSelectScene(SceneView view, Event e)
        {
            view.wantsMouseMove = true;
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            if (e.type == EventType.MouseMove) view.Repaint();
            float cs = Piece.CellSize;
            var piece = PieceUnder(HandleUtility.GUIPointToWorldRay(e.mousePosition), out var hit);
            Vector3Int cell = default;
            bool onCell = piece != null && piece.Shape == PieceShape.Voxel;
            if (onCell)
            {
                cell = Vector3Int.RoundToInt(piece.transform.InverseTransformPoint(hit.point - hit.normal * cs * 0.25f) / cs);
                onCell = piece.Cells.Contains(cell);
            }

            if (e.type == EventType.Repaint)
            {
                var old = Handles.matrix;
                if (_selPiece != null)
                {
                    Handles.matrix = _selPiece.transform.localToWorldMatrix;
                    Handles.color = new Color(1f, 0.85f, 0.2f);
                    foreach (var c in _selCells) Handles.DrawWireCube((Vector3)c * cs, Vector3.one * cs * 1.04f);
                }
                if (onCell)
                {
                    Handles.matrix = piece.transform.localToWorldMatrix;
                    Handles.color = new Color(1f, 1f, 1f, 0.8f);
                    Handles.DrawWireCube((Vector3)cell * cs, Vector3.one * cs * 1.08f);
                }
                Handles.matrix = old;
            }

            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
            {
                if (onCell)
                {
                    if (piece != _selPiece) { _selPiece = piece; _selCells.Clear(); Selection.activeGameObject = piece.gameObject; }
                    if (!_selCells.Remove(cell)) _selCells.Add(cell);
                }
                e.Use();
                Repaint();
            }
        }

        /// <summary>Khi đang vẽ voxel: mũi tên dịch X/Y, PageUp/PageDown dịch Z các mảnh đang chọn. Trả về true nếu đã xử lý phím.</summary>
        private bool HandleShiftKeys(Event e)
        {
            if (e.type != EventType.KeyDown || e.alt || e.control || e.command) return false;
            Vector3Int d;
            switch (e.keyCode)
            {
                case KeyCode.LeftArrow: d = Vector3Int.left; break;
                case KeyCode.RightArrow: d = Vector3Int.right; break;
                case KeyCode.UpArrow: d = Vector3Int.up; break;
                case KeyCode.DownArrow: d = Vector3Int.down; break;
                case KeyCode.PageUp: d = new Vector3Int(0, 0, 1); break;
                case KeyCode.PageDown: d = new Vector3Int(0, 0, -1); break;
                default: return false;
            }
            var sel = SelectedPieces();
            if (sel.Count == 0) return false;
            ShiftPieces(sel, d);
            e.Use();
            Repaint();
            return true;
        }

        // ====================================================================
        //  1. Tự đặt ốc
        // ====================================================================
        private static int RoundUp3(int n) => (n + PuzzleObject.BoxCapacity - 1) / PuzzleObject.BoxCapacity * PuzzleObject.BoxCapacity;

        private void DrawAutoScrews()
        {
            int pieces = ScenePieces().Count;
            int auto = RoundUp3(Mathf.Max(12, 3 * pieces));
            using (new EditorGUILayout.HorizontalScope())
            {
                _autoScrewCount = Mathf.Max(0, EditorGUILayout.IntField(new GUIContent("Số ốc (0 = tự chọn)",
                    $"Làm tròn lên bội của 3. Tự chọn: 3 × số mảnh = {auto}. Mỗi mảnh luôn có ít nhất 2 ốc."), _autoScrewCount));
                if (GUILayout.Button(new GUIContent("Tự đặt ốc", "Chỉ cho màn toàn mảnh Voxel: đặt ốc sao cho mảnh nào cũng ≥2 ốc giữ, có ốc bị che và luôn tháo được"), GUILayout.Width(80)))
                { AutoPlaceScrews(); GUIUtility.ExitGUI(); }
            }
            _autoHiddenPercent = EditorGUILayout.IntSlider(new GUIContent("Ốc ẩn tối đa (%)",
                "Ốc đặt trên mặt bị mảnh khác đè sát: người chơi chỉ thấy khi nhấn giữ để nhìn xuyên. 0 = không có (màn dễ)."), _autoHiddenPercent, 0, 40);
        }

        internal void AutoPlaceScrews(bool ask = true)
        {
            var all = CaptureScenePieces();
            if (all.Count == 0) { SetReport("Chưa có mảnh nào.", MessageType.Warning); return; }
            var common = ToCommonGrid(all, out string err);
            if (common == null) { SetReport(err, MessageType.Error); return; }
            int existing = all.Sum(p => p.screws.Count);
            if (ask && existing > 0 && !EditorUtility.DisplayDialog("Tự đặt ốc", $"Thay {existing} ốc hiện có bằng ốc tự đặt? (Ctrl+Z để hoàn tác)", "Đặt lại", "Huỷ")) return;

            int target = RoundUp3(_autoScrewCount > 0 ? _autoScrewCount : Mathf.Max(12, 3 * all.Count));
            var loader = Loader;
            LevelData level = null;
            try
            {
                EditorUtility.DisplayProgressBar("Tự đặt ốc", $"Đang thử đặt {target} ốc...", 0.5f);
                level = LevelBuilder.AutoScrews(common, target, System.Environment.TickCount & 0xFFFF, loader.PiecePrefab, loader.ScrewPrefab,
                                                out err, out int attempt, hiddenRatio: _autoHiddenPercent / 100f);
                if (level == null)
                {
                    SetReport("Không đặt được ốc: " + err + "\nGợi ý: mảnh cần ít nhất 2 mặt lộ ra; chừa khe 1 ô giữa các mảnh để có ốc bị che; thử đổi số ốc.",
                              MessageType.Error);
                    return;
                }
                int n = level.ScrewCount;
                ReplaceScenePieces(level.pieces, "Tự đặt ốc");
                SetReport($"Đã đặt {n} ốc (lần thử {attempt}, ẩn {LevelBuilder.HiddenScrews(level).Count}). Ốc đang cùng màu đỏ: bấm \"Tự tô màu + thứ tự hộp\" ở mục Hộp.", MessageType.Info);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (level != null) DestroyImmediate(level);
            }
        }
    }
}
