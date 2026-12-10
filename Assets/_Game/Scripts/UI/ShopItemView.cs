using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Một dòng trong danh sách shop (prefab ShopItemView). ShopUI tạo ra nhiều bản, mỗi bản gắn với một ShopItem.
    /// </summary>
    public class ShopItemView : MonoBehaviour
    {
        [SerializeField] private Image swatch;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text description;
        [SerializeField] private Button actionButton;
        [SerializeField] private TMP_Text actionLabel;
        [SerializeField] private Image actionBackground;

        [Tooltip("Hàng icon booster của combo (có HorizontalLayoutGroup). Để trống thì liệt kê booster bằng chữ.")]
        [SerializeField] private RectTransform boosterRow;
        [SerializeField] private float boosterIconSize = 72f;

        private ShopItem _item;
        private ShopUI _shop;

        public void Bind(ShopItem item, ShopUI shop)
        {
            _item = item;
            _shop = shop;
            swatch.color = item.previewColor;
            title.text = item.displayName;
            BuildBoosterRow();
            actionButton.onClick.RemoveAllListeners();
            actionButton.onClick.AddListener(OnAction);
            Refresh();
        }

        public void Refresh()
        {
            if (_item == null) return;

            // Gói nạp (xu / combo booster): mua bằng tiền thật, luôn bấm được.
            if (_item.IsRealMoney)
            {
                // Nhãn nổi bật để ở dòng mô tả (để trên tiêu đề thì tiêu đề dài bị xuống dòng, đè lên mô tả).
                string badge = string.IsNullOrEmpty(_item.badge) ? "" : $"<color=#E8542F><b>{_item.badge}</b></color> · ";
                bool icons = boosterRow != null && _item.boosters != null && _item.boosters.Length > 0;
                // Có hàng icon thì booster đã hiện bằng icon, dòng mô tả chỉ còn nhãn và số xu
                // (combo: "+500 xu" vì xu là quà kèm; gói xu: "500 xu").
                string coins = _item.coins <= 0 ? ""
                    : _item.type == ShopItemType.BoosterCombo ? $"+{_item.coins} xu" : $"{_item.coins} xu";
                string reward = icons ? coins : _item.RewardSummary();
                description.text = (badge + reward).TrimEnd(' ', '·');
                SetAction(_item.RealPriceLabel, UITheme.Current.primary, true);
                return;
            }

            description.text = _item.description;
            if (!Economy.Owns(_item))
                SetAction($"Mua {_item.price} xu", UITheme.Current.primary, Economy.Coins >= _item.price);
            else if (_shop.IsEquipped(_item))
                SetAction("Đang dùng", UITheme.Current.neutral, false);
            else
                SetAction("Dùng", UITheme.Current.success, true);
        }

        /// <summary>Vẽ mỗi booster của gói nạp (combo, quà kèm gói xu) thành một icon kèm số lượng ("x3") ở góc dưới phải.</summary>
        private void BuildBoosterRow()
        {
            if (boosterRow == null) return;
            foreach (Transform c in boosterRow) Destroy(c.gameObject);
            bool show = _item.IsRealMoney && _item.boosters != null && _item.boosters.Length > 0;
            boosterRow.gameObject.SetActive(show);
            if (!show) return;

            foreach (var b in _item.boosters)
            {
                if (b.amount <= 0) continue;
                var icon = new GameObject(b.booster.ToString(), typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                icon.transform.SetParent(boosterRow, false);
                var img = icon.GetComponent<Image>();
                img.sprite = UITheme.Current.BoosterIcon(b.booster);
                img.preserveAspect = true;
                img.raycastTarget = false;
                var le = icon.GetComponent<LayoutElement>();
                le.preferredWidth = le.preferredHeight = boosterIconSize;

                var count = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
                count.transform.SetParent(icon.transform, false);
                var rt = (RectTransform)count.transform;
                rt.anchorMin = new Vector2(0.4f, -0.1f);
                rt.anchorMax = new Vector2(1.3f, 0.4f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var t = count.GetComponent<TextMeshProUGUI>();
                t.font = title.font;
                t.fontSharedMaterial = title.fontSharedMaterial;
                t.text = $"x{b.amount}";
                t.fontSize = Mathf.Max(22f, boosterIconSize * 0.38f);   // icon nhỏ (ô gói xu) vẫn đọc được số
                t.color = title.color;
                t.alignment = TextAlignmentOptions.BottomRight;
                t.raycastTarget = false;
            }
        }

        private void SetAction(string label, Color color, bool interactable)
        {
            actionLabel.text = label;
            // Không bấm được (thiếu xu / đang dùng) thì tô xám thay vì để Button pha mờ màu cam thành màu đục.
            actionBackground.color = interactable ? color : UITheme.Current.neutral;
            actionButton.interactable = interactable;
        }

        private void OnAction() => _shop.OnItemAction(_item);
    }
}
