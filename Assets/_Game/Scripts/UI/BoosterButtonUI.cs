using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Một nút booster trong màn chơi, kiểu "ô đồ chơi trên khay gỗ":
    ///   - Ô vuông màu kem nổi lên (sprite nút nhựa của theme), icon booster to ở giữa, không có chữ tên.
    ///   - Badge tròn ở góc dưới phải: còn lượt thì nền đỏ ghi số lượng; hết lượt thì nền xanh lá có dấu "+"
    ///     (bấm vẫn mua bằng xu như cũ, giá hiện trong toast).
    ///   - Chưa tới level mở khoá (ShopCatalog.boosterUnlockLevel): ẩn ô, chỉ còn ổ khoá và chữ "Level X"; bấm vào báo toast.
    ///   - Búa đang bật: viền cam sáng quanh ô.
    /// Khay gỗ phía sau cả thanh được nút đầu tiên tạo ra (xem <see cref="EnsurePanel"/>).
    ///
    /// Toàn bộ phần nhìn dựng bằng code ở Awake từ các object có sẵn trong scene (nền, chữ tên, Badge),
    /// nên muốn chỉnh kích thước / màu thì sửa các hằng số bên dưới.
    /// </summary>
    public class BoosterButtonUI : MonoBehaviour
    {
        [SerializeField] private BoosterType type;
        [SerializeField] private BoosterController controller;
        [SerializeField] private GameUI gameUI;
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text badge;

        // --- Kích thước (đơn vị canvas, màn tham chiếu 1080 x 1920) ---
        private const float TileSize = 176f;      // cạnh ô booster
        private const float Spacing = 26f;        // khoảng cách giữa các ô
        private const float BadgeSize = 66f;
        private const float PanelPadX = 34f;      // khay gỗ rộng hơn hàng ô mỗi bên
        private const float PanelHeight = 236f;

        // --- Màu ---
        private static readonly Color TileColor = new Color32(0xFF, 0xF1, 0xDA, 0xFF);   // kem
        private static readonly Color WoodFace = new Color32(0xF2, 0xB8, 0x6E, 0xFF);    // mặt khay gỗ
        private static readonly Color WoodEdge = new Color32(0xC9, 0x7F, 0x3C, 0xFF);    // viền khay
        private static readonly Color WoodStripe = new Color32(0xF8, 0xCB, 0x8A, 0xFF);  // vệt sáng trên mặt khay

        private int _lastCount = -1;
        private Image _icon;           // icon booster giữa ô
        private Image _glow;           // viền cam khi Búa bật
        private Image _badgeImage;     // nền tròn của badge
        private Image _lock;           // ổ khoá khi chưa mở
        private TMP_Text _levelText;   // chữ "Level X" khi chưa mở

        public BoosterType Type => type;
        public bool IsLocked => !controller.Catalog.IsUnlocked(type);

        private void Awake() => BuildLook();

        private void OnEnable()
        {
            button.onClick.AddListener(OnClick);
            controller.Changed += Refresh;
            Economy.CoinsChanged += OnCoins;
            Refresh();
        }

        private void OnDisable()
        {
            button.onClick.RemoveListener(OnClick);
            controller.Changed -= Refresh;
            Economy.CoinsChanged -= OnCoins;
        }

        private void Start()
        {
            SortSiblings();
            EnsurePanel(transform.parent);
        }

        // ------------------------------------------------------------------
        // Dựng phần nhìn
        // ------------------------------------------------------------------

        private void BuildLook()
        {
            var theme = UITheme.Current;
            var rt = (RectTransform)transform;
            rt.sizeDelta = new Vector2(TileSize, TileSize);

            // Ô kem nổi: dùng sprite nút nhựa (có bề dày ở cạnh dưới) tô màu kem.
            background.sprite = theme.button;
            background.type = Image.Type.Sliced;
            background.color = TileColor;

            // Bỏ chữ tên booster (icon đã đủ nhận ra; tên có trong popup giới thiệu và shop).
            foreach (var t in GetComponentsInChildren<TMP_Text>(true))
                if (t != badge) t.gameObject.SetActive(false);

            // Viền cam khi Búa bật: một ô to hơn nằm sau ô chính.
            _glow = NewImage("Glow", transform, theme.button, theme.primary);
            Stretch(_glow.rectTransform, -10f, -10f, -10f, -6f);
            _glow.transform.SetAsFirstSibling();
            _glow.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            // Ảnh nền của nút nằm trên chính object này, nên viền cần vẽ sau ô: đặt nền ô vào một ảnh con riêng.
            var face = NewImage("Face", transform, theme.button, TileColor);
            Stretch(face.rectTransform, 0f, 0f, 0f, 0f);
            face.transform.SetSiblingIndex(1);
            face.type = Image.Type.Sliced;
            background.color = Color.clear;   // nền gốc chỉ còn để nhận bấm
            background = face;
            _glow.gameObject.SetActive(false);

            // Icon booster ở giữa (chừa cạnh dưới cho bề dày của ô).
            _icon = NewImage("Icon", transform, theme.BoosterIcon(type), Color.white);
            _icon.preserveAspect = true;
            Stretch(_icon.rectTransform, 26f, 26f, 26f, 36f);

            // Badge: đưa xuống góc dưới phải, tròn.
            _badgeImage = badge.transform.parent.GetComponent<Image>();
            var brt = _badgeImage.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(-14f, 22f);
            brt.sizeDelta = new Vector2(BadgeSize, BadgeSize);
            _badgeImage.sprite = theme.circle;
            _badgeImage.type = Image.Type.Sliced;
            _badgeImage.transform.SetAsLastSibling();
            badge.fontSize = 38f;
            badge.enableAutoSizing = false;
            badge.alignment = TextAlignmentOptions.Center;
            if (!_badgeImage.TryGetComponent<Outline>(out var badgeOutline)) badgeOutline = _badgeImage.gameObject.AddComponent<Outline>();
            badgeOutline.effectColor = Color.white;
            badgeOutline.effectDistance = new Vector2(3f, -3f);

            // Ổ khoá + "Level X" khi chưa mở (ẩn sẵn).
            _lock = NewImage("Lock", transform, theme.lockIcon, Color.white);
            _lock.preserveAspect = true;
            var lrt = _lock.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.anchoredPosition = new Vector2(0f, 26f);
            lrt.sizeDelta = new Vector2(84f, 84f);
            _lock.gameObject.SetActive(false);

            _levelText = new GameObject("LevelText", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            _levelText.rectTransform.SetParent(transform, false);
            var trt = _levelText.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(0f, -44f);
            trt.sizeDelta = new Vector2(TileSize + 20f, 50f);
            _levelText.font = badge.font;
            _levelText.fontSharedMaterial = badge.fontSharedMaterial;
            _levelText.fontSize = 38f;
            _levelText.fontStyle = FontStyles.Bold;
            _levelText.alignment = TextAlignmentOptions.Center;
            _levelText.color = Color.white;
            _levelText.outlineColor = theme.textOutline;
            _levelText.outlineWidth = 0.25f;
            _levelText.raycastTarget = false;
            _levelText.gameObject.SetActive(false);

            // Hàng ô: canh giữa, khoảng cách đều.
            if (transform.parent != null && transform.parent.TryGetComponent<HorizontalLayoutGroup>(out var row))
            {
                row.spacing = Spacing;
                row.childAlignment = TextAnchor.MiddleCenter;
            }
        }

        /// <summary>
        /// Khay gỗ phía sau hàng nút: tạo một lần (nút nào gọi trước thì tạo), nằm ngay sau thanh trong cùng cha.
        /// Gồm viền gỗ đậm, mặt gỗ sáng và một vệt sáng mảnh phía trên cho có khối.
        /// </summary>
        private static void EnsurePanel(Transform bar)
        {
            if (bar == null || bar.parent == null) return;
            if (bar.parent.Find("BoosterPanel") != null) return;
            var theme = UITheme.Current;
            var barRt = (RectTransform)bar;

            int tiles = bar.GetComponentsInChildren<BoosterButtonUI>(true).Length;
            float width = tiles * TileSize + (tiles - 1) * Spacing + PanelPadX * 2f;
            barRt.sizeDelta = new Vector2(width - PanelPadX * 2f, TileSize);

            var edge = NewImage("BoosterPanel", bar.parent, theme.round, WoodEdge);
            var ert = edge.rectTransform;
            ert.anchorMin = barRt.anchorMin;
            ert.anchorMax = barRt.anchorMax;
            ert.pivot = new Vector2(0.5f, 0.5f);
            ert.anchoredPosition = barRt.anchoredPosition + new Vector2(0f, -4f);
            ert.sizeDelta = new Vector2(width, PanelHeight);
            edge.type = Image.Type.Sliced;
            edge.transform.SetSiblingIndex(bar.GetSiblingIndex());   // ngay sau thanh (vẽ trước)

            var face = NewImage("Face", edge.transform, theme.round, WoodFace);
            face.type = Image.Type.Sliced;
            Stretch(face.rectTransform, 8f, 8f, 14f, 8f);

            var stripe = NewImage("Stripe", face.transform, theme.round, WoodStripe);
            stripe.type = Image.Type.Sliced;
            var srt = stripe.rectTransform;
            srt.anchorMin = new Vector2(0f, 1f);
            srt.anchorMax = new Vector2(1f, 1f);
            srt.pivot = new Vector2(0.5f, 1f);
            srt.offsetMin = new Vector2(26f, -22f);
            srt.offsetMax = new Vector2(-26f, -10f);
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.rectTransform.SetParent(parent, false);
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Kéo giãn theo cha, cách các cạnh trái / phải / trên / dưới (số âm = to hơn cha).</summary>
        private static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        // ------------------------------------------------------------------
        // Hành vi
        // ------------------------------------------------------------------

        /// <summary>
        /// Xếp các nút booster trong thanh theo level mở khoá tăng dần, trái sang phải
        /// (đổi ShopCatalog.boosterUnlockLevel thì thứ tự tự đi theo). Nút nào gọi cũng ra cùng kết quả.
        /// </summary>
        private void SortSiblings()
        {
            var parent = transform.parent;
            if (parent == null) return;
            var buttons = new System.Collections.Generic.List<BoosterButtonUI>(parent.GetComponentsInChildren<BoosterButtonUI>(true));
            buttons.Sort((a, b) =>
            {
                int byLevel = a.controller.Catalog.UnlockLevel(a.type).CompareTo(b.controller.Catalog.UnlockLevel(b.type));
                return byLevel != 0 ? byLevel : ((int)a.type).CompareTo((int)b.type);
            });
            for (int i = 0; i < buttons.Count; i++) buttons[i].transform.SetSiblingIndex(i);
        }

        private void OnCoins(int _) => Refresh();

        private void OnClick()
        {
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;
            if (IsLocked)
            {
                gameUI.ShowToast($"Mở ở Level {controller.Catalog.UnlockLevel(type)}");
                UITween.Punch(transform, 0.1f, 0.25f);
                return;
            }
            bool buying = Economy.GetBoosters(type) <= 0;
            string error = controller.TryUse(type);
            if (error != null) gameUI.ShowToast(error);
            else if (type == BoosterType.Hammer && controller.HammerArmed) gameUI.ShowToast("Chạm vào khối muốn phá");
            else if (buying) gameUI.ShowToast($"Đã mua {ShopCatalog.BoosterName(type)}: -{controller.UnitPrice(type)} xu");
            Refresh();
        }

        private void Refresh()
        {
            var theme = UITheme.Current;
            bool locked = IsLocked;
            background.gameObject.SetActive(!locked);
            _icon.gameObject.SetActive(!locked);
            _badgeImage.gameObject.SetActive(!locked);
            _lock.gameObject.SetActive(locked);
            _levelText.gameObject.SetActive(locked);
            if (locked)
            {
                _levelText.text = $"Level {controller.Catalog.UnlockLevel(type)}";
                _glow.gameObject.SetActive(false);
                button.interactable = true;   // vẫn bấm được để báo "Mở ở Level X"
                return;
            }

            int count = Economy.GetBoosters(type);
            if (count > 0)
            {
                badge.text = count.ToString();
                badge.fontSize = 38f;
                _badgeImage.color = theme.badge;
            }
            else
            {
                badge.text = "+";
                badge.fontSize = 52f;
                _badgeImage.color = theme.success;
            }
            // Số lượng đổi (vừa dùng / vừa mua) thì badge giật nhẹ. _lastCount = -1 nghĩa là lần đầu, không giật.
            if (_lastCount >= 0 && count != _lastCount) UITween.Punch(_badgeImage.transform, 0.3f, 0.3f);
            _lastCount = count;

            bool active = type == BoosterType.Hammer && controller.HammerArmed;
            _glow.gameObject.SetActive(active);
            bool usable = active || controller.CanUse(type);
            button.interactable = usable;
            // Không dùng được lúc này (vd khay trống với Chổi) thì icon nhạt đi một chút.
            _icon.color = usable ? Color.white : new Color(1f, 1f, 1f, 0.45f);
        }

        // CanUse phụ thuộc vào trạng thái bàn chơi (khay, hộp), nên kiểm tra lại định kỳ cho nhẹ.
        private float _nextCheck;
        private void Update()
        {
            if (Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 0.25f;
            Refresh();
        }
    }
}
