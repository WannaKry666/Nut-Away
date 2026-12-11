using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Một con ốc gắn trên một mảnh (Piece) của vật thể 3D.
    /// Ốc chỉ lo phần "thân mình": có bị che không, cách rung, cách bay.
    /// Việc bay đi đâu (vào hộp hay vào khay) do ScrewRouter quyết định.
    ///
    /// Cấu trúc prefab:
    ///   Screw (script này + SphereCollider dạng trigger)
    ///     └ Head  (mesh ToyMeshes.ScrewHead: đĩa tròn hơi vòm, nằm phía -Z local, được tô màu)
    ///     └ Slot  (dấu "+" trên đầu ốc, cùng màu nhưng tối hơn, để nhìn thấy ốc đang xoay)
    ///     └ Shaft (Cylinder nhỏ, cắm vào trong mảnh)
    ///
    /// Quy ước hướng: đầu ốc quay về -forward, nên hướng rút ốc ra là <see cref="Outward"/> = -forward.
    /// Gốc ốc nằm sâu trong mảnh <see cref="SurfaceDepth"/>, đầu ốc nhô lên khỏi mặt mảnh một chút.
    ///
    /// Collider là trigger: raycast vẫn bắn trúng được (khi dùng QueryTriggerInteraction.Collide)
    /// nhưng nó không va chạm vật lý và không tính là "chắn đường" ốc khác.
    /// </summary>
    public class Screw : MonoBehaviour
    {
        /// <summary>Gốc ốc nằm sâu trong mảnh bao nhiêu (mặt mảnh = gốc + Outward * SurfaceDepth).</summary>
        public const float SurfaceDepth = 0.1f;

        [SerializeField] private ScrewColor color = ScrewColor.Red;

        [Tooltip("Phần đầu ốc, được tô màu.")]
        [SerializeField] private Renderer headRenderer;

        [Tooltip("Dấu \"+\" trên đầu ốc, tô cùng màu nhưng tối hơn.")]
        [SerializeField] private Renderer slotRenderer;

        [Tooltip("Bán kính dùng để kiểm tra bị che. Nhỏ hơn đầu ốc một chút để chạm mép không tính.")]
        [SerializeField] private float blockRadius = 0.18f;

        [Tooltip("Tốc độ bay (đơn vị/giây) khi tới hộp hoặc khay.")]
        [SerializeField] private float flySpeed = 14f;

        private Piece _holder;
        private bool _shaking;

        public ScrewColor Color => color;

        /// <summary>Đã rời khỏi mảnh.</summary>
        public bool IsRemoved { get; private set; }

        /// <summary>Đang bay. Trong lúc bay, không thể bị chuyển đi nơi khác.</summary>
        public bool IsMoving { get; private set; }

        /// <summary>Hướng rút ốc ra (toạ độ thế giới).</summary>
        public Vector3 Outward => -transform.forward;

        /// <summary>
        /// Số thứ tự của ốc trong level (LevelLoader gán lần lượt theo pieces[i].screws[j]), khớp với chỉ số trong
        /// LevelData.solution. -1 = chưa gán (ốc tạo tay trong Editor).
        /// </summary>
        public int Index { get; set; } = -1;

        private Coroutine _highlight;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            _holder = GetComponentInParent<Piece>();
            ApplyColor();
        }

        /// <summary>Đổi skin: thay material của đầu ốc. Màu vẫn giữ vì màu nằm trong MaterialPropertyBlock.</summary>
        public void SetSkin(Material material)
        {
            if (headRenderer == null || material == null) return;
            headRenderer.sharedMaterial = material;
            ApplyColor();
        }

        /// <summary>Gán màu sau khi tạo ốc (Level Editor, LevelLoader).</summary>
        public void Setup(ScrewColor newColor)
        {
            color = newColor;
            ApplyColor();
        }

        /// <summary>
        /// Có mảnh nào nằm trên đường rút ốc không?
        /// Bắn một khối cầu (SphereCast) từ đầu ốc theo hướng <see cref="Outward"/>.
        /// Kết quả chỉ phụ thuộc hình dạng vật thể, không phụ thuộc góc nhìn của camera.
        /// </summary>
        public bool IsBlocked() => ScanBlockers(null);

        /// <summary>
        /// Ghi vào <paramref name="result"/> mọi mảnh đang nằm trên đường rút ốc.
        /// Công cụ phân tích level dùng hàm này để biết "ốc này phải chờ những mảnh nào rơi đi trước".
        /// </summary>
        public void GetBlockers(List<Piece> result)
        {
            result.Clear();
            ScanBlockers(result);
        }

        private bool ScanBlockers(List<Piece> result)
        {
            // Trong Editor (không Play) Awake không chạy, nên tự tìm mảnh chứa ốc nếu chưa có.
            if (_holder == null) _holder = GetComponentInParent<Piece>();
            return ScanPath(transform.position + Outward * SurfaceDepth, Outward, _holder, result, blockRadius);
        }

        /// <summary>
        /// Mảnh chứa ốc bị Búa phá: ốc ở lại đúng chỗ, chuyển sang làm con của <paramref name="newParent"/> (PuzzleObject)
        /// để vẫn xoay theo vật thể. Ốc vẫn ghim các mảnh khác mà thân nó xuyên qua (_pins giữ nguyên).
        /// </summary>
        public void DetachFromPiece(Transform newParent)
        {
            transform.SetParent(newParent, true);
            _holder = null;
        }

        /// <summary>Bán kính mặc định của khối cầu kiểm tra che (khớp với prefab Screw).</summary>
        public const float DefaultBlockRadius = 0.18f;

        /// <summary>
        /// Chiều dài đường rút ốc tính từ đầu ốc: chỉ mảnh nằm trong khoảng này mới che ốc.
        /// Trước đây là 50 (vô tận) nên mảnh ở rất xa trên cùng đường thẳng (vd. mắt khủng long phía trên cánh tay)
        /// vẫn chặn, người chơi không hiểu vì sao.
        /// 0.6 ≈ chiều dài con ốc (thân 0.45 + đầu): mảnh cách khe 1 ô (0.5) thì không đủ chỗ rút → vẫn che;
        /// cách từ 2 ô (1.0) trở lên thì đủ chỗ → không che.
        /// </summary>
        public const float PullDistance = 0.6f;

        /// <summary>Khối cầu kiểm tra che xuất phát cách mặt mảnh ngần này (ngay trên đầu ốc).</summary>
        public const float PathStartOffset = 0.05f;

        /// <summary>Thân ốc ngắn nhất, tính từ mặt mảnh vào trong: mọi mảnh thân ốc xuyên qua đều bị ốc này ghim.</summary>
        public const float ShaftLength = 0.45f;

        /// <summary>Phần thân ốc thò ra khỏi mặt sau của mảnh chứa nó (đủ cắm vào mảnh nằm sát bên dưới).</summary>
        public const float ShaftBeyond = 0.25f;

        /// <summary>Khối dày hơn mức này là "khối đặc" (cabin, thân xe...): ốc chỉ cắm nông <see cref="ShaftLength"/>, không xuyên hết.</summary>
        public const float MaxPierceThickness = 0.7f;

        /// <summary>
        /// Độ dài thân ốc trên mảnh <paramref name="own"/>:
        ///  - mảnh dày ≤ <see cref="MaxPierceThickness"/>: xuyên hết bề dày rồi thò ra <see cref="ShaftBeyond"/>,
        ///    nên ốc trên khối dày vẫn ghim được mảnh bên dưới (tấm 0.2 → 0.45, đúng như độ dài cũ);
        ///  - mảnh dày hơn (khối đặc): <see cref="ShaftLength"/>, như trước.
        /// </summary>
        public static float ShaftLengthFor(Piece own, Vector3 outward)
        {
            if (own == null) return ShaftLength;
            float t = own.ThicknessAlong(outward);
            return t > MaxPierceThickness ? ShaftLength : Mathf.Max(ShaftLength, t + ShaftBeyond);
        }

        private readonly List<Piece> _pins = new List<Piece>();

        /// <summary>Các mảnh KHÁC mà thân ốc xuyên qua (ngoài mảnh chứa ốc). Ốc ghim cả các mảnh này.</summary>
        public IReadOnlyList<Piece> Pins => _pins;

        /// <summary>LevelLoader gọi sau khi dựng xong level để ốc nhớ các mảnh nó ghim.</summary>
        public void SetPins(List<Piece> pins)
        {
            _pins.Clear();
            _pins.AddRange(pins);
        }

        /// <summary>
        /// Tìm các mảnh khác mà thân ốc xuyên qua: một khối trụ mảnh từ mặt mảnh đi sâu vào trong <see cref="ShaftLengthFor"/>.
        /// Dùng OverlapCapsule (không dùng Raycast) để bắt được cả mảnh mà thân ốc bắt đầu nằm sẵn bên trong.
        /// </summary>
        public void FindPinned(List<Piece> result)
        {
            if (_holder == null) _holder = GetComponentInParent<Piece>();
            FindPinnedAt(transform.position + Outward * SurfaceDepth, Outward, _holder, result);
        }

        /// <summary>Bản static để Level Editor xem trước được cả chỗ chưa có ốc.</summary>
        public static void FindPinnedAt(Vector3 surface, Vector3 outward, Piece own, List<Piece> result)
        {
            result.Clear();
            // Đầu khối trụ (tính cả bán kính 0.03 của nắp tròn) phải nằm hẳn dưới mặt mảnh,
            // không thì nó chạm mảnh đặt sát BÊN TRÊN ốc (mảnh che ốc) và tính nhầm là bị ghim → vòng kẹt.
            const float radius = 0.03f;
            Vector3 a = surface - outward * (0.03f + radius);
            Vector3 b = surface - outward * ShaftLengthFor(own, outward);
            foreach (var col in Physics.OverlapCapsule(a, b, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var p = col.GetComponentInParent<Piece>();
                if (p != null && p != own && !result.Contains(p)) result.Add(p);
            }
        }

        /// <summary>
        /// Kiểm tra đường rút bắt đầu từ điểm <paramref name="surface"/> trên mặt mảnh <paramref name="own"/>,
        /// theo hướng <paramref name="dir"/>. Hàm static để Level Editor kiểm tra được cả chỗ chưa có ốc.
        /// </summary>
        /// <param name="result">null: dừng ở mảnh chặn đầu tiên. Khác null: gom hết các mảnh chặn.</param>
        public static bool ScanPath(Vector3 surface, Vector3 dir, Piece own, List<Piece> result, float radius = DefaultBlockRadius)
        {
            Vector3 origin = surface + dir * PathStartOffset;   // ngay trên đầu ốc

            bool blocked = false;
            var hits = Physics.SphereCastAll(origin, radius, dir, PullDistance, ~0, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                var other = hit.collider.GetComponentInParent<Piece>();
                // Phần khác của CHÍNH mảnh chứa ốc (vd. gai phía trước trên cùng mảnh gai) cũng che ốc.
                // Mặt mảnh nơi ốc nằm thì chạm ở distance 0 và không nằm "phía ngoài" mặt, nên quy tắc bên dưới tự bỏ qua.
                // Mảnh chỉ còn treo trên đúng ốc này thì là mảnh lủng lẳng → không che (giống solver: mảnh còn ≤ 1 ốc không chặn).
                if (other == null) continue;

                // Mảnh đang lủng lẳng (còn 1 ốc) đã rời chỗ cũ nên không còn tính là che.
                // Level Editor/Solver cũng dùng đúng luật này.
                // Mảnh đang rơi (collider còn bật một lúc để nảy khỏi mảnh khác) cũng không che.
                if (Application.isPlaying && (other.IsHanging || other.HasFallen)) continue;

                // distance > 0: có mảnh chắn phía trước trên đường rút.
                // distance = 0: khối cầu đã chạm collider ngay lúc bắt đầu (mảnh nằm sát bên cạnh).
                // Khi đó chỉ tính là che nếu phần gần nhất của mảnh đó nằm "phía ngoài" mặt mảnh của ốc;
                // mảnh nằm ngang hàng hoặc phía sau (ví dụ vách vuông góc ở cạnh) thì không che.
                bool blocks = hit.distance > 0f ||
                              Vector3.Dot(hit.collider.ClosestPoint(origin) - surface, dir) > 0.02f;
                if (!blocks) continue;

                blocked = true;
                if (result == null) return true;
                if (!result.Contains(other)) result.Add(other);
            }
            return blocked;
        }

        /// <summary>Rung để báo "không tháo được".</summary>
        public void Shake()
        {
            if (_shaking || IsMoving) return;
            Sfx.Play(SfxType.Blocked);
            StartCoroutine(ShakeRoutine());
        }

        /// <summary>
        /// Booster Gợi ý / hướng dẫn: ốc phồng lên xẹp xuống theo nhịp trong <paramref name="duration"/> giây
        /// (thời gian thực, vẫn chạy khi game tạm dừng). Gọi lại thì đếm lại từ đầu.
        /// </summary>
        public void Highlight(float duration)
        {
            if (IsRemoved) return;
            StopHighlight();
            _baseScale = transform.localScale;
            _highlight = StartCoroutine(HighlightRoutine(duration));
        }

        /// <summary>Tắt nhấp nháy và trả lại kích thước cũ.</summary>
        public void StopHighlight()
        {
            if (_highlight == null) return;
            StopCoroutine(_highlight);
            _highlight = null;
            transform.localScale = _baseScale;
        }

        public bool IsHighlighted => _highlight != null;

        private IEnumerator HighlightRoutine(float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                // |sin| cho nhịp "phồng – xẹp" khoảng 2.5 lần/giây, to nhất 1.3 lần.
                float k = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2.5f));
                transform.localScale = _baseScale * (1f + 0.3f * k);
                yield return null;
            }
            transform.localScale = _baseScale;
            _highlight = null;
        }

        /// <summary>
        /// Tháo ốc khỏi mảnh rồi bay tới <paramref name="target"/>.
        /// Tới nơi thì ốc thành con của target và gọi <paramref name="onArrived"/>.
        /// </summary>
        public void Unscrew(Transform target, Action onArrived)
        {
            if (IsRemoved) return;
            IsRemoved = true;
            StopAllCoroutines();   // dừng rung nếu đang rung
            _shaking = false;
            StopHighlight();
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
            // Rung theo hướng ngang của chính con ốc (vuông góc với trục ốc).
            Vector3 right = transform.parent != null
                ? transform.parent.InverseTransformDirection(transform.right)
                : transform.right;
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
            Sfx.Play(SfxType.Unscrew, UnityEngine.Random.Range(0.95f, 1.08f));

            // 1) Tách khỏi mảnh: bỏ quan hệ cha con rồi báo cho mảnh biết.
            //    worldPositionStays = true để ốc giữ nguyên vị trí trên màn hình.
            transform.SetParent(null, true);
            if (_holder != null) _holder.RemoveScrew(this);
            // Ốc xuyên qua nhiều mảnh: rút ra thì các mảnh đó cũng mất một ốc giữ (có thể lủng lẳng hoặc rơi cùng lúc).
            foreach (var p in _pins) if (p != null) p.RemoveScrew(this);
            _pins.Clear();

            // 2) Vặn ra: vừa xoay quanh trục ốc vừa rút ra theo hướng Outward.
            Vector3 dir = Outward;
            Vector3 from = transform.position;
            Vector3 to = from + dir * 0.6f;
            const float unscrewTime = 0.3f;
            for (float t = 0; t < unscrewTime; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(from, to, t / unscrewTime);
                transform.Rotate(dir, -900f * Time.deltaTime, Space.World);
                yield return null;
            }

            // 3) Bay tới đích.
            yield return FlyRoutine(target, onArrived);
        }

        private IEnumerator FlyRoutine(Transform target, Action onArrived)
        {
            IsMoving = true;
            transform.SetParent(null, true);

            var cam = Camera.main;
            Vector3 from = transform.position;
            Quaternion fromRot = transform.rotation;
            // Hộp và khay gắn vào camera và được thu nhỏ (xem CameraRig trong scene),
            // nên ốc phải đổi dần kích thước cho khớp với chỗ đến, tránh bị "giật" to/nhỏ lúc tới nơi.
            Vector3 fromScale = transform.localScale;
            // Kích thước đích đọc lại mỗi frame: chỗ đến có thể đang phóng to dần (Giỏ vừa bật ra).
            float duration = Mathf.Clamp(Vector3.Distance(from, target.position) / flySpeed, 0.2f, 0.6f);

            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                k = k * k * (3f - 2f * k);                       // smoothstep: chậm - nhanh - chậm
                Vector3 scale = Vector3.Lerp(fromScale, target.lossyScale, k);
                Vector3 p = Vector3.Lerp(from, target.position, k);
                // Bay "nổi" lên phía camera để không bị vật thể che. Độ nổi tỉ lệ với kích thước ốc.
                Vector3 toCam = cam != null ? (cam.transform.position - p).normalized : Vector3.back;
                p += toCam * Mathf.Sin(k * Mathf.PI) * scale.x;
                transform.position = p;
                transform.rotation = Quaternion.Slerp(fromRot, target.rotation, k);
                transform.localScale = scale;
                yield return null;
            }

            // Tới nơi: thành con của target để đi theo nó (hộp bay đi thì ốc đi theo).
            transform.SetParent(target, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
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

            if (slotRenderer == null) return;
            var slotBlock = new MaterialPropertyBlock();
            slotRenderer.GetPropertyBlock(slotBlock);
            slotBlock.SetColor("_BaseColor", UnityEngine.Color.Lerp(color.ToColor(), UnityEngine.Color.black, 0.45f));   // rãnh chữ thập tối hơn đầu ốc
            slotRenderer.SetPropertyBlock(slotBlock);
        }

        // Khi chọn ốc trong Scene view: vẽ khối cầu kiểm tra và đường rút ốc.
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = UnityEngine.Color.yellow;
            Vector3 origin = transform.position + Outward * (SurfaceDepth + 0.05f);
            Gizmos.DrawWireSphere(origin, blockRadius);
            Gizmos.DrawLine(origin, origin + Outward * 3f);
        }
    }
}
