using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace NutAway
{
    /// <summary>
    /// Điều khiển xoay vật thể 3D (PuzzleObject) và zoom camera.
    ///
    /// - Nhấn rồi thả mà gần như không di chuyển → là "chạm": phát sự kiện <see cref="Tapped"/> (ScrewInput nghe để tháo ốc).
    /// - Nhấn rồi kéo quá <see cref="tapThreshold"/> pixel → là "kéo": xoay vật thể kiểu trackball:
    ///     kéo ngang = xoay quanh trục up của camera, kéo dọc = xoay quanh trục right của camera.
    ///   Vì xoay theo trục của camera (không theo trục của vật thể) nên kéo hướng nào vật thể quay đúng hướng đó,
    ///   dù vật thể đang lộn ngược.
    /// - Thả tay khi đang kéo → vật thể quay tiếp rồi chậm dần (quán tính).
    /// - Lăn chuột, chụm 2 ngón, hoặc kéo thanh zoom dọc (ZoomSlider) → zoom (đổi khoảng cách camera).
    ///
    /// PuzzleObject có Rigidbody kinematic, được xoay bằng MoveRotation trong FixedUpdate,
    /// để các mảnh đang treo bằng HingeJoint (nối vào Rigidbody này) xoay theo đúng cách.
    /// </summary>
    public class ObjectRotator : MonoBehaviour
    {
        [SerializeField] private Camera cam;

        [Tooltip("Rigidbody (kinematic) của vật thể cần xoay.")]
        [SerializeField] private Rigidbody target;

        [Tooltip("Kéo hết chiều cao màn hình thì xoay bao nhiêu độ.")]
        [SerializeField] private float degreesPerScreen = 300f;

        [Tooltip("Di chuyển quá bao nhiêu pixel thì tính là kéo chứ không phải chạm.")]
        [SerializeField] private float tapThreshold = 12f;

        [Tooltip("Quán tính tắt dần nhanh hay chậm (càng lớn càng nhanh dừng).")]
        [SerializeField] private float inertiaDamping = 5f;

        [Tooltip("Tốc độ quay lúc mới vào level (độ/giây, quanh trục đứng) để người chơi biết là xoay được.")]
        [SerializeField] private float introSpin = 150f;

        [Tooltip("Phần màn hình phía trên dành cho HUD, hộp và khay (tính theo chiều cao màn hình).")]
        [SerializeField, Range(0f, 0.6f)] private float safeTop = 0.36f;

        [Tooltip("Phần màn hình phía dưới dành cho thanh booster.")]
        [SerializeField, Range(0f, 0.4f)] private float safeBottom = 0.12f;

        [Tooltip("Lề hai bên (tính theo chiều rộng màn hình).")]
        [SerializeField, Range(0f, 0.2f)] private float safeSide = 0.04f;

        [Tooltip("Lăn chuột 1 nấc thì zoom bao nhiêu phần trăm.")]
        [SerializeField] private float scrollZoom = 0.1f;
        /// <summary>Người chơi chạm (không kéo) tại vị trí màn hình này.</summary>
        public event Action<Vector2> Tapped;

        /// <summary>Phát ra khi người chơi bắt đầu kéo để xoay (dùng để tắt gợi ý "kéo để xoay").</summary>
        public event Action DragStarted;

        /// <summary>Người chơi bắt đầu nhấn (1 ngón) tại vị trí màn hình này (dùng để nhìn xuyên mảnh khi giữ tay).</summary>
        public event Action<Vector2> Pressed;

        /// <summary>Kết thúc lần nhấn: thả tay, chuyển sang chụm 2 ngón, hoặc game tạm dừng.</summary>
        public event Action Released;

        /// <summary>ObjectRotator của scene đang chạy (để Effects.Shake tìm được camera).</summary>
        public static ObjectRotator Current { get; private set; }

        private float _shakeStrength, _shakeTime, _shakeDuration;

        public bool IsDragging { get; private set; }

        private Quaternion _rotation;
        private Vector2 _velocity;            // tốc độ xoay hiện tại (độ/giây) theo 2 trục kéo
        private bool _pressed;
        private Vector2 _pressPos, _lastPos;
        private float _distance, _minDistance, _maxDistance;
        private float _lastPinch;
        // Xoay tự động tới một hướng (booster Gợi ý). _faceTime < 0 = không chạy.
        private Quaternion _faceFrom, _faceTo;
        private float _faceTime = -1f, _faceDuration;

        // Xoay khoe một vòng quanh trục đứng của camera (màn ăn mừng). _spinTime < 0 = không chạy.
        private Quaternion _spinFrom;
        private float _spinTime = -1f, _spinDuration, _spinDegrees;

        /// <summary>Góc xoay của vật thể lúc bắt đầu level (mặt trước của mô hình quay về camera).</summary>
        public Quaternion StartRotation { get; private set; }

        private void Awake()
        {
            if (cam == null) cam = Camera.main;
            Current = this;
        }

        private void Start()
        {
            _rotation = target.rotation;
            StartRotation = _rotation;
            FitCamera();
            _velocity = new Vector2(-introSpin, 0f);
        }

        /// <summary>Đặt camera vừa khung vật thể. Gọi lại khi đổi level.</summary>
        public void FitCamera()
        {
            var renderers = target.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            // Bán kính = khoảng cách từ tâm xoay tới góc xa nhất của vật thể.
            // Vật thể xoay được mọi hướng, nên coi nó như một quả cầu bán kính này.
            float radius = 0f;
            foreach (var r in renderers)
            {
                var b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    radius = Mathf.Max(radius, Vector3.Distance(target.position, corner));
                }
            }

            // Quả cầu phải nằm gọn trong vùng trống giữa màn hình (trừ HUD/hộp/khay phía trên và booster phía dưới).
            // Ở khoảng cách d, màn hình cao 2·d·tan(nửa góc nhìn dọc), rộng bằng chiều cao nhân aspect.
            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float usableH = 1f - safeTop - safeBottom;
            float usableW = 1f - 2f * safeSide;
            float byHeight = radius / (usableH * tanV);
            float byWidth = radius / (usableW * tanV * cam.aspect);
            _distance = Mathf.Max(byHeight, byWidth) * 1.08f;   // thêm chút lề vì phối cảnh làm quả cầu trông to hơn
            _minDistance = _distance * 0.55f;
            _maxDistance = _distance * 1.5f;
            UpdateCamera();
        }

        /// <summary>
        /// Mức zoom từ 0 (xa nhất) tới 1 (gần nhất), dùng cho thanh trượt zoom (ZoomSlider).
        /// Tính theo logarit của khoảng cách để kéo đều tay ở cả hai đầu (giống cảm giác chụm 2 ngón).
        /// </summary>
        public float Zoom01
        {
            get
            {
                if (_minDistance <= 0f || _maxDistance <= _minDistance) return 0.5f;
                return Mathf.InverseLerp(Mathf.Log(_maxDistance), Mathf.Log(_minDistance), Mathf.Log(_distance));
            }
            set
            {
                if (_minDistance <= 0f || _maxDistance <= _minDistance) return;
                _distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(_maxDistance), Mathf.Log(_minDistance), Mathf.Clamp01(value)));
            }
        }

        private void Update()
        {
            // Game tạm dừng (popup Cài đặt đang mở): bỏ thao tác đang dở, không xoay.
            if (GameManager.Paused) { EndPress(); _velocity = Vector2.zero; return; }

            // Đã thắng/thua: không cho kéo xoay nữa (màn ăn mừng tự điều khiển vật thể).
            var gm = GameManager.Instance;
            bool playing = gm == null || gm.State == GameState.Playing;
            if (playing) { if (!HandlePinch()) HandlePointer(); }
            else EndPress();
            HandleScroll();

            UpdateFace();
            UpdateSpin();

            // Quán tính: khi không giữ tay thì vật thể quay tiếp theo _velocity rồi chậm dần.
            if (!_pressed || !IsDragging)
            {
                Rotate(_velocity * Time.deltaTime);
                _velocity *= Mathf.Exp(-inertiaDamping * Time.deltaTime);
            }
            UpdateCamera();
        }

        private void FixedUpdate()
        {
            // Xoay qua Rigidbody để vật lý (bản lề) biết vật thể đang chuyển động.
            target.MoveRotation(_rotation);
        }

        private void HandlePointer()
        {
            var pointer = Pointer.current;
            if (pointer == null) return;
            Vector2 pos = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                // Bấm lên UI (nút, panel) thì bỏ qua.
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
                _pressed = true;
                IsDragging = false;
                _pressPos = _lastPos = pos;
                _velocity = Vector2.zero;   // chạm vào là "giữ" vật thể lại
                _faceTime = -1f;            // đang tự xoay (Gợi ý) thì dừng, nhường tay người chơi
                Pressed?.Invoke(pos);
            }

            if (!_pressed) return;

            if (pointer.press.isPressed)
            {
                if (!IsDragging && (pos - _pressPos).magnitude > tapThreshold) { IsDragging = true; DragStarted?.Invoke(); }
                if (IsDragging)
                {
                    Vector2 deg = (pos - _lastPos) * degreesPerScreen / Screen.height;
                    Rotate(deg);
                    // Ghi lại tốc độ kéo (làm mượt) để dùng làm quán tính khi thả tay.
                    if (Time.deltaTime > 0f) _velocity = Vector2.Lerp(_velocity, deg / Time.deltaTime, 0.5f);
                }
                _lastPos = pos;
            }

            if (pointer.press.wasReleasedThisFrame)
            {
                if (!IsDragging) { _velocity = Vector2.zero; Tapped?.Invoke(pos); }
                EndPress();
            }
        }

        /// <summary>Kết thúc thao tác nhấn hiện tại (nếu có) và báo <see cref="Released"/>.</summary>
        private void EndPress()
        {
            bool was = _pressed;
            _pressed = false;
            IsDragging = false;
            if (was) Released?.Invoke();
        }

        /// <summary>
        /// Xoay êm vật thể trong <paramref name="duration"/> giây để hướng <paramref name="worldDir"/> (toạ độ thế giới,
        /// ví dụ hướng rút của một con ốc) quay thẳng về phía camera. Người chơi chạm vào màn hình thì dừng ngay.
        /// Dùng thời gian thực nên vẫn chạy khi đang có popup.
        /// </summary>
        public void FaceDirection(Vector3 worldDir, float duration = 0.5f)
        {
            if (worldDir.sqrMagnitude < 1e-6f) return;
            Vector3 toCam = -cam.transform.forward;
            // Phép xoay ngắn nhất đưa worldDir về toCam, áp lên góc xoay hiện tại.
            var delta = Quaternion.FromToRotation(worldDir.normalized, toCam);
            _faceFrom = _rotation;
            _faceTo = Quaternion.Normalize(delta * _rotation);
            _faceDuration = Mathf.Max(duration, 0.01f);
            _faceTime = 0f;
            _velocity = Vector2.zero;   // tắt quán tính, kẻo nó kéo vật thể lệch đi
        }

        /// <summary>Đang tự xoay theo <see cref="FaceDirection"/>.</summary>
        public bool IsFacing => _faceTime >= 0f;

        private void UpdateFace()
        {
            if (_faceTime < 0f) return;
            _faceTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_faceTime / _faceDuration);
            float e = 1f - (1f - t) * (1f - t) * (1f - t);   // ease-out: nhanh lúc đầu, chậm dần khi tới nơi
            _rotation = Quaternion.Normalize(Quaternion.Slerp(_faceFrom, _faceTo, e));
            if (t >= 1f) _faceTime = -1f;
        }

        /// <summary>Đặt ngay góc xoay của vật thể (không tween), dừng mọi chuyển động đang có.</summary>
        public void SetView(Quaternion rotation)
        {
            _rotation = Quaternion.Normalize(rotation);
            target.rotation = _rotation;
            _velocity = Vector2.zero;
            _faceTime = _spinTime = -1f;
        }

        /// <summary>Xoay khoe <paramref name="degrees"/> độ quanh trục đứng của camera trong <paramref name="duration"/> giây.</summary>
        public void Spin(float degrees, float duration)
        {
            _spinFrom = _rotation;
            _spinDegrees = degrees;
            _spinDuration = Mathf.Max(duration, 0.01f);
            _spinTime = 0f;
            _velocity = Vector2.zero;
        }

        private void UpdateSpin()
        {
            if (_spinTime < 0f) return;
            _spinTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_spinTime / _spinDuration);
            float e = t * t * (3f - 2f * t);   // smoothstep: chậm – nhanh – chậm
            _rotation = Quaternion.Normalize(Quaternion.AngleAxis(-_spinDegrees * e, cam.transform.up) * _spinFrom);
            if (t >= 1f) _spinTime = -1f;
        }

        /// <summary>Rung camera trong <paramref name="duration"/> giây.</summary>
        public void Shake(float strength, float duration)
        {
            _shakeStrength = Mathf.Max(strength, _shakeTime > 0f ? _shakeStrength : 0f);
            _shakeDuration = _shakeTime = Mathf.Max(duration, 0.01f);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Chụm/mở 2 ngón để zoom. Trả về true nếu đang có 2 ngón trên màn hình.</summary>
        private bool HandlePinch()
        {
            var ts = Touchscreen.current;
            if (ts == null) return false;
            var t0 = ts.touches[0];
            var t1 = ts.touches[1];
            if (!t0.press.isPressed || !t1.press.isPressed) { _lastPinch = 0f; return false; }

            float d = Vector2.Distance(t0.position.ReadValue(), t1.position.ReadValue());
            if (_lastPinch > 0f && d > 0f) _distance = Mathf.Clamp(_distance * _lastPinch / d, _minDistance, _maxDistance);
            _lastPinch = d;

            // Đang chụm thì huỷ thao tác 1 ngón (không tính là chạm/kéo).
            EndPress();
            return true;
        }

        private void HandleScroll()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            float y = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(y) < 0.01f) return;
            // Mỗi nấc chuột thường là 120 (Windows) hoặc 1, nên chỉ lấy dấu.
            _distance = Mathf.Clamp(_distance * (1f - Mathf.Sign(y) * scrollZoom), _minDistance, _maxDistance);
        }

        /// <summary>Xoay thêm theo độ kéo: x quanh trục up của camera, y quanh trục right của camera.</summary>
        private void Rotate(Vector2 deg)
        {
            var t = cam.transform;
            if (float.IsNaN(deg.x) || float.IsNaN(deg.y)) return;
            _rotation = Quaternion.AngleAxis(-deg.x, t.up) * Quaternion.AngleAxis(deg.y, t.right) * _rotation;
            // Nhân quaternion liên tục mỗi frame làm sai số làm tròn cộng dồn, độ dài lệch khỏi 1
            // → MoveRotation báo "Rotation quaternions must be unit length". Chuẩn hoá lại sau mỗi lần xoay.
            _rotation = Quaternion.Normalize(_rotation);
        }

        private void UpdateCamera()
        {
            var t = cam.transform;
            // Camera nhìn thẳng vào tâm vật thể, rồi dịch lên một chút để vật thể nằm thấp hơn giữa màn hình.
            float visibleHeight = 2f * _distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            // Tâm vùng trống lệch xuống so với giữa màn hình một đoạn (safeTop - safeBottom) / 2.
            float offsetY = (safeTop - safeBottom) * 0.5f;
            t.position = target.position - t.forward * _distance + t.up * (visibleHeight * offsetY);

            // Rung: lệch ngẫu nhiên, nhỏ dần về 0 trong thời gian rung.
            if (_shakeTime > 0f)
            {
                _shakeTime -= Time.deltaTime;
                float k = Mathf.Clamp01(_shakeTime / _shakeDuration);
                t.position += (t.right * UnityEngine.Random.Range(-1f, 1f) + t.up * UnityEngine.Random.Range(-1f, 1f)) * _shakeStrength * k;
            }
        }
    }
}
