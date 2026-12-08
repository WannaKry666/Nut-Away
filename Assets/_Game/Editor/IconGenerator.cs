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

        // ------------------------------------------------------------------
        // Hàm khoảng cách (âm = bên trong).
        // ------------------------------------------------------------------
        private static float Circle(Vector2 p, Vector2 center, float radius) => (p - center).magnitude - radius;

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
        private static void Save(string name, Func<Vector2, Color> shape)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    // Trung bình nhiều mẫu trong một điểm ảnh. Cộng màu đã nhân alpha để mép không bị viền đen.
                    Color sum = Color.clear;
                    for (int sy = 0; sy < Samples; sy++)
                        for (int sx = 0; sx < Samples; sx++)
                        {
                            var p = new Vector2((x + (sx + 0.5f) / Samples) / Size, (y + (sy + 0.5f) / Samples) / Size);
                            Color c = shape(p);
                            sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                        }
                    sum /= Samples * Samples;
                    pixels[y * Size + x] = sum.a > 0f ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a) : Color.clear;
                }
            tex.SetPixels(pixels);
            tex.Apply();

            Directory.CreateDirectory(Folder);
            string path = $"{Folder}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
    }
}
