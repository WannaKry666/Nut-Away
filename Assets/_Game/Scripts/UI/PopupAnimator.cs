using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Hiệu ứng mở / đóng popup: nền tối mờ dần hiện lên, thẻ (con tên "Card") bật từ nhỏ ra to.
    /// Đóng thì làm ngược lại, xong mới tắt object.
    ///
    /// Dùng qua hai hàm tĩnh <see cref="Show"/> và <see cref="Hide"/> thay cho panel.SetActive(true/false).
    /// Component tự được thêm vào panel lần đầu gọi, nên không cần gắn tay trong scene hay prefab.
    ///
    /// CanvasGroup điều khiển độ mờ của cả panel và mọi con của nó cùng lúc, và có thể tắt nhận chạm
    /// (blocksRaycasts) để người chơi không bấm nhầm nút trong lúc popup đang thu lại.
    /// </summary>
    public class PopupAnimator : MonoBehaviour
    {
        private const float ShowTime = 0.32f;
        private const float HideTime = 0.16f;

        private CanvasGroup _group;
        private Transform _card;

        public static void Show(GameObject panel) => Get(panel).ShowNow();
        public static void Hide(GameObject panel) => Get(panel).HideNow();

        private static PopupAnimator Get(GameObject panel)
        {
            var a = panel.GetComponent<PopupAnimator>();
            if (a == null) a = panel.AddComponent<PopupAnimator>();
            a.Init();
            return a;
        }

        private void Init()
        {
            if (_group != null) return;
            _group = GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _card = transform.Find("Card");
        }

        private void ShowNow()
        {
            gameObject.SetActive(true);
            _group.alpha = 0f;
            _group.blocksRaycasts = true;
            UITween.Fade(_group, 1f, ShowTime * 0.6f, Ease.OutQuad);
            if (_card != null)
            {
                _card.localScale = Vector3.one * 0.7f;
                UITween.Scale(_card, Vector3.one, ShowTime, Ease.OutBack);
            }
        }

        private void HideNow()
        {
            if (!gameObject.activeSelf) return;
            _group.blocksRaycasts = false;   // đang thu lại thì không nhận chạm nữa
            UITween.Fade(_group, 0f, HideTime, Ease.InQuad, () =>
            {
                gameObject.SetActive(false);
                _group.alpha = 1f;
                _group.blocksRaycasts = true;
                if (_card != null)
                {
                    UITween.Kill(_card);   // tween thu nhỏ có thể chưa kết thúc: huỷ trước rồi mới đặt lại
                    _card.localScale = Vector3.one;
                }
            });
            if (_card != null) UITween.Scale(_card, Vector3.one * 0.85f, HideTime, Ease.InBack);
        }
    }
}
