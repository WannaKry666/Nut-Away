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
        private void SetText(int coins)
        {
            text.text = coins.ToString();
            Fit();
        }

        // ------------------------------------------------------------------
        // Số dài (10000 trở lên) không vừa ô: nới ô xu sang phải, nới hết mức thì thu nhỏ chữ
        // ------------------------------------------------------------------

        [Tooltip("Ô xu được nới rộng thêm tối đa bao nhiêu (đơn vị canvas) khi số quá dài.")]
        [SerializeField] private float maxGrow = 140f;

        [Tooltip("Khi nới, mép phải ô xu luôn cách chữ bên cạnh (vd. \"Level 20\") ít nhất chừng này.")]
        [SerializeField] private float neighbourGap = 32f;

        private RectTransform _rt, _textRt;
        private Vector2 _baseSize, _basePos;
        private float _baseLocalX, _baseTextWidth, _baseFont;
        private bool _canGrow;

        private void Awake()
        {
            // Ghi lại kích thước gốc (như đặt trong scene) để mỗi lần đổi số tính lại từ đầu.
            _rt = (RectTransform)transform;
            _textRt = text.rectTransform;
            _baseSize = _rt.sizeDelta;
            _basePos = _rt.anchoredPosition;
            _baseLocalX = _rt.localPosition.x;
            _baseTextWidth = _textRt.rect.width;
            _baseFont = text.fontSize;
            // Chỉ nới được khi ô xu neo vào một điểm (không bị kéo giãn theo chiều ngang).
            _canGrow = Mathf.Approximately(_rt.anchorMin.x, _rt.anchorMax.x);
        }

        private void Start() => StartCoroutine(FitNextFrame());

        /// <summary>Chữ bên cạnh (vd. "Level 20") được gán trong Start của script khác, nên đợi 1 khung hình rồi đo lại.</summary>
        private IEnumerator FitNextFrame()
        {
            yield return null;
            Fit();
        }

        /// <summary>
        /// Đo bề ngang chữ số ở cỡ chữ gốc. Thiếu chỗ thì nới ô xu sang phải (mép trái và icon đứng yên),
        /// tối đa <see cref="maxGrow"/> và không lấn tới chữ bên cạnh; vẫn thiếu thì thu nhỏ chữ cho vừa.
        /// Nhờ vậy số không bao giờ đè lên icon, còn ô xu không dính vào chữ khác trên thanh trên cùng.
        /// </summary>
        private void Fit()
        {
            if (_rt == null) return;
            text.enableAutoSizing = false;
            text.fontSize = _baseFont;
            const float padding = 24f;   // chừa khoảng thở giữa số và icon
            float need = text.GetPreferredValues(text.text, float.PositiveInfinity, float.PositiveInfinity).x + padding;

            float limit = _canGrow ? Mathf.Min(maxGrow, RoomBeforeNeighbour()) : 0f;
            float grow = Mathf.Clamp(need - _baseTextWidth, 0f, Mathf.Max(0f, limit));
            _rt.sizeDelta = new Vector2(_baseSize.x + grow, _baseSize.y);
            // Giữ mép trái cố định: tâm (pivot) dời sang phải theo phần nới thêm.
            _rt.anchoredPosition = new Vector2(_basePos.x + grow * _rt.pivot.x, _basePos.y);

            float room = _baseTextWidth + grow;
            if (need > room) text.fontSize = _baseFont * room / need;
        }

        /// <summary>
        /// Khoảng trống (đơn vị của cha) từ mép phải gốc của ô xu tới chữ gần nhất nằm cùng hàng bên phải,
        /// trừ đi <see cref="neighbourGap"/>. Đo theo phần chữ thật sự hiện ra (textBounds), không theo khung chữ,
        /// vì "Level 20" có khung rất rộng nhưng chữ chỉ nằm ở giữa.
        /// </summary>
        private float RoomBeforeNeighbour()
        {
            var parent = _rt.parent as RectTransform;
            if (parent == null) return maxGrow;
            float right = _baseLocalX + _baseSize.x * (1f - _rt.pivot.x);
            float top = _rt.localPosition.y + _baseSize.y * (1f - _rt.pivot.y);
            float bottom = _rt.localPosition.y - _baseSize.y * _rt.pivot.y;
            float room = maxGrow;

            foreach (Transform sibling in parent)
            {
                if (sibling == transform || !sibling.gameObject.activeInHierarchy) continue;
                foreach (var t in sibling.GetComponentsInChildren<TMPro.TMP_Text>())
                {
                    if (string.IsNullOrEmpty(t.text)) continue;
                    t.ForceMeshUpdate();
                    Bounds b = t.textBounds;
                    if (b.size.x <= 0f) continue;
                    Vector3 min = parent.InverseTransformPoint(t.transform.TransformPoint(b.min));
                    Vector3 max = parent.InverseTransformPoint(t.transform.TransformPoint(b.max));
                    bool sameRow = max.y > bottom && min.y < top;
                    if (!sameRow || min.x < right - 1f) continue;   // chỉ tính chữ nằm bên phải ô xu
                    room = Mathf.Min(room, min.x - neighbourGap - right);
                }
            }
            return room;
        }
    }
}
