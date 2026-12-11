using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Dựng hình hộp đồ nghề bằng code (không cần file model). Ốc của booster Chổi được đổ vào đây.
    ///   - Thân: hộp hở miệng, loe ra hai bên (miệng rộng hơn đáy), mặt ngoài màu cam.
    ///   - Lòng hộp: cùng hình nhưng nhỏ hơn một bề dày vách, quay mặt vào trong, màu tối hơn.
    ///   - Vành: ống bo tròn chạy quanh miệng hộp.
    ///   - Hai vách đầu: tấm hình thang nhô cao lên ở hai đầu hộp để giữ tay cầm.
    ///   - Tay cầm: thanh tròn nằm ngang nối hai vách đầu.
    ///   - Nhãn: tấm màu kem trên mặt trước, có hai con vít nhỏ ở hai góc.
    /// Mỗi phần là một object con có màu riêng (MaterialPropertyBlock), dùng chung một material Lit.
    ///
    /// Toạ độ: miệng hộp ở y = 0, đáy ở y = -Depth; miệng rộng 2 * HalfWidth theo X, sâu 2 * HalfDepth theo Z.
    /// Camera nhìn theo +Z nên mặt trước của hộp là mặt z = -HalfDepth.
    /// </summary>
    public static class ToolboxMesh
    {
        public const float HalfWidth = 2.4f;      // nửa bề ngang miệng hộp
        public const float HalfDepth = 1.0f;      // nửa bề sâu (trước - sau)
        public const float Depth = 1.45f;         // chiều cao thân hộp
        public const float BottomScale = 0.85f;   // đáy hẹp hơn miệng (theo X)
        public const float Wall = 0.12f;          // bề dày vách
        public const float PostHeight = 1.9f;     // vách đầu nhô cao hơn miệng hộp bao nhiêu
        public const float HandleRadius = 0.18f;
        public const float PostThickness = 0.3f;  // bề dày vách đầu (dày hơn vách thân cho chắc)

        public static readonly Color Body = new Color32(0xF2, 0x9A, 0x2E, 0xFF);    // cam
        public static readonly Color Inner = new Color32(0x9A, 0x4E, 0x18, 0xFF);   // lòng hộp tối
        public static readonly Color Rim = new Color32(0xFF, 0xB8, 0x4A, 0xFF);     // vành sáng
        public static readonly Color Post = new Color32(0xE0, 0x84, 0x22, 0xFF);    // vách đầu đậm hơn thân
        public static readonly Color Handle = new Color32(0x3A, 0x8D, 0xE0, 0xFF);  // tay cầm xanh dương
        public static readonly Color Label = new Color32(0xFF, 0xEC, 0xC8, 0xFF);   // nhãn kem
        public static readonly Color Bolt = new Color32(0x8A, 0x5A, 0x2A, 0xFF);    // vít trên nhãn

        /// <summary>
        /// Dựng hộp đồ nghề từ model Meshy (Resources/MeshyToys/Toolbox/Toolbox.fbx) nếu có: bề ngang bằng miệng hộp
        /// (2 * HalfWidth), đáy ở y = -Depth, tâm X/Z về gốc, mặt trước quay về camera. Trả về false nếu chưa có model.
        /// </summary>
        public static bool BuildMeshy(Transform parent)
        {
            var prefab = Resources.Load<GameObject>("MeshyToys/Toolbox/Toolbox");
            if (prefab == null) return false;
            var model = Object.Instantiate(prefab, parent, false).transform;
            model.name = "Body";   // BasketView chỉ cần các Renderer để tính mép hộp trên màn hình
            model.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);

            // Đo khung bao theo trục của parent (parent đang nghiêng nên không dùng Renderer.bounds của thế giới):
            // đưa 8 góc khung bao của từng mesh về toạ độ parent.
            Bounds Measure()
            {
                Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                {
                    var mb = mf.sharedMesh.bounds;
                    // Nhân dồn các phép biến đổi cục bộ từ mesh lên tới parent (không đi qua toạ độ thế giới,
                    // vì lúc dựng Giỏ đang có scale 0 để chờ bật ra).
                    var m = Matrix4x4.identity;
                    for (var t = mf.transform; t != parent; t = t.parent)
                        m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * m;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = new Vector3((i & 1) == 0 ? mb.min.x : mb.max.x, (i & 2) == 0 ? mb.min.y : mb.max.y, (i & 4) == 0 ? mb.min.z : mb.max.z);
                        var p = m.MultiplyPoint3x4(c);
                        lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                    }
                }
                var bb = new Bounds(); bb.SetMinMax(lo, hi); return bb;
            }
            var b = Measure();
            float k = b.size.x > 0.0001f ? 2f * HalfWidth / b.size.x : 1f;
            model.localScale *= k;
            b = Measure();
            model.localPosition += new Vector3(-b.center.x, -Depth - b.min.y, -b.center.z);
            return true;
        }

        /// <summary>Tạo các phần của hộp làm con của <paramref name="parent"/>.</summary>
        public static void Build(Transform parent, Material material)
        {
            if (BuildMeshy(parent)) return;
            Part(parent, "Body", Shell(0f, false), Body, material);
            Part(parent, "Inner", Shell(Wall, true), Inner, material);
            Part(parent, "Rim", Tube(RimPath(), 0.11f, true, 8), Rim, material);

            float postX = HalfWidth - PostThickness * 0.5f;
            Part(parent, "PostL", PostMesh(-postX), Post, material);
            Part(parent, "PostR", PostMesh(postX), Post, material);

            float handleY = PostHeight - 0.35f;
            var handle = new List<Vector3> { new Vector3(-postX - 0.05f, handleY, 0f), new Vector3(postX + 0.05f, handleY, 0f) };
            Part(parent, "Handle", Tube(handle, HandleRadius, false, 14), Handle, material);

            // Nhãn: tấm mỏng sát mặt trước, ở giữa thân hộp.
            float z = -HalfDepth - 0.02f;
            float labelY = -Depth * 0.5f;
            Part(parent, "Label", Slab(new Vector3(0f, labelY, z - 0.03f), new Vector3(1.9f, 0.8f, 0.06f)), Label, material);
            var bolts = new List<Mesh>();
            foreach (float bx in new[] { -0.75f, 0.75f })
                bolts.Add(Slab(new Vector3(bx, labelY + 0.22f, z - 0.08f), new Vector3(0.16f, 0.16f, 0.05f)));
            Part(parent, "Bolts", Combine(bolts, "ToolboxBolts"), Bolt, material);
        }

        // ------------------------------------------------------------------
        // Hình học
        // ------------------------------------------------------------------

        /// <summary>
        /// 8 góc của khối thân, thu vào <paramref name="inset"/> (dùng cho lòng hộp).
        /// Thứ tự: 4 góc đáy (-x-z, +x-z, +x+z, -x+z) rồi 4 góc miệng cùng thứ tự.
        /// </summary>
        private static Vector3[] Corners(float inset)
        {
            float top = HalfWidth - inset, bottom = HalfWidth * BottomScale - inset, d = HalfDepth - inset;
            float yb = -Depth + inset, yt = 0f;
            return new[]
            {
                new Vector3(-bottom, yb, -d), new Vector3(bottom, yb, -d), new Vector3(bottom, yb, d), new Vector3(-bottom, yb, d),
                new Vector3(-top, yt, -d), new Vector3(top, yt, -d), new Vector3(top, yt, d), new Vector3(-top, yt, d),
            };
        }

        /// <summary>Thân hộp không nắp: 4 vách + đáy. <paramref name="inward"/> = quay mặt vào trong (lòng hộp).</summary>
        private static Mesh Shell(float inset, bool inward)
        {
            var c = Corners(inset);
            var faces = new[]
            {
                new[] { 0, 1, 2, 3 },   // đáy
                new[] { 0, 1, 5, 4 },   // trước
                new[] { 1, 2, 6, 5 },   // phải
                new[] { 2, 3, 7, 6 },   // sau
                new[] { 3, 0, 4, 7 },   // trái
            };
            var center = new Vector3(0f, -Depth * 0.5f, 0f);
            var v = new List<Vector3>();
            var tri = new List<int>();
            foreach (var f in faces) AddQuad(v, tri, c[f[0]], c[f[1]], c[f[2]], c[f[3]], center, inward);
            return Finish(v, tri, inward ? "ToolboxInner" : "ToolboxBody");
        }

        /// <summary>Vách đầu: tấm hình thang dày một bề vách, chân rộng bằng thân hộp, đỉnh hẹp lại.</summary>
        private static Mesh PostMesh(float x)
        {
            float half = PostThickness * 0.5f;
            float yb = -Depth * 0.6f, yt = PostHeight;
            float zb = HalfDepth, zt = HalfDepth * 0.45f;
            // X của vách ở chân nằm trong vách bên của thân (thân loe), lùi vào theo độ loe.
            float xb = Mathf.Sign(x) * (Mathf.Abs(x) - (HalfWidth - HalfWidth * BottomScale) * 0.6f);
            var c = new[]
            {
                new Vector3(xb - half, yb, -zb), new Vector3(xb + half, yb, -zb), new Vector3(xb + half, yb, zb), new Vector3(xb - half, yb, zb),
                new Vector3(x - half, yt, -zt), new Vector3(x + half, yt, -zt), new Vector3(x + half, yt, zt), new Vector3(x - half, yt, zt),
            };
            return Hexa(c, "ToolboxPost");
        }

        /// <summary>Khối hộp chữ nhật tâm <paramref name="center"/>, kích thước <paramref name="size"/>.</summary>
        private static Mesh Slab(Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            var c = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                float sx = (i % 4 == 0 || i % 4 == 3) ? -1f : 1f;
                float sz = (i % 4 < 2) ? -1f : 1f;
                float sy = i < 4 ? -1f : 1f;
                c[i] = center + new Vector3(sx * h.x, sy * h.y, sz * h.z);
            }
            return Hexa(c, "ToolboxSlab");
        }

        /// <summary>Khối 6 mặt phẳng (mỗi mặt pháp tuyến riêng, cạnh sắc) từ 8 góc theo thứ tự của <see cref="Corners"/>.</summary>
        private static Mesh Hexa(Vector3[] c, string name)
        {
            var faces = new[]
            {
                new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 },
                new[] { 0, 1, 5, 4 }, new[] { 1, 2, 6, 5 }, new[] { 2, 3, 7, 6 }, new[] { 3, 0, 4, 7 },
            };
            Vector3 center = Vector3.zero;
            foreach (var p in c) center += p / 8f;
            var v = new List<Vector3>();
            var tri = new List<int>();
            foreach (var f in faces) AddQuad(v, tri, c[f[0]], c[f[1]], c[f[2]], c[f[3]], center, false);
            return Finish(v, tri, name);
        }

        /// <summary>Thêm một mặt tứ giác, tự chọn chiều cuộn để mặt quay ra xa (hoặc về phía) <paramref name="center"/>.</summary>
        private static void AddQuad(List<Vector3> v, List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 center, bool inward)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            Vector3 outDir = (a + b + c + d) * 0.25f - center;
            bool flip = Vector3.Dot(normal, outDir) < 0f;
            if (inward) flip = !flip;
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            if (!flip) { tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); tri.Add(i); tri.Add(i + 2); tri.Add(i + 3); }
            else { tri.Add(i); tri.Add(i + 2); tri.Add(i + 1); tri.Add(i); tri.Add(i + 3); tri.Add(i + 2); }
        }

        /// <summary>Đường chạy quanh miệng hộp, bo tròn 4 góc để vành không bị gãy khúc.</summary>
        private static List<Vector3> RimPath()
        {
            const float r = 0.25f;
            const int seg = 5;
            float w = HalfWidth - Wall * 0.5f - r, d = HalfDepth - Wall * 0.5f - r;
            var centers = new[] { new Vector2(w, -d), new Vector2(w, d), new Vector2(-w, d), new Vector2(-w, -d) };
            var pts = new List<Vector3>();
            for (int k = 0; k < 4; k++)
            {
                float start = -Mathf.PI * 0.5f + k * Mathf.PI * 0.5f;
                for (int s = 0; s <= seg; s++)
                {
                    float a = start + s * (Mathf.PI * 0.5f) / seg;
                    pts.Add(new Vector3(centers[k].x + r * Mathf.Cos(a), 0.02f, centers[k].y + r * Mathf.Sin(a)));
                }
            }
            return pts;
        }

        /// <summary>Ống tròn bán kính <paramref name="radius"/> chạy theo các điểm <paramref name="path"/>.</summary>
        private static Mesh Tube(List<Vector3> path, float radius, bool closed, int sides)
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            int n = path.Count;
            Vector3 prevNormal = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                Vector3 next = closed ? path[(i + 1) % n] : path[Mathf.Min(i + 1, n - 1)];
                Vector3 prev = closed ? path[(i - 1 + n) % n] : path[Mathf.Max(i - 1, 0)];
                Vector3 tangent = (next - prev).normalized;
                Vector3 normal = Vector3.Cross(tangent, Vector3.Cross(prevNormal, tangent)).normalized;
                if (normal.sqrMagnitude < 0.5f) normal = Vector3.Cross(tangent, Vector3.right).normalized;
                prevNormal = normal;
                Vector3 binormal = Vector3.Cross(tangent, normal);
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    v.Add(path[i] + (normal * Mathf.Cos(a) + binormal * Mathf.Sin(a)) * radius);
                }
            }
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int i2 = (i + 1) % n;
                for (int s = 0; s < sides; s++)
                {
                    int s2 = (s + 1) % sides;
                    int a = i * sides + s, b = i * sides + s2, c = i2 * sides + s, d = i2 * sides + s2;
                    tri.Add(a); tri.Add(b); tri.Add(c);
                    tri.Add(b); tri.Add(d); tri.Add(c);
                }
            }
            // Bịt hai đầu ống hở (tay cầm) bằng quạt tam giác.
            if (!closed)
            {
                foreach (int end in new[] { 0, n - 1 })
                {
                    int ci = v.Count;
                    v.Add(path[end]);
                    for (int s = 0; s < sides; s++)
                    {
                        int a = end * sides + s, b = end * sides + (s + 1) % sides;
                        if (end == 0) { tri.Add(ci); tri.Add(b); tri.Add(a); }
                        else { tri.Add(ci); tri.Add(a); tri.Add(b); }
                    }
                }
            }
            return Finish(v, tri, "ToolboxTube");
        }

        private static Mesh Combine(List<Mesh> parts, string name)
        {
            var combine = new CombineInstance[parts.Count];
            for (int i = 0; i < parts.Count; i++) combine[i] = new CombineInstance { mesh = parts[i], transform = Matrix4x4.identity };
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(combine, true, false);
            mesh.RecalculateBounds();
            foreach (var m in parts) Object.Destroy(m);
            return mesh;
        }

        private static Mesh Finish(List<Vector3> v, List<int> tri, string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Part(Transform parent, string name, Mesh mesh, Color color, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            r.SetPropertyBlock(block);
        }
    }
}
