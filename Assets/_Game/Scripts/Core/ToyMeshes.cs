using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Sinh các mesh "đồ chơi nhựa": bo tròn mềm, pháp tuyến mượt để bắt sáng ở cạnh.
    ///   - <see cref="RoundedBox"/>: hộp bo cạnh (thân hộp màu, sau này cả mảnh vật thể).
    ///   - <see cref="ScrewHead"/>: đầu ốc tròn hơi vòm.
    ///   - <see cref="Plus"/>: dấu "+" (rãnh đầu ốc, ô khay đang khoá).
    ///   - <see cref="Well"/>: lỗ tròn có gờ (chỗ đặt ốc trong hộp và trên khay), 2 submesh: gờ sáng + lòng tối.
    ///
    /// Mesh dùng trong prefab được Editor/ToyMeshGenerator lưu thành asset (menu Tools > Nut Away > Tạo mesh đồ chơi).
    /// Quy ước như ốc: mặt "trước" quay về -Z (phía camera).
    /// </summary>
    public static class ToyMeshes
    {
        // ------------------------------------------------------------------
        // Hộp bo cạnh
        // ------------------------------------------------------------------

        /// <summary>
        /// Hộp kích thước <paramref name="size"/>, bo cạnh bán kính <paramref name="radius"/>.
        /// Cách làm: lấy từng điểm trên mặt hộp, tìm điểm gần nhất trong "hộp lõi" (hộp nhỏ hơn mỗi bên một khoảng radius),
        /// rồi đẩy điểm ra cách lõi đúng radius. Mặt phẳng giữ nguyên, cạnh và góc thành cung tròn.
        /// </summary>
        public static Mesh RoundedBox(Vector3 size, float radius, int segments = 4)
        {
            Vector3 h = size * 0.5f;
            radius = Mathf.Min(radius, h.x, h.y, h.z);
            Vector3 core = h - Vector3.one * radius;

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();

            // Các toạ độ mẫu trên một trục: dày ở vùng bo cạnh, thưa ở giữa (giữa là mặt phẳng nên chỉ cần 2 điểm).
            float[] Samples(float half, float coreHalf)
            {
                var list = new List<float>();
                for (int k = 0; k <= segments; k++)
                    list.Add(-coreHalf - radius * Mathf.Cos(Mathf.PI * 0.5f * k / segments));
                for (int k = segments; k >= 0; k--)
                    list.Add(coreHalf + radius * Mathf.Cos(Mathf.PI * 0.5f * k / segments));
                return list.ToArray();
            }

            float[] sx = Samples(h.x, core.x), sy = Samples(h.y, core.y), sz = Samples(h.z, core.z);

            // 6 mặt: (trục pháp tuyến, dấu). u, v là hai trục còn lại.
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                    float[] us = ua == 0 ? sx : ua == 1 ? sy : sz;
                    float[] vs = va == 0 ? sx : va == 1 ? sy : sz;
                    int start = verts.Count;
                    for (int i = 0; i < us.Length; i++)
                    {
                        for (int j = 0; j < vs.Length; j++)
                        {
                            var p = Vector3.zero;
                            p[axis] = sign * h[axis];
                            p[ua] = us[i];
                            p[va] = vs[j];
                            var inner = new Vector3(Mathf.Clamp(p.x, -core.x, core.x),
                                                    Mathf.Clamp(p.y, -core.y, core.y),
                                                    Mathf.Clamp(p.z, -core.z, core.z));
                            var n = (p - inner).normalized;
                            verts.Add(inner + n * radius);
                            normals.Add(n);
                        }
                    }
                    var faceN = Vector3.zero;
                    faceN[axis] = sign;
                    for (int i = 0; i + 1 < us.Length; i++)
                    {
                        for (int j = 0; j + 1 < vs.Length; j++)
                        {
                            int a = start + i * vs.Length + j;
                            int b = a + vs.Length;
                            AddQuad(verts, tris, a, b, b + 1, a + 1, faceN);
                        }
                    }
                }
            }
            return Finish("RoundedBox", verts, normals, tris);
        }

        // ------------------------------------------------------------------
        // Đầu ốc
        // ------------------------------------------------------------------

        /// <summary>
        /// Đầu ốc tròn: đế phẳng ở z = 0, nhô về -Z. Mép bo tròn rồi vòm nhẹ lên tới đỉnh ở giữa.
        /// </summary>
        /// <param name="radius">Bán kính đầu ốc.</param>
        /// <param name="height">Độ nhô ở tâm (đỉnh vòm).</param>
        public static Mesh ScrewHead(float radius, float height, int sides = 32)
        {
            // Mặt cắt (r, z) từ mép đáy đi lên tới tâm đỉnh.
            float rim = height * 0.55f;          // chiều cao thành bên
            float bevel = radius * 0.18f;        // bán kính bo mép trên
            var profile = new List<Vector2> { new Vector2(radius, 0f) };
            for (int k = 0; k <= 5; k++)          // cung bo mép: từ thành đứng sang mặt trên
            {
                float a = Mathf.PI * 0.5f * k / 5;
                profile.Add(new Vector2(radius - bevel + bevel * Mathf.Cos(a), -(rim - bevel) - bevel * Mathf.Sin(a)));
            }
            float r0 = radius - bevel;
            for (int k = 1; k <= 6; k++)          // vòm: z tăng dần theo parabol tới tâm
            {
                float t = (float)k / 6;
                float r = r0 * (1f - t);
                float z = -rim - (height - rim) * (1f - (r / r0) * (r / r0));
                profile.Add(new Vector2(r, z));
            }

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            Lathe(profile, sides, verts, normals, tris);

            // Đáy phẳng (nhìn từ sau, +Z), để ốc bay lật vẫn không bị thủng.
            Disc(Vector3.zero, radius, Vector3.forward, sides, verts, normals, tris);
            return Finish("ScrewHead", verts, normals, tris);
        }

        // ------------------------------------------------------------------
        // Dấu cộng
        // ------------------------------------------------------------------

        /// <summary>Dấu "+" nằm trong mặt XY, dày theo Z, kích thước đơn vị (dài 1). Hai thanh hộp bo cạnh ghép lại.</summary>
        public static Mesh Plus(float width = 0.24f, float thickness = 0.14f)
        {
            var a = RoundedBox(new Vector3(1f, width, thickness), width * 0.45f, 3);
            var b = RoundedBox(new Vector3(width, 1f, thickness), width * 0.45f, 3);
            var mesh = new Mesh { name = "Plus" };
            mesh.CombineMeshes(new[]
            {
                new CombineInstance { mesh = a, transform = Matrix4x4.identity },
                new CombineInstance { mesh = b, transform = Matrix4x4.identity },
            }, true, true);
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------
        // Lỗ tròn có gờ
        // ------------------------------------------------------------------

        /// <summary>
        /// Lỗ tròn: một gờ tròn nhô về -Z cao <paramref name="lip"/>, lòng lỗ là đĩa sát z = 0.
        /// Đặt lên một mặt phẳng thì trông như lỗ lõm xuống. Submesh 0 = gờ (màu sáng), submesh 1 = lòng (màu tối).
        /// </summary>
        public static Mesh Well(float outerRadius, float innerRadius, float lip, int sides = 32)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var rimTris = new List<int>();
            var innerTris = new List<int>();

            float bevel = Mathf.Min(lip, (outerRadius - innerRadius) * 0.5f) * 0.9f;
            float mid = (outerRadius + innerRadius) * 0.5f;
            float halfW = (outerRadius - innerRadius) * 0.5f;

            // Gờ: mặt cắt hình vòm từ mép ngoài (z=0) qua đỉnh (z=-lip) xuống mép trong (z=0).
            var rim = new List<Vector2>();
            for (int k = 0; k <= 10; k++)
            {
                float a = Mathf.PI * k / 10;                  // 0 → π
                float r = mid + halfW * Mathf.Cos(a);
                float z = -lip * Mathf.Pow(Mathf.Sin(a), 0.6f);
                rim.Add(new Vector2(r, z));
            }
            Lathe(rim, sides, verts, normals, rimTris);

            // Lòng lỗ: đĩa tối nằm nhích lên trước mặt đặt lỗ (1/4 độ cao gờ). Nhích quá ít thì khi hộp bị thu nhỏ,
            // độ sâu hai mặt gần như bằng nhau và mặt hộp "thắng" (z-fighting), lòng lỗ biến mất.
            float zIn = -lip * 0.25f;
            var inner = new List<Vector2> { new Vector2(innerRadius * 1.02f, zIn), new Vector2(0f, zIn) };
            Lathe(inner, sides, verts, normals, innerTris);

            var mesh = new Mesh { name = "Well" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(rimTris, 0);
            mesh.SetTriangles(innerTris, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------
        // Hàm phụ
        // ------------------------------------------------------------------

        /// <summary>
        /// Quay mặt cắt (r, z) quanh trục Z (mesh tròn xoay). Pháp tuyến mượt tính từ hướng tiếp tuyến của mặt cắt.
        /// Mặt cắt đi từ ngoài vào trong và nhìn về -Z thì mặt trước quay ra ngoài / về -Z.
        /// </summary>
        private static void Lathe(List<Vector2> profile, int sides, List<Vector3> verts, List<Vector3> normals, List<int> tris)
        {
            int n = profile.Count;
            // Pháp tuyến 2D tại mỗi điểm: vuông góc với tiếp tuyến (trung bình hai đoạn kề), quay về phía ngoài / -Z.
            var n2 = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var prev = profile[Mathf.Max(0, i - 1)];
                var next = profile[Mathf.Min(n - 1, i + 1)];
                var t = (next - prev).normalized;
                n2[i] = new Vector2(-t.y, t.x);   // (dr, dz) → (-dz, dr): nằm bên phải hướng đi, tức phía ngoài / phía -Z
            }

            int start = verts.Count;
            for (int s = 0; s <= sides; s++)
            {
                float a = 2 * Mathf.PI * s / sides;
                float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                for (int i = 0; i < n; i++)
                {
                    verts.Add(new Vector3(profile[i].x * c, profile[i].x * sn, profile[i].y));
                    normals.Add(new Vector3(n2[i].x * c, n2[i].x * sn, n2[i].y).normalized);
                }
            }
            for (int s = 0; s < sides; s++)
            {
                for (int i = 0; i + 1 < n; i++)
                {
                    int a = start + s * n + i;
                    int b = a + n;
                    // Hướng mặt: lấy pháp tuyến trung bình của 4 đỉnh để tự đảo chiều tam giác cho đúng.
                    var want = normals[a] + normals[a + 1] + normals[b] + normals[b + 1];
                    AddQuad(verts, tris, a, b, b + 1, a + 1, want);
                }
            }
        }

        private static void Disc(Vector3 center, float radius, Vector3 normal, int sides, List<Vector3> verts, List<Vector3> normals, List<int> tris)
        {
            int c = verts.Count;
            verts.Add(center);
            normals.Add(normal);
            for (int s = 0; s <= sides; s++)
            {
                float a = 2 * Mathf.PI * s / sides;
                verts.Add(center + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius);
                normals.Add(normal);
            }
            for (int s = 0; s < sides; s++)
                AddTri(verts, tris, c, c + 1 + s, c + 2 + s, normal);
        }

        // Thêm tứ giác a-b-c-d; nếu mặt trước không quay theo want thì đảo chiều.
        private static void AddQuad(List<Vector3> verts, List<int> tris, int a, int b, int c, int d, Vector3 want)
        {
            AddTri(verts, tris, a, b, c, want);
            AddTri(verts, tris, a, c, d, want);
        }

        private static void AddTri(List<Vector3> verts, List<int> tris, int a, int b, int c, Vector3 want)
        {
            var n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
            if (n.sqrMagnitude < 1e-12f) return;   // tam giác suy biến (ở tâm/đỉnh vòm)
            // Unity dùng hệ toạ độ tay trái: tam giác thuận chiều kim đồng hồ (mặt trước) có Cross(b-a, c-a) hướng về phía người nhìn.
            if (Vector3.Dot(n, want) < 0) (b, c) = (c, b);
            tris.Add(a); tris.Add(b); tris.Add(c);
        }

        private static Mesh Finish(string name, List<Vector3> verts, List<Vector3> normals, List<int> tris)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
