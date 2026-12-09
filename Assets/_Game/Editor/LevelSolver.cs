using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Solver CHÍNH XÁC (khác <see cref="LevelAnalysis.Simulate"/> là người chơi tham lam chọn bừa).
    ///
    /// Tìm kiếm theo chiều sâu (DFS) qua mọi cách tháo ốc, có ghi nhớ trạng thái đã biết là thua/thắng,
    /// để trả lời: "người chơi HOÀN HẢO cần tối thiểu bao nhiêu ô khay?" và đo thêm các chỉ số độ khó.
    ///
    /// Luật giống hệt Simulate / game thật:
    ///   - 2 hộp mở, mỗi hộp 3 ốc; hộp đầy thì mở hộp kế tiếp trong boxOrder, hộp mới hút ốc cùng màu từ khay.
    ///   - Ốc không có hộp cùng màu đang mở thì vào khay; khay đủ 5 là thua.
    ///   - Mảnh còn ≤1 ốc (lủng lẳng / rơi) thì thôi che. Lõi luôn che.
    ///
    /// Trạng thái = (tập ốc đã tháo, số hộp đã mở, màu + số ốc của 2 hộp đang mở).
    /// Khay không cần lưu vì suy ra được từ các thứ trên.
    /// </summary>
    public class LevelSolver
    {
        public const int MaxTray = LevelAnalysis.TrayCapacity - 1;   // 4: khay chạm 5 là thua
        public const long DefaultBudget = 2_000_000;                  // giới hạn số nút mỗi lần tìm

        public enum Outcome { Win, Lose, Unknown }

        /// <summary>Kết quả đo độ khó của một level (hình + màu + thứ tự hộp).</summary>
        public class Metrics
        {
            public int minTray = -1;          // khay tối thiểu khi chơi hoàn hảo; -1 = không giải được
            public bool certain = true;       // false = có lần tìm vượt giới hạn nút, kết quả có thể chưa chính xác
            public int greedyTray;            // khay của người chơi tham lam (LevelAnalysis.Evaluate, ván tệ nhất)
            public bool greedyWon;
            public float greedyLoss;          // tỉ lệ ván người chơi tham lam thua (đo độ "dễ đi nhầm")
            public int traps;                 // số nước "bẫy" dọc đường tối ưu (đi vào là chắc chắn thua)
            public int legalMoves;            // tổng số nước hợp lệ dọc đường tối ưu
            public float TrapRate => legalMoves == 0 ? 0f : (float)traps / legalMoves;
            public int forcedSteps;           // số bước không có ốc nào vào thẳng hộp (bị ép dùng khay)
            public int tenseSteps;            // số bước khay ≥ 3
            public List<int> solution = new List<int>();   // chỉ số ốc theo thứ tự tháo (đường tối ưu)
            public long nodes;
            public double ms;

            public string Summary()
            {
                if (minTray < 0) return certain ? "KHÔNG giải được (kể cả chơi hoàn hảo)" : "Chưa tìm ra lời giải (vượt giới hạn tìm kiếm)";
                return $"Chơi hoàn hảo cần {minTray} ô khay{(certain ? "" : " (chưa chắc chắn)")}; " +
                       $"người chơi tham lam: {(greedyWon ? greedyTray + " ô" : "thua")}, thua {greedyLoss:P0} số ván.\n" +
                       $"Bẫy: {traps}/{legalMoves} nước ({TrapRate:P0}). Bước bị ép dùng khay: {forcedSteps}. Bước khay ≥3: {tenseSteps}.";
            }
        }

        // ---------------------------------------------------------------- dữ liệu cố định
        private readonly LevelAnalysis.Graph _g;
        private readonly IList<ScrewColor> _order;
        private readonly int _n;
        private readonly int[] _color;
        private readonly int[][] _pins;        // các mảnh mỗi ốc ghim (gồm mảnh chứa ốc)
        private readonly int[][] _blockers;
        private readonly bool[] _core;

        // ---------------------------------------------------------------- trạng thái đang tìm
        private readonly int[] _left;          // số ốc còn lại trên mỗi mảnh
        private ulong _ra, _rb;                // bitmask ốc đã tháo (ốc 0–63, 64–127)
        private int _removed;
        private int _limit;
        private long _nodes, _budget;
        private readonly HashSet<Key> _dead = new HashSet<Key>();
        private readonly HashSet<Key> _won = new HashSet<Key>();
        private readonly List<int> _path = new List<int>();
        private readonly int[][] _moveBuf, _scoreBuf;   // bộ đệm nước đi theo độ sâu (tránh cấp phát)

        /// <summary>Hộp + khay. Struct nhỏ để chép nhanh khi thử một nước rồi quay lui.</summary>
        private struct Boxes
        {
            public int q;                  // số hộp đã lấy ra khỏi boxOrder
            public int c0, n0, c1, n1;     // màu và số ốc của 2 hộp đang mở
            public bool o0, o1;            // hộp còn mở không (hết boxOrder thì đóng)
            public ulong tray;             // số ốc trong khay theo màu, mỗi màu 8 bit
            public int trayTotal;

            public int Tray(int c) => (int)((tray >> (c * 8)) & 0xFF);
            public void AddTray(int c, int d) { tray = (ulong)((long)tray + ((long)d << (c * 8))); trayTotal += d; }
        }

        private readonly struct Key : IEquatable<Key>
        {
            private readonly ulong _a, _b;
            private readonly long _s;
            public Key(ulong a, ulong b, in Boxes x)
            {
                _a = a; _b = b;
                // Ép q về uint trước khi ghép bit: tránh cảnh báo CS0675 (int âm bị "kéo dãn dấu" khi đổi sang long).
                _s = (uint)x.q | ((long)x.c0 << 8) | ((long)x.n0 << 12) | ((x.o0 ? 1L : 0L) << 15)
                         | ((long)x.c1 << 16) | ((long)x.n1 << 20) | ((x.o1 ? 1L : 0L) << 23);
            }
            public bool Equals(Key o) => _a == o._a && _b == o._b && _s == o._s;
            public override bool Equals(object obj) => obj is Key k && Equals(k);
            public override int GetHashCode() => HashCode.Combine(_a, _b, _s);
        }

        public LevelSolver(LevelAnalysis.Graph g, IList<ScrewColor> order)
        {
            _g = g;
            _order = order;
            _n = g.ScrewCount;
            if (_n > 128) throw new ArgumentException($"Solver chỉ hỗ trợ tối đa 128 ốc (level có {_n}).");
            _color = g.screwColor.Select(c => (int)c).ToArray();
            _pins = Enumerable.Range(0, _n).Select(s => g.Pins(s).ToArray()).ToArray();
            _blockers = g.blockers.Select(b => b.ToArray()).ToArray();
            _core = g.pieceCore.ToArray();
            _left = g.pieceScrews.ToArray();
            _moveBuf = new int[_n + 1][];
            _scoreBuf = new int[_n + 1][];
            for (int i = 0; i <= _n; i++) { _moveBuf[i] = new int[_n]; _scoreBuf[i] = new int[_n]; }
        }

        // ================================================================ API

        /// <summary>Đo đủ các chỉ số cho một level.</summary>
        public static Metrics Measure(LevelAnalysis.Graph g, IList<ScrewColor> order, long budget = DefaultBudget)
        {
            var sw = Stopwatch.StartNew();
            var m = new Metrics();
            var greedy = LevelAnalysis.Evaluate(g, order, 40);
            m.greedyWon = greedy.won;
            m.greedyTray = greedy.maxTray;
            m.greedyLoss = GreedyLossRate(g, order, 40, 99);

            // 1) Khay tối thiểu.
            m.minTray = MinTray(g, order, budget, out m.certain, m.solution, out long nodes);
            m.nodes += nodes;

            // 2) Bẫy, bước bị ép, bước căng: đi dọc đường tối ưu, mỗi bước xét mọi nước hợp lệ (giới hạn khay 4).
            if (m.minTray >= 0)
            {
                var s = new LevelSolver(g, order) { _limit = MaxTray, _budget = budget };
                s.WalkSolution(m);
                m.nodes += s._nodes;
            }
            m.ms = sw.Elapsed.TotalMilliseconds;
            return m;
        }

        /// <summary>
        /// Khay tối thiểu khi chơi hoàn hảo: thử giới hạn 0, 1, 2, 3, 4; giới hạn nhỏ nhất thắng được là đáp án.
        /// Trả về -1 nếu không thắng được. certain = false nếu có giới hạn nào tìm vượt ngân sách nút
        /// (khi đó đáp án có thể còn nhỏ hơn).
        /// </summary>
        public static int MinTray(LevelAnalysis.Graph g, IList<ScrewColor> order, long budget, out bool certain,
                                  List<int> solution, out long nodes)
        {
            certain = true;
            nodes = 0;
            for (int limit = 0; limit <= MaxTray; limit++)
            {
                var s = new LevelSolver(g, order);
                var r = s.Run(limit, budget);
                nodes += s._nodes;
                if (r == Outcome.Unknown) { certain = false; continue; }
                if (r == Outcome.Win) { solution?.AddRange(s._path); return limit; }
            }
            return -1;
        }

        /// <summary>Tỉ lệ ván người chơi tham lam (LevelAnalysis.Simulate) thua, trên <paramref name="runs"/> ván.</summary>
        public static float GreedyLossRate(LevelAnalysis.Graph g, IList<ScrewColor> order, int runs = 40, int seed = 1)
        {
            var rng = new System.Random(seed);
            int lost = 0;
            for (int i = 0; i < runs; i++) if (!LevelAnalysis.Simulate(g, order, rng).won) lost++;
            return (float)lost / runs;
        }

        /// <summary>Tìm cách thắng mà khay không bao giờ vượt <paramref name="limit"/>. Đường thắng nằm ở _path.</summary>
        public Outcome Run(int limit, long budget = DefaultBudget)
        {
            _limit = limit;
            _budget = budget;
            _nodes = 0;
            _dead.Clear(); _won.Clear(); _path.Clear();
            return Dfs(Start(), 0);
        }

        // ================================================================ luật

        private Boxes Start()
        {
            var b = new Boxes();
            Refill(ref b, 0);
            Refill(ref b, 1);
            return b;
        }

        private bool Removed(int s) => s < 64 ? (_ra & (1UL << s)) != 0 : (_rb & (1UL << (s - 64))) != 0;

        private void SetRemoved(int s, bool on)
        {
            if (s < 64) { if (on) _ra |= 1UL << s; else _ra &= ~(1UL << s); }
            else { if (on) _rb |= 1UL << (s - 64); else _rb &= ~(1UL << (s - 64)); }
        }

        private bool Free(int s)
        {
            if (Removed(s)) return false;
            foreach (var p in _blockers[s])
                if (_core[p] || _left[p] > 1) return false;
            return true;
        }

        /// <summary>Hộp đang mở nhận được màu c (giống OpenBoxFor trong Simulate: ưu tiên hộp 0).</summary>
        private static int OpenFor(in Boxes b, int c)
        {
            if (b.o0 && b.c0 == c && b.n0 < PuzzleObject.BoxCapacity) return 0;
            if (b.o1 && b.c1 == c && b.n1 < PuzzleObject.BoxCapacity) return 1;
            return -1;
        }

        /// <summary>Mở hộp kế tiếp ở ô i; hút ốc cùng màu từ khay; đầy luôn thì mở tiếp.</summary>
        private void Refill(ref Boxes b, int i)
        {
            while (true)
            {
                if (b.q >= _order.Count) { if (i == 0) b.o0 = false; else b.o1 = false; return; }
                int c = (int)_order[b.q++];
                int take = Mathf.Min(PuzzleObject.BoxCapacity, b.Tray(c));
                b.AddTray(c, -take);
                if (i == 0) { b.c0 = c; b.n0 = take; b.o0 = true; } else { b.c1 = c; b.n1 = take; b.o1 = true; }
                if (take < PuzzleObject.BoxCapacity) return;
            }
        }

        /// <summary>Đưa một ốc màu c vào hộp hoặc khay. Trả về false nếu khay vượt giới hạn.</summary>
        private bool Place(ref Boxes b, int c)
        {
            int i = OpenFor(b, c);
            if (i == 0) { if (++b.n0 == PuzzleObject.BoxCapacity) Refill(ref b, 0); return true; }
            if (i == 1) { if (++b.n1 == PuzzleObject.BoxCapacity) Refill(ref b, 1); return true; }
            b.AddTray(c, 1);
            return b.trayTotal <= _limit;
        }

        // Tháo ốc: mọi mảnh ốc ghim mất một ốc giữ (ốc xuyên nhiều mảnh).
        private void Take(int s) { SetRemoved(s, true); foreach (int p in _pins[s]) _left[p]--; _removed++; }
        private void Untake(int s) { SetRemoved(s, false); foreach (int p in _pins[s]) _left[p]++; _removed--; }

        /// <summary>Hộp màu c tới sau bao nhiêu hộp nữa (càng nhỏ càng nên giữ trong khay).</summary>
        private int Wait(in Boxes b, int c)
        {
            for (int k = b.q; k < _order.Count; k++) if ((int)_order[k] == c) return k - b.q;
            return 999;
        }

        /// <summary>
        /// Liệt kê ốc tự do, sắp theo độ "hứa hẹn" (không bỏ nước nào, chỉ để tìm ra lời giải sớm):
        /// vào thẳng hộp trước, rồi ốc làm mảnh lủng lẳng/rơi, rồi ốc có hộp tới sớm.
        /// </summary>
        private int Moves(in Boxes b, int depth)
        {
            var mv = _moveBuf[depth];
            var sc = _scoreBuf[depth];
            int count = 0;
            for (int s = 0; s < _n; s++)
            {
                if (!Free(s)) continue;
                int score;
                if (OpenFor(b, _color[s]) >= 0) score = 0;
                else
                {
                    bool frees = false;   // tháo xong có mảnh nào (trong các mảnh ốc ghim) còn 1 ốc → thôi che
                    foreach (int p in _pins[s]) if (!_core[p] && _left[p] == 2) { frees = true; break; }
                    score = (frees ? 100 : 1000) + Wait(b, _color[s]);
                }
                // chèn có thứ tự (danh sách ngắn nên insertion sort là đủ)
                int j = count++;
                while (j > 0 && sc[j - 1] > score) { mv[j] = mv[j - 1]; sc[j] = sc[j - 1]; j--; }
                mv[j] = s; sc[j] = score;
            }
            return count;
        }

        private Outcome Dfs(Boxes b, int depth)
        {
            if (_removed == _n) return Outcome.Win;
            if (++_nodes > _budget) return Outcome.Unknown;

            var key = new Key(_ra, _rb, b);
            if (_dead.Contains(key)) return Outcome.Lose;
            if (_won.Contains(key)) return Outcome.Win;

            bool unknown = false;
            int count = Moves(b, depth);
            var mv = _moveBuf[depth];
            for (int i = 0; i < count; i++)
            {
                int s = mv[i];
                var nb = b;
                if (!Place(ref nb, _color[s])) continue;   // khay vượt giới hạn
                Take(s);
                _path.Add(s);
                var r = Dfs(nb, depth + 1);
                if (r == Outcome.Win) { Untake(s); _won.Add(key); return Outcome.Win; }   // giữ _path
                _path.RemoveAt(_path.Count - 1);
                Untake(s);
                if (r == Outcome.Unknown) unknown = true;
            }
            if (unknown) return Outcome.Unknown;
            _dead.Add(key);
            return Outcome.Lose;
        }

        /// <summary>
        /// Đi lại đường tối ưu. Ở mỗi bước: đếm nước hợp lệ, nước nào là bẫy (khay đầy ngay, hoặc từ đó không còn thắng được),
        /// bước nào bị ép dùng khay, và khay sau bước đó.
        /// </summary>
        private void WalkSolution(Metrics m)
        {
            var b = Start();
            foreach (int step in m.solution)
            {
                bool anyDirect = false;
                for (int s = 0; s < _n; s++)
                {
                    if (!Free(s)) continue;
                    m.legalMoves++;
                    if (OpenFor(b, _color[s]) >= 0) anyDirect = true;
                    var nb = b;
                    if (!Place(ref nb, _color[s])) { m.traps++; continue; }   // khay chạm 5: thua ngay
                    Take(s);
                    var r = Dfs(nb, 0);
                    Untake(s);
                    _path.Clear();   // chỉ cần biết thắng/thua, không cần đường đi
                    if (r == Outcome.Lose) m.traps++;
                    else if (r == Outcome.Unknown) m.certain = false;
                }
                if (!anyDirect) m.forcedSteps++;
                Place(ref b, _color[step]);
                Take(step);
                if (b.trayTotal >= 3) m.tenseSteps++;
            }
        }

        // ================================================================ báo cáo & tự kiểm tra

        private const string LevelDir = "Assets/_Game/Levels";
        private const string PiecePrefabPath = "Assets/_Game/Prefabs/Piece.prefab";
        private const string ScrewPrefabPath = "Assets/_Game/Prefabs/Screw.prefab";

        [MenuItem("Tools/Nut Away/Báo cáo độ khó")]
        private static void ReportMenu() => Debug.Log(ReportAll());

        /// <summary>Đo mọi level trong LevelDatabase, trả về bảng (gọi được qua Unity CLI).</summary>
        public static string ReportAll()
        {
            var piecePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PiecePrefabPath).GetComponent<Piece>();
            var screwPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScrewPrefabPath).GetComponent<Screw>();
            var db = AssetDatabase.LoadAssetAtPath<LevelDatabase>($"{LevelDir}/LevelDatabase.asset");
            var sb = new StringBuilder();
            sb.AppendLine("Màn | Ốc | Hộp | Khay hoàn hảo | Khay tham lam | Tham lam thua | Bẫy | Tỉ lệ bẫy | Bị ép | Khay≥3 | Nút | Thời gian");
            for (int i = 0; i < db.levels.Count; i++)
            {
                var level = db.levels[i];
                if (level == null) { sb.AppendLine($"{i + 1:00} | (trống)"); continue; }
                var g = LevelAnalysis.Analyze(level, piecePrefab, screwPrefab);
                var m = Measure(g, level.boxOrder);
                string min = m.minTray < 0 ? (m.certain ? "KHÔNG GIẢI ĐƯỢC" : "chưa rõ") : m.minTray + (m.certain ? "" : "?");
                sb.AppendLine($"{i + 1:00} | {g.ScrewCount} | {level.boxOrder.Count} | {min} | {(m.greedyWon ? m.greedyTray.ToString() : "thua")} | {m.greedyLoss:P0} | " +
                              $"{m.traps}/{m.legalMoves} | {m.TrapRate:P0} | {m.forcedSteps} | {m.tenseSteps} | {m.nodes:N0} | {m.ms / 1000:0.0}s");
            }
            return sb.ToString();
        }

        [MenuItem("Tools/Nut Away/Solver: tự kiểm tra")]
        private static void SelfTestMenu() => Debug.Log(SelfTest());

        /// <summary>
        /// Ca kiểm thử dựng tay (không cần scene), khớp trang minh hoạ 9 ốc:
        /// tấm ốp (mảnh 0) có P1..P6, thanh (mảnh 1) có T1..T3 đè lên P4..P6.
        /// </summary>
        public static string SelfTest()
        {
            const ScrewColor R = ScrewColor.Red, B = ScrewColor.Blue, Y = ScrewColor.Yellow, P = ScrewColor.Purple;
            var sb = new StringBuilder();
            bool allOk = true;

            void Check(string name, LevelAnalysis.Graph g, ScrewColor[] order, int expect)
            {
                var m = Measure(g, order);
                bool ok = m.minTray == expect && m.certain;
                allOk &= ok;
                sb.AppendLine($"{(ok ? "OK " : "SAI")} {name}: khay hoàn hảo = {m.minTray} (mong đợi {expect}); tham lam = {(m.greedyWon ? m.greedyTray.ToString() : "thua")}; bẫy {m.traps}/{m.legalMoves}");
            }

            // Thứ tự ốc: P1 P2 P3 P4 P5 P6 T1 T2 T3
            LevelAnalysis.Graph NineScrews(params ScrewColor[] colors)
            {
                var g = new LevelAnalysis.Graph();
                g.pieceCore.AddRange(new[] { false, false });
                g.pieceScrews.AddRange(new[] { 6, 3 });
                for (int i = 0; i < 9; i++)
                {
                    g.screwColor.Add(colors[i]);
                    g.screwPiece.Add(i < 6 ? 0 : 1);
                    g.blockers.Add(i >= 3 && i < 6 ? new List<int> { 1 } : new List<int>());
                }
                return g;
            }

            var hard = NineScrews(R, R, B, R, B, B, Y, Y, Y);
            var easy = NineScrews(R, R, R, Y, Y, Y, B, B, B);
            Check("9 ốc, Khó, Đỏ→Xanh→Vàng", hard, new[] { R, B, Y }, 2);
            Check("9 ốc, Khó, Vàng→Đỏ→Xanh", hard, new[] { Y, R, B }, 0);
            Check("9 ốc, Dễ, Đỏ→Xanh→Vàng", easy, new[] { R, B, Y }, 0);

            // Tấm 6 ốc (Vàng×3, Tím×3) che hết 3 Đỏ + 3 Xanh; mở đầu Đỏ, Xanh → phải gửi 5 ốc vào khay → thua.
            var gate = new LevelAnalysis.Graph();
            gate.pieceCore.AddRange(new[] { false, false, false });
            gate.pieceScrews.AddRange(new[] { 6, 3, 3 });
            var plate = new[] { Y, Y, Y, P, P, P };
            foreach (var c in plate) { gate.screwColor.Add(c); gate.screwPiece.Add(0); gate.blockers.Add(new List<int>()); }
            for (int i = 0; i < 6; i++) { gate.screwColor.Add(i < 3 ? R : B); gate.screwPiece.Add(i < 3 ? 1 : 2); gate.blockers.Add(new List<int> { 0 }); }
            Check("Tấm 6 ốc che hết (Đỏ→Xanh→Vàng→Tím)", gate, new[] { R, B, Y, P }, -1);
            Check("Tấm 6 ốc che hết (Vàng→Tím→Đỏ→Xanh)", gate, new[] { Y, P, R, B }, 0);

            // Ốc xuyên nhiều mảnh: tấm (mảnh 0) có 3 ốc Đỏ, mỗi ốc xuyên qua khung (mảnh 1, không có ốc riêng).
            // Tấm + khung cùng che 3 ốc Xanh trên đáy (mảnh 2). Tháo 2 ốc Đỏ → tấm và khung cùng còn 1 ốc → cùng thôi che.
            // Nếu luật ghim sai (khung không mất ốc giữ) thì khung che mãi → không giải được.
            var pin = new LevelAnalysis.Graph();
            pin.pieceCore.AddRange(new[] { false, false, false });
            pin.pieceScrews.AddRange(new[] { 3, 3, 3 });
            for (int i = 0; i < 3; i++)
            {
                pin.screwColor.Add(R); pin.screwPiece.Add(0); pin.blockers.Add(new List<int>());
                pin.screwPins.Add(new List<int> { 0, 1 });
            }
            for (int i = 0; i < 3; i++)
            {
                pin.screwColor.Add(B); pin.screwPiece.Add(2); pin.blockers.Add(new List<int> { 0, 1 });
                pin.screwPins.Add(new List<int> { 2 });
            }
            Check("Ốc xuyên 2 mảnh (tấm + khung)", pin, new[] { R, B }, 0);

            sb.Insert(0, allOk ? "Solver tự kiểm tra: TẤT CẢ ĐÚNG\n" : "Solver tự kiểm tra: CÓ CA SAI\n");
            return sb.ToString();
        }
    }
}
