using UnityEngine;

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

        private HoldingTray _basket;
        private Vector3 _fullScale;
        private float _shown;            // 0 = ẩn hẳn, 1 = hiện đủ
        private Vector2Int _screenSize;  // kích thước màn hình lúc căn vị trí lần trước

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
        }

        private void Start() => Place();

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
            if (Mathf.Approximately(_shown, target)) return;
            _shown = Mathf.MoveTowards(_shown, target, Time.deltaTime / popTime);
            // Bật ra hơi lố rồi về (OutBack) cho vui mắt; thu lại thì đơn giản.
            float k = target > 0f ? UITween.Evaluate(Ease.OutBack, _shown) : _shown;
            transform.localScale = _fullScale * k;
        }
    }
}
