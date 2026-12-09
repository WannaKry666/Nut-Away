using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Phân tích level trong Editor (không cần Play):
    ///
    /// 1) <see cref="Analyze"/>: dựng tạm level, với mỗi ốc ghi lại các mảnh đang chặn đường rút của nó.
    ///    Vì luật che không phụ thuộc góc nhìn, ta có một "đồ thị phụ thuộc" cố định:
    ///    ốc tháo được khi mọi mảnh chặn nó đã lủng lẳng hoặc rơi (trừ lõi, lõi luôn chặn).
    /// 2) <see cref="Simulate"/>: chơi thử theo đúng luật (2 hộp mở, khay 5 ô) với một người chơi "khá khôn".
    /// 3) <see cref="GenerateBoxOrder"/>: thử nhiều thứ tự hộp ngẫu nhiên, giữ thứ tự thắng được
    ///    và có số ô khay cần dùng gần với mục tiêu (dùng khay nhiều = khó hơn).
    ///
    /// Luật giống lúc chơi: mảnh còn 1 ốc (lủng lẳng) hoặc đã rơi thì không còn che ốc nào.
    /// </summary>
    public static class LevelAnalysis
    {
        public const int TrayCapacity = 5;
        private const int OpenBoxes = 2;

        public class Graph
        {
            public int ScrewCount => screwColor.Count;
            public List<ScrewColor> screwColor = new List<ScrewColor>();
            public List<int> screwPiece = new List<int>();
            public List<List<int>> blockers = new List<List<int>>();   // chỉ số mảnh chặn từng ốc
            public List<bool> pieceCore = new List<bool>();
            public List<int> pieceScrews = new List<int>();             // số ốc GHIM mỗi mảnh (ốc của nó + ốc khác xuyên qua)
            public List<List<int>> screwPins = new List<List<int>>();   // các mảnh mỗi ốc ghim (gồm cả mảnh chứa ốc)

            /// <summary>Các mảnh ốc s ghim. Đồ thị dựng tay (không có screwPins) thì chỉ là mảnh chứa ốc.</summary>
            public IReadOnlyList<int> Pins(int s) => s < screwPins.Count ? screwPins[s] : new[] { screwPiece[s] };
        }

        public struct Result
        {
            public bool won;
            public int maxTray;   // số ô khay nhiều nhất từng phải dùng
            public int moves;
            public override string ToString() => won ? $"thắng, khay tối đa {maxTray}" : $"THUA sau {moves} nước";
        }

        /// <summary>Dựng tạm level ở chỗ khuất trong scene đang mở, đọc phụ thuộc che, rồi xoá đi.</summary>
        public static Graph Analyze(LevelData level, Piece piecePrefab, Screw screwPrefab)
        {
            var g = new Graph();
            var root = new GameObject("__LevelAnalysis") { hideFlags = HideFlags.HideAndDontSave };
            root.transform.position = new Vector3(0, -5000, 0);   // xa mọi thứ khác trong scene
            try
            {
                var pieces = level.pieces.Select(pd => LevelLoader.CreatePiece(pd, piecePrefab, screwPrefab, root.transform)).ToList();
                Physics.SyncTransforms();   // để collider vừa tạo có mặt cho truy vấn vật lý

                var tmp = new List<Piece>();
                for (int i = 0; i < pieces.Count; i++)
                {
                    g.pieceCore.Add(level.pieces[i].isCore);
                    g.pieceScrews.Add(0);
                }
                for (int i = 0; i < pieces.Count; i++)
                {
                    // Thứ tự ốc con giống thứ tự trong PieceData vì CreatePiece tạo lần lượt.
                    foreach (var s in pieces[i].GetComponentsInChildren<Screw>())
                    {
                        s.GetBlockers(tmp);
                        g.screwColor.Add(s.Color);
                        g.screwPiece.Add(i);
                        g.blockers.Add(tmp.Select(p => pieces.IndexOf(p)).Where(k => k >= 0).ToList());
                        // Ốc xuyên nhiều mảnh: ghim mảnh của nó + mọi mảnh thân ốc đi qua.
                        s.FindPinned(tmp);
                        var pins = new List<int> { i };
                        pins.AddRange(tmp.Select(p => pieces.IndexOf(p)).Where(k => k >= 0 && k != i));
                        g.screwPins.Add(pins);
                        foreach (var p in pins) g.pieceScrews[p]++;
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            return g;
        }

        /// <summary>
        /// Chơi thử một lần. Người chơi mô phỏng:
        ///   ưu tiên ốc vào thẳng được hộp đang mở; nếu không có thì chọn ốc có hộp sắp tới sớm nhất (cho vào khay).
        ///   Hoà nhau thì chọn ngẫu nhiên theo <paramref name="rng"/>.
        /// </summary>
        public static Result Simulate(Graph g, IList<ScrewColor> order, System.Random rng)
        {
            int n = g.ScrewCount;
            var removed = new bool[n];
            var left = g.pieceScrews.ToArray();
            // Mảnh không còn che ốc khác khi đã rơi (0 ốc) hoặc đang lủng lẳng (1 ốc). Lõi thì luôn che.
            bool NotBlocking(int p) => !g.pieceCore[p] && left[p] <= 1;
            var gone = new bool[left.Length];
            for (int p = 0; p < gone.Length; p++) gone[p] = NotBlocking(p);
            var boxColor = new ScrewColor[OpenBoxes];
            var boxCount = new int[OpenBoxes];
            var boxOpen = new bool[OpenBoxes];
            var tray = new List<ScrewColor>();
            int q = 0, remaining = n, maxTray = 0, moves = 0;

            void Refill(int i)
            {
                boxOpen[i] = false;
                if (q >= order.Count) return;
                boxColor[i] = order[q++];
                boxCount[i] = 0;
                boxOpen[i] = true;
                // Hộp mới mở: ốc cùng màu trong khay tự bay sang.
                for (int k = tray.Count - 1; k >= 0 && boxCount[i] < PuzzleObject.BoxCapacity; k--)
                    if (tray[k] == boxColor[i]) { tray.RemoveAt(k); boxCount[i]++; }
                if (boxCount[i] == PuzzleObject.BoxCapacity) Refill(i);
            }

            int OpenBoxFor(ScrewColor c)
            {
                for (int i = 0; i < OpenBoxes; i++)
                    if (boxOpen[i] && boxColor[i] == c && boxCount[i] < PuzzleObject.BoxCapacity) return i;
                return -1;
            }

            bool Free(int s)
            {
                if (removed[s]) return false;
                foreach (var b in g.blockers[s]) if (!gone[b]) return false;
                return true;
            }

            for (int i = 0; i < OpenBoxes; i++) Refill(i);

            while (remaining > 0)
            {
                var free = Enumerable.Range(0, n).Where(Free).ToList();
                if (free.Count == 0) return new Result { won = false, maxTray = maxTray, moves = moves };

                var direct = free.Where(s => OpenBoxFor(g.screwColor[s]) >= 0).ToList();
                int pick;
                if (direct.Count > 0) pick = direct[rng.Next(direct.Count)];
                else
                {
                    // Hộp màu này sắp tới sau bao nhiêu hộp nữa (càng sớm càng ít phải giữ trong khay).
                    int Wait(int s)
                    {
                        for (int k = q; k < order.Count; k++) if (order[k] == g.screwColor[s]) return k;
                        return int.MaxValue;
                    }
                    int best = free.Min(Wait);
                    var ties = free.Where(s => Wait(s) == best).ToList();
                    pick = ties[rng.Next(ties.Count)];
                }

                moves++;
                removed[pick] = true;
                remaining--;
                foreach (int p in g.Pins(pick))
                {
                    left[p]--;
                    if (NotBlocking(p)) gone[p] = true;
                }

                var c = g.screwColor[pick];
                int box = OpenBoxFor(c);
                if (box >= 0)
                {
                    if (++boxCount[box] == PuzzleObject.BoxCapacity) Refill(box);
                }
                else
                {
                    tray.Add(c);
                    maxTray = Mathf.Max(maxTray, tray.Count);
                    if (tray.Count >= TrayCapacity) return new Result { won = false, maxTray = maxTray, moves = moves };
                }
            }
            return new Result { won = true, maxTray = maxTray, moves = moves };
        }

        /// <summary>Chơi thử nhiều lần với cách chọn ngẫu nhiên khác nhau; trả về lần tệ nhất.</summary>
        public static Result Evaluate(Graph g, IList<ScrewColor> order, int runs = 8, int seed = 1)
        {
            var rng = new System.Random(seed);
            Result worst = new Result { won = true };
            for (int i = 0; i < runs; i++)
            {
                var r = Simulate(g, order, rng);
                if (!r.won) return r;
                if (r.maxTray > worst.maxTray) worst = r;
            }
            return worst;
        }

        /// <summary>
        /// Tìm thứ tự hộp thắng được mà số ô khay tối đa gần <paramref name="targetTray"/> nhất.
        /// Trả về null nếu không tìm được thứ tự nào thắng được.
        /// </summary>
        public static List<ScrewColor> GenerateBoxOrder(Graph g, int targetTray, int seed, out Result result, int tries = 400)
        {
            var rng = new System.Random(seed);
            var boxes = new List<ScrewColor>();
            foreach (var grp in g.screwColor.GroupBy(c => c))
                for (int k = 0; k < grp.Count() / PuzzleObject.BoxCapacity; k++) boxes.Add(grp.Key);

            List<ScrewColor> best = null;
            result = default;
            int bestScore = int.MaxValue;
            for (int t = 0; t < tries; t++)
            {
                var order = boxes.OrderBy(_ => rng.Next()).ToList();
                var r = Evaluate(g, order, 8, seed + t);
                if (!r.won) continue;
                int score = Mathf.Abs(r.maxTray - targetTray);
                if (score < bestScore) { best = order; bestScore = score; result = r; }
                if (score == 0) break;
            }
            return best;
        }
    }
}
