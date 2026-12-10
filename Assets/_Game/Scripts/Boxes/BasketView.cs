using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Phần "nhìn" của Giỏ (booster Chổi). Dữ liệu ô nào chứa ốc nào vẫn do <see cref="HoldingTray"/> trên cùng object giữ,
    /// nên Giỏ hoạt động y như khay chờ: ốc trong giỏ tự bay vào hộp cùng màu khi hộp đó mở.
    ///
    /// Script này chỉ lo hai việc:
    ///   1. Đặt Giỏ ở góc phải dưới màn hình (theo toạ độ viewport, nên màn hình dài/ngắn đều đúng chỗ).
    ///   2. Giỏ trống thì thu nhỏ biến mất; có ốc thì bật ra.
    ///
    /// Cấu trúc (dựng bằng menu/eval, nằm dưới CameraRig cạnh HoldingTray):
    ///   Basket (HoldingTray + BasketView)
    ///     └ Body          (thân giỏ)
    ///     └ TraySlot0..6  (ô chứa ốc, prefab TraySlot)
    /// </summary>
    [RequireComponent(typeof(HoldingTray))]
    public class BasketView : MonoBehaviour
    {
        [Tooltip("Tâm Giỏ theo toạ độ viewport (0,0 = góc trái dưới, 1,1 = góc phải trên).")]
        [SerializeField] private Vector2 viewport = new Vector2(0.8f, 0.2f);

        [Tooltip("Thời gian bật ra / thu lại (giây).")]
        [SerializeField] private float popTime = 0.25f;

        [Tooltip("Thân giỏ (dùng chung mesh và material với thân hộp ốc), tô màu bên dưới.")]
        [SerializeField] private Renderer body;
        [SerializeField] private Color bodyColor = new Color(0.85f, 0.6f, 0.35f);   // màu mây tre

        private HoldingTray _basket;
        private Vector3 _fullScale;
        private float _shown;            // 0 = ẩn hẳn, 1 = hiện đủ
        private Vector2Int _screenSize;  // kích thước màn hình lúc đặt vị trí lần trước

        private void Awake()
        {
            _basket = GetComponent<HoldingTray>();
            _fullScale = transform.localScale;
            transform.localScale = Vector3.zero;

            if (body != null)
            {
                var block = new MaterialPropertyBlock();
                body.GetPropertyBlock(block);
                block.SetColor("_BaseColor", bodyColor);
                body.SetPropertyBlock(block);
            }
        }

        private void Start() => Place();

        /// <summary>
        /// Đặt Giỏ ở điểm <see cref="viewport"/>, giữ nguyên khoảng cách tới camera như lúc dựng scene.
        /// Giỏ là con của CameraRig (gắn vào camera) nên chỉ cần tính lại khi đổi kích thước màn hình.
        /// </summary>
        private void Place()
        {
            var cam = Camera.main;
            if (cam == null) return;
            _screenSize = new Vector2Int(Screen.width, Screen.height);
            float depth = Vector3.Dot(transform.position - cam.transform.position, cam.transform.forward);
            transform.position = cam.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, depth));
        }

        private void LateUpdate()
        {
            if (Screen.width != _screenSize.x || Screen.height != _screenSize.y) Place();

            // Ốc còn đang bay tới giỏ cũng tính (HoldingTray giữ chỗ ngay lúc Reserve), nên giỏ bật ra trước khi ốc tới.
            float target = _basket.Count > 0 ? 1f : 0f;
            if (Mathf.Approximately(_shown, target)) return;
            _shown = Mathf.MoveTowards(_shown, target, Time.deltaTime / popTime);
            // Bật ra hơi lố rồi về (OutBack) cho vui mắt; thu lại thì đơn giản.
            float k = target > 0f ? UITween.Evaluate(Ease.OutBack, _shown) : _shown;
            transform.localScale = _fullScale * k;
        }
    }
}
