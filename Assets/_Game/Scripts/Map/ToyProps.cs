using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Đồ chơi trang trí cho bản đồ Home, ghép hoàn toàn từ khối dựng sẵn (hộp, trụ, cầu) nên không cần model:
    /// khối chữ xếp chồng, cây thông khối, cây tròn, nhà đồ chơi, bóng, con quay, ô tô, tháp xếp vòng, cổng vòm, vịt.
    /// Mỗi món đặt gốc ở mặt đất (y = 0) và cao khoảng 1–2 đơn vị (nút level rộng 1.6).
    /// Mọi khối dùng chung một material, màu đổi bằng <see cref="LevelMap3D.Tint"/>; collider bị xoá để chạm chỉ trúng nút level.
    /// </summary>
    public static class ToyProps
    {
        public const int KindCount = 10;

        /// <summary>Bảng màu đồ chơi: tươi, hơi pastel.</summary>
        private static readonly Color[] Palette =
        {
            new Color(0.95f, 0.33f, 0.3f),    // đỏ
            new Color(1f, 0.78f, 0.22f),      // vàng
            new Color(0.3f, 0.58f, 0.95f),    // xanh dương
            new Color(0.36f, 0.78f, 0.42f),   // xanh lá
            new Color(1f, 0.56f, 0.2f),       // cam
            new Color(0.66f, 0.45f, 0.9f),    // tím
            new Color(1f, 0.55f, 0.72f),      // hồng
        };

        private static Material _material;
        private static System.Random _rng;

        /// <summary>Tỉ lệ xuất hiện của từng loại (cây nhiều hơn để vẫn ra "phong cảnh").</summary>
        private static readonly int[] Weights = { 3, 4, 4, 2, 2, 1, 2, 1, 1, 1 };

        /// <summary>Bốc ngẫu nhiên một loại theo <see cref="Weights"/>.</summary>
        public static int RandomKind(System.Random rng)
        {
            int total = 0;
            foreach (int w in Weights) total += w;
            int pick = rng.Next(total);
            for (int k = 0; k < Weights.Length; k++)
            {
                if (pick < Weights[k]) return k;
                pick -= Weights[k];
            }
            return 0;
        }

        // ------------------------------------------------------------------
        // Model Meshy: nếu có file trong Resources/MeshyToys/<Tên>/<Tên>.fbx thì dùng model đó,
        // không có thì quay về món ghép từ khối như cũ.
        // ------------------------------------------------------------------

        /// <summary>Tên model Meshy theo từng loại (cùng thứ tự với switch trong <see cref="Make"/>).</summary>
        private static readonly string[] ModelNames =
            { "Blocks", "Pine", "RoundTree", "House", "Ball", "Top", "Car", "RingStacker", "Arch", "Duck" };

        /// <summary>Chiều cao mong muốn (đơn vị thế giới) của từng loại, gần bằng bản ghép khối.</summary>
        private static readonly float[] ModelHeights = { 1.5f, 2.0f, 1.9f, 1.7f, 0.9f, 1.0f, 0.8f, 1.3f, 1.2f, 1.0f };

        /// <summary>Góc xoay thêm quanh trục Y để mặt trước model Meshy quay về phía camera.</summary>
        public static float ModelYaw = 180f;

        /// <summary>
        /// Dựng model Meshy làm con của <paramref name="parent"/>: chỉnh cỡ theo chiều cao (hoặc bề ngang nếu
        /// <paramref name="byWidth"/>), đặt đáy chạm đất (y = 0), tâm X/Z về gốc. Trả về null nếu chưa có model.
        /// </summary>
        private static Transform MeshyModel(string name, Transform parent, float size, bool byWidth = false)
        {
            var prefab = Resources.Load<GameObject>($"MeshyToys/{name}/{name}");
            if (prefab == null) return null;

            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var model = Object.Instantiate(prefab, root, false).transform;
            model.localRotation = Quaternion.Euler(0f, ModelYaw, 0f);
            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);

            // Đo khung bao trong toạ độ của root để tính tỉ lệ và độ lệch.
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return root;
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            Vector3 min = root.InverseTransformPoint(b.min), max = root.InverseTransformPoint(b.max);
            Vector3 extent = max - min;
            float measure = byWidth ? extent.x : extent.y;
            float k = measure > 0.0001f ? size / measure : 1f;
            model.localScale *= k;
            Vector3 center = (min + max) * 0.5f;
            model.localPosition = new Vector3(-center.x * k, -min.y * k, -center.z * k);
            return root;
        }

        /// <summary>Tạo một món đồ chơi loại <paramref name="kind"/> làm con của <paramref name="parent"/>.</summary>
        public static Transform Make(int kind, Transform parent, Material material, System.Random rng)
        {
            _material = material;
            _rng = rng;
            if (kind >= 0 && kind < ModelNames.Length)
            {
                var meshy = MeshyModel(ModelNames[kind], parent, ModelHeights[kind]);
                if (meshy != null) return meshy;
            }
            var root = new GameObject("Toy").transform;
            root.SetParent(parent, false);
            switch (kind)
            {
                case 0: Blocks(root); break;
                case 1: Pine(root); break;
                case 2: RoundTree(root); break;
                case 3: House(root); break;
                case 4: Ball(root); break;
                case 5: Top(root); break;
                case 6: Car(root); break;
                case 7: RingStacker(root); break;
                case 8: Arch(root); break;
                default: Duck(root); break;
            }
            return root;
        }

        // ------------------------------------------------------------------
        // Từng món
        // ------------------------------------------------------------------

        /// <summary>1–3 khối chữ xếp chồng, mỗi mặt bên có một ô vuông sáng màu (chỗ in chữ).</summary>
        private static void Blocks(Transform root)
        {
            root.name = "Blocks";
            int n = 1 + _rng.Next(3);
            const float s = 0.8f;
            for (int i = 0; i < n; i++)
            {
                var cube = new GameObject("Block").transform;
                cube.SetParent(root, false);
                cube.localPosition = new Vector3(R(-0.08f, 0.08f), s * (i + 0.5f), R(-0.08f, 0.08f));
                cube.localRotation = Quaternion.Euler(0f, R(-25f, 25f), 0f);
                Color c = Pick();
                Box(cube, Vector3.zero, Vector3.one * s, c);
                Color label = Color.Lerp(c, Color.white, 0.6f);
                // Ô vuông nhô ra một chút ở 4 mặt bên.
                for (int f = 0; f < 4; f++)
                {
                    var rot = Quaternion.Euler(0f, f * 90f, 0f);
                    var p = Box(cube, rot * new Vector3(0f, 0f, -s * 0.5f - 0.01f), new Vector3(s * 0.62f, s * 0.62f, 0.03f), label);
                    p.localRotation = rot;
                }
            }
        }

        /// <summary>Cây thông khối: thân hộp, 3 tầng lá hộp nhỏ dần, xoay so le 45°.</summary>
        private static void Pine(Transform root)
        {
            root.name = "Pine";
            Box(root, new Vector3(0f, 0.3f, 0f), new Vector3(0.26f, 0.6f, 0.26f), new Color(0.6f, 0.38f, 0.22f));
            Color leaf = Color.Lerp(new Color(0.2f, 0.62f, 0.35f), new Color(0.38f, 0.78f, 0.38f), R(0f, 1f));
            float y = 0.55f;
            for (int i = 0; i < 3; i++)
            {
                float w = 1.35f - i * 0.38f;
                var t = Box(root, new Vector3(0f, y + 0.24f, 0f), new Vector3(w, 0.48f, w), Color.Lerp(leaf, Color.white, i * 0.08f));
                t.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 0f : 45f, 0f);
                y += 0.42f;
            }
        }

        /// <summary>Cây gỗ đồ chơi: thân trụ tròn, tán là quả cầu (xanh lá hoặc hồng như hoa anh đào).</summary>
        private static void RoundTree(Transform root)
        {
            root.name = "RoundTree";
            Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 0.45f, 0f), new Vector3(0.24f, 0.45f, 0.24f), new Color(0.62f, 0.4f, 0.24f));
            Color crown = _rng.NextDouble() < 0.25 ? new Color(1f, 0.62f, 0.78f)
                : Color.Lerp(new Color(0.36f, 0.75f, 0.3f), new Color(0.62f, 0.86f, 0.32f), R(0f, 1f));
            Shape(root, PrimitiveType.Sphere, new Vector3(0f, 1.3f, 0f), Vector3.one * R(1.1f, 1.4f), crown);
        }

        /// <summary>
        /// Nhà đồ chơi: thân hộp màu, mái là khối hộp xoay 45° quanh trục dọc nhà (nửa dưới chìm trong thân nên
        /// chỉ thấy hình tam giác), cửa, cửa sổ, ống khói.
        /// </summary>
        private static void House(Transform root)
        {
            root.name = "House";
            const float w = 1.3f, h = 1f, d = 1.1f;
            Color wall = Color.Lerp(Pick(), Color.white, 0.45f);
            Box(root, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), wall);
            float side = w / Mathf.Sqrt(2f);
            var roof = Box(root, new Vector3(0f, h, 0f), new Vector3(side, side, d + 0.16f), Pick());
            roof.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Box(root, new Vector3(0.38f, h + 0.45f, 0.15f), new Vector3(0.18f, 0.45f, 0.18f), new Color(0.75f, 0.35f, 0.3f));
            Box(root, new Vector3(-0.25f, 0.3f, -d * 0.5f - 0.01f), new Vector3(0.32f, 0.6f, 0.04f), new Color(0.55f, 0.34f, 0.2f));
            Box(root, new Vector3(0.3f, 0.6f, -d * 0.5f - 0.01f), new Vector3(0.32f, 0.3f, 0.04f), new Color(0.7f, 0.88f, 1f));
        }

        /// <summary>Quả bóng có một sọc ngang khác màu.</summary>
        private static void Ball(Transform root)
        {
            root.name = "Ball";
            float s = R(0.7f, 1f);
            var ball = new GameObject("BallBody").transform;
            ball.SetParent(root, false);
            ball.localPosition = new Vector3(0f, s * 0.5f, 0f);
            ball.localRotation = Quaternion.Euler(R(-40f, 40f), R(0f, 360f), R(-40f, 40f));
            Shape(ball, PrimitiveType.Sphere, Vector3.zero, Vector3.one * s, Pick());
            Shape(ball, PrimitiveType.Cylinder, Vector3.zero, new Vector3(s * 1.02f, s * 0.12f, s * 1.02f), Color.white);
        }

        /// <summary>Con quay: đĩa to, đĩa nhỏ, núm cầm, phần đáy hình cầu dẹt; nghiêng nhẹ.</summary>
        private static void Top(Transform root)
        {
            root.name = "SpinningTop";
            var top = new GameObject("TopBody").transform;
            top.SetParent(root, false);
            top.localRotation = Quaternion.Euler(R(-12f, 12f), 0f, R(-12f, 12f));
            Color a = Pick(), b = Pick();
            Shape(top, PrimitiveType.Sphere, new Vector3(0f, 0.32f, 0f), new Vector3(0.75f, 0.6f, 0.75f), a);
            Shape(top, PrimitiveType.Cylinder, new Vector3(0f, 0.52f, 0f), new Vector3(1f, 0.08f, 1f), b);
            Shape(top, PrimitiveType.Cylinder, new Vector3(0f, 0.66f, 0f), new Vector3(0.6f, 0.08f, 0.6f), a);
            Shape(top, PrimitiveType.Cylinder, new Vector3(0f, 0.9f, 0f), new Vector3(0.14f, 0.18f, 0.14f), b);
        }

        /// <summary>Ô tô đồ chơi: thân, cabin, kính, 4 bánh.</summary>
        private static void Car(Transform root)
        {
            root.name = "Car";
            Color body = Pick();
            Box(root, new Vector3(0f, 0.38f, 0f), new Vector3(1.4f, 0.36f, 0.75f), body);
            Box(root, new Vector3(-0.1f, 0.72f, 0f), new Vector3(0.75f, 0.34f, 0.66f), Color.Lerp(body, Color.white, 0.3f));
            Box(root, new Vector3(-0.1f, 0.74f, 0f), new Vector3(0.6f, 0.24f, 0.68f), new Color(0.7f, 0.88f, 1f));
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var wheel = Shape(root, PrimitiveType.Cylinder, new Vector3(sx * 0.45f, 0.2f, sz * 0.38f),
                        new Vector3(0.4f, 0.07f, 0.4f), new Color(0.22f, 0.22f, 0.26f));
                    wheel.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }
        }

        /// <summary>Tháp xếp vòng: đế, cọc, 4 vòng nhỏ dần theo màu cầu vồng, núm tròn trên đỉnh.</summary>
        private static void RingStacker(Transform root)
        {
            root.name = "RingStacker";
            Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(1f, 0.06f, 1f), new Color(0.95f, 0.85f, 0.6f));
            Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 0.7f, 0f), new Vector3(0.14f, 0.65f, 0.14f), new Color(0.95f, 0.85f, 0.6f));
            for (int i = 0; i < 4; i++)
                Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 0.22f + i * 0.24f, 0f),
                    new Vector3(0.9f - i * 0.13f, 0.11f, 0.9f - i * 0.13f), Palette[i]);
            Shape(root, PrimitiveType.Sphere, new Vector3(0f, 1.38f, 0f), Vector3.one * 0.3f, Palette[5]);
        }

        /// <summary>Cổng vòm khối: 2 cột và 1 thanh ngang.</summary>
        private static void Arch(Transform root)
        {
            root.name = "Arch";
            Color a = Pick(), b = Pick();
            Box(root, new Vector3(-0.55f, 0.5f, 0f), new Vector3(0.36f, 1f, 0.4f), a);
            Box(root, new Vector3(0.55f, 0.5f, 0f), new Vector3(0.36f, 1f, 0.4f), a);
            Box(root, new Vector3(0f, 1.17f, 0f), new Vector3(1.6f, 0.34f, 0.46f), b);
        }

        /// <summary>Vịt cao su: thân cầu dẹt, đầu cầu, mỏ cam, 2 mắt.</summary>
        private static void Duck(Transform root)
        {
            root.name = "Duck";
            Color yellow = new Color(1f, 0.85f, 0.2f);
            Shape(root, PrimitiveType.Sphere, new Vector3(0f, 0.32f, 0f), new Vector3(0.85f, 0.62f, 1.05f), yellow);
            Shape(root, PrimitiveType.Sphere, new Vector3(0f, 0.82f, -0.3f), Vector3.one * 0.55f, yellow);
            Box(root, new Vector3(0f, 0.78f, -0.6f), new Vector3(0.26f, 0.09f, 0.22f), new Color(1f, 0.5f, 0.15f));
            for (int side = -1; side <= 1; side += 2)
                Shape(root, PrimitiveType.Sphere, new Vector3(side * 0.14f, 0.92f, -0.52f), Vector3.one * 0.08f, new Color(0.1f, 0.1f, 0.12f));
        }

        // ------------------------------------------------------------------
        // Lâu đài đồ chơi (đích cuối đường)
        // ------------------------------------------------------------------

        /// <summary>
        /// Lâu đài xếp từ khối gỗ màu, đặt ở cuối con đường. Gốc toạ độ là giữa mặt trước cổng, trên mặt đất;
        /// lâu đài nằm về phía +Z (xa camera), rộng khoảng 7 và cao khoảng 7 đơn vị.
        ///   - thân tường kem, răng cưa trên đỉnh tường trước và sau, cổng gỗ vòm tròn ở giữa;
        ///   - 2 tháp tròn hồng phía trước (mái nón đỏ), 2 tháp xanh nhỏ phía sau (mái nón xanh);
        ///   - tháp chính vuông ở giữa (mái chóp tím);
        ///   - cờ vàng phấp phới trên các mái (<see cref="FlagWave"/>).
        /// </summary>
        public static Transform Castle(Transform parent, Material material)
        {
            // Có lâu đài Meshy thì dùng: rộng bằng bản ghép khối (~6.7), mặt trước đặt ở gốc toạ độ, lùi về +Z.
            var meshy = MeshyModel("Castle", parent, 6.7f, byWidth: true);
            if (meshy != null)
            {
                var model = meshy.GetChild(0);
                var rs = model.GetComponentsInChildren<Renderer>();
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                float front = meshy.InverseTransformPoint(b.min).z;
                model.localPosition -= new Vector3(0f, 0f, front);
                return meshy;
            }

            _material = material;
            var root = new GameObject("ToyCastle").transform;
            root.SetParent(parent, false);

            Color wall = new Color(1f, 0.93f, 0.76f);
            Color wallDark = new Color(0.93f, 0.83f, 0.62f);
            Color wood = new Color(0.55f, 0.33f, 0.2f);
            Color window = new Color(0.3f, 0.36f, 0.6f);

            // Thân tường + răng cưa.
            const float w = 5.2f, h = 2.2f, d = 3.2f;
            Box(root, new Vector3(0f, h * 0.5f, d * 0.5f), new Vector3(w, h, d), wall);
            for (int i = 0; i < 7; i++)
            {
                float x = -w * 0.5f + 0.3f + i * (w - 0.6f) / 6f;
                Box(root, new Vector3(x, h + 0.2f, 0.2f), new Vector3(0.42f, 0.4f, 0.4f), wallDark);
                Box(root, new Vector3(x, h + 0.2f, d - 0.2f), new Vector3(0.42f, 0.4f, 0.4f), wallDark);
            }

            // Cổng: cánh cửa chữ nhật + nửa trên tròn (trụ nằm ngang), viền đá sáng hơn phía sau.
            Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 1.5f, -0.02f), new Vector3(2f, 0.04f, 2f), wallDark)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            Box(root, new Vector3(0f, 0.75f, -0.03f), new Vector3(1.5f, 1.5f, 0.06f), wood);
            Shape(root, PrimitiveType.Cylinder, new Vector3(0f, 1.5f, -0.05f), new Vector3(1.5f, 0.04f, 1.5f), wood)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            Box(root, new Vector3(0f, 1.05f, -0.08f), new Vector3(0.06f, 2.1f, 0.03f), Color.Lerp(wood, Color.black, 0.3f));

            // Tháp chính vuông ở giữa, mái chóp 4 mặt.
            const float keep = 2.2f, keepH = 2.2f;
            Box(root, new Vector3(0f, h + keepH * 0.5f, d * 0.55f), new Vector3(keep, keepH, keep), new Color(1f, 0.86f, 0.55f));
            for (int side = -1; side <= 1; side += 2)
                Box(root, new Vector3(side * 0.5f, h + keepH * 0.55f, d * 0.55f - keep * 0.5f - 0.02f), new Vector3(0.38f, 0.6f, 0.04f), window);
            float keepTop = h + keepH;
            MeshShape(root, ConeMesh(4), new Vector3(0f, keepTop, d * 0.55f),
                new Vector3(keep * 1.25f * Mathf.Sqrt(2f), 1.7f, keep * 1.25f * Mathf.Sqrt(2f)), new Color(0.66f, 0.45f, 0.9f));
            Flag(root, new Vector3(0f, keepTop + 1.7f, d * 0.55f), 1.1f, 0f);

            // 4 tháp tròn: 2 to phía trước, 2 nhỏ phía sau.
            Tower(root, new Vector3(-w * 0.5f, 0f, 0.3f), 1.45f, 3.3f, new Color(1f, 0.66f, 0.76f), new Color(0.95f, 0.33f, 0.3f), window, 0.7f);
            Tower(root, new Vector3(w * 0.5f, 0f, 0.3f), 1.45f, 3.3f, new Color(1f, 0.66f, 0.76f), new Color(0.95f, 0.33f, 0.3f), window, 2.1f);
            Tower(root, new Vector3(-w * 0.45f, 0f, d - 0.2f), 1.2f, 2.9f, new Color(0.6f, 0.78f, 1f), new Color(0.3f, 0.52f, 0.95f), window, -1f);
            Tower(root, new Vector3(w * 0.45f, 0f, d - 0.2f), 1.2f, 2.9f, new Color(0.6f, 0.78f, 1f), new Color(0.3f, 0.52f, 0.95f), window, -1f);
            return root;
        }

        /// <summary>Tháp tròn: thân trụ, cửa sổ phía trước, mái nón; <paramref name="flagPhase"/> &lt; 0 thì không cắm cờ.</summary>
        private static void Tower(Transform root, Vector3 pos, float dia, float height, Color body, Color roof, Color window, float flagPhase)
        {
            Shape(root, PrimitiveType.Cylinder, pos + Vector3.up * height * 0.5f, new Vector3(dia, height * 0.5f, dia), body);
            Box(root, pos + new Vector3(0f, height * 0.68f, -dia * 0.5f + 0.02f), new Vector3(0.3f, 0.5f, 0.06f), window);
            Box(root, pos + new Vector3(0f, height - 0.08f, 0f), new Vector3(dia + 0.15f, 0.16f, dia + 0.15f), Color.Lerp(body, Color.white, 0.3f))
                .localRotation = Quaternion.Euler(0f, 45f, 0f);
            float roofH = dia * 1.05f;
            MeshShape(root, ConeMesh(16), pos + Vector3.up * height, new Vector3(dia * 1.25f, roofH, dia * 1.25f), roof);
            if (flagPhase >= 0f) Flag(root, pos + Vector3.up * (height + roofH), 0.8f, flagPhase);
        }

        /// <summary>Cột cờ + lá cờ vàng; lá cờ gắn vào điểm xoay ở cột nên phấp phới quanh cột.</summary>
        private static void Flag(Transform root, Vector3 basePos, float poleH, float phase)
        {
            Shape(root, PrimitiveType.Cylinder, basePos + Vector3.up * poleH * 0.5f, new Vector3(0.07f, poleH * 0.5f, 0.07f), new Color(0.85f, 0.85f, 0.88f));
            var pivot = new GameObject("FlagPivot").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = basePos + Vector3.up * (poleH - 0.2f);
            Box(pivot, new Vector3(0.3f, 0f, 0f), new Vector3(0.6f, 0.36f, 0.04f), new Color(1f, 0.8f, 0.2f));
            var wave = pivot.gameObject.AddComponent<FlagWave>();
            wave.phase = phase;
        }

        private static readonly System.Collections.Generic.Dictionary<int, Mesh> Cones = new System.Collections.Generic.Dictionary<int, Mesh>();

        /// <summary>
        /// Mesh hình nón (đường kính đáy 1, cao 1, đáy ở y = 0, đỉnh ở y = 1) với <paramref name="segments"/> mặt bên;
        /// 4 mặt bên là hình chóp vuông. Mỗi tam giác có đỉnh riêng nên các mặt phẳng, cạnh sắc như khối gỗ.
        /// </summary>
        private static Mesh ConeMesh(int segments)
        {
            if (Cones.TryGetValue(segments, out var cached) && cached != null) return cached;
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            Vector3 apex = Vector3.up;
            Vector3 Corner(int i)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / segments;
                return new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
            }
            for (int i = 0; i < segments; i++)
            {
                // Thứ tự (góc i, đỉnh, góc i+1) theo chiều kim đồng hồ khi nhìn từ ngoài → mặt quay ra ngoài.
                int s = verts.Count;
                verts.Add(Corner(i)); verts.Add(apex); verts.Add(Corner(i + 1));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            }
            var mesh = new Mesh { name = $"Cone{segments}" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Cones[segments] = mesh;
            return mesh;
        }

        private static Transform MeshShape(Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Color color)
        {
            var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _material;
            LevelMap3D.Tint(r, color);
            return go.transform;
        }

        // ------------------------------------------------------------------
        // Tiện ích
        // ------------------------------------------------------------------
        private static float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        private static Color Pick() => Palette[_rng.Next(Palette.Length)];

        private static Transform Box(Transform parent, Vector3 pos, Vector3 size, Color color) =>
            Shape(parent, PrimitiveType.Cube, pos, size, color);

        private static Transform Shape(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = _material;
            LevelMap3D.Tint(r, color);
            return go.transform;
        }
    }
}
