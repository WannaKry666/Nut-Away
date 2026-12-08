using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Màn hình Shop: hai tab (Booster, Skin), mỗi tab là một danh sách cuộn (ScrollRect).
    /// Các dòng được tạo lúc chạy từ ShopCatalog, nên thêm món hàng mới chỉ cần tạo thêm ShopItem asset.
    /// </summary>
    public class ShopUI : MonoBehaviour
    {
        [SerializeField] private ShopCatalog catalog;
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform listContent;   // Content của ScrollRect (có VerticalLayoutGroup)
        [SerializeField] private ShopItemView itemPrefab;
        [SerializeField] private Button boosterTab;
        [SerializeField] private Button skinTab;
        [SerializeField] private GameUI gameUI;

        private readonly List<ShopItemView> _views = new List<ShopItemView>();
        private ShopItemType _tab = ShopItemType.Booster;

        public bool IsOpen => panel.activeSelf;

        private void Awake() => panel.SetActive(false);

        private void OnEnable()
        {
            Economy.CoinsChanged += OnCoins;
            Economy.BoostersChanged += RefreshAll;
            Economy.ItemsChanged += RefreshAll;
        }

        private void OnDisable()
        {
            Economy.CoinsChanged -= OnCoins;
            Economy.BoostersChanged -= RefreshAll;
            Economy.ItemsChanged -= RefreshAll;
        }

        private void OnCoins(int _) => RefreshAll();

        // ------- Các nút gọi những hàm public dưới đây (nối trong Inspector) -------
        public void Open()
        {
            panel.SetActive(true);
            ShowTab(_tab);
        }

        public void Close() => panel.SetActive(false);
        public void ShowBoosters() => ShowTab(ShopItemType.Booster);
        public void ShowSkins() => ShowTab(ShopItemType.Skin);

        private void ShowTab(ShopItemType tab)
        {
            _tab = tab;
            boosterTab.interactable = tab != ShopItemType.Booster;   // tab đang mở thì mờ đi
            skinTab.interactable = tab != ShopItemType.Skin;

            // Xoá các dòng cũ rồi tạo lại.
            foreach (var v in _views) Destroy(v.gameObject);
            _views.Clear();

            var items = tab == ShopItemType.Booster ? catalog.Boosters : catalog.Skins.OrderBy(s => s.skinTarget);
            foreach (var item in items)
            {
                var view = Instantiate(itemPrefab, listContent);
                view.Bind(item, this);
                _views.Add(view);
            }
        }

        private void RefreshAll()
        {
            foreach (var v in _views) v.Refresh();
        }

        public bool IsEquipped(ShopItem item) => catalog.EquippedSkin(item.skinTarget) == item;

        /// <summary>Dòng trong shop gọi khi bấm nút Mua/Dùng.</summary>
        public void OnItemAction(ShopItem item)
        {
            if (item.type == ShopItemType.Skin && Economy.Owns(item))
            {
                Economy.Equip(item);
                gameUI.ShowToast($"Đã dùng {item.displayName}");
                return;
            }

            if (Economy.TryBuy(item))
            {
                gameUI.ShowToast($"Đã mua {item.displayName}");
                if (item.type == ShopItemType.Skin) Economy.Equip(item);   // mua skin xong thì dùng luôn
            }
            else
            {
                gameUI.ShowToast("Không đủ xu");
            }
        }
    }
}
