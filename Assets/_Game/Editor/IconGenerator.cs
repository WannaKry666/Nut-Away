using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Vẽ các icon UI bằng code rồi lưu thành PNG (Sprite) trong Assets/_Game/Sprites.
    ///
    /// Cách vẽ: với mỗi điểm ảnh, hỏi "điểm này nằm trong hình nào?" bằng hàm khoảng cách (SDF):
    /// giá trị âm = bên trong, dương = bên ngoài. Lấy nhiều mẫu trong một điểm ảnh (4x4) rồi trung bình
    /// để mép hình mịn, không răng cưa. Các hình được "tô" chồng lên nhau theo thứ tự (lớp sau đè lớp trước).
    /// </summary>
    public static class IconGenerator
    {
        private const int Size = 256;
        private const int Samples = 4;
        private const string Folder = "Assets/_Game/Sprites";

        private static readonly Color Outline = new Color32(0x2B, 0x35, 0x50, 0xFF);
        private const float Stroke = 0.035f;   // độ dày viền (theo tỉ lệ cạnh ảnh)

        [MenuItem("Tools/Nut Away/Tạo icon")]
        public static void GenerateAll()
        {
            Save("icon_gear", Gear);
            Save("icon_shop", Shop);
            Save("icon_coin", Coin);
            Save("icon_star", Star);

            // Gắn icon vào UITheme để code lúc chạy (màn thắng) lấy được qua UITheme.Current.
            var theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            if (theme != null)
            {
                theme.coinIcon = AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/icon_coin.png");
                theme.star = AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/icon_star.png");
                EditorUtility.SetDirty(theme);
                AssetDatabase.SaveAssets();
            }
            Debug.Log("Đã tạo icon trong " + Folder);
        }

        // ------------------------------------------------------------------
        // Các hình. p = toạ độ trong ảnh, (0,0) góc dưới trái, (1,1) góc trên phải.
        // Trả về màu (alpha = 0 nghĩa là không vẽ gì).
        // ------------------------------------------------------------------

        /// <summary>Bánh răng trắng có lỗ ở giữa (đặt trên nút màu).</summary>
        private static Color Gear(Vector2 p)
        {
            Vector2 d = p - new Vector2(0.5f, 0.5f);
            float r = d.magnitude;
            float angle = Mathf.Atan2(d.y, d.x);
            // 8 răng: bán kính ngoài nhô ra ở các góc gần bội số của 45°.
            float tooth = Mathf.Abs(Mathf.Repeat(angle / (Mathf.PI * 2f) * 8f, 1f) - 0.5f) < 0.22f ? 0.44f : 0.34f;
            float outer = r - tooth;
            float hole = 0.13f - r;
            float sd = Mathf.Max(outer, hole);
            return sd < 0f ? Color.white : Color.clear;
        }

        /// <summary>Cửa hàng nhỏ: mái hiên sọc đỏ-trắng, tường kem, cửa sổ và cửa xanh.</summary>
        private static Color Shop(Vector2 p)
        {
            var red = new Color32(0xE8, 0x50, 0x5B, 0xFF);
            var darkRed = new Color32(0xC2, 0x3B, 0x47, 0xFF);
            var cream = new Color32(0xFF, 0xF4, 0xDF, 0xFF);
            var blue = new Color32(0x4A, 0x7B, 0xD0, 0xFF);
            var glass = new Color32(0xA8, 0xD8, 0xF0, 0xFF);
            var gold = new Color32(0xFF, 0xC8, 0x3D, 0xFF);

            Color c = Color.clear;
            // Tường
            c = Layer(c, p, Box(p, new Vector2(0.5f, 0.35f), new Vector2(0.31f, 0.24f), 0.03f), cream);
            // Cửa sổ trái
            c = Layer(c, p, Box(p, new Vector2(0.32f, 0.36f), new Vector2(0.085f, 0.085f), 0.02f), glass, outlineWidth: 0.025f);
            // Cửa phải + tay nắm
            c = Layer(c, p, Box(p, new Vector2(0.62f, 0.27f), new Vector2(0.1f, 0.16f), 0.02f), blue, outlineWidth: 0.025f);
            c = Layer(c, p, Circle(p, new Vector2(0.67f, 0.26f), 0.018f), gold, outlineWidth: 0f);
            // Mái trên cùng
            c = Layer(c, p, Box(p, new Vector2(0.5f, 0.83f), new Vector2(0.36f, 0.05f), 0.03f), darkRed);
            // Mái hiên: 5 sọc, đáy mỗi sọc là nửa hình tròn (viền vỏ sò)
            const int stripes = 5;
            const float left = 0.12f, width = 0.76f;
            float w = width / stripes;
            float awning = float.MaxValue;
            for (int i = 0; i < stripes; i++)
            {
                float cx = left + w * (i + 0.5f);
                float stripe = Mathf.Min(Box(p, new Vector2(cx, 0.69f), new Vector2(w * 0.5f, 0.1f), 0f),
                                         Circle(p, new Vector2(cx, 0.59f), w * 0.5f));
                awning = Mathf.Min(awning, stripe);
            }
            int index = Mathf.Clamp((int)((p.x - left) / w), 0, stripes - 1);
            c = Layer(c, p, awning, index % 2 == 0 ? (Color)red : Color.white);
            return c;
        }

        /// <summary>Đồng xu vàng, giữa dập nổi hình con tán lục giác (hợp chủ đề vặn ốc).</summary>
        private static Color Coin(Vector2 p)
        {
            var gold = new Color32(0xFF, 0xC8, 0x3D, 0xFF);
            var darkGold = new Color32(0xE0, 0x9A, 0x1E, 0xFF);
            var light = new Color32(0xFF, 0xE8, 0x8A, 0xFF);
            var c0 = new Vector2(0.5f, 0.5f);

            Color c = Color.clear;
            // Vành ngoài tối (cạnh đồng xu) lệch xuống một chút cho cảm giác dày.
            c = Layer(c, p, Circle(p, c0 + new Vector2(0f, -0.03f), 0.42f), darkGold);
            // Mặt đồng xu.
            c = Layer(c, p, Circle(p, c0 + new Vector2(0f, 0.01f), 0.40f), gold);
            // Vòng chìm bên trong.
            c = Layer(c, p, Circle(p, c0 + new Vector2(0f, 0.01f), 0.29f), darkGold, outlineWidth: 0f);
            c = Layer(c, p, Circle(p, c0 + new Vector2(0f, 0.01f), 0.26f), gold, outlineWidth: 0f);
            // Con tán lục giác + lỗ tròn ở giữa.
            c = Layer(c, p, Hexagon(p, c0 + new Vector2(0f, 0.01f), 0.15f), light, outlineWidth: 0.02f);
            c = Layer(c, p, Circle(p, c0 + new Vector2(0f, 0.01f), 0.06f), darkGold, outlineWidth: 0f);
            return c;
        }

        /// <summary>
        /// Ngôi sao vàng bo tròn đầu cánh, có viền và vệt sáng. Sao "chưa đạt" dùng cùng ảnh, tô xám bằng Image.color.
        /// </summary>
        private static Color Star(Vector2 p)
        {
            var gold = new Color32(0xFF, 0xC8, 0x3D, 0xFF);
            var light = new Color32(0xFF, 0xE8, 0x8A, 0xFF);
            var c0 = new Vector2(0.5f, 0.47f);
            Color c = Color.clear;
            c = Layer(c, p, Star5(p - c0, 0.36f, 0.5f) - 0.05f, gold, outlineWidth: 0.04f);
            // Vệt sáng: ngôi sao nhỏ hơn lệch lên trên-trái, chỉ tô phần nằm trong sao lớn.
            float inner = Mathf.Max(Star5(p - c0 - new Vector2(-0.03f, 0.04f), 0.2f, 0.5f) - 0.03f, Star5(p - c0, 0.36f, 0.5f) - 0.05f);
            c = Layer(c, p, inner, light, outlineWidth: 0f);
            return c;
        }

        /// <summary>Ngôi sao 5 cánh nhọn hướng lên (công thức SDF của Inigo Quilez). r = bán kính đỉnh, rf = độ "mập" cánh.</summary>
        private static float Star5(Vector2 p, float r, float rf)
        {
            var k1 = new Vector2(0.809016994f, -0.587785252f);
            var k2 = new Vector2(-k1.x, k1.y);
            p.x = Mathf.Abs(p.x);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            Vector2 ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        // ------------------------------------------------------------------
        // Hàm khoảng cách (âm = bên trong).
        // ------------------------------------------------------------------
        private static float Circle(Vector2 p, Vector2 center, float radius) => (p - center).magnitude - radius;

        /// <summary>Lục giác đều (đỉnh hướng sang trái/phải), r = khoảng cách từ tâm tới cạnh.</summary>
        private static float Hexagon(Vector2 p, Vector2 center, float r)
        {
            Vector2 d = p - center;
            float x = Mathf.Abs(d.x), y = Mathf.Abs(d.y);
            return Mathf.Max(x * 0.866f + y * 0.5f, y) - r;
        }

        /// <summary>Hình chữ nhật bo góc: tâm, nửa kích thước, bán kính bo.</summary>
        private static float Box(Vector2 p, Vector2 center, Vector2 half, float round)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - half + Vector2.one * round;
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - round;
        }

        /// <summary>Tô một hình (có viền) đè lên màu hiện tại.</summary>
        private static Color Layer(Color under, Vector2 p, float sd, Color fill, float outlineWidth = Stroke)
        {
            if (sd < 0f) return fill;
            if (sd < outlineWidth) return Outline;
            return under;
        }

        // ------------------------------------------------------------------
        // Vẽ ra ảnh và lưu PNG.
        // ------------------------------------------------------------------
        /// <summary>Icon vuông Size x Size, hình vẽ theo toạ độ chuẩn hoá 0..1.</summary>
        private static void Save(string name, Func<Vector2, Color> shape)
        {
            WritePng($"{Folder}/{name}.png", Size, Size, px => shape(px / Size), Vector4.zero);
        }

        /// <summary>
        /// Vẽ ảnh w x h (hình vẽ theo toạ độ điểm ảnh), lưu PNG và nhập thành Sprite.
        /// border (trái, dưới, phải, trên) khác 0 thì sprite dùng được kiểu 9-slice (Image Type = Sliced).
        /// </summary>
        private static void WritePng(string path, int w, int h, Func<Vector2, Color> shape, Vector4 border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // Trung bình nhiều mẫu trong một điểm ảnh. Cộng màu đã nhân alpha để mép không bị viền đen.
                    Color sum = Color.clear;
                    for (int sy = 0; sy < Samples; sy++)
                        for (int sx = 0; sx < Samples; sx++)
                        {
                            var p = new Vector2(x + (sx + 0.5f) / Samples, y + (sy + 0.5f) / Samples);
                            Color c = shape(p);
                            sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                        }
                    sum /= Samples * Samples;
                    pixels[y * w + x] = sum.a > 0f ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a) : Color.clear;
                }
            tex.SetPixels(pixels);
            tex.Apply();

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.spriteBorder = border;
            importer.SaveAndReimport();
        }

        // ==================================================================
        // Sprite UI 9-slice: vẽ màu TRẮNG / XÁM để Image.color tô ra màu thật (nhân màu).
        // Một sprite trắng dùng được cho mọi màu nút trong UITheme.
        //
        // 9-slice: ảnh chia 9 ô bởi 4 đường "border". Bốn góc giữ nguyên, các cạnh kéo dài theo một chiều,
        // ô giữa kéo dài cả hai chiều. Nhờ vậy ảnh 128x128 phủ được nút 680x180 mà góc bo vẫn tròn đều.
        // ==================================================================
        private const string UiFolder = "Assets/_Game/Sprites/UI";
        private const string ThemePath = "Assets/_Game/Resources/UITheme.asset";
        private const int UiSize = 128;
        private const float Radius = 36f;     // bán kính bo góc (điểm ảnh)
        private const float ButtonDepth = 14f; // độ dày "đáy" nút nhựa

        [MenuItem("Tools/Nut Away/Tạo sprite UI")]
        public static void GenerateUiSprites()
        {
            const float m = 2f; // chừa 2 px trống quanh mép để khử răng cưa không bị cắt
            float b = Radius + m + 2f;

            // Thẻ bo tròn: một hình chữ nhật bo góc trắng.
            WritePng($"{UiFolder}/ui_round.png", UiSize, UiSize,
                px => Fill(RoundRect(px, m, m, UiSize - m, UiSize - m, Radius), Color.white),
                new Vector4(b, b, b, b));

            // Nút nhựa: lớp đáy xám (thành mặt bên của nút) + mặt nút trắng nằm cao hơn ButtonDepth.
            // Tô màu cam lên thì mặt nút cam sáng, đáy cam tối -> trông như phím đồ chơi nổi lên.
            var baseGrey = new Color(0.66f, 0.66f, 0.66f, 1f);
            WritePng($"{UiFolder}/ui_button.png", UiSize, UiSize, px =>
            {
                float face = RoundRect(px, m, m + ButtonDepth, UiSize - m, UiSize - m, Radius);
                float body = RoundRect(px, m, m, UiSize - m, UiSize - m - ButtonDepth, Radius);
                // Vệt sáng mảnh ở mép trên mặt nút cho cảm giác bóng nhựa.
                float gloss = RoundRect(px, m + 10f, UiSize - m - 26f, UiSize - m - 10f, UiSize - m - 12f, 7f);
                Color c = Fill(body, baseGrey);
                c = Over(c, Fill(face, new Color(0.93f, 0.93f, 0.93f, 1f)));
                c = Over(c, Fill(gloss, new Color(1f, 1f, 1f, 0.75f)));
                return c;
            }, new Vector4(b, b + ButtonDepth, b, b));

            // Hình tròn: border = nửa cạnh -> kéo ngang thành viên thuốc, dùng cho badge, thanh coin, tab.
            const float half = UiSize * 0.5f;
            WritePng($"{UiFolder}/ui_circle.png", UiSize, UiSize,
                px => Fill(Circle(px, new Vector2(half, half), half - m), Color.white),
                new Vector4(half - 1f, half - 1f, half - 1f, half - 1f));

            // Bóng mềm: độ trong suốt giảm dần ra ngoài mép (không cắt gọn như các hình trên).
            // Phần mờ dày 2*soft quanh mép; border phải phủ hết vùng mờ + góc bo (60 &lt; 64 = nửa ảnh).
            const float soft = 16f;
            WritePng($"{UiFolder}/ui_shadow.png", UiSize, UiSize, px =>
            {
                float sd = RoundRect(px, soft + m, soft + m, UiSize - soft - m, UiSize - soft - m, 26f);
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-soft, soft, sd));
                return new Color(0f, 0f, 0f, a);
            }, new Vector4(60f, 60f, 60f, 60f));

            CreateOrUpdateTheme();
            Debug.Log("Đã tạo sprite UI trong " + UiFolder + " và cập nhật " + ThemePath);
        }

        /// <summary>Tạo Resources/UITheme.asset nếu chưa có, rồi gắn 4 sprite vừa sinh vào.</summary>
        private static void CreateOrUpdateTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            if (theme == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ThemePath));
                theme = ScriptableObject.CreateInstance<UITheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
            }
            theme.round = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiFolder}/ui_round.png");
            theme.button = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiFolder}/ui_button.png");
            theme.circle = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiFolder}/ui_circle.png");
            theme.shadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiFolder}/ui_shadow.png");
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Hình chữ nhật bo góc theo toạ độ 2 góc (x0,y0)-(x1,y1), đơn vị điểm ảnh.</summary>
        private static float RoundRect(Vector2 p, float x0, float y0, float x1, float y1, float round)
        {
            var center = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
            var halfSize = new Vector2((x1 - x0) * 0.5f, (y1 - y0) * 0.5f);
            return Box(p, center, halfSize, Mathf.Min(round, halfSize.x, halfSize.y));
        }

        /// <summary>Bên trong hình (sd &lt; 0) thì trả về màu, ngoài thì trong suốt.</summary>
        private static Color Fill(float sd, Color c) => sd < 0f ? c : Color.clear;

        /// <summary>Đặt màu "top" (có thể bán trong suốt) đè lên màu "under".</summary>
        private static Color Over(Color under, Color top)
        {
            if (top.a <= 0f) return under;
            float a = top.a + under.a * (1f - top.a);
            Color rgb = (top * top.a + under * under.a * (1f - top.a)) / a;
            return new Color(rgb.r, rgb.g, rgb.b, a);
        }
    }
}
