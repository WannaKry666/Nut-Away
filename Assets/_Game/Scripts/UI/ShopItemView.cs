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

        private static readonly Color BuyColor = new Color(0.98f, 0.55f, 0.18f);
        private static readonly Color UseColor = new Color(0.30f, 0.72f, 0.36f);
        private static readonly Color DoneColor = new Color(0.35f, 0.38f, 0.48f);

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
                description.text = $"{_item.description}\nĐang có: {Economy.GetBoosters(_item.booster)}";
                SetAction($"Mua {_item.price} xu", BuyColor, Economy.Coins >= _item.price);
                return;
            }

            description.text = _item.description;
            if (!Economy.Owns(_item))
                SetAction($"Mua {_item.price} xu", BuyColor, Economy.Coins >= _item.price);
            else if (_shop.IsEquipped(_item))
                SetAction("Đang dùng", DoneColor, false);
            else
                SetAction("Dùng", UseColor, true);
        }

        private void SetAction(string label, Color color, bool interactable)
        {
            actionLabel.text = label;
            actionBackground.color = color;
            actionButton.interactable = interactable;
        }

        private void OnAction() => _shop.OnItemAction(_item);
    }
}
