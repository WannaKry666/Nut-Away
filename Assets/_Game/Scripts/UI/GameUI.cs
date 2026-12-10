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

        private void Awake()
        {
            winPanel.SetActive(false);
            losePanel.SetActive(false);
            toast.alpha = 0f;
            if (dragHint != null) dragHint.SetActive(false);
        }

        public void SetLevel(int levelNumber) => levelText.text = $"Level {levelNumber}";
        public void SetTitle(string text) => levelText.text = text;

        public void ShowWin(int reward)
        {
            winRewardText.text = $"+{reward} xu";
            PopupAnimator.Show(winPanel);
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
