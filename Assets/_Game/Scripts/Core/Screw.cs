using System.Collections;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Một con ốc gắn trên ván. Chạm vào thì tháo ra, trừ khi có ván khác nằm phía trước che nó.
    ///
    /// Cấu trúc prefab:
    ///   Screw (script này + SphereCollider dạng trigger)
    ///     └ Head  (Cylinder dẹt, mặt quay về camera, được tô màu)
    ///     └ Shaft (Cylinder nhỏ, cắm vào trong ván)
    ///
    /// Collider là trigger: raycast vẫn bắn trúng được (khi dùng QueryTriggerInteraction.Collide)
    /// nhưng nó không va chạm vật lý với ván khác.
    /// </summary>
    public class Screw : MonoBehaviour
    {
        [SerializeField] private ScrewColor color = ScrewColor.Red;

        [Tooltip("Phần đầu ốc, được tô màu.")]
        [SerializeField] private Renderer headRenderer;

        [Tooltip("Bán kính dùng để kiểm tra bị che. Nhỏ hơn đầu ốc một chút để chạm mép không tính.")]
        [SerializeField] private float blockRadius = 0.18f;

        private Plate _plate;
        private bool _busy;        // đang chạy hoạt ảnh (rung hoặc tháo)

        public ScrewColor Color => color;
        public bool IsRemoved { get; private set; }

        private void Awake()
        {
            _plate = GetComponentInParent<Plate>();
            ApplyColor();
        }

        /// <summary>
        /// Có ván nào ở phía trước (gần camera hơn ván của mình) che ốc không?
        /// Bắn một khối cầu (SphereCast) từ ốc về phía camera, tức là hướng -Z.
        /// </summary>
        public bool IsBlocked()
        {
            float myZ = _plate != null ? _plate.transform.position.z : transform.position.z;

            var hits = Physics.SphereCastAll(transform.position, blockRadius, Vector3.back, 50f,
                                             ~0, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                var other = hit.collider.GetComponentInParent<Plate>();
                if (other == null || other == _plate) continue;

                // Chỉ ván nằm phía trước (Z nhỏ hơn) mới tính là che.
                if (other.transform.position.z < myZ - 0.01f)
                    return true;
            }
            return false;
        }

        /// <summary>Người chơi chạm vào ốc. Trả về true nếu tháo được.</summary>
        public bool TryUnscrew()
        {
            if (_busy || IsRemoved) return false;

            if (IsBlocked())
            {
                StartCoroutine(ShakeRoutine());
                return false;
            }

            IsRemoved = true;
            StartCoroutine(UnscrewRoutine());
            return true;
        }

        // Ốc rung qua lại để báo "không tháo được".
        private IEnumerator ShakeRoutine()
        {
            _busy = true;
            Vector3 start = transform.localPosition;
            const float duration = 0.3f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float offset = Mathf.Sin(t * 60f) * 0.06f * (1f - t / duration);
                transform.localPosition = start + transform.parent.InverseTransformDirection(Vector3.right) * offset;
                yield return null;   // chờ sang frame kế tiếp
            }
            transform.localPosition = start;
            _busy = false;
        }

        private IEnumerator UnscrewRoutine()
        {
            _busy = true;
            GetComponent<Collider>().enabled = false;

            // 1) Tách khỏi ván: bỏ quan hệ cha con rồi báo cho ván biết.
            //    worldPositionStays = true để ốc giữ nguyên vị trí trên màn hình.
            transform.SetParent(null, true);
            if (_plate != null) _plate.RemoveScrew(this);

            // 2) Vặn ra: vừa xoay quanh trục Z vừa tiến về phía camera.
            Vector3 from = transform.position;
            Vector3 to = from + Vector3.back * 0.6f;
            const float unscrewTime = 0.35f;
            for (float t = 0; t < unscrewTime; t += Time.deltaTime)
            {
                float k = t / unscrewTime;
                transform.position = Vector3.Lerp(from, to, k);
                transform.Rotate(0f, 0f, -900f * Time.deltaTime, Space.World);
                yield return null;
            }

            // 3) Bay lên khỏi màn hình rồi biến mất.
            //    (Bước 2 sẽ đổi chỗ này thành "bay vào hộp cùng màu hoặc vào khay chờ".)
            from = transform.position;
            to = from + Vector3.up * 12f;
            const float flyTime = 0.5f;
            for (float t = 0; t < flyTime; t += Time.deltaTime)
            {
                float k = t / flyTime;
                transform.position = Vector3.Lerp(from, to, k * k);   // k*k: chậm lúc đầu, nhanh dần
                yield return null;
            }
            Destroy(gameObject);
        }

        // ------------------------------------------------------------------
        // Tô màu đầu ốc theo enum, cả trong Editor lẫn lúc chạy.
        // ------------------------------------------------------------------
        private void OnValidate() => ApplyColor();

        private void ApplyColor()
        {
            if (headRenderer == null) return;
            var block = new MaterialPropertyBlock();
            headRenderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color.ToColor());
            headRenderer.SetPropertyBlock(block);
        }

        // Vẽ vòng tròn bán kính kiểm tra che khi chọn ốc trong Scene view.
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = UnityEngine.Color.yellow;
            Gizmos.DrawWireSphere(transform.position, blockRadius);
        }
    }
}
