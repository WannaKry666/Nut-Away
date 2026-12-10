using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Màn hình Shop: hai tab (Booster, Skin), mỗi tab là một danh sách cuộn (ScrollRect).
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
        private ShopItemType _tab = ShopItemType.Booster;
        private Coroutine _toastRoutine;

        public bool IsOpen => panel.activeSelf;

        private void Awake()
        {
            panel.SetActive(false);
            if (toast != null) toast.alpha = 0f;

            if (openButton != null) openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            if (dimButton != null) dimButton.onClick.AddListener(Close);
            boosterTab.onClick.AddListener(ShowBoosters);
            skinTab.onClick.AddListener(ShowSkins);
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
            ShowTab(_tab);
            if (inGame) GameManager.SetPaused(true);
        }

        public void Close()
        {
            PopupAnimator.Hide(panel);
            if (inGame) GameManager.SetPaused(false);
        }

        public void ShowBoosters() => ShowTab(ShopItemType.Booster);
        public void ShowSkins() => ShowTab(ShopItemType.Skin);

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

        private void ShowTab(ShopItemType tab)
        {
            _tab = tab;
            PaintTab(boosterTab, tab == ShopItemType.Booster);
            PaintTab(skinTab, tab == ShopItemType.Skin);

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
