using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Chọn con ốc nên tháo tiếp theo (booster Gợi ý, hướng dẫn chạm ốc).
    ///
    /// Ưu tiên lời giải của Solver lưu trong <see cref="LevelData.solution"/>. Người chơi có thể đã đi khác lời giải,
    /// nên không đi theo đúng "bước thứ k" mà lấy ốc đầu tiên trong lời giải còn tháo được và không làm khay nguy hiểm:
    ///   1. Theo lời giải: ốc chưa tháo, không bị chặn, và vào thẳng được hộp đang mở hoặc khay còn ≥ 2 ô trống.
    ///   2. Không có (hoặc level chưa có lời giải): ốc tháo được vào thẳng hộp đang mở.
    ///   3. Không có nữa: ốc tháo được có hộp cùng màu sắp ra sớm nhất (cần khay còn ô trống).
    ///   4. Không còn nước nào: null.
    /// </summary>
    public static class HintPicker
    {
        /// <summary>Khay phải còn ít nhất chừng này ô trống thì mới gợi ý cho ốc vào khay (theo lời giải).</summary>
        private const int SafeFreeSlots = 2;

        public static Screw Pick(LevelData level, BoxQueue boxes, HoldingTray tray)
        {
            // Lấy mọi ốc còn trên vật thể. Mảnh lủng lẳng đã tách khỏi PuzzleObject nên phải tìm cả scene.
            var byIndex = new Dictionary<int, Screw>();
            var free = new List<Screw>();
            foreach (var s in Object.FindObjectsByType<Screw>(FindObjectsSortMode.None))
            {
                if (s.IsRemoved || s.IsMoving || s.IsBlocked()) continue;
                free.Add(s);
                if (s.Index >= 0) byIndex[s.Index] = s;
            }
            if (free.Count == 0) return null;

            int freeSlots = tray.Capacity - tray.Count;

            // 1) Theo lời giải.
            if (level != null && level.HasSolution)
            {
                foreach (int i in level.solution)
                {
                    if (!byIndex.TryGetValue(i, out var s)) continue;   // đã tháo hoặc đang bị chặn
                    if (boxes.FindOpenBox(s.Color) != null || freeSlots >= SafeFreeSlots) return s;
                }
            }

            // 2) Vào thẳng hộp.
            foreach (var s in free)
                if (boxes.FindOpenBox(s.Color) != null) return s;

            // 3) Hộp cùng màu sắp ra sớm nhất.
            if (freeSlots <= 0) return null;
            Screw best = null;
            int bestDist = int.MaxValue;
            foreach (var s in free)
            {
                int d = boxes.QueueDistance(s.Color);
                if (d >= 0 && d < bestDist) { bestDist = d; best = s; }
            }
            return best;
        }
    }
}
