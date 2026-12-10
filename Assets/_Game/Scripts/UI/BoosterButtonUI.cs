using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Một nút booster trong màn chơi: hiện tên, số lượng còn lại (hoặc giá nếu đã hết),
    /// và sáng lên khi Búa đang bật.
    /// Chưa tới level mở khoá (ShopCatalog.boosterUnlockLevel) thì hiện ổ khoá, badge "Lv X", nút xám; bấm vào chỉ báo toast.
    /// </summary>
    public class BoosterButtonUI : MonoBehaviour
    {
        [SerializeField] private BoosterType type;
        [SerializeField] private BoosterController controller;
        [SerializeField] private GameUI gameUI;
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text badge;

        private int _lastCount = -1;
        private Image _lock;   // icon ổ khoá, tạo bằng code lần đầu cần

        public BoosterType Type => type;
        public bool IsLocked => !controller.Catalog.IsUnlocked(type);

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
            string error = controller.TryUse(type);
            if (error != null) gameUI.ShowToast(error);
            else if (type == BoosterType.Hammer && controller.HammerArmed) gameUI.ShowToast("Chạm vào ốc bất kỳ để đập");
            Refresh();
        }

        private void Refresh()
        {
            bool locked = IsLocked;
            SetLockIcon(locked);
            if (locked)
            {
                badge.text = $"Lv {controller.Catalog.UnlockLevel(type)}";
                background.color = UITheme.Current.neutral;
                button.interactable = true;   // vẫn bấm được để báo "Mở ở Level X"
                return;
            }

            int count = Economy.GetBoosters(type);
            badge.text = count > 0 ? count.ToString() : $"{controller.UnitPrice(type)} xu";
            // Số lượng đổi (vừa dùng / vừa mua) thì badge giật nhẹ. _lastCount = -1 nghĩa là lần đầu, không giật.
            if (_lastCount >= 0 && count != _lastCount) UITween.Punch(badge.transform.parent, 0.3f, 0.3f);
            _lastCount = count;
            bool active = type == BoosterType.Hammer && controller.HammerArmed;
            // Màu lấy từ theme: xanh dương bình thường, cam khi Búa đang bật.
            background.color = active ? UITheme.Current.primary : UITheme.Current.secondary;
            button.interactable = active || controller.CanUse(type);
        }

        /// <summary>Hiện/ẩn ổ khoá ở góc trên trái nút. Image được tạo bằng code ở lần đầu cần.</summary>
        private void SetLockIcon(bool on)
        {
            if (_lock == null)
            {
                if (!on) return;
                _lock = new GameObject("Lock", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                var rt = _lock.rectTransform;
                rt.SetParent(transform, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(18f, -14f);
                rt.sizeDelta = Vector2.one * 72f;
                rt.localRotation = Quaternion.Euler(0f, 0f, 12f);
                _lock.sprite = UITheme.Current.lockIcon;
                _lock.raycastTarget = false;
                _lock.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
            _lock.gameObject.SetActive(on);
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
