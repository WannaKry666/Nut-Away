using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Phần "nhìn" của Hộp đồ nghề (booster Chổi; trong code vẫn gọi là Basket). Dữ liệu ô nào chứa ốc nào vẫn do <see cref="HoldingTray"/> trên cùng object giữ,
    /// nên nó hoạt động y như khay chờ: ốc trong hộp đồ nghề tự bay vào hộp cùng màu khi hộp đó mở.
    ///
    /// Hộp đồ nghề nhỏ cỡ một icon, nằm sát mép phải ngay dưới khay chờ (độ cao đặt trong scene, vị trí ngang căn theo viewport).
    /// Ốc bay vào nhỏ lại theo kích thước ô đích (Screw.FlyRoutine).
    ///
    /// Hình hộp đồ nghề được dựng bằng code lúc chạy (<see cref="ToolboxMesh"/>), nghiêng về phía camera để thấy lòng hộp.
    /// 7 ô chứa ốc xếp thành đống (4 dưới, 3 trên, mỗi ô lệch và nghiêng một chút) nên ốc trông như bị đổ vào;
    /// lỗ tròn của ô bị ẩn để chỉ thấy ốc nằm trong hộp.
    ///
    /// Cấu trúc:
    ///   Basket (HoldingTray + BasketView)
    ///     └ Visual        (tạo lúc chạy: thân, lòng, vành, vách đầu, tay cầm, nhãn)
    ///     └ TraySlot0..6  (ô chứa ốc, prefab TraySlot)
    /// </summary>
    [RequireComponent(typeof(HoldingTray))]
    public class BasketView : MonoBehaviour
    {
        [Tooltip("Thời gian bật ra / thu lại (giây).")]
        [SerializeField] private float popTime = 0.25f;

        [Tooltip("Material Lit dùng chung cho các phần của hộp (màu tô bằng MaterialPropertyBlock).")]
        [SerializeField] private Material material;

        [Tooltip("Nghiêng hộp về phía camera (độ) để thấy lòng hộp và ốc bên trong.")]
        [SerializeField] private float tilt = 12f;

        [Tooltip("Tâm hộp đồ nghề theo chiều ngang màn hình (viewport: 0 = mép trái, 1 = mép phải). Chiều cao giữ như đặt trong scene (ngay dưới khay).")]
        [SerializeField, Range(0f, 1f)] private float viewportX = 0.88f;

        [Tooltip("Khoảng hở giữa nhãn đếm ốc và mép trái hộp (đơn vị canvas).")]
        [SerializeField] private float labelGap = 6f;

        private HoldingTray _basket;
        private Vector3 _fullScale;
        private float _shown;            // 0 = ẩn hẳn, 1 = hiện đủ
        private Vector2Int _screenSize;  // kích thước màn hình lúc căn vị trí lần trước

        // Nhãn đếm ốc "3/7" bên trái hộp (tạo lúc chạy trên Canvas của GameUI).
        private RectTransform _canvasRect;
        private RectTransform _label;
        private TMP_Text _labelText;
        private int _shownCount = -1;    // số đang hiện trên nhãn (-1 = chưa cập nhật lần nào)
        private float _punch;            // 1 → 0: nảy nhẹ khi số thay đổi
        private Renderer[] _visualParts; // các phần thân hộp (để tính mép trái trên màn hình)

        /// <summary>Góc nghiêng (dùng để tính chỗ đặt các ô khi dựng scene).</summary>
        public float Tilt => tilt;

        private void Awake()
        {
            _basket = GetComponent<HoldingTray>();
            _fullScale = transform.localScale;
            transform.localScale = Vector3.zero;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            // Xoay quanh trục X một góc âm: miệng hộp ngả về phía camera (camera nhìn theo +Z).
            visual.localRotation = Quaternion.Euler(-tilt, 0f, 0f);
            ToolboxMesh.Build(visual, material);
            _visualParts = visual.GetComponentsInChildren<Renderer>();
        }

        private void Start()
        {
            Place();
            BuildLabel();
        }

        /// <summary>
        /// Dựng nhãn đếm ốc: viên thuốc nền tối + chữ trắng có viền, cùng kiểu với các nhãn HUD khác.
        /// Nằm dưới cùng Canvas để popup / hướng dẫn luôn che được nó.
        /// </summary>
        private void BuildLabel()
        {
            var ui = FindAnyObjectByType<GameUI>();
            if (ui == null) return;
            var canvas = ui.GetComponentInParent<Canvas>().rootCanvas;
            _canvasRect = (RectTransform)canvas.transform;

            var theme = UITheme.Current;
            var pill = UIBuild.Image(canvas.transform, "BasketCount", theme.round, theme.pill, new Vector2(96f, 50f));
            _label = pill.rectTransform;
            _label.SetAsFirstSibling();
            _label.anchorMin = _label.anchorMax = new Vector2(0.5f, 0.5f);
            _label.pivot = new Vector2(1f, 0.5f);   // mép phải bám vào cạnh trái hộp
            _labelText = UIBuild.Text(_label, "Text", "", 34f, true, new Vector2(96f, 50f));
            _labelText.textWrappingMode = TextWrappingModes.NoWrap;
            _label.localScale = Vector3.zero;
        }

        /// <summary>Đặt nhãn sát mép trái hộp (tính theo khung hình của các phần hộp trên màn hình), cập nhật số và độ to.</summary>
        private void UpdateLabel()
        {
            if (_label == null) return;
            var cam = Camera.main;

            int count = _basket.Count, cap = _basket.Capacity;
            if (count != _shownCount)
            {
                if (_shownCount >= 0 && count > 0) _punch = 1f;
                _shownCount = count;
                _labelText.text = $"{count}/{cap}";
                // Đầy thì chữ đỏ: không quét thêm được nữa.
                _labelText.color = count >= cap ? UITheme.Current.danger : UITheme.Current.textLight;
            }

            if (_shown <= 0f || cam == null)
            {
                if (_label.localScale != Vector3.zero) _label.localScale = Vector3.zero;
                return;
            }

            // Mép trái hộp lúc hiện đủ: tâm hộp trừ nửa bề ngang thật (bounds của các phần hộp, chia cho độ phóng hiện tại).
            Vector3 center = transform.position;
            float halfWidth = 0.5f;
            var renderers = _visualParts;
            if (renderers != null && renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                float s = transform.localScale.x / Mathf.Max(0.0001f, _fullScale.x);
                center = b.center;
                halfWidth = b.extents.x / Mathf.Max(0.05f, s);
            }
            Vector3 screen = cam.WorldToScreenPoint(center - cam.transform.right * halfWidth);
            if (screen.z <= 0f) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out var local);
            _label.anchoredPosition = local + new Vector2(-labelGap, 0f);

            // Bật ra cùng nhịp với hộp, cộng thêm cú nảy khi số thay đổi.
            _punch = Mathf.MoveTowards(_punch, 0f, Time.deltaTime / 0.25f);
            float k = _shown >= 1f ? 1f : UITween.Evaluate(Ease.OutBack, _shown);
            _label.localScale = Vector3.one * (k * (1f + 0.25f * Mathf.Sin(_punch * Mathf.PI)));
        }

        private void OnDestroy()
        {
            if (_label != null) Destroy(_label.gameObject);
        }

        /// <summary>
        /// Căn hộp sát mép phải: giữ nguyên độ cao và khoảng cách tới camera, chỉ đổi vị trí ngang theo <see cref="viewportX"/>.
        /// Màn hình hẹp/rộng khác nhau vẫn nằm đúng mép. Hộp là con của CameraRig nên chỉ cần căn lại khi đổi kích thước màn hình.
        /// </summary>
        private void Place()
        {
            var cam = Camera.main;
            if (cam == null) return;
            _screenSize = new Vector2Int(Screen.width, Screen.height);
            Vector3 vp = cam.WorldToViewportPoint(transform.position);
            vp.x = viewportX;
            transform.position = cam.ViewportToWorldPoint(vp);
        }

        private void LateUpdate()
        {
            if (Screen.width != _screenSize.x || Screen.height != _screenSize.y) Place();

            // Ốc còn đang bay tới hộp cũng tính (HoldingTray giữ chỗ ngay lúc Reserve), nên hộp bật ra trước khi ốc tới.
            float target = _basket.Count > 0 ? 1f : 0f;
            UpdateLabel();
            if (Mathf.Approximately(_shown, target)) return;
            _shown = Mathf.MoveTowards(_shown, target, Time.deltaTime / popTime);
            // Bật ra hơi lố rồi về (OutBack) cho vui mắt; thu lại thì đơn giản.
            float k = target > 0f ? UITween.Evaluate(Ease.OutBack, _shown) : _shown;
            transform.localScale = _fullScale * k;
        }
    }
}
