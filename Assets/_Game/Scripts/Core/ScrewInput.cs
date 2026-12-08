using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace NutAway
{
    /// <summary>
    /// Nhận thao tác chạm và gửi tới con ốc bị chạm.
    ///
    /// - Bản 3D: có <see cref="rotator"/>. Rotator mới phân biệt được chạm và kéo, nên ScrewInput chỉ nghe sự kiện Tapped.
    /// - Bản 2D cũ: không có rotator, tự đọc Pointer.current lúc bấm xuống như trước.
    /// </summary>
    public class ScrewInput : MonoBehaviour
    {
        [SerializeField] private Camera cam;

        [Tooltip("Nơi quyết định ốc bay vào hộp hay vào khay.")]
        [SerializeField] private ScrewRouter router;

        [Tooltip("Bản 3D: bộ xoay vật thể, nó báo khi nào là một lần chạm.")]
        [SerializeField] private ObjectRotator rotator;

        [Tooltip("Tạm thời cho bước 3D-1 (chưa có hộp/khay): ốc tháo ra bay tới đây rồi biến mất.")]
        [SerializeField] private Transform fallbackTarget;

        private readonly RaycastHit[] _hits = new RaycastHit[32];

        private void Awake()
        {
            if (cam == null) cam = Camera.main;
        }

        private void OnEnable()
        {
            if (rotator != null) rotator.Tapped += HandleTap;
        }

        private void OnDisable()
        {
            if (rotator != null) rotator.Tapped -= HandleTap;
        }

        private void Update()
        {
            if (rotator != null) return;   // bản 3D: đã có sự kiện Tapped

            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            HandleTap(pointer.position.ReadValue());
        }

        private void HandleTap(Vector2 screenPos)
        {
            // Chỉ nhận thao tác khi đang chơi (đã thắng/thua thì thôi).
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;

            var screw = PickScrew(cam.ScreenPointToRay(screenPos));
            if (screw == null) return;

            if (router != null) { router.HandleTap(screw); return; }

            // Chưa có hộp/khay (bước 3D-1): bị che thì rung, không thì tháo và bay đi.
            if (screw.IsRemoved || screw.IsMoving) return;
            if (screw.IsBlocked()) screw.Shake();
            else if (fallbackTarget != null) screw.Unscrew(fallbackTarget, () => Destroy(screw.gameObject));
        }

        /// <summary>
        /// Con ốc gần camera nhất mà tia đi qua, nhưng chỉ khi nó không nằm sau một mảnh
        /// (ốc ở mặt sau của vật thể thì không chạm được, phải xoay ra trước).
        /// </summary>
        private Screw PickScrew(Ray ray)
        {
            // QueryTriggerInteraction.Collide: tia trúng được cả collider trigger (collider của ốc là trigger).
            int count = Physics.RaycastNonAlloc(ray, _hits, 200f, ~0, QueryTriggerInteraction.Collide);

            float nearestSolid = float.MaxValue;   // mặt mảnh gần nhất mà tia chạm
            for (int i = 0; i < count; i++)
                if (!_hits[i].collider.isTrigger)
                    nearestSolid = Mathf.Min(nearestSolid, _hits[i].distance);

            Screw best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var screw = _hits[i].collider.GetComponent<Screw>();
                if (screw == null || _hits[i].distance >= bestDist) continue;
                // Cho phép lệch một chút vì đầu ốc nằm sát mặt mảnh.
                if (_hits[i].distance > nearestSolid + 0.15f) continue;
                best = screw;
                bestDist = _hits[i].distance;
            }
            return best;
        }
    }
}
