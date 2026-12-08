using System;
using System.Collections.Generic;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Bộ giải level: kiểm tra level có giải được không và ước lượng độ khó.
    ///
    /// Solver không dùng vật lý của Unity. Nó tự mô phỏng luật chơi trên một "trạng thái trừu tượng":
    ///   - removed : ốc nào đã được tháo (bitmask 64 bit, mỗi bit là một ốc).
    ///   - hai hộp đang mở: màu gì (vị trí trong boxOrder) và đã có bao nhiêu ốc.
    ///   - khay    : mỗi màu đang có mấy ốc.
    /// Sau đó dùng DFS (tìm kiếm theo chiều sâu) kèm ghi nhớ các trạng thái đã thăm,
    /// để không phải duyệt lại cùng một trạng thái đến từ thứ tự bấm khác nhau.
    ///
    /// Giới hạn: ván còn 1 ốc thì trong game nó xoay theo bản lề và có thể để lộ ốc bên dưới.
    /// Solver coi ván vẫn đứng yên ở chỗ cũ cho tới khi hết ốc. Nghĩa là solver hơi khắt khe hơn game thật:
    /// solver nói "giải được" thì chắc chắn giải được.
    /// </summary>
    public class LevelSolver
    {
        public const int MaxScrews = 64;
        public const int DefaultTrayCapacity = 5;

        /// <summary>Phải giống blockRadius mặc định trong Screw.cs.</summary>
        public const float BlockRadius = 0.18f;

        public class Result
        {
            public bool solvable;
            public bool aborted;            // dừng vì duyệt quá nhiều trạng thái
            public int nodes;               // số trạng thái đã duyệt
            public int minTray = -1;        // số ốc nhiều nhất phải nằm trong khay cùng lúc khi chơi tối ưu
            public float randomWinRate;     // tỉ lệ thắng khi bấm ngẫu nhiên
            public List<int> solution;      // thứ tự ốc cần bấm (chỉ số ốc)
            // Độ khó kết hợp hai thước đo:
            //   - bấm ngẫu nhiên thắng ít → nhiều nước đi sai dẫn tới thua;
            //   - phải dồn nhiều ốc vào khay → người chơi phải tính trước.
            public string Difficulty =>
                !solvable ? "Không giải được" :
                randomWinRate < 0.25f || minTray >= 3 ? "Khó" :
                randomWinRate < 0.6f || minTray >= 1 ? "Trung bình" : "Dễ";
        }

        // ---------------- Dữ liệu tĩnh của level ----------------
        private readonly int _n;                 // số ốc
        private readonly int[] _color;           // màu của từng ốc
        private readonly ulong[] _plateMask;     // ốc của từng ván
        private readonly int[][] _blockers;      // với mỗi ốc: các ván (chỉ số) nằm trước che nó
        private readonly int[] _queue;           // thứ tự hộp
        private readonly ulong _all;

        public int ScrewCount => _n;
        public Vector2[] ScrewWorldPositions { get; }

        public LevelSolver(LevelData level)
        {
            var positions = new List<Vector2>();
            var colors = new List<int>();
            var plateOfScrew = new List<int>();
            var plates = level.plates;
            _plateMask = new ulong[plates.Count];

            for (int p = 0; p < plates.Count; p++)
            {
                foreach (var s in plates[p].screws)
                {
                    if (colors.Count >= MaxScrews)
                        throw new InvalidOperationException($"Solver chỉ hỗ trợ tối đa {MaxScrews} ốc.");
                    _plateMask[p] |= 1UL << colors.Count;
                    positions.Add(LocalToWorld(plates[p], s.localPosition));
                    colors.Add((int)s.color);
                    plateOfScrew.Add(p);
                }
            }

            _n = colors.Count;
            _color = colors.ToArray();
            _all = _n == 64 ? ulong.MaxValue : (1UL << _n) - 1;
            ScrewWorldPositions = positions.ToArray();

            // Tính sẵn: ván nào che ốc nào (chỉ ván ở lớp cao hơn mới che được).
            _blockers = new int[_n][];
            for (int i = 0; i < _n; i++)
            {
                var list = new List<int>();
                int myLayer = plates[plateOfScrew[i]].layer;
                for (int p = 0; p < plates.Count; p++)
                    if (plates[p].layer > myLayer && Overlaps(plates[p], positions[i], BlockRadius))
                        list.Add(p);
                _blockers[i] = list.ToArray();
            }

            _queue = new int[level.boxOrder.Count];
            for (int i = 0; i < _queue.Length; i++) _queue[i] = (int)level.boxOrder[i];
        }

        // ---------------- Hình học ----------------
        public static Vector2 LocalToWorld(PlateData p, Vector2 local)
            => p.position + (Vector2)(Quaternion.Euler(0, 0, p.rotation) * local);

        /// <summary>Hình tròn (tâm c, bán kính r) có chạm hình chữ nhật xoay của ván không?</summary>
        public static bool Overlaps(PlateData p, Vector2 c, float r)
        {
            Vector2 local = Quaternion.Euler(0, 0, -p.rotation) * (c - p.position);
            float dx = Mathf.Max(Mathf.Abs(local.x) - p.size.x * 0.5f, 0f);
            float dy = Mathf.Max(Mathf.Abs(local.y) - p.size.y * 0.5f, 0f);
            return dx * dx + dy * dy < r * r;
        }

        /// <summary>Ốc i có bị che khi các ốc trong <paramref name="removed"/> đã được tháo không?</summary>
        public bool IsBlocked(int i, ulong removed)
        {
            foreach (int p in _blockers[i])
                if ((_plateMask[p] & ~removed) != 0)   // ván p còn ít nhất 1 ốc → vẫn còn ở đó
                    return true;
            return false;
        }

        // ---------------- Trạng thái ----------------
        private struct State : IEquatable<State>
        {
            public ulong removed;
            public int next;          // hộp tiếp theo trong hàng đợi
            public int box0, box1;    // chỉ số trong _queue của 2 hộp đang mở (-1 = không có)
            public int fill0, fill1;  // số ốc trong mỗi hộp
            public ulong tray;        // 8 màu x 4 bit: số ốc mỗi màu trong khay

            public int TrayCount(int c) => (int)((tray >> (c * 4)) & 0xF);
            public void TrayAdd(int c, int d) => tray = (ulong)((long)tray + ((long)d << (c * 4)));

            public int TrayTotal
            {
                get { int t = 0; for (int c = 0; c < 8; c++) t += TrayCount(c); return t; }
            }

            public bool Equals(State o) => removed == o.removed && next == o.next && box0 == o.box0 && box1 == o.box1
                                           && fill0 == o.fill0 && fill1 == o.fill1 && tray == o.tray;
            public override bool Equals(object obj) => obj is State s && Equals(s);
            public override int GetHashCode() => HashCode.Combine(removed, next, box0, box1, fill0, fill1, tray);
        }

        private State Initial()
        {
            var s = new State { box0 = -1, box1 = -1 };
            OpenNext(ref s, 0);
            OpenNext(ref s, 1);
            return s;
        }

        private void OpenNext(ref State s, int slot)
        {
            int b = s.next < _queue.Length ? s.next++ : -1;
            if (slot == 0) { s.box0 = b; s.fill0 = 0; } else { s.box1 = b; s.fill1 = 0; }
        }

        private int BoxColor(int b) => b < 0 ? -1 : _queue[b];

        /// <summary>Hộp đầy thì đổi hộp mới, rồi đổ ốc từ khay sang. Lặp tới khi không đổi gì nữa.</summary>
        private void Settle(ref State s)
        {
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int slot = 0; slot < 2; slot++)
                {
                    int b = slot == 0 ? s.box0 : s.box1;
                    if (b < 0) continue;
                    ref int fill = ref (slot == 0 ? ref s.fill0 : ref s.fill1);
                    int c = BoxColor(b);

                    int move = Mathf.Min(LevelData.BoxCapacity - fill, s.TrayCount(c));
                    if (move > 0) { fill += move; s.TrayAdd(c, -move); changed = true; }

                    if (fill >= LevelData.BoxCapacity) { OpenNext(ref s, slot); changed = true; }
                }
            }
        }

        /// <summary>Bấm ốc i. Trả về false nếu nước đi không hợp lệ hoặc dẫn tới thua.</summary>
        private bool Apply(ref State s, int i, int trayCapacity)
        {
            int c = _color[i];
            s.removed |= 1UL << i;

            if (BoxColor(s.box0) == c && s.fill0 < LevelData.BoxCapacity) s.fill0++;
            else if (BoxColor(s.box1) == c && s.fill1 < LevelData.BoxCapacity) s.fill1++;
            else
            {
                if (s.TrayTotal >= trayCapacity) return false;   // khay hết chỗ
                s.TrayAdd(c, 1);
            }

            Settle(ref s);

            // Luật thua của game: khay đầy mà không ốc nào chuyển đi được.
            if (_loseWhenFull && trayCapacity > 0 && s.TrayTotal >= trayCapacity && s.removed != _all) return false;
            return true;
        }

        private List<int> LegalMoves(in State s)
        {
            var moves = new List<int>();
            int c0 = BoxColor(s.box0), c1 = BoxColor(s.box1);
            // Thử các ốc vào thẳng hộp trước: thường dẫn tới lời giải nhanh hơn.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < _n; i++)
                {
                    if ((s.removed & (1UL << i)) != 0 || IsBlocked(i, s.removed)) continue;
                    bool toBox = _color[i] == c0 || _color[i] == c1;
                    if ((pass == 0) == toBox) moves.Add(i);
                }
            return moves;
        }

        // ---------------- DFS ----------------
        private HashSet<State> _visited;
        private bool _loseWhenFull = true;
        private int _nodeLimit;
        private int _nodes;
        private bool _aborted;

        private bool Dfs(State s, int trayCap, List<int> path)
        {
            if (s.removed == _all) return true;
            if (!_visited.Add(s)) return false;
            if (++_nodes > _nodeLimit) { _aborted = true; return false; }

            foreach (int i in LegalMoves(s))
            {
                var t = s;
                if (!Apply(ref t, i, trayCap)) continue;
                path.Add(i);
                if (Dfs(t, trayCap, path)) return true;
                path.RemoveAt(path.Count - 1);
                if (_aborted) return false;
            }
            return false;
        }

        /// <summary>Tìm một lời giải với khay có <paramref name="trayCapacity"/> ô.</summary>
        /// <param name="loseWhenFull">true: khay đầy là thua (luật thật). false: chỉ cấm vượt quá số ô (dùng để đo số ô cần).</param>
        public bool TrySolve(int trayCapacity, int nodeLimit, out List<int> solution, out int nodes, out bool aborted,
                             bool loseWhenFull = true)
        {
            _loseWhenFull = loseWhenFull;
            _visited = new HashSet<State>();
            _nodeLimit = nodeLimit;
            _nodes = 0;
            _aborted = false;
            solution = new List<int>();
            bool ok = Dfs(Initial(), trayCapacity, solution);
            nodes = _nodes;
            aborted = _aborted;
            if (!ok) solution = null;
            return ok;
        }

        /// <summary>Chơi ngẫu nhiên nhiều lần, trả về tỉ lệ thắng (0..1). Tỉ lệ thấp = level khó.</summary>
        public float RandomWinRate(int playouts, int seed = 12345, int trayCapacity = DefaultTrayCapacity)
        {
            _loseWhenFull = true;
            var rng = new System.Random(seed);
            int wins = 0;
            for (int k = 0; k < playouts; k++)
            {
                var s = Initial();
                while (true)
                {
                    if (s.removed == _all) { wins++; break; }
                    var moves = LegalMoves(s);
                    if (moves.Count == 0) break;
                    if (!Apply(ref s, moves[rng.Next(moves.Count)], trayCapacity)) break;
                }
            }
            return playouts == 0 ? 0 : (float)wins / playouts;
        }

        /// <summary>Phân tích đầy đủ: giải được không, cần ít nhất mấy ô khay, tỉ lệ thắng ngẫu nhiên.</summary>
        public Result Analyze(int nodeLimit = 500000, int playouts = 300)
        {
            var r = new Result();
            r.solvable = TrySolve(DefaultTrayCapacity, nodeLimit, out r.solution, out r.nodes, out r.aborted);
            if (r.solvable)
            {
                // Số ốc nhiều nhất phải nằm cùng lúc trong khay nếu chơi tối ưu (0 = không cần dùng khay).
                for (int cap = 0; cap < DefaultTrayCapacity; cap++)
                    if (TrySolve(cap, nodeLimit, out _, out _, out _, loseWhenFull: false)) { r.minTray = cap; break; }
            }
            r.randomWinRate = RandomWinRate(playouts);
            return r;
        }
    }
}
