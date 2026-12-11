using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Menu Tools/Nut Away/Trang trí UI: duyệt toàn bộ UI có sẵn (3 prefab popup + Canvas của Home và Game)
    /// rồi gán sprite, màu, font theo <see cref="UITheme"/>.
    ///
    /// Mỗi object được gắn một <see cref="UIStyleTag"/> ghi vai trò (nút chính, thẻ, chữ tối...).
    /// Lần đầu Styler tự đoán vai trò theo tên object; những lần sau nó đọc lại nhãn, nên bạn sửa Role
    /// trong Inspector rồi chạy lại menu là xong. Chạy bao nhiêu lần cũng cho cùng kết quả.
    /// </summary>
    public static class UIStyler
    {
        private static readonly string[] Prefabs =
        {
            "Assets/_Game/Prefabs/UI/ShopItemView.prefab",
            "Assets/_Game/Prefabs/UI/ShopPopup.prefab",
            "Assets/_Game/Prefabs/UI/SettingsPopup.prefab",
        };
        private static readonly string[] Scenes =
        {
            "Assets/_Game/Scenes/Home.unity",
            "Assets/_Game/Scenes/Game.unity",
        };

        private const float ButtonDepth = 17f;   // độ dày đáy trong ui_button.png (bản Meshy: 26 px / PPU 150)
        private const float ButtonBorderY = 72f; // tổng border trên + dưới của ui_button (48 + 60 px / PPU 150)

        private static UITheme theme;
        private static Sprite coinIcon;

        [MenuItem("Tools/Nut Away/Trang trí UI")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("Thoát Play Mode trước khi trang trí UI."); return; }
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogError("Có scene chưa lưu, hãy lưu (Ctrl+S) rồi chạy lại.");
                    return;
                }

            theme = AssetDatabase.LoadAssetAtPath<UITheme>("Assets/_Game/Resources/UITheme.asset");
            coinIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Game/Sprites/icon_coin.png");
            if (theme == null || theme.button == null || theme.font == null)
            {
                Debug.LogError("Theme chưa đủ: chạy 'Tạo sprite UI' và 'Tạo font UI' trước.");
                return;
            }

            // 1) Prefab: mở nội dung prefab, trang trí, lưu lại.
            foreach (var path in Prefabs)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                Style(root.transform, null, true);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }

            // 2) Scene: nhớ các scene đang mở để mở lại sau khi xong.
            var setup = EditorSceneManager.GetSceneManagerSetup();
            foreach (var path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var go in scene.GetRootGameObjects())
                    if (go.GetComponent<Canvas>() != null) Style(go.transform, null, true);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);

            Debug.Log("Đã trang trí UI cho " + Prefabs.Length + " prefab và " + Scenes.Length + " scene.");
        }

        // ------------------------------------------------------------------
        // Duyệt cây. context = vai trò của object cha gần nhất có ảnh nền (để đoán kiểu chữ bên trong).
        // ------------------------------------------------------------------
        private static void Style(Transform t, UIRole? context, bool isRoot)
        {
            // Prefab lồng trong scene (ShopPopup, SettingsPopup) đã được trang trí trong prefab gốc: bỏ qua,
            // nếu sửa ở đây sẽ tạo ra "override" làm prefab và scene lệch nhau.
            if (!isRoot && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) return;
            if (t.GetComponent<TMP_SubMeshUI>() != null) return;

            var tag = t.GetComponent<UIStyleTag>();
            UIRole? role = tag != null ? tag.role : Guess(t, context);
            if (role.HasValue && tag == null)
            {
                tag = t.gameObject.AddComponent<UIStyleTag>();
                tag.role = role.Value;
            }
            if (role.HasValue) Apply(t, role.Value);

            if (t.GetComponent<CoinCounterUI>() != null) AddCoinIcon(t);

            // Chữ không làm thay đổi ngữ cảnh; ảnh nền thì có.
            UIRole? childContext = role.HasValue && role.Value < UIRole.TextLight ? role : context;
            foreach (Transform child in t) Style(child, childContext, false);
        }

        /// <summary>Đoán vai trò lần đầu, theo tên object và màu chữ cũ.</summary>
        private static UIRole? Guess(Transform t, UIRole? context)
        {
            string n = t.name;
            var text = t.GetComponent<TMP_Text>();
            if (text != null)
            {
                Color c = text.color;
                bool yellow = c.r > 0.9f && c.g > 0.7f && c.b < 0.5f;  // chữ vàng cũ = số xu / giá
                if (yellow) return UIRole.TextCoin;
                if (context == UIRole.Card || context == UIRole.CardInner) return UIRole.TextDark;
                return UIRole.TextLight;
            }

            if (t.GetComponent<Image>() == null) return null;
            if (n == "Card") return UIRole.Card;
            if (n == "ShopItemView") return UIRole.CardInner;
            if (n == "Panel" || n == "WinPanel" || n == "LosePanel") return UIRole.Dim;
            if (n == "Coins" || n == "Toast" || n == "DragHint" || n == "Badge") return UIRole.Pill;
            if (t.GetComponent<Button>() == null) return null;   // Icon, Swatch, Finger... để nguyên

            switch (n)
            {
                case "PlayButton": case "RetryButton": case "HomeButton": case "ActionButton":
                    return UIRole.ButtonPrimary;
                case "NextButton": case "ReviveButton": case "Toggle":
                    return UIRole.ButtonSuccess;
                case "CloseButton":
                    return UIRole.ButtonDanger;
                case "TabBooster": case "TabSkin":
                    return UIRole.ButtonNeutral;
                default:
                    return UIRole.ButtonSecondary;  // icon Shop/Settings, Chơi lại, booster
            }
        }

        private static void Apply(Transform t, UIRole role)
        {
            var rt = (RectTransform)t;
            var img = t.GetComponent<Image>();
            var text = t.GetComponent<TMP_Text>();

            switch (role)
            {
                case UIRole.Card:
                    // Có khung Meshy thì dùng khung có viền, chưa có thì quay về ô bo tròn cũ.
                    SetImage(img, theme.cardSprite != null ? theme.cardSprite : theme.round, theme.card, 1f);
                    // Bóng cứng lệch xuống: thẻ trông như một tấm nhựa dày đặt trên bàn.
                    // Không dùng "??" với object Unity: object đã huỷ vẫn khác null theo C#, chỉ == null mới đúng.
                    var shadow = t.GetComponent<Shadow>();
                    if (shadow == null) shadow = t.gameObject.AddComponent<Shadow>();
                    shadow.effectColor = theme.shadow;
                    shadow.effectDistance = new Vector2(0f, -16f);
                    break;
                case UIRole.CardInner:
                    SetImage(img, theme.round, theme.cardInner, 1.3f);
                    break;
                case UIRole.Dim:
                    if (img != null) { img.sprite = null; img.type = Image.Type.Simple; img.color = theme.dim; }
                    break;
                case UIRole.Pill:
                    // Hình tròn 9-slice: chỉnh hệ số để bán kính bo = nửa chiều cao -> hai đầu tròn trọn.
                    float h = Mathf.Max(rt.rect.height, 1f);
                    SetImage(img, theme.circle, theme.pill, Mathf.Max(1f, 126f / h));
                    break;
                case UIRole.TextLight:
                    SetText(text, theme.fontOutline, theme.textLight, false);
                    break;
                case UIRole.TextDark:
                    SetText(text, theme.fontPlain, theme.textDark, true);
                    break;
                case UIRole.TextCoin:
                    SetText(text, theme.fontOutline, theme.coin, false);
                    if (text != null) text.textWrappingMode = TextWrappingModes.NoWrap; // số xu luôn một dòng
                    break;
                case UIRole.Skip:
                    break;
                default: // các loại nút
                    float bh = Mathf.Max(rt.rect.height, 1f);
                    // Nút thấp hơn tổng border thì thu nhỏ border lại (hệ số > 1) để góc không bị méo.
                    float mult = Mathf.Max(1f, ButtonBorderY / (bh * 0.85f));
                    SetImage(img, theme.button, UIStyleTag.ButtonColor(role, theme), mult);
                    SetButtonColors(t.GetComponent<Button>());
                    if (t.GetComponent<ButtonPress>() == null) t.gameObject.AddComponent<ButtonPress>();
                    LiftLabel(t, ButtonDepth / mult);
                    break;
            }
        }

        private static void SetImage(Image img, Sprite sprite, Color color, float ppuMultiplier)
        {
            if (img == null) return;
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
            img.color = color;
            EditorUtility.SetDirty(img);
        }

        private static void SetText(TMP_Text text, Material mat, Color color, bool keepAlpha)
        {
            if (text == null) return;
            float a = text.color.a;
            text.font = theme.font;
            text.fontSharedMaterial = mat;
            text.color = keepAlpha ? new Color(color.r, color.g, color.b, a) : color;
            EditorUtility.SetDirty(text);
        }

        /// <summary>
        /// Màu của Button chỉ còn là "bộ lọc" nhân lên màu Image: bình thường giữ nguyên, nhấn thì tối đi,
        /// bị khoá thì xám mờ. Màu thật của nút nằm ở Image.color (theo vai trò).
        /// </summary>
        private static void SetButtonColors(Button b)
        {
            if (b == null) return;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = Color.white;
            cb.selectedColor = Color.white;
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            cb.disabledColor = new Color(0.85f, 0.85f, 0.85f, 0.8f);
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            b.transition = Selectable.Transition.ColorTint;
            EditorUtility.SetDirty(b);
        }

        /// <summary>
        /// Mặt nút nằm cao hơn đáy một đoạn = độ dày đáy, nên đẩy chữ lên để chữ nằm giữa MẶT nút.
        /// Chỉ áp dụng cho chữ con phủ kín nút (neo co giãn 4 phía), chữ đặt riêng (booster) để nguyên.
        /// </summary>
        private static void LiftLabel(Transform button, float depth)
        {
            foreach (Transform c in button)
            {
                var text = c.GetComponent<TMP_Text>();
                if (text == null) continue;
                var rt = (RectTransform)c;
                if (rt.anchorMin != Vector2.zero || rt.anchorMax != Vector2.one) continue;
                if (Mathf.Abs(rt.offsetMax.y) > 0.01f) continue;
                rt.offsetMin = new Vector2(rt.offsetMin.x, depth);
                EditorUtility.SetDirty(rt);
            }
        }

        /// <summary>Thêm icon đồng xu bên trái ô xu (chỉ thêm một lần) và chừa chỗ cho chữ số.</summary>
        private static void AddCoinIcon(Transform coins)
        {
            if (coinIcon == null) return;
            var rt = (RectTransform)coins;
            float h = rt.rect.height;
            float size = h * 0.8f;

            var icon = coins.Find("CoinIcon") as RectTransform;
            if (icon == null)
            {
                var go = new GameObject("CoinIcon", typeof(RectTransform), typeof(Image));
                icon = (RectTransform)go.transform;
                icon.SetParent(coins, false);
                icon.SetAsFirstSibling();
            }
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.sizeDelta = new Vector2(size, size);
            icon.anchoredPosition = new Vector2(h * 0.1f, 0f);
            var img = icon.GetComponent<Image>();
            img.sprite = coinIcon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            EditorUtility.SetDirty(img);

            // Chữ số nằm ở phần còn lại bên phải icon.
            foreach (Transform c in coins)
            {
                if (c == icon || c.GetComponent<TMP_Text>() == null) continue;
                var trt = (RectTransform)c;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(h * 0.1f + size, 0f);
                trt.offsetMax = new Vector2(-h * 0.25f, 0f);
                EditorUtility.SetDirty(trt);
            }
        }
    }
}
