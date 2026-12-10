using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Một nút booster trong màn chơi: hiện tên, số lượng còn lại (hoặc giá nếu đã hết),
    /// và sáng lên khi Búa đang bật.
    /// </summary>
    public class BoosterButtonUI : MonoBehaviour
    {
        [SerializeField] private BoosterType type;
        [SerializeField] private BoosterController controller;
        [SerializeField] private GameUI gameUI;
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text badge;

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
            string error = controller.TryUse(type);
            if (error != null) gameUI.ShowToast(error);
            else if (type == BoosterType.Hammer && controller.HammerArmed) gameUI.ShowToast("Chạm vào ốc bất kỳ để đập");
            Refresh();
        }

        private void Refresh()
        {
            int count = Economy.GetBoosters(type);
            badge.text = count > 0 ? count.ToString() : $"{controller.UnitPrice(type)} xu";
            bool active = type == BoosterType.Hammer && controller.HammerArmed;
            // Màu lấy từ theme: xanh dương bình thường, cam khi Búa đang bật.
            background.color = active ? UITheme.Current.primary : UITheme.Current.secondary;
            button.interactable = active || controller.CanUse(type);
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
