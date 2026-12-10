using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Màn hình Shop: danh sách cuộn (ScrollRect) các gói nạp: combo booster ở trên, lưới gói xu ở dưới.
    /// Tab Skin (mua skin bằng xu) đang tắt; bật lại bằng <see cref="showSkinTab"/>.
    /// Các dòng được tạo lúc chạy từ ShopCatalog, nên thêm món hàng mới chỉ cần tạo thêm ShopItem asset.
    ///
    /// Dùng chung cho màn Home và màn chơi (prefab ShopPopup), giống SettingsPopup:
    /// script nằm trên object LUÔN bật, phần hiển thị là <see cref="panel"/>.
    /// Các nút được nối bằng code trong Awake; nút mở (icon Shop trên HUD) do scene gán vào <see cref="openButton"/>.
    /// </summary>
    public class ShopUI : MonoBehaviour
    {
        [SerializeField] private ShopCatalog catalog;
        public ShopCatalog Catalog => catalog;
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform listContent;   // Content của ScrollRect (có VerticalLayoutGroup)
        [SerializeField] private ShopItemView itemPrefab;

        [Tooltip("Tắt: shop chỉ bán gói nạp, ẩn cả hai nút tab. Bật: hiện tab Nạp và tab Skin.")]
        [SerializeField] private bool showSkinTab;

        [Header("Tab Nạp")]
        [Tooltip("Dòng combo: chiếm cả hàng, nội dung căn giữa.")]
        [SerializeField] private ShopItemView comboPrefab;
        [Tooltip("Ô gói xu trong lưới.")]
        [SerializeField] private ShopItemView coinTilePrefab;
        [SerializeField, Min(1)] private int coinGridColumns = 3;
        [SerializeField] private float coinTileHeight = 330f;
        [SerializeField] private float coinGridSpacing = 20f;
        [SerializeField] private Button boosterTab;
        [SerializeField] private Button skinTab;

        [Tooltip("Bật ở màn chơi: mở Shop thì tạm dừng game.")]
        [SerializeField] private bool inGame;

        [Header("Nút")]
        [SerializeField] private Button openButton;    // icon Shop ở góc trên HUD
        [SerializeField] private Button closeButton;
        [SerializeField] private Button dimButton;     // bấm ra ngoài thẻ cũng đóng (có thể để trống)

        [Header("Thông báo trong Shop")]
        [SerializeField] private CanvasGroup toast;
        [SerializeField] private TMP_Text toastText;

        private readonly List<ShopItemView> _views = new List<ShopItemView>();
        private readonly List<GameObject> _spawned = new List<GameObject>();   // con trực tiếp của listContent (dòng, lưới)
        private bool _topUpTab = true;   // true: tab Nạp (gói xu, combo booster). false: tab Skin.
        private Coroutine _toastRoutine;

        public bool IsOpen => panel.activeSelf;

        private void Awake()
        {
            panel.SetActive(false);
            if (toast != null) toast.alpha = 0f;

            if (openButton != null) openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            if (dimButton != null) dimButton.onClick.AddListener(Close);
            boosterTab.onClick.AddListener(ShowTopUps);
            skinTab.onClick.AddListener(ShowSkins);
            boosterTab.gameObject.SetActive(showSkinTab);
            skinTab.gameObject.SetActive(showSkinTab);
        }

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

        public void Open()
        {
            PopupAnimator.Show(panel);   // bật panel ngay, hiệu ứng chạy sau
            ShowTab(_topUpTab);
            if (inGame) GameManager.SetPaused(true);
        }

        public void Close()
        {
            PopupAnimator.Hide(panel);
            if (inGame) GameManager.SetPaused(false);
        }

        public void ShowTopUps() => ShowTab(true);
        public void ShowSkins() => ShowTab(false);

        /// <summary>Dòng thông báo ngắn trong Shop. Dùng thời gian thật vì game có thể đang tạm dừng.</summary>
        private void ShowToast(string message)
        {
            if (toast == null) return;
            toastText.text = message;
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastRoutine());
        }

        private IEnumerator ToastRoutine()
        {
            toast.alpha = 1f;
            yield return new WaitForSecondsRealtime(1.2f);
            for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                toast.alpha = 1f - t / 0.4f;
                yield return null;
            }
            toast.alpha = 0f;
        }

        private void ShowTab(bool topUp)
        {
            if (!showSkinTab) topUp = true;
            _topUpTab = topUp;
            if (showSkinTab)
            {
                PaintTab(boosterTab, topUp);
                PaintTab(skinTab, !topUp);
            }

            // Xoá các dòng cũ rồi tạo lại.
            foreach (var go in _spawned) Destroy(go);
            _spawned.Clear();
            _views.Clear();

            if (topUp) BuildTopUpTab();
            else
                foreach (var item in catalog.Skins.OrderBy(s => s.skinTarget))
                    Spawn(itemPrefab, item, listContent);
        }

        /// <summary>
        /// Tab Nạp: mỗi combo chiếm một hàng (nội dung căn giữa), bên dưới là lưới gói xu 3 cột.
        /// Thiếu prefab mới thì dùng prefab dòng thường.
        /// </summary>
        private void BuildTopUpTab()
        {
            foreach (var combo in catalog.TopUps.Where(i => i.type == ShopItemType.BoosterCombo))
                Spawn(comboPrefab != null ? comboPrefab : itemPrefab, combo, listContent);

            var packs = catalog.TopUps.Where(i => i.type == ShopItemType.CoinPack).ToList();
            if (packs.Count == 0) return;

            if (coinTilePrefab == null)
            {
                foreach (var p in packs) Spawn(itemPrefab, p, listContent);
                return;
            }

            // Lưới tạo bằng code: GridLayoutGroup báo chiều cao ưu tiên cho VerticalLayoutGroup của Content.
            var grid = new GameObject("CoinGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            grid.transform.SetParent(listContent, false);
            _spawned.Add(grid);
            var g = grid.GetComponent<GridLayoutGroup>();
            float width = listContent.rect.width > 0 ? listContent.rect.width : 880f;
            float cellW = (width - coinGridSpacing * (coinGridColumns - 1)) / coinGridColumns;
            g.cellSize = new Vector2(cellW, coinTileHeight);
            g.spacing = new Vector2(coinGridSpacing, coinGridSpacing);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = coinGridColumns;
            g.childAlignment = TextAnchor.UpperCenter;

            foreach (var p in packs) Spawn(coinTilePrefab, p, grid.transform, false);
        }

        private void Spawn(ShopItemView prefab, ShopItem item, Transform parent, bool track = true)
        {
            var view = Instantiate(prefab, parent);
            view.Bind(item, this);
            _views.Add(view);
            if (track) _spawned.Add(view.gameObject);
        }

        /// <summary>Tab đang mở: màu cam và to hơn một chút. Tab còn lại: xám, kích thước thường.</summary>
        private static void PaintTab(Button tab, bool active)
        {
            tab.image.color = active ? UITheme.Current.primary : UITheme.Current.neutral;
            // Dùng tween (không gán thẳng): tween mới huỷ hiệu ứng "bật lại" của ButtonPress đang chạy trên nút,
            // nếu gán thẳng thì ButtonPress sẽ kéo scale về giá trị cũ ngay sau đó.
            UITween.Scale(tab.transform, Vector3.one * (active ? 1.08f : 1f), 0.2f, Ease.OutBack);
        }

        private void RefreshAll()
        {
            foreach (var v in _views) v.Refresh();
        }

        public bool IsEquipped(ShopItem item) => catalog.EquippedSkin(item.skinTarget) == item;

        /// <summary>Dòng trong shop gọi khi bấm nút Mua/Dùng.</summary>
        public void OnItemAction(ShopItem item)
        {
            if (item.IsRealMoney)
            {
                PaymentService.Purchase(item, ok =>
                    ShowToast(ok ? $"Nạp thành công: {item.RewardSummary()}" : "Thanh toán không thành công"));
                return;
            }

            if (item.type == ShopItemType.Skin && Economy.Owns(item))
            {
                Economy.Equip(item);
                ShowToast($"Đã dùng {item.displayName}");
                return;
            }

            if (Economy.TryBuy(item))
            {
                ShowToast($"Đã mua {item.displayName}");
                if (item.type == ShopItemType.Skin) Economy.Equip(item);   // mua skin xong thì dùng luôn
            }
            else
            {
                ShowToast("Không đủ xu");
            }
        }
    }
}
