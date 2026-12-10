using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Sinh mesh cho các hình lăng trụ (tam giác, lục giác, chữ L, chữ T, chữ thập).
    ///
    /// Quy ước chung (giống hình trụ): mặt cắt nằm trong mặt phẳng XZ, đùn theo trục Y.
    /// Mesh có kích thước đơn vị (mọi toạ độ trong -0.5..0.5), Body của mảnh được scale theo Size,
    /// nên Size.x, Size.z = khung bao mặt cắt; Size.y = độ dày khối. Ốc thường đặt trên mặt đỉnh (+Y).
    ///
    /// Mỗi mặt có đỉnh riêng (pháp tuyến phẳng) để khối trông sắc cạnh, hợp kiểu màu đơn sắc.
    /// Mesh sinh một lần rồi dùng chung cho mọi mảnh cùng hình.
    /// </summary>
    public static class ShapeMeshes
    {
        private const float T = 1f / 6f;   // nửa bề rộng cánh chữ T / chữ thập (cánh rộng 1/3)

        private static readonly Dictionary<PieceShape, Mesh> s_Cache = new Dictionary<PieceShape, Mesh>();

        /// <summary>Hình được dựng từ mesh sinh ra ở đây (không dùng mesh hộp / trụ có sẵn).</summary>
        public static bool IsGenerated(PieceShape s) => s >= PieceShape.Prism3;

        /// <summary>Hình lồi: dùng được MeshCollider lồi. Hình lõm (L, T, chữ thập) dùng vài BoxCollider ghép lại.</summary>
        public static bool IsConvex(PieceShape s) => s == PieceShape.Prism3 || s == PieceShape.Hex;

        /// <summary>
        /// Các hộp collider (trong không gian đơn vị của Body) ghép thành hình lõm, dạng (tâm, kích thước).
        /// Rỗng với hình lồi.
        /// </summary>
        public static (Vector3 center, Vector3 size)[] ColliderBoxes(PieceShape s)
        {
            switch (s)
            {
                case PieceShape.LShape:   // 3 ô của lưới 2×2, khuyết góc trên-phải
                    return new[] { Box(-0.5f, 0.5f, -0.5f, 0f), Box(-0.5f, 0f, 0f, 0.5f) };
                case PieceShape.Tee:      // thanh ngang ở trên + chân ở giữa
                    return new[] { Box(-0.5f, 0.5f, T, 0.5f), Box(-T, T, -0.5f, T) };
                case PieceShape.Cross:    // thanh ngang + thanh dọc cắt nhau ở giữa
                    return new[] { Box(-0.5f, 0.5f, -T, T), Box(-T, T, -0.5f, 0.5f) };
                default:
                    return new (Vector3, Vector3)[0];
            }
        }

        public static Mesh Get(PieceShape s)
        {
            if (s_Cache.TryGetValue(s, out var m) && m != null) return m;
            m = Build(s);
            m.name = "Shape_" + s;
            m.hideFlags = HideFlags.DontSave;   // mesh sinh lúc chạy, không ghi vào scene/prefab
            s_Cache[s] = m;
            return m;
        }

        // ------------------------------------------------------------------
        // Hộp bo cạnh cho mảnh Box
        // ------------------------------------------------------------------

        private static readonly Dictionary<Vector3Int, Mesh> s_RoundedCache = new Dictionary<Vector3Int, Mesh>();

        /// <summary>
        /// Mesh hộp bo cạnh dùng cho mảnh kích thước <paramref name="size"/>, nhưng toạ độ đã chia cho size (hộp đơn vị).
        /// Body vẫn scale theo Size như cũ, nên collider và mọi code đang dựa vào "Body.localScale = Size" không đổi.
        /// Vì bo cạnh được tính ở kích thước thật rồi mới chia, khi scale lại cung bo vẫn tròn đều, không bị méo.
        /// Cache theo kích thước (làm tròn 1 mm): các mảnh cùng cỡ dùng chung một mesh.
        /// </summary>
        public static Mesh RoundedUnitBox(Vector3 size)
        {
            var key = Vector3Int.RoundToInt(size * 1000f);
            if (s_RoundedCache.TryGetValue(key, out var m) && m != null) return m;

            float minDim = Mathf.Min(size.x, size.y, size.z);
            float radius = Mathf.Min(0.06f, minDim * 0.25f);   // bo nhỏ: đủ bắt sáng ở cạnh, mặt đặt ốc vẫn phẳng
            m = ToyMeshes.RoundedBox(size, radius, 3);

            // Đưa về hộp đơn vị. Pháp tuyến phải nhân với size (nghịch đảo của phép chia) để sau khi Body scale lại vẫn đúng.
            var verts = m.vertices;
            var normals = m.normals;
            var inv = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = Vector3.Scale(verts[i], inv);
                normals[i] = Vector3.Scale(normals[i], size).normalized;
            }
            m.vertices = verts;
            m.normals = normals;
            m.RecalculateBounds();
            m.name = $"RoundedBox_{size.x:0.##}x{size.y:0.##}x{size.z:0.##}";
            m.hideFlags = HideFlags.DontSave;
            s_RoundedCache[key] = m;
            return m;
        }

        // ------------------------------------------------------------------
        // Mảnh voxel: ghép từ các ô vuông cạnh Piece.CellSize
        // ------------------------------------------------------------------

        /// <summary>Độ vát ở cạnh lồi của khối voxel (đơn vị thế giới). Đủ để cạnh bắt sáng như đồ chơi nhựa.</summary>
        public const float VoxelBevel = 0.05f;

        /// <summary>Độ lệch giữa hai lớp chống chớp liền nhau (xem tham số depthLayer của <see cref="VoxelMesh"/>).</summary>
        public const float VoxelDepthStep = 0.0015f;

        /// <summary>Số lớp chống chớp. Màn có tới ngần này mảnh thì mảnh nào cũng một lớp riêng; lệch tối đa ~0.024.</summary>
        public const int VoxelDepthLayers = 16;

        private static readonly Dictionary<string, Mesh> s_VoxelCache = new Dictionary<string, Mesh>();

        private static readonly Vector3Int[] Dirs =
        {
            Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down,
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        /// <summary>Khoá cache: danh sách ô đã sắp xếp, nên cùng tập ô thì dùng chung mesh.</summary>
        private static string VoxelKey(IEnumerable<Vector3Int> cells, float cell)
        {
            var list = new List<Vector3Int>(new HashSet<Vector3Int>(cells));
            list.Sort((a, b) => a.z != b.z ? a.z.CompareTo(b.z) : a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            var sb = new System.Text.StringBuilder();
            sb.Append(cell.ToString("0.###")).Append(':');
            foreach (var c in list) sb.Append(c.x).Append(',').Append(c.y).Append(',').Append(c.z).Append(';');
            return sb.ToString();
        }

        /// <summary>
        /// Mesh khối voxel (toạ độ thật, Body không scale). Chỉ sinh mặt lộ ra ngoài (mặt giữa hai ô liền nhau bị bỏ).
        /// Cạnh lồi được vát 45°: mặt ô lùi vào <see cref="VoxelBevel"/> ở cạnh lồi, nối với mặt bên bằng một dải vát,
        /// góc lồi (3 mặt gặp nhau) lấp bằng một tam giác. Cạnh phẳng (mặt chạy tiếp sang ô bên) và cạnh lõm giữ nguyên,
        /// nên nhiều ô liền nhau trông như một khối liền, chỉ viền ngoài là bo.
        /// </summary>
        /// <param name="depthLayer">
        /// Lớp chống chớp (z-fighting): mesh dời đi <see cref="VoxelDepthStep"/> × depthLayer theo cả 3 trục.
        /// Mảnh treo 1 ốc xoay quanh ốc nên mặt của nó vẫn nằm đúng mặt phẳng với mặt mảnh bên cạnh trong khi hai mảnh
        /// chồng lên nhau; mỗi mảnh một lớp khác nhau thì hai mặt luôn lệch nhau một chút, GPU vẽ ổn định.
        /// Chỉ dời hình vẽ, collider giữ nguyên.
        /// </param>
        public static Mesh VoxelMesh(IReadOnlyList<Vector3Int> cells, float cell, int depthLayer = 0)
        {
            string key = VoxelKey(cells, cell) + "#" + depthLayer;
            if (s_VoxelCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var set = new HashSet<Vector3Int>(cells);
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            float h = cell * 0.5f, b = Mathf.Min(VoxelBevel, cell * 0.25f);

            bool Solid(Vector3Int p) => set.Contains(p);
            Vector3 F(Vector3Int v) => v;

            void Tri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 n)
            {
                if (Vector3.Cross(p1 - p0, p2 - p0).sqrMagnitude < 1e-12f) return;   // tam giác suy biến (vát = 0)
                if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) < 0) (p1, p2) = (p2, p1);
                int i = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(p2);
                normals.Add(n); normals.Add(n); normals.Add(n);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n) { Tri(p0, p1, p2, n); Tri(p0, p2, p3, n); }

            foreach (var c in set)
            {
                Vector3 C = F(c) * cell;
                for (int ni = 0; ni < 6; ni++)
                {
                    var n = Dirs[ni];
                    if (Solid(c + n)) continue;   // mặt kề ô khác: không lộ ra

                    // Hai trục nằm trong mặt.
                    var u = ni < 2 ? Vector3Int.up : Vector3Int.right;
                    var v = ni < 4 ? new Vector3Int(0, 0, 1) : Vector3Int.up;
                    // Mặt lùi vào ở cạnh lồi (ô bên cạnh trống), giữ nguyên ở cạnh phẳng / lõm.
                    float Lim(Vector3Int t) => Solid(c + t) ? h : h - b;
                    Vector3 Corner(int su, int sv) => C + F(n) * h + F(u) * (su * Lim(u * su)) + F(v) * (sv * Lim(v * sv));
                    Quad(Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), F(n));

                    // Dải vát cho từng cạnh lồi. Mỗi cạnh do hai mặt chung, chỉ mặt có chỉ số hướng nhỏ hơn sinh dải.
                    for (int ti = 0; ti < 6; ti++)
                    {
                        var t = Dirs[ti];
                        if (ti <= ni || ti == (ni ^ 1) || Solid(c + t)) continue;   // ni^1 = hướng ngược của n
                        // Trục còn lại, dọc theo cạnh.
                        var s = Vector3Int.one - new Vector3Int(Mathf.Abs(n.x + t.x), Mathf.Abs(n.y + t.y), Mathf.Abs(n.z + t.z));
                        Vector3 edgeN = (F(n) + F(t)).normalized;
                        Vector3 Pn(int ss) => C + F(n) * h + F(t) * (h - b) + F(s) * (ss * Lim(s * ss));
                        Vector3 Pt(int ss) => C + F(t) * h + F(n) * (h - b) + F(s) * (ss * Lim(s * ss));
                        Quad(Pn(-1), Pn(1), Pt(1), Pt(-1), edgeN);

                        for (int ss = -1; ss <= 1; ss += 2)
                        {
                            var side = s * ss;
                            int si = System.Array.IndexOf(Dirs, side);
                            if (!Solid(c + side))
                            {
                                // Góc lồi 3 mặt: một tam giác. Chỉ sinh từ cạnh của hai hướng nhỏ nhất để không lặp.
                                if (si > ti)
                                    Tri(Pn(ss), Pt(ss), C + F(side) * h + F(n) * (h - b) + F(t) * (h - b), (F(n) + F(t) + F(side)).normalized);
                            }
                            else
                            {
                                // Ô bên cạnh dọc cạnh có góc đầy (không vát tiếp): bịt đầu dải vát bằng tam giác.
                                var d = c + side;
                                if (Solid(d + n) || Solid(d + t))
                                    Tri(Pn(ss), Pt(ss), C + F(n) * h + F(t) * h + F(side) * h, -F(side));
                            }
                        }
                    }
                }
            }

            if (depthLayer != 0)
            {
                var shift = Vector3.one * (VoxelDepthStep * depthLayer);
                for (int i = 0; i < verts.Count; i++) verts[i] += shift;
            }

            var mesh = new Mesh();
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.name = $"Voxel_{set.Count}";
            mesh.hideFlags = HideFlags.DontSave;
            s_VoxelCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Gộp các ô thành ít hộp collider (tham lam: kéo dài theo X, rồi Y, rồi Z), dạng (tâm, kích thước) trong toạ độ thật.
        /// Ô phủ đúng bằng hộp nên raycast / cast ốc chạm đúng mặt ô (không vát).
        /// </summary>
        public static (Vector3 center, Vector3 size)[] VoxelBoxes(IReadOnlyList<Vector3Int> cells, float cell)
        {
            var left = new HashSet<Vector3Int>(cells);
            var order = new List<Vector3Int>(left);
            order.Sort((a, b) => a.z != b.z ? a.z.CompareTo(b.z) : a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            var result = new List<(Vector3, Vector3)>();
            foreach (var c in order)
            {
                if (!left.Contains(c)) continue;
                int x1 = c.x, y1 = c.y, z1 = c.z;
                while (left.Contains(new Vector3Int(x1 + 1, c.y, c.z))) x1++;
                bool Row(int y, int z) { for (int x = c.x; x <= x1; x++) if (!left.Contains(new Vector3Int(x, y, z))) return false; return true; }
                while (Row(y1 + 1, c.z)) y1++;
                bool Slab(int z) { for (int y = c.y; y <= y1; y++) if (!Row(y, z)) return false; return true; }
                while (Slab(z1 + 1)) z1++;
                for (int z = c.z; z <= z1; z++)
                    for (int y = c.y; y <= y1; y++)
                        for (int x = c.x; x <= x1; x++)
                            left.Remove(new Vector3Int(x, y, z));
                var min = new Vector3(c.x, c.y, c.z);
                var max = new Vector3(x1, y1, z1);
                result.Add(((min + max) * 0.5f * cell, (max - min + Vector3.one) * cell));
            }
            return result.ToArray();
        }

        /// <summary>Khung bao các ô (toạ độ thật): kích thước và tâm.</summary>
        public static (Vector3 center, Vector3 size) VoxelBounds(IReadOnlyList<Vector3Int> cells, float cell)
        {
            if (cells == null || cells.Count == 0) return (Vector3.zero, Vector3.one * cell);
            Vector3Int min = cells[0], max = cells[0];
            foreach (var c in cells) { min = Vector3Int.Min(min, c); max = Vector3Int.Max(max, c); }
            Vector3 mn = min, mx = max;
            return ((mn + mx) * 0.5f * cell, (mx - mn + Vector3.one) * cell);
        }

        // ------------------------------------------------------------------
        private static (Vector3, Vector3) Box(float x0, float x1, float z0, float z1) =>
            (new Vector3((x0 + x1) * 0.5f, 0, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 1f, z1 - z0));

        private static Mesh Build(PieceShape s)
        {
            switch (s)
            {
                case PieceShape.Prism3:
                    // Tam giác cân, đáy ở -Z, đỉnh ở +Z.
                    return Extrude(new[] { V(-0.5f, -0.5f), V(0.5f, -0.5f), V(0f, 0.5f) }, null);
                case PieceShape.Hex:
                    // Lục giác nhọn theo X, lấp đầy khung bao (đều khi Size.z = Size.x × 0.866).
                    return Extrude(new[] { V(0.5f, 0f), V(0.25f, 0.5f), V(-0.25f, 0.5f), V(-0.5f, 0f), V(-0.25f, -0.5f), V(0.25f, -0.5f) }, null);
                case PieceShape.LShape:
                    return Extrude(
                        new[] { V(-0.5f, -0.5f), V(0.5f, -0.5f), V(0.5f, 0f), V(0f, 0f), V(0f, 0.5f), V(-0.5f, 0.5f) },
                        new[] { R(-0.5f, 0.5f, -0.5f, 0f), R(-0.5f, 0f, 0f, 0.5f) });
                case PieceShape.Tee:
                    return Extrude(
                        new[] { V(-T, -0.5f), V(T, -0.5f), V(T, T), V(0.5f, T), V(0.5f, 0.5f), V(-0.5f, 0.5f), V(-0.5f, T), V(-T, T) },
                        new[] { R(-0.5f, 0.5f, T, 0.5f), R(-T, T, -0.5f, T) });
                case PieceShape.Cross:
                    return Extrude(
                        new[] { V(-T, -0.5f), V(T, -0.5f), V(T, -T), V(0.5f, -T), V(0.5f, T), V(T, T),
                                V(T, 0.5f), V(-T, 0.5f), V(-T, T), V(-0.5f, T), V(-0.5f, -T), V(-T, -T) },
                        new[] { R(-0.5f, 0.5f, -T, T), R(-T, T, -0.5f, -T), R(-T, T, T, 0.5f) });
                default:
                    return Extrude(new[] { V(-0.5f, -0.5f), V(0.5f, -0.5f), V(0.5f, 0.5f), V(-0.5f, 0.5f) }, null);
            }
        }

        private static Vector2 V(float x, float z) => new Vector2(x, z);
        private static Rect R(float x0, float x1, float z0, float z1) => Rect.MinMaxRect(x0, z0, x1, z1);

        /// <summary>
        /// Đùn đa giác (toạ độ x, z) theo trục Y từ -0.5 tới 0.5.
        /// outline: viền đa giác theo thứ tự ngược chiều kim đồng hồ.
        /// caps: chia mặt đáy/đỉnh thành các hình chữ nhật không chồng nhau (cho hình lõm); null = hình lồi, quạt tam giác.
        /// </summary>
        private static Mesh Extrude(Vector2[] outline, Rect[] caps)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();

            // Thêm một tam giác, tự đảo chiều nếu cần để mặt trước nhìn theo pháp tuyến n.
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0) (b, c) = (c, b);
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                normals.Add(n); normals.Add(n); normals.Add(n);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                Tri(a, b, c, n);
                Tri(a, c, d, n);
            }

            // Mặt đỉnh (y = +0.5) và mặt đáy (y = -0.5).
            foreach (float y in new[] { 0.5f, -0.5f })
            {
                var n = new Vector3(0, Mathf.Sign(y), 0);
                if (caps == null)
                {
                    for (int i = 1; i + 1 < outline.Length; i++)
                        Tri(P(outline[0], y), P(outline[i], y), P(outline[i + 1], y), n);
                }
                else
                {
                    foreach (var r in caps)
                        Quad(new Vector3(r.xMin, y, r.yMin), new Vector3(r.xMax, y, r.yMin),
                             new Vector3(r.xMax, y, r.yMax), new Vector3(r.xMin, y, r.yMax), n);
                }
            }

            // Mặt bên: mỗi cạnh viền một tứ giác. Đa giác ngược chiều kim đồng hồ → phía ngoài cạnh (dx, dz) là (dz, -dx).
            for (int i = 0; i < outline.Length; i++)
            {
                var p0 = outline[i];
                var p1 = outline[(i + 1) % outline.Length];
                var d = p1 - p0;
                var n = new Vector3(d.y, 0, -d.x).normalized;
                Quad(P(p0, -0.5f), P(p1, -0.5f), P(p1, 0.5f), P(p0, 0.5f), n);
            }

            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 P(Vector2 p, float y) => new Vector3(p.x, y, p.y);
    }
}
