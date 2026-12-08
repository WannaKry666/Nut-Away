using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace NutAway
{
    /// <summary>
    /// Đọc thao tác chạm/click và gửi tới con ốc bị chạm.
    /// Project chỉ bật Input System mới, nên dùng <c>Pointer.current</c>; nó gom chuột, cảm ứng và bút vào một chỗ.
    /// </summary>
    public class ScrewInput : MonoBehaviour
    {
        [SerializeField] private Camera cam;

        [Tooltip("Nơi quyết định ốc bay vào hộp hay vào khay.")]
        [SerializeField] private ScrewRouter router;

        private readonly RaycastHit[] _hits = new RaycastHit[16];

        private void Awake()
        {
            if (cam == null) cam = Camera.main;
        }

        private void Update()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;

            // Chỉ nhận thao tác khi đang chơi (đã thắng/thua thì thôi).
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;

            // Bấm trúng UI (nút, panel) thì không tính là bấm vào ốc.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            // Đổi điểm trên màn hình thành tia đi từ camera vào scene.
            Ray ray = cam.ScreenPointToRay(pointer.position.ReadValue());

            // QueryTriggerInteraction.Collide: tia trúng được cả collider trigger (collider của ốc là trigger).
            int count = Physics.RaycastNonAlloc(ray, _hits, 100f, ~0, QueryTriggerInteraction.Collide);

            // Lấy con ốc gần camera nhất mà tia đi qua.
            // Nếu ốc bị ván che một phần thì vẫn chọn được, và ốc sẽ rung để báo là bị che.
            Screw best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var screw = _hits[i].collider.GetComponent<Screw>();
                if (screw != null && _hits[i].distance < bestDist)
                {
                    best = screw;
                    bestDist = _hits[i].distance;
                }
            }

            if (best != null) router.HandleTap(best);
        }
    }
}
