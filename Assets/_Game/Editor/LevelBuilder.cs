using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Phần chung để dựng màn bằng code rồi ghi thành file Level_NN.asset thật (sửa tiếp được bằng Level Editor):
    ///  - <see cref="FinishLevel"/>: kiểm tra hình, tô màu + thứ tự hộp theo lời giải (LevelDesigner), đo solver, ghi file.
    ///  - <see cref="CheckPhysical"/> / <see cref="CheckGeometry"/>: chặn hình lỗi (mảnh lấn nhau, đầu ốc tràn mặt, ốc quá gần).
    ///  - <see cref="PeelLayers"/>: "bóc lớp" để chắc mọi ốc đều tháo được.
    /// Cách dựng hình hiện tại là voxel (LevelBuilderVoxel.cs + VoxelLibrary.cs). Kiểu "lắp ghép" khung/lưới cũ đã bỏ.
    /// </summary>
    public static partial class LevelBuilder
    {
        private const string LevelDir = "Assets/_Game/Levels";
        private const string PiecePrefabPath = "Assets/_Game/Prefabs/Piece.prefab";
        private const string ScrewPrefabPath = "Assets/_Game/Prefabs/Screw.prefab";

        /// <summary>Thông số một màn dùng trong FinishLevel.</summary>
        private class Spec
        {
            public int number;
            public int colors;     // số màu dùng
            public int tray;       // số ô khay mục tiêu
        }

        /// <summary>
        /// Phần chung của mọi cách dựng hình: kiểm tra hình, tỉa mảnh không ốc thừa, tô màu + thứ tự hộp theo lời giải,
        /// đo bằng solver rồi ghi file (shapeOnly: chỉ kiểm tra hình). Luôn huỷ <paramref name="level"/> (bản tạm) khi xong.
        /// </summary>
        private static string FinishLevel(string head, int number, int colorCount, int trayTarget, LevelData level, LevelDatabase db,
                                          Piece piecePrefab, Screw screwPrefab, bool shapeOnly)
        {
            var spec = new Spec { number = number, colors = colorCount, tray = trayTarget };
            try
            {
                // --- Kiểm tra hình ---
                var problems = CheckGeometry(level);
                int n = level.ScrewCount;
                if (n % PuzzleObject.BoxCapacity != 0) problems.Add($"tổng {n} ốc không chia hết cho 3");
                if (problems.Count > 0) return $"{head} | LỖI HÌNH: {string.Join("; ", problems.Take(6))}";

                var physical = CheckPhysical(level, piecePrefab, screwPrefab);
                if (physical.Count > 0) return $"{head} | LỖI HÌNH: {string.Join("; ", physical.Take(6))}{(physical.Count > 6 ? $" (+{physical.Count - 6})" : "")}";

                var g = LevelAnalysis.Analyze(level, piecePrefab, screwPrefab);
                // Tỉa dầm khung thừa: dầm không mang ốc mà có < 2 ốc ghim thì sẽ rơi ngay từ đầu → bỏ đi.
                // (Bỏ mảnh không ốc không làm đổi thứ tự ốc, và không làm mảnh khác yếu đi.)
                int pruned = 0;
                while (true)
                {
                    var drop = new HashSet<int>(Enumerable.Range(0, level.pieces.Count)
                        .Where(p => level.pieces[p].screws.Count == 0 && g.pieceScrews[p] < 2));
                    if (drop.Count == 0) break;
                    pruned += drop.Count;
                    level.pieces = level.pieces.Where((pd, i) => !drop.Contains(i)).ToList();
                    g = LevelAnalysis.Analyze(level, piecePrefab, screwPrefab);
                }
                int multi = Enumerable.Range(0, n).Count(s => g.Pins(s).Count >= 2);
                for (int s = 0; s < n; s++)
                    if (g.blockers[s].Any(p => g.pieceCore[p]))
                        return $"{head} | LỖI: ốc trên {level.pieces[g.screwPiece[s]].name} bị lõi chặn vĩnh viễn";
                var selfCovered = SelfCoveredScrews(g, level);
                if (selfCovered != null) return $"{head} | LỖI: {selfCovered}";
                // Ốc xuyên nhiều mảnh: mỗi mảnh (trừ lõi) phải được ≥2 ốc ghim, không thì lủng lẳng/rơi ngay từ đầu.
                var weak = Enumerable.Range(0, level.pieces.Count).Where(p => !g.pieceCore[p] && g.pieceScrews[p] < 2).ToList();
                if (weak.Count > 0)
                    return $"{head} | LỖI HÌNH: mảnh ít hơn 2 ốc giữ: " +
                           string.Join(", ", weak.Take(6).Select(p => $"{level.pieces[p].name} ({g.pieceScrews[p]})"));

                var layer = PeelLayers(g);
                if (layer == null) return $"{head} | LỖI: có ốc không bao giờ tháo được — {DescribeStuck(g, level)}";
                int covered = layer.Count(l => l > 0);
                int depth = layer.Max();
                int hiddenN = HiddenScrews(level).Count;   // ốc nằm hẳn dưới mảnh khác
                if (shapeOnly)
                {
                    var shapes = level.pieces.GroupBy(pd => pd.shape).Select(gr => $"{gr.Key}×{gr.Count()}");
                    return $"{head} | {level.pieces.Count} mảnh (tỉa {pruned}) | {n} ốc | ghim ≥2 mảnh: {multi} | " +
                           $"bị che lúc đầu {covered}/{n} | ẩn {hiddenN} | độ sâu {depth} | {string.Join(" ", shapes)} | HÌNH OK";
                }

                // --- Gán màu + thứ tự hộp: dựng theo lời giải rồi vá đường tắt (LevelDesigner) ---
                List<ScrewColor> bestColors = null, bestOrder = null;
                // Độ khó vừa phải: không cố tạo bẫy (người chơi đi nhầm một chút vẫn thắng được).
                var ds = new LevelDesigner.Spec { colors = spec.colors, target = spec.tray, emphasizeTraps = false };
                // Thử vài seed, giữ bản tốt nhất. Đo mỗi bản bằng solver đầy đủ (Designer dùng ngân sách nhỏ nên có thể tưởng đã trúng).
                // Điểm: lệch khay mục tiêu là chính (×100), phụ thêm tỉ lệ người chơi tham lam thua (0–50) để màn không quá gắt.
                LevelDesigner.Result designed = null;
                int designedScore = int.MaxValue;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    var r = LevelDesigner.Design(g, ds, spec.number * 1000 + 7 + attempt * 101);
                    if (r == null) continue;
                    for (int s = 0; s < n; s++) g.screwColor[s] = r.colors[s];
                    var mr = LevelSolver.Measure(g, r.order);
                    int sc = mr.minTray < 0 ? 100000
                        : Mathf.Abs(mr.minTray - spec.tray) * 100 + (mr.certain ? 0 : 10) + Mathf.RoundToInt(mr.greedyLoss * 50);
                    if (sc < designedScore) { designedScore = sc; designed = r; }
                    if (designedScore <= 15) break;   // trúng mục tiêu và người chơi tham lam hiếm khi thua
                }
                if (designed != null) { bestColors = designed.colors.ToList(); bestOrder = designed.order; }

                // Dự phòng: cách cũ (tô theo độ sâu + xáo thứ tự hộp) nếu Designer không dựng được.
                LevelAnalysis.Result bestResult = default;
                int bestScore = bestOrder != null ? 0 : int.MaxValue;
                for (int attempt = 0; attempt < 24 && bestScore > 0; attempt++)
                {
                    var rng = new System.Random(spec.number * 1000 + attempt);
                    // Xen kẽ: lần chẵn trải đều độ sâu (khó), lần lẻ trộn một phần ngẫu nhiên.
                    var colors = AssignColors(layer, spec.colors, rng, attempt % 2 == 0 ? 1f : 0.5f);
                    for (int s = 0; s < n; s++) g.screwColor[s] = colors[s];

                    var order = LevelAnalysis.GenerateBoxOrder(g, spec.tray, spec.number * 7919 + attempt, out _, 300);
                    if (order == null) continue;
                    var check = LevelAnalysis.Evaluate(g, order, 40, attempt + 11);
                    if (!check.won) continue;
                    int score = Mathf.Abs(check.maxTray - spec.tray);
                    if (score < bestScore) { bestScore = score; bestColors = colors; bestOrder = order; bestResult = check; }
                }
                if (bestOrder == null) return $"{head} | LỖI: không tìm được cách gán màu nào giải được";

                int k = 0;
                foreach (var pd in level.pieces)
                    foreach (var sd in pd.screws)
                        sd.color = bestColors[k++];
                level.boxOrder = bestOrder;
                if (!level.Validate(out var msg)) return $"{head} | LỖI: {msg}";

                // Đo lại bằng solver chính xác (ngân sách đầy đủ) để báo cáo.
                for (int s = 0; s < n; s++) g.screwColor[s] = bestColors[s];
                var m = LevelSolver.Measure(g, bestOrder);
                if (m.minTray < 0) return $"{head} | LỖI: màu dựng ra không giải được — {m.Summary()}";
                level.solution = new List<int>(m.solution);   // cho booster Gợi ý
                var asset = SaveLevel(spec.number, level, db);
                string how = designed != null ? $"theo lời giải, {designed.steps} bước vá" : "cách cũ";
                return $"{head} | {level.pieces.Count} (tỉa {pruned} dầm) | {n} | {multi} | {bestColors.Distinct().Count()} | {bestOrder.Count} | " +
                       $"{covered}/{n} ({100 * covered / n}%) | ẩn {hiddenN} | {depth} | {m.minTray}{(m.certain ? "" : "?")} ({spec.tray}) | " +
                       $"{(m.greedyWon ? m.greedyTray.ToString() : "thua")} | {m.greedyLoss:P0} | " +
                       (m.minTray == spec.tray && m.certain ? "OK" : "lệch mục tiêu") + $" ({how}) → {asset}";
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(level);
            }
        }

        /// <summary>Ghi đè vào file cũ nếu có (giữ GUID để các tham chiếu không bị mất), rồi đặt vào database.</summary>
        private static string SaveLevel(int number, LevelData level, LevelDatabase db)
        {
            string path = $"{LevelDir}/Level_{number:00}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<LevelData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<LevelData>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.pieces = level.pieces;
            asset.boxOrder = level.boxOrder;
            asset.solution = level.solution;
            EditorUtility.SetDirty(asset);

            while (db.levels.Count < number) db.levels.Add(null);
            db.levels[number - 1] = asset;
            return path;
        }

        /// <summary>
        /// "Bóc lớp": lượt 0 = các ốc tháo được ngay; gỡ hết chúng rồi xem lượt 1 tháo được ốc nào... (bỏ qua màu).
        /// Trả về lượt của từng ốc, hoặc null nếu có ốc không bao giờ tháo được.
        /// </summary>
        private static int[] PeelLayers(LevelAnalysis.Graph g)
        {
            int n = g.ScrewCount;
            var layer = Enumerable.Repeat(-1, n).ToArray();
            var left = g.pieceScrews.ToArray();
            int done = 0, round = 0;
            while (done < n)
            {
                var free = Enumerable.Range(0, n).Where(s => layer[s] < 0 &&
                    g.blockers[s].All(p => !g.pieceCore[p] && left[p] <= 1)).ToList();
                if (free.Count == 0) return null;
                foreach (var s in free) { layer[s] = round; foreach (int p in g.Pins(s)) left[p]--; }
                done += free.Count;
                round++;
            }
            return layer;
        }

        /// <summary>Bóc lớp tới khi kẹt rồi mô tả vài ốc kẹt: nằm trên mảnh nào, bị mảnh nào chặn, mảnh chặn còn mấy ốc giữ.</summary>
        private static string DescribeStuck(LevelAnalysis.Graph g, LevelData level)
        {
            int n = g.ScrewCount;
            var done = new bool[n];
            var left = g.pieceScrews.ToArray();
            while (true)
            {
                var free = Enumerable.Range(0, n).Where(s => !done[s] &&
                    g.blockers[s].All(p => !g.pieceCore[p] && left[p] <= 1)).ToList();
                if (free.Count == 0) break;
                foreach (var s in free) { done[s] = true; foreach (int p in g.Pins(s)) left[p]--; }
            }
            string Name(int p) => level.pieces[p].name;
            var stuck = Enumerable.Range(0, n).Where(s => !done[s]).ToList();
            return $"{stuck.Count} ốc kẹt, ví dụ: " + string.Join("; ", stuck.Take(3).Select(s =>
                $"ốc trên {Name(g.screwPiece[s])} (ghim {string.Join("+", g.Pins(s).Select(Name))}) bị chặn bởi " +
                string.Join(", ", g.blockers[s].Where(p => g.pieceCore[p] || left[p] > 1).Select(p => $"{Name(p)}[giữ {left[p]}{(g.pieceCore[p] ? ", lõi" : "")}]"))));
        }

        /// <summary>
        /// Chia ốc thành các bộ 3 rồi tô màu từng bộ.
        /// spread = 1: mỗi bộ gồm 1 ốc nông + 1 ốc giữa + 1 ốc sâu. spread nhỏ hơn: một phần bộ lấy ngẫu nhiên.
        /// Số bộ mỗi màu chia đều (màu nào cũng có ít nhất 1 hộp).
        /// </summary>
        private static List<ScrewColor> AssignColors(int[] layer, int colorCount, System.Random rng, float spread)
        {
            int n = layer.Length, triples = n / 3;
            var sorted = Enumerable.Range(0, n).OrderBy(s => layer[s]).ThenBy(_ => rng.Next()).ToList();
            var shallow = sorted.Take(triples).ToList();
            var mid = sorted.Skip(triples).Take(triples).OrderBy(_ => rng.Next()).ToList();
            var deep = sorted.Skip(2 * triples).OrderBy(_ => rng.Next()).ToList();

            var groups = new List<int[]>();
            for (int i = 0; i < triples; i++) groups.Add(new[] { shallow[i], mid[i], deep[i] });

            // Trộn một phần: đổi chỗ ngẫu nhiên vài ốc giữa các bộ.
            int swaps = Mathf.RoundToInt((1f - spread) * n);
            for (int i = 0; i < swaps; i++)
            {
                var a = groups[rng.Next(triples)]; var c = groups[rng.Next(triples)];
                int ia = rng.Next(3), ic = rng.Next(3);
                (a[ia], c[ic]) = (c[ic], a[ia]);
            }

            colorCount = Mathf.Min(colorCount, triples);
            var palette = Enumerable.Range(0, 8).Select(i => (ScrewColor)i).OrderBy(_ => rng.Next()).Take(colorCount).ToList();
            var groupColor = Enumerable.Range(0, triples).Select(i => palette[i % colorCount]).OrderBy(_ => rng.Next()).ToList();

            var result = new ScrewColor[n];
            for (int i = 0; i < triples; i++)
                foreach (var s in groups[i]) result[s] = groupColor[i];
            return result.ToList();
        }

        /// <summary>
        /// Dựng tạm level rồi kiểm tra bằng collider thật:
        ///  - hai mảnh không được lấn vào nhau (chỉ được chạm mặt);
        ///  - đầu mọi ốc phải nằm trọn trên mặt mảnh chứa nó (hình tam giác, lục giác, chữ L... không phải hình chữ nhật).
        /// </summary>
        private static List<string> CheckPhysical(LevelData level, Piece piecePrefab, Screw screwPrefab)
        {
            var list = new List<string>();
            var root = new GameObject("__CheckPhysical") { hideFlags = HideFlags.HideAndDontSave };
            root.transform.position = new Vector3(0, -6000, 0);
            try
            {
                var pieces = level.pieces.Select(pd => LevelLoader.CreatePiece(pd, piecePrefab, screwPrefab, root.transform)).ToList();
                Physics.SyncTransforms();
                var cols = pieces.Select(p => p.transform.Find("Body").GetComponents<Collider>().Where(c => c.enabled).ToArray()).ToList();
                for (int i = 0; i < pieces.Count; i++)
                    for (int j = i + 1; j < pieces.Count; j++)
                    {
                        float worst = 0f;
                        foreach (var a in cols[i])
                            foreach (var b in cols[j])
                                if (a.bounds.Intersects(b.bounds) &&
                                    Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float d))
                                    worst = Mathf.Max(worst, d);
                        if (worst > 0.03f) list.Add($"lấn nhau {worst:0.00}: {pieces[i].name} / {pieces[j].name}");
                    }
                foreach (var p in pieces)
                    foreach (var s in p.GetComponentsInChildren<Screw>())
                    {
                        Vector3 surface = s.transform.position + s.Outward * Screw.SurfaceDepth;
                        if (!LevelEditorWindow.HeadFits(p, p.transform.InverseTransformPoint(surface), p.transform.InverseTransformDirection(s.Outward)))
                            list.Add($"đầu ốc tràn ra ngoài mặt {p.name}");
                    }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
            return list;
        }

        /// <summary>Luật giống Level Editor: mảnh thường có ≥2 ốc, đầu ốc không chồng nhau.</summary>
        /// <summary>
        /// Ốc bị chính mảnh của nó che (vd. gai phía trước che ốc ở gai phía sau trên cùng mảnh): theo luật thì chỉ rút được
        /// khi mảnh đã lủng lẳng, nhưng người chơi nhìn vào thấy vô lý → không cho phép. null = không có.
        /// </summary>
        private static string SelfCoveredScrews(LevelAnalysis.Graph g, LevelData level)
        {
            var bad = Enumerable.Range(0, g.ScrewCount).Where(s => g.blockers[s].Contains(g.screwPiece[s])).ToList();
            if (bad.Count == 0) return null;
            return "ốc bị chính mảnh của nó che: " +
                   string.Join(", ", bad.Take(4).Select(s => $"{level.pieces[g.screwPiece[s]].name} ({g.screwColor[s]})"));
        }

        private static List<string> CheckGeometry(LevelData level)
        {
            var list = new List<string>();
            var heads = new List<(Vector3 p, Vector3 n, string piece)>();
            foreach (var pd in level.pieces)
            {
                // (Số ốc giữ mỗi mảnh kiểm tra sau Analyze, vì phải tính cả ốc của mảnh khác xuyên qua.)
                var rot = Quaternion.Euler(pd.rotation);
                foreach (var s in pd.screws)
                {
                    var dir = (rot * s.localDirection).normalized;
                    heads.Add((pd.position + rot * s.localPosition + dir * Screw.SurfaceDepth, dir, pd.name));
                }
            }
            for (int i = 0; i < heads.Count; i++)
                for (int j = i + 1; j < heads.Count; j++)
                {
                    var (pa, na, a) = heads[i]; var (pb, nb, c) = heads[j];
                    Vector3 d = pb - pa;
                    bool close = Vector3.Dot(na, nb) > 0.5f
                        ? Mathf.Abs(Vector3.Dot(d, na)) < 0.08f && Vector3.ProjectOnPlane(d, na).magnitude < 0.49f
                        : d.magnitude < 0.34f;
                    if (close) list.Add($"ốc quá gần: {a} / {c}");
                }
            return list;
        }
    }
}
