using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Tạo TMP Font Asset từ file Baloo 2 (.ttf) cùng 2 material, rồi gắn vào UITheme.
    ///
    /// TextMeshPro không vẽ chữ thẳng từ .ttf mà dùng "SDF": mỗi ký tự được lưu trong một ảnh atlas dưới dạng
    /// bản đồ khoảng cách tới mép chữ. Nhờ vậy chữ phóng to vẫn sắc nét, và shader có thể làm chữ đậm hơn
    /// (Dilate), thêm viền (Outline) hay bóng (Underlay) chỉ bằng cách đổi số trên material, không cần ảnh mới.
    ///
    /// Atlas để chế độ Dynamic: ký tự nào xuất hiện (kể cả chữ có dấu tiếng Việt) thì lúc đó mới được vẽ vào atlas.
    /// </summary>
    public static class FontGenerator
    {
        private const string Folder = "Assets/_Game/Fonts";
        private const string FontFile = Folder + "/Baloo2-VariableFont_wght.ttf";
        private const string AssetPath = Folder + "/Baloo2 SDF.asset";
        private const string OutlinePath = Folder + "/Baloo2 SDF - Outline.mat";
        private const string ThemePath = "Assets/_Game/Resources/UITheme.asset";
        private const string LiberationPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        // File .ttf là bản "variable": TMP đọc độ đậm mặc định (Regular). Dilate > 0 làm nét dày lên cho giống ExtraBold.
        private const float Dilate = 0.18f;

        [MenuItem("Tools/Nut Away/Tạo font UI")]
        public static void Generate()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontFile);
            if (font == null)
            {
                Debug.LogError("Không thấy " + FontFile);
                return;
            }

            // Đã có font asset thì giữ nguyên (các Text đang tham chiếu tới nó), chỉ cập nhật material.
            var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
            if (fontAsset == null)
            {
                // 90 = cỡ chữ khi vẽ vào atlas; 12 = khoảng đệm quanh mỗi ký tự (cần đủ rộng cho viền và bóng).
                fontAsset = TMP_FontAsset.CreateFontAsset(font, 90, 12, GlyphRenderMode.SDFAA, 1024, 1024,
                                                          AtlasPopulationMode.Dynamic, true);
                fontAsset.name = "Baloo2 SDF";
                AssetDatabase.CreateAsset(fontAsset, AssetPath);
                // Atlas và material phải được lưu làm "asset con" bên trong file font asset, nếu không sẽ mất khi tắt Unity.
                fontAsset.atlasTextures[0].name = "Baloo2 SDF Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
                fontAsset.material.name = "Baloo2 SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            // Ký tự nào Baloo 2 không có thì mượn từ LiberationSans.
            var liberation = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LiberationPath);
            if (fontAsset.fallbackFontAssetTable == null)
                fontAsset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
            if (liberation != null && !fontAsset.fallbackFontAssetTable.Contains(liberation))
                fontAsset.fallbackFontAssetTable.Add(liberation);

            var theme = AssetDatabase.LoadAssetAtPath<UITheme>(ThemePath);
            if (theme == null)
            {
                Debug.LogError("Chưa có UITheme, chạy Tools/Nut Away/Tạo sprite UI trước.");
                return;
            }

            // Material thường: chỉ làm đậm.
            Material plain = fontAsset.material;
            plain.SetFloat(ShaderUtilities.ID_FaceDilate, Dilate);

            // Material có viền + bóng: tạo bản sao của material thường, cùng atlas.
            var outline = AssetDatabase.LoadAssetAtPath<Material>(OutlinePath);
            if (outline == null)
            {
                outline = new Material(plain) { name = "Baloo2 SDF - Outline" };
                AssetDatabase.CreateAsset(outline, OutlinePath);
            }
            outline.CopyPropertiesFromMaterial(plain);
            outline.SetFloat(ShaderUtilities.ID_FaceDilate, Dilate);
            // Viền tối dày vừa phải bao quanh chữ trắng.
            outline.EnableKeyword(ShaderUtilities.Keyword_Outline);
            outline.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
            outline.SetColor(ShaderUtilities.ID_OutlineColor, theme.textOutline);
            // Bóng đặc (không mờ) lệch xuống dưới: trông như chữ in nổi trên đồ chơi.
            outline.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            outline.SetColor(ShaderUtilities.ID_UnderlayColor, theme.textOutline);
            outline.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            outline.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.6f);
            outline.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.22f);
            outline.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0f);

            theme.font = fontAsset;
            theme.fontPlain = plain;
            theme.fontOutline = outline;

            EditorUtility.SetDirty(plain);
            EditorUtility.SetDirty(outline);
            EditorUtility.SetDirty(fontAsset);
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            Debug.Log("Đã tạo " + AssetPath + " và " + OutlinePath);
        }
    }
}
