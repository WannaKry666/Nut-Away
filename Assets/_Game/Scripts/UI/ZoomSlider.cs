using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Thanh zoom dọc ở góc dưới trái màn chơi: viên thuốc dài mỏng, dấu + ở đầu trên, − ở đầu dưới,
    /// phần đã zoom tô đậm từ dưới lên tới núm tròn. Kéo lên = phóng to (camera lại gần), kéo xuống = thu nhỏ.
    /// Gắn cùng object với Slider (hướng Bottom To Top, giá trị 0..1).
    ///
    /// Hai chiều đồng bộ:
    ///   - Người chơi kéo thanh → đặt <see cref="ObjectRotator.Zoom01"/>.
    ///   - Zoom bằng chụm 2 ngón / lăn chuột → thanh tự chạy theo (trừ lúc đang kéo thanh).
    /// Hết lượt chơi (thắng/thua) thì thanh xám lại và không kéo được.
    /// </summary>
    [RequireComponent(typeof(Slider))]
    public class ZoomSlider : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private ObjectRotator rotator;

        [Header("Phần cần tô màu")]
        [SerializeField] private Graphic track;          // thân viên thuốc
        [SerializeField] private Graphic fill;           // phần đã zoom
        [SerializeField] private Graphic[] accents;      // núm kéo, dấu + và −

        [Header("Màu khi dùng được")]
        [SerializeField] private Color trackColor = new Color(0.85f, 0.91f, 0.98f);
        [SerializeField] private Color fillColor = new Color(0.47f, 0.65f, 0.9f);
        [SerializeField] private Color accentColor = new Color(0.18f, 0.44f, 0.82f);

        [Header("Màu khi khoá (xám)")]
        [SerializeField] private Color disabledTrack = new Color(0.88f, 0.88f, 0.88f);
        [SerializeField] private Color disabledAccent = new Color(0.62f, 0.62f, 0.62f);

        private Slider _slider;
        private bool _dragging;
        private bool? _enabledShown;

        private void Awake()
        {
            _slider = GetComponent<Slider>();
            _slider.minValue = 0f;
            _slider.maxValue = 1f;
            _slider.wholeNumbers = false;
            _slider.transition = Selectable.Transition.None;   // màu do script này quyết định
            if (rotator == null) rotator = FindAnyObjectByType<ObjectRotator>();
            _slider.onValueChanged.AddListener(v => { if (rotator != null) rotator.Zoom01 = v; });
        }

        // Slider cũng nhận 2 sự kiện này (cùng object), ở đây chỉ để biết đang kéo hay không.
        public void OnPointerDown(PointerEventData e) => _dragging = true;
        public void OnPointerUp(PointerEventData e) => _dragging = false;

        private void LateUpdate()
        {
            var gm = GameManager.Instance;
            bool usable = rotator != null && (gm == null || gm.State == GameState.Playing);
            if (_enabledShown != usable) Paint(usable);
            if (!usable) _dragging = false;

            if (rotator == null || _dragging) return;
            _slider.SetValueWithoutNotify(rotator.Zoom01);
        }

        private void Paint(bool usable)
        {
            _enabledShown = usable;
            _slider.interactable = usable;
            if (track != null) track.color = usable ? trackColor : disabledTrack;
            if (fill != null) fill.color = usable ? fillColor : disabledTrack;
            if (accents != null)
                foreach (var g in accents)
                    if (g != null) g.color = usable ? accentColor : disabledAccent;
        }
    }
}
