using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Giao diện trong màn chơi: HUD (tên level, nút chơi lại), hai panel Thắng/Thua và dòng thông báo ngắn (toast).
    /// Script này chỉ bật/tắt và đổi chữ. Các nút được nối với GameManager ngay trong Inspector
    /// (mục OnClick của Button), nên không cần code AddListener.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private GameObject winPanel;
        [SerializeField] private TMP_Text winRewardText;
        [SerializeField] private GameObject losePanel;
        [SerializeField] private Button reviveButton;
        [SerializeField] private TMP_Text reviveLabel;
        [SerializeField] private CanvasGroup toast;
        [SerializeField] private TMP_Text toastText;
        [SerializeField] private GameObject dragHint;

        private Coroutine _toastRoutine;
        private Vector2 _toastPos;   // vị trí gốc của toast (điểm dừng khi trượt lên)

        private void Awake()
        {
            winPanel.SetActive(false);
            losePanel.SetActive(false);
            toast.alpha = 0f;
            _toastPos = ((RectTransform)toast.transform).anchoredPosition;
            if (dragHint != null) dragHint.SetActive(false);
        }

        public void SetLevel(int levelNumber) => levelText.text = $"Level {levelNumber}";
        public void SetTitle(string text) => levelText.text = text;

        /// <summary>
        /// Hiện popup thắng kèm màn ăn mừng. Gọi TRƯỚC khi cộng xu, để ô xu kịp "giữ" con số cũ
        /// tới khi đồng xu bay tới nơi rồi mới chạy số.
        /// </summary>
        public void ShowWin(int reward, int stars)
        {
            winRewardText.text = $"+{reward} xu";
            PopupAnimator.Show(winPanel);
            CoinCounterUI.Hold(Settings.Vfx ? WinCelebration.FirstCoinArrival : 0.5f);
            WinCelebration.Play(winPanel, stars, (RectTransform)winRewardText.transform);
        }

        /// <param name="reviveText">Chữ trên nút hồi sinh; null thì ẩn nút.</param>
        public void ShowLose(string reviveText)
        {
            reviveButton.gameObject.SetActive(reviveText != null);
            if (reviveText != null) reviveLabel.text = reviveText;
            PopupAnimator.Show(losePanel);
        }

        public void HideLose() => PopupAnimator.Hide(losePanel);

        /// <summary>Gợi ý "kéo để xoay" ở level đầu.</summary>
        public void ShowDragHint(bool show)
        {
            if (dragHint != null) dragHint.SetActive(show);
        }

        /// <summary>Hiện một dòng thông báo ngắn rồi mờ dần.</summary>
        public void ShowToast(string message)
        {
            toastText.text = message;
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastRoutine());
        }

        private IEnumerator ToastRoutine()
        {
            // Trượt lên từ thấp hơn 40 đơn vị, vừa trượt vừa hiện rõ dần.
            var rt = (RectTransform)toast.transform;
            rt.anchoredPosition = _toastPos + new Vector2(0f, -40f);
            toast.alpha = 0f;
            UITween.Move(rt, _toastPos, 0.25f, Ease.OutBack);
            UITween.Fade(toast, 1f, 0.15f);
            yield return new WaitForSecondsRealtime(0.15f);
            toast.alpha = 1f;
            // Dùng thời gian thực (unscaled): khi game tạm dừng (timeScale = 0) toast vẫn chạy và mờ đi bình thường.
            yield return new WaitForSecondsRealtime(1.2f);
            for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
            {
                toast.alpha = 1f - t / 0.4f;
                yield return null;
            }
            toast.alpha = 0f;
        }
    }
}
