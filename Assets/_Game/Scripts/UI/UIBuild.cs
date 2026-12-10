using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Tạo nhanh các phần tử UI bằng code (Image, chữ, nút) theo đúng style của UITheme.
    /// Dùng cho những UI chỉ thỉnh thoảng mới hiện (hướng dẫn, popup giới thiệu booster) để khỏi dựng sẵn trong scene.
    /// </summary>
    public static class UIBuild
    {
        public static RectTransform Rect(Transform parent, string name)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Kéo giãn phủ kín cha.</summary>
        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>Image ở giữa cha. sprite 9-slice (round, button, circle) thì tự đặt kiểu Sliced.</summary>
        public static Image Image(Transform parent, string name, Sprite sprite, Color color, Vector2 size, bool raycast = false)
        {
            var img = Rect(parent, name).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            img.rectTransform.sizeDelta = size;
            return img;
        }

        /// <summary>Chữ TMP. outline = true: chữ trắng có viền (đặt trên nền màu); false: chữ tối trên nền sáng.</summary>
        public static TMP_Text Text(Transform parent, string name, string text, float size, bool outline, Vector2 box)
        {
            var theme = UITheme.Current;
            var t = Rect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            if (theme.font != null) t.font = theme.font;
            var mat = outline ? theme.fontOutline : theme.fontPlain;
            if (mat != null) t.fontSharedMaterial = mat;
            t.color = outline ? theme.textLight : theme.textDark;
            t.rectTransform.sizeDelta = box;
            return t;
        }

        /// <summary>Nút kiểu nhựa có chữ, màu theo theme, có hiệu ứng lún và tiếng bấm như các nút khác.</summary>
        public static Button Button(Transform parent, string name, string label, Color color, Vector2 size, System.Action onClick)
        {
            var img = Image(parent, name, UITheme.Current.button, color, size, raycast: true);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick());
            img.gameObject.AddComponent<ButtonPress>();
            img.gameObject.AddComponent<ButtonSfx>();
            var t = Text(img.transform, "Text", label, size.y * 0.36f, true, size);
            t.rectTransform.anchoredPosition = new Vector2(0f, 6f);   // nhích lên vì nút có "đáy" dày ở dưới
            return b;
        }
    }
}
