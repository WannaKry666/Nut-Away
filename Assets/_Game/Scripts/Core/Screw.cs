using System;
using System.Collections;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Một con ốc gắn trên ván. Ốc chỉ lo phần "thân mình": có bị che không, cách rung, cách bay.
    /// Việc bay đi đâu (vào hộp hay vào khay) do ScrewRouter quyết định.
    ///
    /// Cấu trúc prefab:
    ///   Screw (script này + SphereCollider dạng trigger)
    ///     └ Head  (Cylinder dẹt, mặt quay về camera, được tô màu)
    ///     └ Slot  (rãnh trên đầu ốc, để nhìn thấy ốc đang xoay)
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

        [Tooltip("Tốc độ bay (đơn vị/giây) khi tới hộp hoặc khay.")]
        [SerializeField] private float flySpeed = 14f;

        private Plate _plate;
        private bool _shaking;

        public ScrewColor Color => color;

        /// <summary>Đã rời khỏi ván.</summary>
        public bool IsRemoved { get; private set; }

        /// <summary>Đang bay. Trong lúc bay, không thể bị chuyển đi nơi khác.</summary>
        public bool IsMoving { get; private set; }

        private void Awake()
        {
            _plate = GetComponentInParent<Plate>();
            ApplyColor();
        }

        /// <summary>Đổi skin: thay material của đầu ốc. Màu vẫn giữ vì màu nằm trong MaterialPropertyBlock.</summary>
        public void SetSkin(Material material)
        {
            if (headRenderer == null || material == null) return;
            headRenderer.sharedMaterial = material;
            ApplyColor();
        }

        /// <summary>LevelLoader gọi sau khi Instantiate để gán màu.</summary>
        public void Setup(ScrewColor newColor)
        {
            color = newColor;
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

        /// <summary>Rung để báo "không tháo được".</summary>
        public void Shake()
        {
            if (!_shaking && !IsMoving) StartCoroutine(ShakeRoutine());
        }

        /// <summary>
        /// Tháo ốc khỏi ván rồi bay tới <paramref name="target"/>.
        /// Tới nơi thì ốc thành con của target và gọi <paramref name="onArrived"/>.
        /// </summary>
        public void Unscrew(Transform target, Action onArrived)
        {
            if (IsRemoved) return;
            IsRemoved = true;
            StopAllCoroutines();   // dừng rung nếu đang rung
            _shaking = false;
            StartCoroutine(UnscrewRoutine(target, onArrived));
        }

        /// <summary>Bay từ chỗ hiện tại (ví dụ khay) tới chỗ khác (ví dụ hộp).</summary>
        public void MoveTo(Transform target, Action onArrived)
        {
            StartCoroutine(FlyRoutine(target, onArrived));
        }

        private IEnumerator ShakeRoutine()
        {
            _shaking = true;
            Vector3 start = transform.localPosition;
            Vector3 right = transform.parent != null
                ? transform.parent.InverseTransformDirection(Vector3.right)
                : Vector3.right;
            const float duration = 0.3f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float offset = Mathf.Sin(t * 60f) * 0.06f * (1f - t / duration);
                transform.localPosition = start + right * offset;
                yield return null;   // chờ sang frame kế tiếp
            }
            transform.localPosition = start;
            _shaking = false;
        }

        private IEnumerator UnscrewRoutine(Transform target, Action onArrived)
        {
            IsMoving = true;
            GetComponent<Collider>().enabled = false;

            // 1) Tách khỏi ván: bỏ quan hệ cha con rồi báo cho ván biết.
            //    worldPositionStays = true để ốc giữ nguyên vị trí trên màn hình.
            transform.SetParent(null, true);
            if (_plate != null) _plate.RemoveScrew(this);

            // 2) Vặn ra: vừa xoay quanh trục Z vừa tiến về phía camera.
            Vector3 from = transform.position;
            Vector3 to = from + Vector3.back * 0.6f;
            const float unscrewTime = 0.3f;
            for (float t = 0; t < unscrewTime; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(from, to, t / unscrewTime);
                transform.Rotate(0f, 0f, -900f * Time.deltaTime, Space.World);
                yield return null;
            }

            // 3) Bay tới đích.
            yield return FlyRoutine(target, onArrived);
        }

        private IEnumerator FlyRoutine(Transform target, Action onArrived)
        {
            IsMoving = true;
            transform.SetParent(null, true);

            Vector3 from = transform.position;
            Quaternion fromRot = transform.rotation;
            float duration = Mathf.Clamp(Vector3.Distance(from, target.position) / flySpeed, 0.2f, 0.6f);

            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                k = k * k * (3f - 2f * k);                       // smoothstep: chậm - nhanh - chậm
                Vector3 p = Vector3.Lerp(from, target.position, k);
                p += Vector3.back * Mathf.Sin(k * Mathf.PI) * 1f; // bay "nổi" lên phía camera để không bị ván che
                transform.position = p;
                transform.rotation = Quaternion.Slerp(fromRot, target.rotation, k);
                yield return null;
            }

            // Tới nơi: thành con của target để đi theo nó (hộp bay đi thì ốc đi theo).
            transform.SetParent(target, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            IsMoving = false;
            onArrived?.Invoke();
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
