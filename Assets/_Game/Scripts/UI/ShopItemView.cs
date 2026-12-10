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

        private ShopItem _item;
        private ShopUI _shop;

        public void Bind(ShopItem item, ShopUI shop)
        {
            _item = item;
            _shop = shop;
            swatch.color = item.previewColor;
            title.text = item.displayName;
            actionButton.onClick.RemoveAllListeners();
            actionButton.onClick.AddListener(OnAction);
            Refresh();
        }

        public void Refresh()
        {
            if (_item == null) return;

            if (_item.type == ShopItemType.Booster)
            {
                // Booster chưa mở khoá thì chưa cho mua (mua rồi cũng chưa dùng được).
                if (!_shop.Catalog.IsUnlocked(_item.booster))
                {
                    description.text = _item.description;
                    SetAction($"Mở ở Lv {_shop.Catalog.UnlockLevel(_item.booster)}", UITheme.Current.neutral, false);
                    swatch.color = Color.Lerp(_item.previewColor, UITheme.Current.neutral, 0.7f);
                    return;
                }
                swatch.color = _item.previewColor;
                description.text = $"{_item.description}\nĐang có: {Economy.GetBoosters(_item.booster)}";
                SetAction($"Mua {_item.price} xu", UITheme.Current.primary, Economy.Coins >= _item.price);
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
