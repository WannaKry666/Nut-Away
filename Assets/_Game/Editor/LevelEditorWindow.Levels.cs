using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Level Editor — quản lý danh sách màn: xoá, đổi thứ tự, nhân bản, đánh số lại tên file,
    /// và bảng tổng quan mọi màn (kèm độ khó đo bằng Solver, lưu đệm trong Library/).
    /// </summary>
    public partial class LevelEditorWindow
    {
        private static readonly Regex LevelFileName = new Regex(@"^Level_\d+$");
        private const string StatsPath = "Library/NutAwayLevelStats.json";

        [SerializeField] private bool _showList = true;
        private Vector2 _listScroll;

        // ====================================================================
        //  Nút quản lý màn (hàng thứ hai của mục Level)
        // ====================================================================
        private void DrawLevelManageButtons()
        {
            var db = FindDatabase();
            int index = db != null && _level != null ? db.levels.IndexOf(_level) : -1;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(index <= 0))
                    if (GUILayout.Button(new GUIContent("▲ Lên", "Đổi chỗ với màn trước (tên file đổi theo)"))) { MoveLevel(-1); GUIUtility.ExitGUI(); }
                using (new EditorGUI.DisabledScope(index < 0 || index >= db.levels.Count - 1))
                    if (GUILayout.Button(new GUIContent("▼ Xuống", "Đổi chỗ với màn sau (tên file đổi theo)"))) { MoveLevel(+1); GUIUtility.ExitGUI(); }
                using (new EditorGUI.DisabledScope(_level == null))
                    if (GUILayout.Button(new GUIContent("Nhân bản", "Chép màn này thành màn mới ngay phía sau"))) { DuplicateLevel(); GUIUtility.ExitGUI(); }

                var oldBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(1f, 0.55f, 0.55f);   // đỏ nhạt: tránh bấm nhầm
                bool del;
                using (new EditorGUI.DisabledScope(_level == null))
                    del = GUILayout.Button(new GUIContent("Xoá level", "Xoá level đang mở (file vào Thùng rác) và đổi tên các màn sau cho khớp số thứ tự"));
                GUI.backgroundColor = oldBg;
                if (del) { DeleteLevel(); GUIUtility.ExitGUI(); }
            }
        }

        /// <summary>Đổi chỗ màn đang mở với màn trước (-1) hoặc sau (+1).</summary>
        internal void MoveLevel(int delta)
        {
            var db = FindDatabase();
            int i = db != null ? db.levels.IndexOf(_level) : -1;
            int j = i + delta;
            if (i < 0 || j < 0 || j >= db.levels.Count) return;
            if (!ConfirmLeave()) return;
            (db.levels[i], db.levels[j]) = (db.levels[j], db.levels[i]);
            Undo.ClearUndo(db);   // tên file đổi theo nên không hoàn tác bằng Ctrl+Z được
            EditorUtility.SetDirty(db);
            RenumberFiles(db);
            ShowNotification(new GUIContent($"{_level.name} — vị trí {j + 1}"));
        }

        /// <summary>Chép màn đang mở thành file mới, chèn ngay sau nó rồi mở bản sao.</summary>
        internal void DuplicateLevel()
        {
            if (!ConfirmLeave()) return;
            var db = FindDatabase();
            string src = AssetDatabase.GetAssetPath(_level);
            string dst = AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(src).Replace('\\', '/') + "/Level_copy.asset");
            if (!AssetDatabase.CopyAsset(src, dst)) { Debug.LogError($"Không chép được {src}"); return; }
            var copy = AssetDatabase.LoadAssetAtPath<LevelData>(dst);
            if (db != null)
            {
                int i = db.levels.IndexOf(_level);
                db.levels.Insert(i >= 0 ? i + 1 : db.levels.Count, copy);
                Undo.ClearUndo(db);
                EditorUtility.SetDirty(db);
                RenumberFiles(db);
            }
            AssetDatabase.SaveAssets();
            _level = copy;
            LoadIntoScene();
            ShowNotification(new GUIContent($"Đã nhân bản thành {copy.name}"));
        }

        /// <summary>
        /// Xoá level đang mở: gỡ khỏi LevelDatabase, chuyển file vào Thùng rác của hệ điều hành,
        /// đổi tên các màn phía sau (Level_08 → Level_07 ...) cho khớp số thứ tự mới, rồi mở màn kế bên.
        /// Không có Undo (file đã rời project) — lấy lại từ Thùng rác nếu xoá nhầm.
        /// </summary>
        internal void DeleteLevel(bool ask = true)
        {
            var db = FindDatabase();
            int index = db != null ? db.levels.IndexOf(_level) : -1;
            string where = index >= 0 ? $" (vị trí {index + 1}/{db.levels.Count})" : "";
            string after = index >= 0 && index < db.levels.Count - 1 ? "\nCác màn phía sau sẽ lùi lên 1 số và được đổi tên file cho khớp." : "";
            if (ask && !EditorUtility.DisplayDialog("Xoá level",
                    $"Xoá {_level.name}{where}?{after}\n\nFile được chuyển vào Thùng rác, không hoàn tác được bằng Ctrl+Z.",
                    "Xoá", "Huỷ")) return;

            string path = AssetDatabase.GetAssetPath(_level);
            if (db != null && index >= 0)
            {
                db.levels.RemoveAt(index);
                Undo.ClearUndo(db);   // lịch sử Undo cũ của database trỏ tới file đã xoá
                EditorUtility.SetDirty(db);
            }
            Undo.ClearUndo(_level);
            if (!AssetDatabase.MoveAssetToTrash(path))
            {
                Debug.LogError($"Không chuyển được {path} vào Thùng rác.");
                return;
            }
            if (db != null) RenumberFiles(db);

            // Mở màn kế bên (màn đứng vào chỗ vừa xoá, nếu không có thì màn trước).
            _level = null;
            if (db != null && db.levels.Count > 0)
                _level = db.levels[Mathf.Clamp(index, 0, db.levels.Count - 1)];
            if (_level != null) LoadIntoScene();
            else ReplaceScenePieces(new List<PieceData>(), "Xoá level");
            ShowNotification(new GUIContent("Đã xoá level"));
        }

        /// <summary>
        /// Đổi tên mọi file kiểu Level_NN cho khớp vị trí trong database (vị trí 7 → Level_07).
        /// Hai bước qua tên tạm, để đổi chỗ hai màn không bị trùng tên giữa chừng. File tên khác thì giữ nguyên.
        /// </summary>
        internal static void RenumberFiles(LevelDatabase db)
        {
            var todo = new List<(LevelData lv, string wanted)>();
            for (int i = 0; i < db.levels.Count; i++)
            {
                var lv = db.levels[i];
                if (lv == null) continue;
                string wanted = $"Level_{i + 1:00}";
                // File mới nhân bản (Level_copy...) cũng được đánh số.
                if (lv.name != wanted && (LevelFileName.IsMatch(lv.name) || lv.name.StartsWith("Level_copy"))) todo.Add((lv, wanted));
            }
            if (todo.Count == 0) { AssetDatabase.SaveAssets(); return; }

            var errors = new List<string>();
            for (int k = 0; k < todo.Count; k++)
            {
                string err = AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(todo[k].lv), $"__renum_{k}");
                if (!string.IsNullOrEmpty(err)) errors.Add($"{todo[k].lv.name}: {err}");
            }
            foreach (var (lv, wanted) in todo)
            {
                string err = AssetDatabase.RenameAsset(AssetDatabase.GetAssetPath(lv), wanted);
                if (!string.IsNullOrEmpty(err)) errors.Add($"{lv.name} → {wanted}: {err}");
            }
            AssetDatabase.SaveAssets();
            if (errors.Count > 0) Debug.LogWarning("Không đổi tên được:\n" + string.Join("\n", errors));
        }

        // ====================================================================
        //  Danh sách màn
        // ====================================================================
        [System.Serializable] private class StatEntry { public string guid, hash; public int minTray; public bool certain; public float greedyLoss; }
        [System.Serializable] private class StatFile { public List<StatEntry> entries = new List<StatEntry>(); }
        private static StatFile _stats;

        private static StatFile Stats
        {
            get
            {
                if (_stats != null) return _stats;
                try { _stats = File.Exists(StatsPath) ? JsonUtility.FromJson<StatFile>(File.ReadAllText(StatsPath)) : null; }
                catch { _stats = null; }
                return _stats ??= new StatFile();
            }
        }

        private static void SaveStats() => File.WriteAllText(StatsPath, JsonUtility.ToJson(Stats, true));

        /// <summary>Mã băm nội dung màn (mảnh, ốc, thứ tự hộp): đổi gì là kết quả đo cũ hết hiệu lực.</summary>
        private static string ContentHash(LevelData lv) =>
            Hash128.Compute(Fingerprint(lv.pieces) + "#" + string.Join(",", lv.boxOrder)).ToString();

        private static StatEntry FindStat(LevelData lv)
        {
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(lv));
            string hash = ContentHash(lv);
            return Stats.entries.FirstOrDefault(e => e.guid == guid && e.hash == hash);
        }

        private static void StoreStat(LevelData lv, LevelSolver.Metrics m)
        {
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(lv));
            Stats.entries.RemoveAll(e => e.guid == guid);
            Stats.entries.Add(new StatEntry { guid = guid, hash = ContentHash(lv), minTray = m.minTray, certain = m.certain, greedyLoss = m.greedyLoss });
            SaveStats();
        }

        /// <summary>Đo độ khó một màn (file đã lưu) bằng Solver rồi lưu đệm. Có thể mất vài phút với màn lớn.</summary>
        internal static LevelSolver.Metrics MeasureLevel(LevelData lv)
        {
            var loader = Loader;
            var g = LevelAnalysis.Analyze(lv, loader.PiecePrefab, loader.ScrewPrefab);
            var m = LevelSolver.Measure(g, lv.boxOrder);
            StoreStat(lv, m);
            return m;
        }

        private void DrawLevelList()
        {
            var db = FindDatabase();
            _showList = EditorGUILayout.Foldout(_showList, $"Danh sách màn ({(db != null ? db.levels.Count : 0)})", true, EditorStyles.foldoutHeader);
            if (!_showList || db == null) return;

            const float wNum = 26, wName = 80, wSmall = 40, wTray = 46, wLoss = 46, wBtn = 40;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("#", EditorStyles.miniBoldLabel, GUILayout.Width(wNum));
                GUILayout.Label("File", EditorStyles.miniBoldLabel, GUILayout.Width(wName));
                GUILayout.Label(new GUIContent("Mảnh"), EditorStyles.miniBoldLabel, GUILayout.Width(wSmall));
                GUILayout.Label(new GUIContent("Ốc"), EditorStyles.miniBoldLabel, GUILayout.Width(wSmall));
                GUILayout.Label(new GUIContent("Màu"), EditorStyles.miniBoldLabel, GUILayout.Width(wSmall));
                GUILayout.Label(new GUIContent("Hộp", "Số ốc mỗi màu khớp số hộp"), EditorStyles.miniBoldLabel, GUILayout.Width(wSmall));
                GUILayout.Label(new GUIContent("Khay", "Ô khay tối thiểu khi chơi hoàn hảo (0 dễ → 4 cực khó). ? = chưa đo hoặc đã sửa sau lần đo"), EditorStyles.miniBoldLabel, GUILayout.Width(wTray));
                GUILayout.Label(new GUIContent("Thua", "Tỉ lệ ván người chơi tham lam thua"), EditorStyles.miniBoldLabel, GUILayout.Width(wLoss));
                GUILayout.FlexibleSpace();
            }

            LevelData open = null, measure = null;
            _listScroll = EditorGUILayout.BeginScrollView(_listScroll, GUILayout.Height(Mathf.Min(22 * db.levels.Count + 6, 240)));
            for (int i = 0; i < db.levels.Count; i++)
            {
                var lv = db.levels[i];
                var row = EditorGUILayout.BeginHorizontal(GUILayout.Height(20));
                if (lv == _level && lv != null) EditorGUI.DrawRect(row, new Color(0.25f, 0.5f, 1f, 0.25f));
                GUILayout.Label((i + 1).ToString(), GUILayout.Width(wNum));
                if (lv == null)
                {
                    GUILayout.Label("(trống)", EditorStyles.miniLabel);
                    EditorGUILayout.EndHorizontal();
                    continue;
                }
                if (GUILayout.Button(lv.name, EditorStyles.label, GUILayout.Width(wName))) open = lv;
                int screws = lv.ScrewCount;
                GUILayout.Label(lv.pieces.Count.ToString(), GUILayout.Width(wSmall));
                GUILayout.Label(screws.ToString(), GUILayout.Width(wSmall));
                GUILayout.Label(lv.CountScrews().Count.ToString(), GUILayout.Width(wSmall));
                bool ok = lv.Validate(out _);
                var okStyle = new GUIStyle(EditorStyles.label) { normal = { textColor = ok ? new Color(0.4f, 0.85f, 0.4f) : new Color(1f, 0.4f, 0.4f) } };
                GUILayout.Label(ok ? "✓" : "✗", okStyle, GUILayout.Width(wSmall));
                var st = FindStat(lv);
                string tray = st == null ? "?" : st.minTray < 0 ? "✗" : st.minTray + (st.certain ? "" : "~");
                GUILayout.Label(new GUIContent(tray, st != null && st.minTray < 0 ? "Không giải được với thứ tự hộp hiện tại" : null), GUILayout.Width(wTray));
                GUILayout.Label(st == null ? "" : $"{st.greedyLoss:P0}", GUILayout.Width(wLoss));
                using (new EditorGUI.DisabledScope(!ok))
                    if (GUILayout.Button(new GUIContent("Đo", "Chạy Solver cho màn này (file đã lưu)"), EditorStyles.miniButton, GUILayout.Width(wBtn))) measure = lv;
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();

            if (GUILayout.Button("Đo tất cả màn chưa đo")) { MeasureAllUnmeasured(db); GUIUtility.ExitGUI(); }

            if (open != null && open != _level && ConfirmLeave()) { _level = open; LoadIntoScene(); GUIUtility.ExitGUI(); }
            if (measure != null)
            {
                var m = MeasureLevel(measure);
                ShowNotification(new GUIContent(m.minTray < 0 ? $"{measure.name}: không giải được" : $"{measure.name}: khay {m.minTray}, thua {m.greedyLoss:P0}"));
                GUIUtility.ExitGUI();
            }
        }

        private void MeasureAllUnmeasured(LevelDatabase db)
        {
            var todo = db.levels.Where(lv => lv != null && lv.Validate(out _) && FindStat(lv) == null).ToList();
            if (todo.Count == 0) { ShowNotification(new GUIContent("Màn nào cũng đã đo")); return; }
            if (!EditorUtility.DisplayDialog("Đo độ khó",
                    $"Chạy Solver cho {todo.Count} màn. Unity sẽ đứng trong lúc đo (màn lớn mất vài phút).\n" +
                    "Chỉ huỷ được giữa hai màn.", "Đo", "Huỷ")) return;
            try
            {
                for (int i = 0; i < todo.Count; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Đo độ khó", $"{todo[i].name} ({i + 1}/{todo.Count})", (float)i / todo.Count)) break;
                    MeasureLevel(todo[i]);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            Repaint();
        }
    }
}
