using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Dựng 20 màn voxel từ <see cref="VoxelLibrary"/>:
    ///  1. Mô hình → các mảnh voxel (chưa có ốc).
    ///  2. Tự đặt ốc (<see cref="PlaceScrews"/>) lên mặt lộ ra của từng mảnh, theo thứ tự "bóc lớp" để luôn tháo được.
    ///  3. Phần chung với màn cũ (<see cref="FinishLevel"/>): kiểm tra hình, tô màu + thứ tự hộp theo lời giải, đo solver, ghi file.
    ///
    /// Menu: Tools > Nut Away > Tạo màn voxel 1–20. Mỗi màn mất từ vài giây tới khoảng một phút (Unity đứng trong lúc dựng).
    /// </summary>
    public static partial class LevelBuilder
    {
        /// <summary>Thông số từng màn: số ốc mong muốn, số màu, số ô khay mục tiêu khi chơi hoàn hảo.</summary>
        private static readonly (int screws, int colors, int tray)[] VoxelSpecs =
        {
            (12, 3, 0), (12, 3, 0), (15, 3, 0), (18, 4, 1), (21, 4, 1),     // 1–5: dạy luật
            (24, 5, 2), (27, 5, 2), (27, 5, 2), (30, 5, 2), (30, 5, 2),     // 6–10
            (33, 6, 2), (33, 6, 2), (36, 6, 2), (36, 6, 2), (39, 6, 2),     // 11–15
            (42, 7, 3), (42, 7, 3), (45, 7, 3), (45, 7, 3), (48, 8, 3),     // 16–20
        };

        private const float SameFaceSpacing = 0.7f;    // hai ốc cùng mặt phẳng: cách ≥ 0.7 (không sát nhau như 0.5)
        private const float CornerSpacing = 0.5f;      // hai ốc trên hai mặt khác hướng

        [MenuItem("Tools/Nut Away/Tạo màn voxel 1–20")]
        public static void BuildVoxelMenu()
        {
            if (!EditorUtility.DisplayDialog("Nut Away", "Dựng lại 20 màn voxel (ghi đè Level_01..20). Unity sẽ đứng vài phút.", "Dựng", "Huỷ")) return;
            Debug.Log(BuildVoxelRange(1, VoxelLibrary.Count));
        }

        /// <summary>Dựng các màn voxel from..to, ghi file và trả về bảng báo cáo.</summary>
        public static string BuildVoxelRange(int from, int to, bool shapeOnly = false)
        {
            var piecePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PiecePrefabPath).GetComponent<Piece>();
            var screwPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScrewPrefabPath).GetComponent<Screw>();
            var db = shapeOnly ? null : AssetDatabase.LoadAssetAtPath<LevelDatabase>($"{LevelDir}/LevelDatabase.asset");
            var sb = new StringBuilder();
            for (int number = from; number <= to; number++)
            {
                var t0 = DateTime.Now;
                sb.Append(BuildVoxel(number, db, piecePrefab, screwPrefab, shapeOnly));
                sb.AppendLine($" ({(DateTime.Now - t0).TotalSeconds:0.0}s)");
            }
            if (db != null)
            {
                EditorUtility.SetDirty(db);
                AssetDatabase.SaveAssets();
            }
            return sb.ToString();
        }

        /// <summary>
        /// Tỉ lệ ốc ẩn tối đa (ốc nằm hẳn dưới mảnh khác, chỉ thấy khi nhìn xuyên) của màn <paramref name="number"/>:
        /// màn dễ (khay mục tiêu 0) không có; từ màn khó đầu tiên tăng đều 20% → 40% ở màn cuối.
        /// </summary>
        private static float HiddenRatioFor(int number)
        {
            if (VoxelSpecs[number - 1].tray == 0) return 0f;
            int first = Array.FindIndex(VoxelSpecs, s => s.tray > 0) + 1;   // màn đầu tiên có ốc ẩn (hiện là 4)
            int last = VoxelSpecs.Length;
            float t = last > first ? (number - first) / (float)(last - first) : 1f;
            return Mathf.Lerp(0.2f, 0.4f, t);
        }

        private static string BuildVoxel(int number, LevelDatabase db, Piece piecePrefab, Screw screwPrefab, bool shapeOnly)
        {
            var model = VoxelLibrary.Get(number);
            var spec = VoxelSpecs[number - 1];
            string head = $"{number:00} | {model.name}";

            float hiddenRatio = HiddenRatioFor(number);
            var level = AutoScrews(model.ToPieces(), spec.screws, number * 977, piecePrefab, screwPrefab, out string error, out int attempt, hiddenRatio: hiddenRatio);
            if (level == null) return $"{head} | LỖI ĐẶT ỐC: {error}";
            return FinishLevel(head + $" (lần đặt ốc {attempt})", number, spec.colors, spec.tray, level, db, piecePrefab, screwPrefab, shapeOnly);
        }

        /// <summary>
        /// Tự đặt khoảng <paramref name="target"/> ốc lên các mảnh voxel (cùng vị trí, không xoay: ô của mọi mảnh chung một lưới).
        /// Thử nhiều seed tới khi được bản hợp lệ: hình không lỗi, mọi mảnh ≥ 2 ốc giữ, bóc lớp tháo được hết,
        /// không ốc nào bị chính mảnh của nó che. Không sửa <paramref name="basePieces"/>.
        /// Trả về LevelData tạm (người gọi tự huỷ) với ốc màu đỏ và boxOrder rỗng, hoặc null kèm lý do.
        /// Dùng chung cho builder 20 màn và nút "Tự đặt ốc" của Level Editor.
        /// </summary>
        internal static LevelData AutoScrews(List<PieceData> basePieces, int target, int seedBase, Piece piecePrefab, Screw screwPrefab,
                                             out string error, out int attemptUsed, int attempts = 40, float hiddenRatio = 0f)
        {
            error = "";
            attemptUsed = 0;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                var rng = new System.Random(seedBase + attempt * 31);
                var pieces = PlaceScrews(basePieces.Select(ClonePiece).ToList(), target, rng, hiddenRatio, out error);
                if (pieces == null) continue;

                var level = ScriptableObject.CreateInstance<LevelData>();
                level.hideFlags = HideFlags.HideAndDontSave;
                level.pieces = pieces;
                var problems = CheckGeometry(level);
                if (problems.Count == 0) problems = CheckPhysical(level, piecePrefab, screwPrefab);
                if (problems.Count > 0) { error = string.Join("; ", problems.Take(4)); UnityEngine.Object.DestroyImmediate(level); continue; }

                var g = LevelAnalysis.Analyze(level, piecePrefab, screwPrefab);
                var weak = Enumerable.Range(0, pieces.Count).Where(p => g.pieceScrews[p] < 2).ToList();
                var layer = PeelLayers(g);
                var self = SelfCoveredScrews(g, level) ?? HiddenNotBlocked(g, level);
                if (weak.Count > 0 || layer == null || self != null)
                {
                    error = weak.Count > 0 ? "mảnh < 2 ốc giữ: " + string.Join(", ", weak.Select(p => pieces[p].name))
                          : self != null ? self
                                         : "kẹt — " + DescribeStuck(g, level);
                    UnityEngine.Object.DestroyImmediate(level);
                    continue;
                }
                level.hideFlags = HideFlags.None;
                attemptUsed = attempt + 1;
                return level;
            }
            return null;
        }

        /// <summary>Bản sao sâu của một mảnh, bỏ hết ốc (để đặt ốc lại từ đầu).</summary>
        internal static PieceData ClonePiece(PieceData p) => new PieceData
        {
            name = p.name, shape = p.shape, position = p.position, rotation = p.rotation, size = p.size,
            color = p.color, isCore = p.isCore, cells = new List<Vector3Int>(p.cells), screws = new List<ScrewData>(),
        };

        // ====================================================================
        //  Tự đặt ốc
        // ====================================================================
        private class Cand
        {
            public int piece;
            public Vector3Int cell, n;
            public Vector3 surface;          // tâm mặt ô (toạ độ mô hình, đơn vị thế giới)
            public HashSet<int> blockers;    // các mảnh nằm trên đường rút ốc (theo cột ô phía trước mặt)
            public bool hidden;              // mặt bị mảnh khác đè sát: ốc ẩn hẳn, chỉ thấy khi nhìn xuyên
        }

        private static readonly Vector3Int[] Dirs6 =
        {
            Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        /// <summary>
        /// Đặt ốc vào giữa mặt lộ ra của các ô.
        ///  - "Bóc lớp" theo mảnh: lượt 0 là các mảnh có ≥2 mặt không bị gì chặn; gỡ chúng đi thì lượt 1 là các mảnh
        ///    lộ thêm mặt... Ốc của mảnh ở lượt k chỉ được đặt ở chỗ mà mọi mảnh chặn đều thuộc lượt nhỏ hơn k,
        ///    nên luôn có thứ tự tháo (không vòng kẹt). Ưu tiên chỗ bị mảnh khác che để có chiều sâu.
        ///  - Đầu ốc tại tâm mặt ô (bán kính 0.2 &lt; nửa ô 0.25) nên luôn nằm trọn trên mặt; đường rút của ốc
        ///    (khối cầu bán kính 0.18) chỉ quét đúng cột ô phía trước, nên tính chặn theo lưới ô là đủ.
        /// Trả về null nếu không đặt được (báo lý do qua <paramref name="error"/>).
        /// </summary>
        private static List<PieceData> PlaceScrews(List<PieceData> pieces, int target, System.Random rng, float hiddenRatio, out string error)
        {
            error = "";
            int P = pieces.Count;
            var occ = new Dictionary<Vector3Int, int>();
            for (int p = 0; p < P; p++)
                foreach (var c in pieces[p].cells) occ[c] = p;
            float cs = Piece.CellSize;
            // Tầm dò che theo đúng luật trong game (Screw.ScanPath): khối cầu xuất phát cách mặt PathStartOffset,
            // đi tối đa PullDistance, bán kính DefaultBlockRadius → chạm được mảnh có mặt gần cách mặt ốc < reachDist.
            // Ô thứ k phía trước (k = 1 là ô sát mặt) có mặt gần cách mặt ốc (k - 1) ô.
            float reachDist = Screw.PathStartOffset + Screw.PullDistance + Screw.DefaultBlockRadius;
            int reach = 1;
            while (reach * cs < reachDist) reach++;   // k = 2..reach là các ô nằm trong tầm (0.6 → chỉ ô cách khe 1 ô)

            // --- Mọi chỗ có thể đặt ốc ---
            var cands = new List<Cand>[P];
            for (int p = 0; p < P; p++)
            {
                cands[p] = new List<Cand>();
                foreach (var c in pieces[p].cells)
                    foreach (var n in Dirs6)
                    {
                        var blockers = new HashSet<int>();
                        bool hidden = false;
                        if (occ.TryGetValue(c + n, out int top))
                        {
                            // Mặt sát ô của chính mảnh: mặt bên trong, không đặt được.
                            // Mặt bị mảnh KHÁC đè sát: "ốc ẩn" — chỉ thấy khi nhìn xuyên, tháo được khi mảnh đè đã lủng lẳng/rơi.
                            // Mảnh đè là lõi thì không bao giờ rơi → bỏ.
                            if (hiddenRatio <= 0f || top == p || pieces[top].isCore) continue;
                            hidden = true;
                            blockers.Add(top);
                        }
                        bool selfCovered = false;
                        for (int k = 2; k <= reach; k++)
                            if (occ.TryGetValue(c + n * k, out int q))
                            {
                                if (q == p) selfCovered = true; else blockers.Add(q);
                            }
                        // Phần khác của chính mảnh nằm trước mặt (vd. gai trước che gai sau): người chơi thấy rõ ốc bị che
                        // nhưng chỉ rút được khi mảnh đã lủng lẳng → khó hiểu, nên không đặt ốc ở đây.
                        if (selfCovered) continue;
                        cands[p].Add(new Cand { piece = p, cell = c, n = n, surface = ((Vector3)c + (Vector3)n * 0.5f) * cs, blockers = blockers, hidden = hidden });
                    }
            }

            // --- Thứ tự tháo mảnh: mảnh "ngoài" (che nhiều chỗ của mảnh khác) trước, mảnh "trong" (bị che nhiều) sau ---
            // Mảnh đứng sau được đặt ốc ở chỗ bị các mảnh đứng trước che → có chiều sâu mà không bao giờ vòng kẹt.
            var score = new float[P];
            for (int p = 0; p < P; p++)
                foreach (var c in cands[p])
                    foreach (int q in c.blockers) { score[q] += 1f; score[p] -= 1f; }
            var order = Enumerable.Range(0, P).OrderByDescending(p => score[p] + (float)rng.NextDouble() * 1.5f).ToList();
            // Sửa thứ tự: mảnh nào chưa có đủ 2 chỗ không bị mảnh đứng sau che thì dời xuống cuối.
            for (int iter = 0; ; iter++)
            {
                int bad = -1;
                for (int i = 0; i < P && bad < 0; i++)
                {
                    var before = new HashSet<int>(order.Take(i));
                    if (cands[order[i]].Count(c => !c.hidden && c.blockers.All(before.Contains)) < 2) bad = i;   // không trông vào ốc ẩn (có giới hạn số lượng)
                }
                if (bad < 0) break;
                if (iter > P * P)
                {
                    error = "mảnh không bao giờ lộ đủ 2 mặt: " + pieces[order[bad]].name;
                    return null;
                }
                int moved = order[bad];
                order.RemoveAt(bad);
                order.Add(moved);
            }
            var stage = new int[P];
            for (int i = 0; i < P; i++) stage[order[i]] = i;

            // --- Số ốc mỗi mảnh: tối thiểu 2, phần dư chia theo diện tích lộ ra ---
            var quota = Enumerable.Repeat(2, P).ToArray();
            int extra = target - 2 * P;
            var cap = Enumerable.Range(0, P).Select(p => Mathf.Max(2, cands[p].Count / 4)).ToArray();
            for (int guard = 0; extra > 0 && guard < 1000; guard++)
            {
                int total = Enumerable.Range(0, P).Sum(p => quota[p] < cap[p] ? cands[p].Count : 0);
                if (total == 0) break;
                int pick = rng.Next(total);
                for (int p = 0; p < P; p++)
                {
                    if (quota[p] >= cap[p]) continue;
                    if (pick < cands[p].Count) { quota[p]++; extra--; break; }
                    pick -= cands[p].Count;
                }
            }

            // --- Chọn chỗ đặt ---
            var chosen = new List<Cand>();
            // Ốc ẩn tối đa: hiddenRatio × tổng số ốc (vd. 20%), để người chơi không phải đoán quá nhiều.
            int maxHidden = Mathf.FloorToInt(target * hiddenRatio), hiddenCount = 0;
            bool HiddenOk(Cand c) => !c.hidden || hiddenCount < maxHidden;
            bool Fits(Cand c)
            {
                foreach (var o in chosen)
                {
                    Vector3 d = o.surface - c.surface;
                    if (o.n == c.n)
                    {
                        if (Mathf.Abs(Vector3.Dot(d, (Vector3)c.n)) < 0.08f && d.magnitude < SameFaceSpacing - 0.01f) return false;
                    }
                    else if (d.magnitude < CornerSpacing - 0.01f) return false;
                }
                return true;
            }
            // Chỗ hợp lệ của mảnh p: mọi mảnh chặn đều bóc trước p.
            List<Cand> Pool(int p) => cands[p].Where(c => c.blockers.All(q => stage[q] < stage[p])).ToList();

            var perPiece = new List<Cand>[P];
            // Mảnh ít chỗ đặt làm trước để không bị mảnh khác giành mất chỗ.
            foreach (int p in Enumerable.Range(0, P).OrderBy(p => Pool(p).Count).ThenBy(_ => rng.Next()))
            {
                perPiece[p] = new List<Cand>();
                // Ưu tiên chỗ bị che (có chiều sâu), rồi ngẫu nhiên.
                var ranked = Pool(p).OrderByDescending(c => c.blockers.Count > 0 ? 1 : 0).ThenBy(_ => rng.Next()).ToList();
                // Không lấy toàn chỗ bị che: mảnh còn cần ốc tháo được sớm cho nhịp chơi đều. Xen kẽ che / không che.
                // Trong nhóm bị che: ưu tiên ốc ẩn (đè sát) để số ốc ẩn sát mức trần hiddenRatio.
                var covered = ranked.Where(c => c.blockers.Count > 0).OrderByDescending(c => c.hidden ? 1 : 0).ToList();
                var open = ranked.Where(c => c.blockers.Count == 0).ToList();
                var mixed = new List<Cand>();
                for (int i = 0; i < Mathf.Max(covered.Count, open.Count); i++)
                {
                    if (i < covered.Count) mixed.Add(covered[i]);
                    if (i < open.Count) mixed.Add(open[i]);
                }
                foreach (var c in mixed)
                {
                    if (perPiece[p].Count >= quota[p]) break;
                    if (!Fits(c) || !HiddenOk(c)) continue;
                    chosen.Add(c); if (c.hidden) hiddenCount++;
                    perPiece[p].Add(c);
                }
                if (perPiece[p].Count < 2) { error = $"{pieces[p].name} chỉ đặt được {perPiece[p].Count} ốc"; return null; }
            }

            // --- Tổng số ốc chia hết cho 3: thêm ốc vào mảnh còn chỗ, không được thì bớt ở mảnh có > 2 ốc ---
            for (int guard = 0; chosen.Count % PuzzleObject.BoxCapacity != 0 && guard < 50; guard++)
            {
                bool added = false;
                foreach (int p in Enumerable.Range(0, P).OrderBy(_ => rng.Next()))
                {
                    var c = Pool(p).FirstOrDefault(x => !chosen.Contains(x) && Fits(x) && HiddenOk(x));
                    if (c == null) continue;
                    chosen.Add(c); perPiece[p].Add(c); if (c.hidden) hiddenCount++; added = true; break;
                }
                if (added) continue;
                int r = Enumerable.Range(0, P).FirstOrDefault(p => perPiece[p].Count > 2);
                if (perPiece[r].Count <= 2) break;
                var drop = perPiece[r][perPiece[r].Count - 1];
                perPiece[r].Remove(drop); chosen.Remove(drop); if (drop.hidden) hiddenCount--;
            }
            if (chosen.Count % PuzzleObject.BoxCapacity != 0) { error = $"không cân được tổng số ốc ({chosen.Count})"; return null; }

            // --- Ghi ốc vào mảnh (toạ độ local của mảnh = toạ độ mô hình, vì mảnh chỉ dời vị trí, không xoay) ---
            for (int p = 0; p < P; p++)
                foreach (var c in perPiece[p])
                {
                    Vector3 n = c.n;
                    pieces[p].screws.Add(new ScrewData { localPosition = c.surface - n * Screw.SurfaceDepth, localDirection = n, color = ScrewColor.Red });
                }
            return pieces;
        }

        /// <summary>
        /// Các ốc ẩn của màn voxel: mặt ô chứa ốc bị một ô của mảnh KHÁC đè sát.
        /// Trả về (chỉ số ốc theo thứ tự mảnh → ốc, giống LevelAnalysis; mảnh đè).
        /// </summary>
        internal static List<(int screw, int cover)> HiddenScrews(LevelData level)
        {
            var result = new List<(int, int)>();
            var occ = new Dictionary<Vector3Int, int>();
            for (int p = 0; p < level.pieces.Count; p++)
                if (level.pieces[p].shape == PieceShape.Voxel && level.pieces[p].cells != null)
                    foreach (var c in level.pieces[p].cells) occ[c] = p;
            float cs = Piece.CellSize;
            int s = 0;
            for (int p = 0; p < level.pieces.Count; p++)
                foreach (var sd in level.pieces[p].screws)
                {
                    int index = s++;
                    if (level.pieces[p].shape != PieceShape.Voxel) continue;
                    Vector3 n = sd.localDirection.normalized;
                    Vector3 surface = sd.localPosition + n * Screw.SurfaceDepth;
                    var cell = Vector3Int.RoundToInt(surface / cs - n * 0.5f);
                    var nn = Vector3Int.RoundToInt(n);
                    if (occ.TryGetValue(cell + nn, out int q) && q != p) result.Add((index, q));
                }
            return result;
        }

        /// <summary>An toàn: mọi ốc ẩn phải được luật game (SphereCast) tính là bị mảnh đè chặn. null = ổn.</summary>
        private static string HiddenNotBlocked(LevelAnalysis.Graph g, LevelData level)
        {
            foreach (var (s, cover) in HiddenScrews(level))
                if (!g.blockers[s].Contains(cover))
                    return $"ốc ẩn dưới {level.pieces[cover].name} không bị tính là chặn";
            return null;
        }
    }
}
