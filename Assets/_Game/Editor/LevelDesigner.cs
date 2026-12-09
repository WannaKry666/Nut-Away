using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Tô màu ốc + xếp thứ tự hộp "theo lời giải" cho một hình đã có (vị trí mảnh và ốc cố định).
    ///
    /// Bước 1 — Dựng theo lời giải (<see cref="Construct"/>):
    ///   Chơi thử một lần khi CHƯA có màu. Mỗi bước chọn một ốc đang tự do rồi QUYẾT ĐỊNH nó đi đâu:
    ///     - "vào hộp": tô nó màu của hộp đang mở;
    ///     - "vào khay": tô nó màu của một hộp sẽ mở sau (chưa mở thì người chơi buộc phải gửi vào khay).
    ///   Lúc nào cho vào khay do một "đường cong khay" quyết định (lên đỉnh, xả, lên lại).
    ///   Khi cần đẩy khay lên, ưu tiên tháo ốc trên mảnh đang che nhiều ốc khác → tạo "cổng":
    ///   phải gửi vài ốc vào khay mới mở được phần bên dưới.
    ///   Vì màu được tô đúng theo luật trên một đường chơi thật, màn chắc chắn có lời giải.
    ///
    /// Bước 2 — Vá đường tắt (<see cref="Climb"/>):
    ///   Người chơi có thể tìm được đường dễ hơn đường đã dựng. Dùng <see cref="LevelSolver"/> đo khay tối thiểu
    ///   khi chơi hoàn hảo, rồi leo đồi: đổi màu giữa 2 ốc hoặc đổi chỗ 2 hộp kề nhau, giữ thay đổi nếu điểm không tệ đi.
    ///   Điểm = |khay tối thiểu − mục tiêu|, phụ thêm tỉ lệ người chơi tham lam thua (bẫy) cho màn cần nhiều bẫy.
    /// </summary>
    public static class LevelDesigner
    {
        public class Spec
        {
            public int colors = 6;          // số màu dùng
            public int target = 2;          // khay tối thiểu khi chơi hoàn hảo mong muốn
            public bool emphasizeTraps;     // màn cần nhiều bẫy (tăng tỉ lệ người chơi tham lam thua)
            public int iterations = 160;    // số bước leo đồi mỗi lần dựng
            public int attempts = 3;        // số lần dựng lại từ đầu (seed khác)
            public long budget = 300_000;   // ngân sách nút solver trong lúc leo đồi
        }

        public class Result
        {
            public ScrewColor[] colors;
            public List<ScrewColor> order;
            public int minTray;
            public bool certain;
            public float greedyLoss;
            public int score;
            public int steps;               // số bước leo đồi đã dùng
            public bool OnTarget(int target) => minTray == target && certain;
        }

        // ================================================================ API

        /// <summary>Dựng màu + thứ tự hộp đạt mục tiêu. Trả về phương án tốt nhất tìm được (null nếu hình không dựng được).</summary>
        public static Result Design(LevelAnalysis.Graph g, Spec spec, int seed)
        {
            var rng = new System.Random(seed);
            Result best = null;
            for (int a = 0; a < spec.attempts; a++)
            {
                var built = Construct(g, spec, rng);
                if (built == null) continue;
                var r = Climb(g, spec, built.Value.colors, built.Value.order, rng);
                if (best == null || r.score < best.score) best = r;
                // Đạt mục tiêu: màn thường thì dừng; màn cần bẫy thì dừng khi bẫy đã đủ cao.
                if (best.OnTarget(spec.target) && (!spec.emphasizeTraps || best.greedyLoss >= 0.5f)) break;
            }
            if (best != null) Apply(g, best.colors);
            return best;
        }

        /// <summary>Chỉ tìm thứ tự hộp (giữ nguyên màu ốc): xáo nhiều lần, chọn thứ tự có khay tối thiểu gần mục tiêu nhất.</summary>
        public static List<ScrewColor> FindBoxOrder(LevelAnalysis.Graph g, int target, int seed, out int minTray, int tries = 200, bool greedyMustWin = false)
        {
            var rng = new System.Random(seed);
            var boxes = new List<ScrewColor>();
            foreach (var grp in g.screwColor.GroupBy(c => c))
                for (int k = 0; k < grp.Count() / PuzzleObject.BoxCapacity; k++) boxes.Add(grp.Key);

            List<ScrewColor> best = null;
            int bestScore = int.MaxValue;
            minTray = -1;
            for (int t = 0; t < tries && bestScore > 0; t++)
            {
                var order = boxes.OrderBy(_ => rng.Next()).ToList();
                int m = LevelSolver.MinTray(g, order, 200_000, out bool certain, null, out _);
                if (m < 0) continue;
                int score = Mathf.Abs(m - target) * 100 + (certain ? 0 : 30);
                if (greedyMustWin && LevelSolver.GreedyLossRate(g, order, 20, t) > 0f) score += 50;
                if (score < bestScore) { bestScore = score; best = order; minTray = m; }
            }
            return best;
        }

        // ================================================================ Bước 1: dựng theo lời giải

        private static (ScrewColor[] colors, List<ScrewColor> order)? Construct(LevelAnalysis.Graph g, Spec spec, System.Random rng)
        {
            int n = g.ScrewCount, boxes = n / PuzzleObject.BoxCapacity;
            if (n % PuzzleObject.BoxCapacity != 0 || boxes < 2) return null;
            int colorCount = Mathf.Clamp(spec.colors, 2, Mathf.Min(8, boxes));

            // Thứ tự hộp: mỗi màu ít nhất 1 hộp, chia đều, xáo ngẫu nhiên; 2 hộp mở đầu khác màu.
            var palette = Enumerable.Range(0, 8).OrderBy(_ => rng.Next()).Take(colorCount).ToList();
            var order = Enumerable.Range(0, boxes).Select(i => palette[i % colorCount]).OrderBy(_ => rng.Next()).ToList();
            for (int k = 2; k < boxes && order[0] == order[1]; k++)
                if (order[k] != order[0]) (order[1], order[k]) = (order[k], order[1]);

            int peak = Mathf.Min(LevelSolver.MaxTray, spec.target + 1);
            // Đường cong khay theo tiến độ t = số ốc đã tháo / tổng: hai đợt căng, có khoảng xả ở giữa và cuối.
            float w1 = 0.10f + 0.08f * (float)rng.NextDouble(), w2 = 0.48f + 0.08f * (float)rng.NextDouble();
            int Desired(float t) => (t >= w1 && t < w1 + 0.28f) || (t >= w2 && t < w2 + 0.34f) ? peak : 0;

            var color = Enumerable.Repeat(-1, n).ToArray();
            var removed = new bool[n];
            var left = g.pieceScrews.ToArray();
            int q = 0, done = 0;
            var bc = new int[2]; var bn = new int[2]; var bo = new bool[2];
            var tray = new int[8]; int trayTotal = 0;

            void Refill(int i)
            {
                while (true)
                {
                    if (q >= boxes) { bo[i] = false; return; }
                    int c = order[q++];
                    int take = Mathf.Min(PuzzleObject.BoxCapacity, tray[c]);
                    tray[c] -= take; trayTotal -= take;
                    bc[i] = c; bn[i] = take; bo[i] = true;
                    if (take < PuzzleObject.BoxCapacity) return;
                }
            }
            int OpenFor(int c) => bo[0] && bc[0] == c && bn[0] < 3 ? 0 : bo[1] && bc[1] == c && bn[1] < 3 ? 1 : -1;
            bool Free(int s) => !removed[s] && g.blockers[s].All(p => !g.pieceCore[p] && left[p] <= 1);
            // Số hộp màu c chưa mở; khay giữ được tối đa 3 ốc mỗi hộp như vậy.
            int Future(int c) { int k = 0; for (int j = q; j < boxes; j++) if (order[j] == c) k++; return k; }
            int Wait(int c) { for (int j = q; j < boxes; j++) if (order[j] == c) return j - q; return 999; }
            // "Giá trị mở khoá": tháo ốc này giúp các mảnh nó ghim gần thôi che bao nhiêu ốc khác
            // (ốc xuyên nhiều mảnh thì cộng dồn: một ốc then chốt mở khoá được nhiều).
            float Unlock(int s)
            {
                float sum = 0f;
                foreach (int p in g.Pins(s))
                {
                    if (g.pieceCore[p] || left[p] <= 1) continue;
                    int covered = 0;
                    for (int k = 0; k < n; k++) if (!removed[k] && g.blockers[k].Contains(p)) covered++;
                    sum += covered / (float)(left[p] - 1);
                }
                return sum;
            }

            Refill(0); Refill(1);
            while (done < n)
            {
                var free = Enumerable.Range(0, n).Where(Free).ToList();
                if (free.Count == 0) return null;   // hình có ốc không bao giờ tháo được
                float t = done / (float)n;

                // Màu được phép cho vào khay: không có hộp đang mở nhận nó, còn hộp tương lai đủ chỗ.
                var trayColors = palette.Where(c => OpenFor(c) < 0 && tray[c] < 3 * Future(c)).ToList();
                bool toTray = trayTotal < Desired(t) && trayTotal + 1 <= peak && trayColors.Count > 0;

                int s, c2;
                if (toTray)
                {
                    // Cổng: ốc trên mảnh che nhiều ốc nhất (chia cho số ốc còn phải tháo), có chút ngẫu nhiên.
                    s = free.OrderByDescending(x => Unlock(x) + (float)rng.NextDouble() * 0.5f).First();
                    // Giữ trong khay 1–3 hộp nữa mới dùng tới.
                    int want = 1 + rng.Next(3);
                    c2 = trayColors.OrderBy(c => Mathf.Abs(Wait(c) - want) + (float)rng.NextDouble() * 0.5f).First();
                }
                else
                {
                    // Vào hộp: ưu tiên ốc ít mở khoá (giữ cổng đóng lâu), tô màu một hộp đang mở.
                    s = free.OrderBy(x => Unlock(x) + (float)rng.NextDouble() * 1.5f).First();
                    var open = Enumerable.Range(0, 2).Where(i => bo[i] && bn[i] < 3).ToList();
                    if (open.Count == 0) return null;   // không nên xảy ra: tổng sức chứa hộp = tổng số ốc
                    c2 = bc[open[rng.Next(open.Count)]];
                }

                // Đưa ốc đi đúng theo luật (giống LevelAnalysis.Simulate).
                color[s] = c2;
                int box = OpenFor(c2);
                if (box >= 0) { if (++bn[box] == PuzzleObject.BoxCapacity) Refill(box); }
                else { tray[c2]++; trayTotal++; }
                removed[s] = true;
                foreach (int p in g.Pins(s)) left[p]--;
                done++;
            }
            if (trayTotal != 0) return null;   // không nên xảy ra: mọi ốc khay đều có hộp tương lai
            return (color.Select(c => (ScrewColor)c).ToArray(), order.Select(c => (ScrewColor)c).ToList());
        }

        // ================================================================ Bước 2: leo đồi vá đường tắt

        private static void Apply(LevelAnalysis.Graph g, ScrewColor[] colors)
        {
            for (int s = 0; s < colors.Length; s++) g.screwColor[s] = colors[s];
        }

        private static Result Evaluate(LevelAnalysis.Graph g, Spec spec, ScrewColor[] colors, List<ScrewColor> order, List<int> solution)
        {
            Apply(g, colors);
            solution?.Clear();
            var r = new Result { colors = colors, order = order };
            r.minTray = LevelSolver.MinTray(g, order, spec.budget, out r.certain, solution, out _);
            r.greedyLoss = LevelSolver.GreedyLossRate(g, order, 30, 5);
            if (r.minTray < 0) r.score = 100_000;
            else
            {
                r.score = Mathf.Abs(r.minTray - spec.target) * 1000 + (r.certain ? 0 : 300);
                // Màn cần bẫy: thưởng khi người chơi tham lam hay thua. Màn thường: phạt nhẹ nếu thua quá nhiều.
                // Thưởng tối đa tới 60%: hơn nữa thì người chơi bình thường gần như luôn thua, quá gắt.
                r.score += spec.emphasizeTraps ? -Mathf.RoundToInt(Mathf.Min(r.greedyLoss, 0.6f) * 200)
                                               : Mathf.RoundToInt(Mathf.Max(0f, r.greedyLoss - 0.5f) * 200);
            }
            return r;
        }

        private static Result Climb(LevelAnalysis.Graph g, Spec spec, ScrewColor[] colors, List<ScrewColor> order, System.Random rng)
        {
            var solution = new List<int>();
            var cur = Evaluate(g, spec, colors, order, solution);
            var curSolution = new List<int>(solution);
            int n = colors.Length;
            for (int it = 0; it < spec.iterations; it++)
            {
                if (cur.score <= (spec.emphasizeTraps ? -120 : 0)) break;   // đã đạt mục tiêu (và đủ bẫy)
                var nc = (ScrewColor[])cur.colors.Clone();
                var no = new List<ScrewColor>(cur.order);
                if (rng.NextDouble() < 0.75)
                {
                    // Đổi màu 2 ốc (giữ nguyên số ốc mỗi màu). Một nửa số lần lấy ốc ở đầu đường tối ưu:
                    // đó là chỗ người chơi giỏi "né" được khay.
                    int a = rng.NextDouble() < 0.5 && curSolution.Count > 0
                        ? curSolution[rng.Next(Mathf.Max(1, curSolution.Count * 2 / 5))]
                        : rng.Next(n);
                    int b = rng.Next(n);
                    if (nc[a] == nc[b]) continue;
                    (nc[a], nc[b]) = (nc[b], nc[a]);
                }
                else
                {
                    int k = rng.Next(no.Count - 1);
                    if (no[k] == no[k + 1]) continue;
                    (no[k], no[k + 1]) = (no[k + 1], no[k]);
                }
                var next = Evaluate(g, spec, nc, no, solution);
                cur.steps = it + 1;
                if (next.score <= cur.score)
                {
                    next.steps = it + 1;
                    cur = next;
                    curSolution = new List<int>(solution);
                }
            }
            Apply(g, cur.colors);
            return cur;
        }
    }
}
