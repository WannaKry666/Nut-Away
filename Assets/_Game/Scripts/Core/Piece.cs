using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    public enum PieceShape { Box, Cylinder }

    /// <summary>
    /// Một mảnh của vật thể 3D (vách, mái, cửa, thanh ngang...). Được giữ bởi các ốc là con của nó.
    ///
    /// Cấu trúc prefab:
    ///   Piece (script này + Rigidbody)          ← KHÔNG scale root, để ốc con không bị méo
    ///     └ Body (MeshRenderer + BoxCollider + MeshCollider), được scale theo Size
    ///     └ Screw, Screw...
    ///
    /// Trạng thái theo số ốc còn lại:
    ///   ≥ 2 ốc → kinematic, là con của PuzzleObject nên xoay theo vật thể.
    ///   1 ốc   → tách khỏi PuzzleObject, nối HingeJoint vào Rigidbody của PuzzleObject,
    ///            trục bản lề = trục ốc → mảnh lủng lẳng quanh ốc theo trọng lực.
    ///   0 ốc   → bỏ bản lề, tắt collider (để không che ốc khác nữa), rơi xuống rồi tự huỷ.
    /// Mảnh lõi (isCore) không có ốc và không bao giờ rơi.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Piece : MonoBehaviour
    {
        [SerializeField] private PieceShape shape = PieceShape.Box;

        [Tooltip("Kích thước theo trục local X, Y, Z. Cylinder: X = Z = đường kính, Y = chiều cao.")]
        [SerializeField] private Vector3 size = new Vector3(2f, 2f, 0.2f);

        [SerializeField] private Color color = new Color(0.85f, 0.70f, 0.50f);

        [Tooltip("Mảnh lõi: khung giữ cố định, không có ốc, không rơi.")]
        [SerializeField] private bool isCore;

        [Header("Tham chiếu trong prefab")]
        [SerializeField] private Transform body;
        [SerializeField] private Mesh boxMesh;
        [SerializeField] private Mesh cylinderMesh;

        private static readonly List<Piece> s_All = new List<Piece>();

        private readonly List<Screw> _screws = new List<Screw>();
        private Rigidbody _rb;
        private HingeJoint _hinge;
        private bool _fallen;

        public PieceShape Shape => shape;
        public Vector3 Size => size;
        public Color Color => color;
        public bool IsCore => isCore;
        public bool HasFallen => _fallen;
        public int ScrewCount => _screws.Count;

        /// <summary>Đang treo trên 1 ốc (lủng lẳng). Khi đó mảnh không còn che ốc khác.</summary>
        public bool IsHanging => _hinge != null && !_fallen;

        private Collider[] Colliders => body != null ? body.GetComponents<Collider>() : new Collider[0];

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.angularDamping = 0.6f;   // đung đưa chậm dần, không lắc mãi
            ApplyVisuals();
        }

        private void OnEnable() => s_All.Add(this);
        private void OnDisable() => s_All.Remove(this);

        private void Start()
        {
            // Giống Plate: đợi Start để mọi ốc con đã được tạo.
            GetComponentsInChildren(_screws);

            // Các mảnh không va vào nhau, chỉ "chặn đường rút ốc" (kiểm tra bằng cast).
            foreach (var other in s_All)
                if (other != this)
                    foreach (var a in Colliders)
                        foreach (var b in other.Colliders)
                            Physics.IgnoreCollision(a, b);

            UpdatePhysicsState();
        }

        private void Update()
        {
            if (_fallen && transform.position.y < -30f)
                Destroy(gameObject);
        }

        public void Setup(PieceShape newShape, Vector3 newSize, Color newColor, bool core)
        {
            shape = newShape;
            size = newSize;
            color = newColor;
            isCore = core;
            ApplyVisuals();
        }

        public void SetSkin(Material material)
        {
            if (body == null || material == null) return;
            body.GetComponent<Renderer>().sharedMaterial = material;
            ApplyVisuals();
        }

        public void RemoveScrew(Screw screw)
        {
            _screws.Remove(screw);
            UpdatePhysicsState();
        }

        private void UpdatePhysicsState()
        {
            if (isCore || _screws.Count >= 2) return;   // vẫn kinematic, đi theo vật thể

            // Rigidbody không-kinematic không nên là con của một object đang bị xoay,
            // nên tách mảnh ra khỏi PuzzleObject trước, nhớ lại Rigidbody của vật thể để nối bản lề.
            var owner = transform.parent != null ? transform.parent.GetComponentInParent<Rigidbody>() : null;
            if (_hinge != null) owner = _hinge.connectedBody;
            transform.SetParent(null, true);
            _rb.isKinematic = false;

            if (_screws.Count == 1)
            {
                var screw = _screws[0].transform;
                if (_hinge == null) _hinge = gameObject.AddComponent<HingeJoint>();
                _hinge.connectedBody = owner;                                   // null = nối vào thế giới
                _hinge.anchor = transform.InverseTransformPoint(screw.position);
                _hinge.axis = transform.InverseTransformDirection(screw.forward); // trục ốc
                _hinge.autoConfigureConnectedAnchor = true;
                // Đẩy nhẹ để thấy ngay mảnh bắt đầu xoay quanh ốc.
                _rb.AddTorque(screw.forward * Random.Range(-1f, 1f), ForceMode.Impulse);
            }
            else
            {
                if (_hinge != null) Destroy(_hinge);
                _fallen = true;
                foreach (var c in Colliders) c.enabled = false;   // mảnh đang rơi không che ốc nào
                Sfx.Play(SfxType.PieceFall, Random.Range(0.9f, 1.1f));
                Effects.Burst(transform.position, color, 24);
                Effects.Shake(0.08f, 0.15f);
                Haptics.Vibrate();
                // Văng nhẹ ra ngoài (ra xa tâm vật thể) cho đẹp mắt.
                Vector3 away = owner != null ? (transform.position - owner.position).normalized : Vector3.zero;
                _rb.AddForce(away * 2f + Vector3.up * 1f, ForceMode.Impulse);
                _rb.AddTorque(Random.insideUnitSphere * 0.5f, ForceMode.Impulse);
            }
        }

        // ------------------------------------------------------------------
        // Hình dạng và màu, chạy cả trong Editor.
        // ------------------------------------------------------------------
        private void OnValidate()
        {
            size = Vector3.Max(size, Vector3.one * 0.1f);
            ApplyVisuals();
        }

        private void ApplyVisuals()
        {
            if (body == null) return;

            var mf = body.GetComponent<MeshFilter>();
            var box = body.GetComponent<BoxCollider>();
            var meshCol = body.GetComponent<MeshCollider>();

            if (shape == PieceShape.Cylinder)
            {
                if (mf != null) mf.sharedMesh = cylinderMesh;
                // Mesh Cylinder của Unity cao 2 đơn vị, nên scale Y = chiều cao / 2.
                body.localScale = new Vector3(size.x, size.y * 0.5f, size.z);
                if (meshCol != null) { meshCol.sharedMesh = cylinderMesh; meshCol.convex = true; meshCol.enabled = !_fallen; }
                if (box != null) box.enabled = false;
            }
            else
            {
                if (mf != null) mf.sharedMesh = boxMesh;
                body.localScale = size;
                if (box != null) { box.size = Vector3.one; box.center = Vector3.zero; box.enabled = !_fallen; }
                if (meshCol != null) meshCol.enabled = false;
            }

            var r = body.GetComponent<Renderer>();
            if (r != null)
            {
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                r.SetPropertyBlock(block);
            }
        }
    }
}
