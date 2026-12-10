using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Ghi lời giải của Solver vào LevelData.solution để booster Gợi ý dùng lúc chơi.
    ///
    /// Chỉ chạy phần tìm đường thắng (LevelSolver.MinTray), bỏ phần đo người chơi tham lam, nên nhanh hơn "Chạy Solver".
    /// Màn lớn vẫn có thể mất vài phút và Unity đứng trong lúc tìm.
    /// Từ CLI: <c>NutAway.EditorTools.HintSolutions.Write(5)</c> (mỗi lần một màn), <c>HintSolutions.Report()</c> để xem màn nào thiếu.
    /// </summary>
    public static class HintSolutions
    {
        private const string PiecePrefabPath = "Assets/_Game/Prefabs/Piece.prefab";
        private const string ScrewPrefabPath = "Assets/_Game/Prefabs/Screw.prefab";
        private const string DatabasePath = "Assets/_Game/Levels/LevelDatabase.asset";

        [MenuItem("Tools/Nut Away/Ghi lời giải cho Gợi ý (màn đang chọn)")]
        private static void WriteSelected()
        {
            var level = Selection.activeObject as LevelData;
            if (level == null) { EditorUtility.DisplayDialog("Gợi ý", "Chọn một file Level_XX trong Project trước.", "OK"); return; }
            Debug.Log(Write(level));
        }

        [MenuItem("Tools/Nut Away/Ghi lời giải cho Gợi ý (màn đang chọn)", true)]
        private static bool WriteSelectedValid() => Selection.activeObject is LevelData;

        [MenuItem("Tools/Nut Away/Kiểm tra lời giải Gợi ý")]
        private static void ReportMenu() => Debug.Log(Report());

        /// <summary>Ghi lời giải cho màn số <paramref name="number"/> (tính từ 1) trong LevelDatabase.</summary>
        public static string Write(int number)
        {
            var db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(DatabasePath);
            if (db == null || number < 1 || number > db.levels.Count || db.levels[number - 1] == null)
                return $"Không có màn {number}";
            return Write(db.levels[number - 1]);
        }

        /// <summary>Chạy Solver rồi ghi lời giải vào file level. Trả về một dòng báo cáo.</summary>
        public static string Write(LevelData level)
        {
            var piecePrefab = AssetDatabase.LoadAssetAtPath<Piece>(PiecePrefabPath);
            var screwPrefab = AssetDatabase.LoadAssetAtPath<Screw>(ScrewPrefabPath);
            var sw = System.Diagnostics.Stopwatch.StartNew();

            var g = LevelAnalysis.Analyze(level, piecePrefab, screwPrefab);
            var solution = new List<int>();
            int minTray = LevelSolver.MinTray(g, level.boxOrder, LevelSolver.DefaultBudget, out bool certain, solution, out long nodes);
            if (minTray < 0)
                return $"{level.name}: KHÔNG tìm được lời giải ({(certain ? "chắc chắn" : "vượt ngân sách")}, {nodes} nút)";

            Undo.RecordObject(level, "Ghi lời giải Gợi ý");
            level.solution = solution;
            EditorUtility.SetDirty(level);
            AssetDatabase.SaveAssetIfDirty(level);
            return $"{level.name}: {solution.Count} bước, khay {minTray}{(certain ? "" : "?")}, {sw.ElapsedMilliseconds / 1000f:0.0}s";
        }

        /// <summary>Liệt kê màn nào đã có / thiếu lời giải.</summary>
        public static string Report()
        {
            var db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(DatabasePath);
            var sb = new StringBuilder("Lời giải Gợi ý:\n");
            for (int i = 0; i < db.levels.Count; i++)
            {
                var lv = db.levels[i];
                if (lv == null) { sb.AppendLine($"{i + 1}: (ô trống)"); continue; }
                sb.AppendLine($"{i + 1} {lv.name}: " + (lv.HasSolution ? $"OK ({lv.solution.Count} bước)" : $"THIẾU ({lv.solution?.Count ?? 0}/{lv.ScrewCount})"));
            }
            int missing = db.levels.Count(lv => lv != null && !lv.HasSolution);
            sb.Append(missing == 0 ? "Đủ cả." : $"Thiếu {missing} màn.");
            return sb.ToString();
        }
    }
}
