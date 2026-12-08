using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Một tấm ván được giữ bởi các con ốc (là con của nó trong Hierarchy).
    ///
    /// Cấu trúc prefab:
    ///   Plate (script này + Rigidbody + BoxCollider)   ← KHÔNG scale root
    ///     └ Body (Cube, chỉ để hiển thị, được scale theo Size)
    ///     └ Screw, Screw...                           ← ốc là con nên đi theo ván khi ván xoay
    ///
    /// Vì sao không scale root? Nếu root bị scale (3,1,1) thì ốc con cũng bị kéo méo thành hình bầu dục.
    ///
    /// Trạng thái vật lý theo số ốc còn lại:
    ///   ≥ 2 ốc  → Rigidbody kinematic: đứng yên, vật lý không tác động.
    ///   1 ốc    → hết kinematic + HingeJoint tại vị trí ốc → ván đung đưa quanh ốc như bản lề.
    ///   0 ốc    → bỏ HingeJoint → ván rơi tự do theo trọng lực.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public class Plate : MonoBehaviour, IScrewHolder
    {
        /// <summary>Độ dày ván theo trục Z.</summary>
        public const float Thickness = 0.2f;

        /// <summary>Khoảng cách Z giữa hai lớp ván. Lớp càng cao thì càng gần camera (Z càng âm).</summary>
        public const float LayerSpacing = 0.3f;

        [Tooltip("Kích thước ván (rộng x cao) theo đơn vị thế giới.")]
        [SerializeField] private Vector2 size = new Vector2(3f, 1f);

        [Tooltip("Màu ván.")]
        [SerializeField] private Color color = new Color(0.85f, 0.70f, 0.50f);

        [Tooltip("Object con chỉ để hiển thị (Cube).")]
        [SerializeField] private Transform body;

        // Danh sách mọi ván đang có trong scene, dùng để tắt va chạm giữa các ván với nhau.
        private static readonly List<Plate> s_All = new List<Plate>();

        private readonly List<Screw> _screws = new List<Screw>();
        private Rigidbody _rb;
        private BoxCollider _col;
        private HingeJoint _hinge;

        public Vector2 Size => size;
        public int ScrewCount => _screws.Count;
        public BoxCollider Collider => _col;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _col = GetComponent<BoxCollider>();

            // MaterialPropertyBlock không được lưu vào scene, nên lúc chạy game phải gán màu lại.
            ApplyVisuals();

            // Ván chỉ chuyển động trong mặt phẳng XY: khoá vị trí Z và chỉ cho xoay quanh trục Z.
            _rb.constraints = RigidbodyConstraints.FreezePositionZ
                            | RigidbodyConstraints.FreezeRotationX
                            | RigidbodyConstraints.FreezeRotationY;
            _rb.isKinematic = true;
        }

        private void OnEnable()  => s_All.Add(this);
        private void OnDisable() => s_All.Remove(this);

        private void Start()
        {
            // Ốc nào là con của ván thì đang giữ ván.
            // Làm trong Start chứ không phải Awake: khi LevelLoader tạo level, ván được Instantiate (Awake chạy ngay)
            // rồi mới tới lượt các ốc. Start chạy sau đó, lúc mọi ốc đã có mặt.
            GetComponentsInChildren(_screws);

            // Các ván không được va vào nhau (ván rơi xuyên qua ván khác).
            foreach (var other in s_All)
                if (other != this)
                    Physics.IgnoreCollision(_col, other._col);

            UpdatePhysicsState();
        }

        private void Update()
        {
            // Rơi khỏi màn hình thì xoá cho nhẹ.
            if (transform.position.y < -20f)
                Destroy(gameObject);
        }

        public Color Color => color;

        /// <summary>Đổi skin: thay material của thân ván. Màu vẫn giữ nhờ MaterialPropertyBlock.</summary>
        public void SetSkin(Material material)
        {
            if (body == null || material == null) return;
            body.GetComponent<Renderer>().sharedMaterial = material;
            ApplyVisuals();
        }

        /// <summary>LevelLoader gọi sau khi Instantiate để gán kích thước và màu.</summary>
        public void Setup(Vector2 newSize, Color newColor)
        {
            size = newSize;
            color = newColor;
            ApplyVisuals();
        }

        /// <summary>Ốc gọi hàm này khi nó vừa được tháo ra khỏi ván.</summary>
        public void RemoveScrew(Screw screw)
        {
            _screws.Remove(screw);
            UpdatePhysicsState();
        }

        private void UpdatePhysicsState()
        {
            if (_screws.Count >= 2)
            {
                _rb.isKinematic = true;
                return;
            }

            // Từ đây ván bắt đầu chịu tác động của vật lý.
            _rb.isKinematic = false;

            if (_screws.Count == 1)
            {
                if (_hinge == null) _hinge = gameObject.AddComponent<HingeJoint>();

                // anchor tính trong toạ độ local của ván. connectedBody = null nghĩa là nối với "thế giới" (điểm cố định).
                _hinge.anchor = transform.InverseTransformPoint(_screws[0].transform.position);
                _hinge.axis = Vector3.forward;   // xoay quanh trục Z
                _hinge.autoConfigureConnectedAnchor = true;

                // Đẩy nhẹ để ván bắt đầu đung đưa ngay cả khi đang cân bằng.
                _rb.AddTorque(new Vector3(0f, 0f, Random.Range(-1f, 1f)), ForceMode.Impulse);
            }
            else
            {
                if (_hinge != null) Destroy(_hinge);
                _rb.WakeUp();
            }
        }

        /// <summary>Lớp hiện tại suy ra từ vị trí Z (lớp 0 ở Z = 0, lớp 1 ở Z = -0.3...).</summary>
        public int Layer => Mathf.RoundToInt(-transform.position.z / LayerSpacing);

        // ------------------------------------------------------------------
        // Phần chạy trong Editor: sửa Size/Color trong Inspector thì thấy ngay.
        // ------------------------------------------------------------------
        private void OnValidate()
        {
            size.x = Mathf.Max(0.2f, size.x);
            size.y = Mathf.Max(0.2f, size.y);
            ApplyVisuals();
        }

        private void ApplyVisuals()
        {
            if (body != null)
            {
                body.localScale = new Vector3(size.x, size.y, Thickness);

                // MaterialPropertyBlock: đổi màu riêng cho object này mà không tạo thêm material mới.
                var r = body.GetComponent<Renderer>();
                if (r != null)
                {
                    var block = new MaterialPropertyBlock();
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", color);   // URP Lit dùng _BaseColor
                    r.SetPropertyBlock(block);
                }
            }

            var col = GetComponent<BoxCollider>();
            if (col != null)
            {
                col.size = new Vector3(size.x, size.y, Thickness);
                col.center = Vector3.zero;
            }
        }
    }
}
