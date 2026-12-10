using System.Collections;
using TMPro;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Hiện số xu. Tự cập nhật nhờ lắng nghe sự kiện Economy.CoinsChanged.
    /// Khi số đổi, con số chạy dần tới giá trị mới (count-up) rồi ô xu giật nhẹ (punch).
    /// </summary>
    public class CoinCounterUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;

        // Màn thắng cho xu bay về ô xu: giữ con số đứng yên tới khi đồng xu đầu tiên bay tới nơi.
        private static float holdUntil;

        /// <summary>Hoãn việc chạy số thêm <paramref name="seconds"/> giây (thời gian thực).</summary>
        public static void Hold(float seconds) => holdUntil = Time.unscaledTime + seconds;

        private int _shown;
        private Coroutine _count;

        // Đăng ký trong OnEnable, huỷ trong OnDisable: nếu quên huỷ, sự kiện static vẫn giữ tham chiếu tới
        // object đã bị xoá và gây lỗi khi được gọi.
        private void OnEnable()
        {
            Economy.CoinsChanged += Refresh;
            // Vừa hiện ra thì hiện ngay số hiện tại, không chạy số.
            _shown = Economy.Coins;
            SetText(_shown);
        }

        private void OnDisable()
        {
            Economy.CoinsChanged -= Refresh;
            _count = null;   // coroutine tự dừng khi object tắt
        }

        private void Refresh(int coins)
        {
            if (!isActiveAndEnabled) return;
            if (_count != null) StopCoroutine(_count);
            _count = StartCoroutine(CountTo(coins));
        }

        private IEnumerator CountTo(int target)
        {
            while (Time.unscaledTime < holdUntil) yield return null;

            int from = _shown;
            const float duration = 0.5f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                _shown = Mathf.RoundToInt(Mathf.Lerp(from, target, UITween.Evaluate(Ease.OutQuad, t / duration)));
                SetText(_shown);
                yield return null;
            }
            _shown = target;
            SetText(_shown);
            UITween.Punch(transform, 0.12f, 0.25f);
            _count = null;
        }

        // Chỉ hiện số: icon đồng xu nằm ngay bên trái (do Trang trí UI thêm vào).
        private void SetText(int coins) => text.text = coins.ToString();
    }
}
