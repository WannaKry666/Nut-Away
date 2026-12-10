using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Hình dạng mảnh. Thêm hình mới thì luôn thêm vào CUỐI (file level lưu hình bằng số thứ tự).
    /// Các hình từ Prism3 trở đi là lăng trụ: mặt cắt trong mặt XZ, đùn theo Y (xem <see cref="ShapeMeshes"/>).
    /// </summary>
    public enum PieceShape
    {
        Box,        // hộp: vuông, chữ nhật, tấm, thanh, khối dày
        Cylinder,   // trụ tròn
        Prism3,     // lăng trụ tam giác
        Hex,        // lăng trụ lục giác
        LShape,     // khối chữ L
        Tee,        // khối chữ T
        Cross,      // khối chữ thập
        Voxel,      // ghép từ các ô vuông cạnh Piece.CellSize (danh sách ô trong Piece.Cells)
    }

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

        [Tooltip("Kích thước theo trục local X, Y, Z. Cylinder: X = Z = đường kính, Y = chiều cao. " +
                 "Lăng trụ (tam giác, lục giác, L, T, chữ thập): X, Z = khung bao mặt cắt, Y = độ dày.")]
        [SerializeField] private Vector3 size = new Vector3(2f, 2f, 0.2f);

        [SerializeField] private Color color = new Color(0.85f, 0.70f, 0.50f);

        [Tooltip("Mảnh lõi: khung giữ cố định, không có ốc, không rơi.")]
        [SerializeField] private bool isCore;

        [Tooltip("Chỉ dùng cho hình Voxel: các ô (toạ độ nguyên, local của mảnh). Ô (x, y, z) có tâm tại (x, y, z) × CellSize.")]
        [SerializeField] private List<Vector3Int> cells = new List<Vector3Int>();

        [Header("Tham chiếu trong prefab")]
        [SerializeField] private Transform body;
        [SerializeField] private Mesh boxMesh;
        [SerializeField] private Mesh cylinderMesh;

        /// <summary>Cạnh một ô voxel (đơn vị thế giới). Bằng khoảng cách tối thiểu giữa hai ốc, nên mỗi mặt ô vừa một ốc.</summary>
        public const float CellSize = 0.5f;

        private static readonly List<Piece> s_All = new List<Piece>();

        private readonly List<Screw> _screws = new List<Screw>();
        private Rigidbody _rb;
        private HingeJoint _hinge;
        private bool _fallen;
        private int _depthLayer = -1;                // lớp chống chớp của mesh voxel, xem ShapeMeshes.VoxelMesh

        // ----- Nhìn xuyên: giữ tay trên mảnh thì mảnh mờ đi để thấy các ốc bị che phía sau -----
        private const float GhostAlpha = 0.25f;      // độ đặc khi mờ hẳn (0 = vô hình, 1 = đặc)
        private const float GhostFadeSpeed = 8f;     // tốc độ chuyển mờ/đặc (đơn vị alpha mỗi giây)
        private static Material s_GhostMaterial;     // material URP Lit Transparent dùng chung, nạp từ Resources
        private Material _normalMaterial;            // material thường (skin) để trả lại khi hết mờ
        private bool _seeThrough;                    // đang được giữ tay → muốn mờ
        private float _alpha = 1f;                   // độ đặc hiện tại, chạy dần về đích

        // ----- Mảnh treo trên 1 ốc: xoay chậm, êm để không rối mắt -----
        private const float HangDamping = 4f;        // cản xoay khi treo (càng lớn càng nhanh dừng)
        private const float HangMaxSpeed = 3f;       // tốc độ xoay tối đa khi treo (rad/giây ≈ 170°/giây)
        private const float HangKick = 0.25f;        // cú đẩy nhẹ lúc vừa treo để thấy mảnh bắt đầu lắc

        // ----- Va chạm giữa các mảnh -----
        private const float MaxPushSpeed = 1f;       // tốc độ tối đa khi bị đẩy ra khỏi mảnh khác (mặc định Unity 10 → văng mạnh)
        private const float FallCollideTime = 0.6f;  // mảnh rơi còn va chạm trong ngần này giây, sau đó rơi xuyên
        private bool _collidersOff;                  // đã tắt collider (mảnh rơi đủ lâu)
        private float _fallTime;

        private static PhysicsMaterial s_Slippery;
        /// <summary>Vật liệu vật lý không ma sát, ít nảy, dùng chung cho mọi mảnh.</summary>
        private static PhysicsMaterial Slippery => s_Slippery != null ? s_Slippery : s_Slippery = new PhysicsMaterial("PieceSlippery")
        {
            staticFriction = 0f, dynamicFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum,
            bounciness = 0.1f, bounceCombine = PhysicsMaterialCombine.Minimum,
        };

        public PieceShape Shape => shape;
        public Vector3 Size => size;
        public Color Color => color;
        public bool IsCore => isCore;
        public IReadOnlyList<Vector3Int> Cells => cells;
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
            // Gộp (không ghi đè) vì LevelLoader có thể đã thêm ốc của mảnh khác xuyên qua mảnh này (AddPin).
            foreach (var s in GetComponentsInChildren<Screw>())
                if (!_screws.Contains(s)) _screws.Add(s);

            // Các mảnh va chạm với nhau (kiểu Screwdom): mảnh treo tựa vào mảnh bên cạnh, mảnh rơi nảy khỏi vật thể.
            // Mảnh còn ≥ 2 ốc là kinematic nên giữa chúng không có va chạm, chỉ mảnh treo / đang rơi mới bị đẩy.
            // Mặt trơn (không ma sát): mảnh ráp khít mặt sát mặt vẫn trượt qua nhau được, không bị dính kẹt.
            foreach (var c in Colliders) c.sharedMaterial = Slippery;
            _rb.maxDepenetrationVelocity = MaxPushSpeed;

            UpdatePhysicsState();
        }

        private void Update()
        {
            if (_fallen && transform.position.y < -30f)
                Destroy(gameObject);

            // Mảnh rơi chỉ va chạm lúc đầu (nảy khỏi các mảnh bên cạnh), sau đó tắt collider để rơi xuyên hẳn ra ngoài,
            // không bị nằm lại trên nóc vật thể.
            if (_fallen && !_collidersOff && Time.time - _fallTime > FallCollideTime)
            {
                _collidersOff = true;
                foreach (var c in Colliders) c.enabled = false;
            }
            UpdateSeeThrough();
        }

        // ------------------------------------------------------------------
        // Booster Búa: phá vỡ cả khối
        // ------------------------------------------------------------------

        /// <summary>Búa phá được mảnh này không: mảnh lõi (khung) và mảnh đã rơi thì không.</summary>
        public bool CanShatter => !isCore && !_fallen;

        /// <summary>
        /// Búa đập vỡ mảnh: ốc đang gắn trên mảnh ở lại đúng chỗ (chuyển sang làm con của <paramref name="keepScrewsUnder"/>,
        /// thường là PuzzleObject, để vẫn xoay theo vật thể) và hết bị mảnh này che.
        /// Mảnh tắt va chạm ngay (để ốc phía sau hết bị chặn trong cùng frame), nổ hạt, văng ra, thu nhỏ rồi biến mất.
        /// </summary>
        public void Shatter(Transform keepScrewsUnder)
        {
            if (!CanShatter) return;

            foreach (var s in GetComponentsInChildren<Screw>())
                if (!s.IsRemoved) s.DetachFromPiece(keepScrewsUnder);

            foreach (var c in Colliders) c.enabled = false;
            _collidersOff = true;
            _seeThrough = false;
            _fallen = true;
            _fallTime = Time.time;
            if (_hinge != null) Destroy(_hinge);

            // Hiệu ứng: hạt màu mảnh toả ra ở tâm khung hình, rung camera.
            var r = body != null ? body.GetComponent<Renderer>() : GetComponentInChildren<Renderer>();
            Vector3 center = r != null ? r.bounds.center : transform.position;
            float sizeScale = r != null ? Mathf.Clamp(r.bounds.size.magnitude * 0.5f, 0.6f, 2f) : 1f;
            Effects.Burst(center, color, 40, sizeScale);
            Effects.Shake(0.15f, 0.25f);

            // Văng nhẹ ra ngoài và lộn vòng, đồng thời thu nhỏ dần cho gọn.
            transform.SetParent(null, true);
            _rb.isKinematic = false;
            _rb.angularDamping = 0.6f;
            _rb.maxAngularVelocity = 7f;
            _rb.AddForce(Vector3.up * 2.5f + Random.onUnitSphere * 1.5f, ForceMode.Impulse);
            _rb.AddTorque(Random.insideUnitSphere * 1.5f, ForceMode.Impulse);
            StartCoroutine(ShrinkAndDestroy(0.35f));
        }

        private System.Collections.IEnumerator ShrinkAndDestroy(float duration)
        {
            Vector3 start = transform.localScale;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                transform.localScale = start * (1f - t / duration);
                yield return null;
            }
            Destroy(gameObject);
        }

        /// <summary>Bật/tắt nhìn xuyên (ScrewInput gọi khi người chơi nhấn giữ / thả tay trên mảnh).</summary>
        public void SetSeeThrough(bool on)
        {
            if (_fallen) on = false;
            _seeThrough = on;
        }

        /// <summary>Chạy alpha dần về đích; đổi sang material trong suốt khi bắt đầu mờ, trả lại material thường khi đặc hẳn.</summary>
        private void UpdateSeeThrough()
        {
            float goal = _seeThrough ? GhostAlpha : 1f;
            if (Mathf.Approximately(_alpha, goal)) return;
            if (body == null) return;

            var r = body.GetComponent<Renderer>();
            if (s_GhostMaterial == null) s_GhostMaterial = Resources.Load<Material>("PieceGhost");
            if (r == null || s_GhostMaterial == null) return;

            // Material đặc (Opaque) không vẽ được độ trong, nên lúc mờ phải đổi sang material Transparent.
            if (_alpha >= 1f)
            {
                _normalMaterial = r.sharedMaterial;
                r.sharedMaterial = s_GhostMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            _alpha = Mathf.MoveTowards(_alpha, goal, GhostFadeSpeed * Time.deltaTime);

            if (_alpha >= 1f)
            {
                r.sharedMaterial = _normalMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            ApplyColor(r);
        }

        /// <param name="newCells">Chỉ dùng khi hình là Voxel (Size khi đó tự tính theo khung bao các ô). null = giữ ô cũ.</param>
        public void Setup(PieceShape newShape, Vector3 newSize, Color newColor, bool core, IEnumerable<Vector3Int> newCells = null)
        {
            shape = newShape;
            size = newSize;
            color = newColor;
            isCore = core;
            if (newCells != null) cells = new List<Vector3Int>(new HashSet<Vector3Int>(newCells));
            if (shape == PieceShape.Voxel && cells.Count == 0) cells.Add(Vector3Int.zero);   // voxel có ít nhất 1 ô
            ApplyVisuals();
        }

        /// <summary>Thay danh sách ô (Level Editor: vẽ voxel). Không đổi hình, màu.</summary>
        public void SetCells(IEnumerable<Vector3Int> newCells)
        {
            cells = new List<Vector3Int>(new HashSet<Vector3Int>(newCells));
            if (cells.Count == 0) cells.Add(Vector3Int.zero);
            ApplyVisuals();
        }

        public void SetSkin(Material material)
        {
            if (body == null || material == null) return;
            // Đang mờ thì chỉ nhớ skin mới, hết mờ sẽ tự gắn lại.
            if (_alpha < 1f) _normalMaterial = material;
            else body.GetComponent<Renderer>().sharedMaterial = material;
            ApplyVisuals();
        }

        /// <summary>Một ốc của mảnh khác xuyên qua mảnh này: tính là một ốc giữ mảnh.</summary>
        public void AddPin(Screw screw)
        {
            if (!_screws.Contains(screw)) _screws.Add(screw);
        }

        public void RemoveScrew(Screw screw)
        {
            if (!_screws.Remove(screw) || _fallen) return;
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
                // Cản xoay nhiều hơn và giới hạn tốc độ để mảnh lắc chậm, êm (trước đây quay quá nhanh, rối mắt).
                _rb.angularDamping = HangDamping;
                _rb.maxAngularVelocity = HangMaxSpeed;
                // Đẩy nhẹ để thấy ngay mảnh bắt đầu xoay quanh ốc.
                _rb.AddTorque(screw.forward * Random.Range(-HangKick, HangKick), ForceMode.Impulse);
            }
            else
            {
                if (_hinge != null) Destroy(_hinge);
                // Rơi thì trả lại cản và tốc độ thường để mảnh lộn vòng tự nhiên.
                _rb.angularDamping = 0.6f;
                _rb.maxAngularVelocity = 7f;
                _seeThrough = false;   // mảnh đã rơi thì đặc lại
                _fallen = true;
                _fallTime = Time.time;   // collider còn bật thêm FallCollideTime giây để nảy khỏi mảnh khác (xem Update)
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
            if (shape == PieceShape.Voxel && cells.Count == 0) cells.Add(Vector3Int.zero);
            // Trong OnValidate không được thêm component. Thiếu BoxCollider cho hình ghép (L, T, chữ thập)
            // thì đợi Editor rảnh rồi dựng lại.
            if (!ApplyVisuals(false))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.delayCall += () => { if (this != null) ApplyVisuals(); };
#endif
            }
        }

        /// <summary>
        /// Độ dày mảnh theo một hướng (thế giới): bề dày khung bao của mảnh đo dọc hướng đó.
        /// Ốc đặt trên mặt phẳng của mảnh thì đây đúng bằng quãng thân ốc đi xuyên qua chính mảnh này.
        /// </summary>
        public float ThicknessAlong(Vector3 worldDir)
        {
            Vector3 d = transform.InverseTransformDirection(worldDir.normalized);
            return Mathf.Abs(d.x) * size.x + Mathf.Abs(d.y) * size.y + Mathf.Abs(d.z) * size.z;
        }

        /// <summary>Gán mesh, scale và collider theo hình. Trả về false nếu còn thiếu collider mà không được phép thêm.</summary>
        private bool ApplyVisuals(bool canAddComponents = true)
        {
            if (body == null) return true;

            var mf = body.GetComponent<MeshFilter>();
            var boxes = body.GetComponents<BoxCollider>();
            var meshCol = body.GetComponent<MeshCollider>();
            bool complete = true;

            // Hình ghép từ nhiều hộp (L, T, chữ thập, voxel) cần nhiều BoxCollider: thêm cho đủ nếu được phép.
            var parts = shape == PieceShape.Voxel ? ShapeMeshes.VoxelBoxes(cells, CellSize) : ShapeMeshes.ColliderBoxes(shape);
            if (parts.Length > boxes.Length)
            {
                if (canAddComponents)
                {
                    for (int i = boxes.Length; i < parts.Length; i++) body.gameObject.AddComponent<BoxCollider>();
                    boxes = body.GetComponents<BoxCollider>();
                }
                else complete = false;
            }
            foreach (var b in boxes) b.enabled = false;
            if (meshCol != null) meshCol.enabled = false;

            if (shape == PieceShape.Cylinder)
            {
                if (mf != null) mf.sharedMesh = cylinderMesh;
                // Mesh Cylinder của Unity cao 2 đơn vị, nên scale Y = chiều cao / 2.
                body.localScale = new Vector3(size.x, size.y * 0.5f, size.z);
                if (meshCol != null) { meshCol.sharedMesh = cylinderMesh; meshCol.convex = true; meshCol.enabled = !_collidersOff; }
            }
            else if (shape == PieceShape.Voxel)
            {
                // Voxel: mesh ở toạ độ thật nên Body không scale. Size = khung bao các ô (ThicknessAlong dùng để tính thân ốc).
                size = ShapeMeshes.VoxelBounds(cells, CellSize).size;
                // Lớp chống chớp theo thứ tự mảnh trong vật thể: các mảnh cùng màn luôn khác lớp nhau.
                // Tính một lần rồi giữ, để mảnh đã tách khỏi vật thể (đổi thứ tự con) không bị đổi mesh giữa chừng.
                if (_depthLayer < 0) _depthLayer = transform.GetSiblingIndex() % ShapeMeshes.VoxelDepthLayers;
                if (mf != null) mf.sharedMesh = ShapeMeshes.VoxelMesh(cells, CellSize, _depthLayer);
                body.localScale = Vector3.one;
                for (int i = 0; i < parts.Length && i < boxes.Length; i++)
                {
                    boxes[i].center = parts[i].center;
                    boxes[i].size = parts[i].size;
                    boxes[i].enabled = !_collidersOff;
                }
            }
            else if (shape == PieceShape.Box)
            {
                // Hộp bo cạnh nhẹ (kiểu đồ chơi nhựa), thay cho Cube gốc (boxMesh) trước đây.
                if (mf != null) mf.sharedMesh = ShapeMeshes.RoundedUnitBox(size);
                body.localScale = size;
                if (boxes.Length > 0) { boxes[0].size = Vector3.one; boxes[0].center = Vector3.zero; boxes[0].enabled = !_collidersOff; }
            }
            else
            {
                // Lăng trụ: mesh đơn vị sinh bằng code, Body scale theo Size.
                var mesh = ShapeMeshes.Get(shape);
                if (mf != null) mf.sharedMesh = mesh;
                body.localScale = size;
                if (ShapeMeshes.IsConvex(shape))
                {
                    if (meshCol != null) { meshCol.sharedMesh = mesh; meshCol.convex = true; meshCol.enabled = !_collidersOff; }
                }
                else
                {
                    // Hình lõm: MeshCollider lõm không dùng được khi mảnh treo/rơi (Rigidbody động), nên ghép bằng hộp.
                    for (int i = 0; i < parts.Length && i < boxes.Length; i++)
                    {
                        boxes[i].center = parts[i].center;
                        boxes[i].size = parts[i].size;
                        boxes[i].enabled = !_collidersOff;
                    }
                }
            }

            var r = body.GetComponent<Renderer>();
            if (r != null) ApplyColor(r);
            return complete;
        }

        /// <summary>Gán màu mảnh (kèm độ đặc hiện tại) qua MaterialPropertyBlock, không tạo material mới.</summary>
        private void ApplyColor(Renderer r)
        {
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            var c = color;
            c.a = _alpha;
            block.SetColor("_BaseColor", c);
            r.SetPropertyBlock(block);
        }
    }
}
