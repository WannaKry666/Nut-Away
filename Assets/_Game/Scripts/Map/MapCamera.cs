using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace NutAway
{
    /// <summary>
    /// Camera của bản đồ 3D: nhìn chếch xuống con đường, kéo dọc màn hình để trượt dọc đường, có quán tính.
    /// Chạm (không kéo) vào nút level đã mở thì chơi level đó.
    ///
    /// Camera không xoay theo đường; nó chỉ dịch theo Z (độ sâu) và theo X để bám tâm đường.
    /// </summary>
    public class MapCamera : MonoBehaviour
    {
        [SerializeField] private Camera cam;
        [SerializeField] private LevelMap3D map;
        [SerializeField] private HomeUI home;

        [Header("Góc nhìn")]
        [SerializeField] private float pitch = 22f;        // nhìn xuống bao nhiêu độ
        [SerializeField] private float height = 5.2f;
        [SerializeField] private float back = 7.5f;        // lùi sau điểm đang nhìn bao xa (theo Z)
        [SerializeField] private float followX = 0.6f;     // bám tâm đường theo X bao nhiêu (1 = bám hẳn)
        [Tooltip("Level hiện tại nằm cách điểm nhìn bao xa về phía camera, để nó ở nửa dưới màn hình.")]
        [SerializeField] private float focusOffset = -0.3f;

        [Header("Kéo")]
        [SerializeField] private float unitsPerScreen = 14f;   // kéo hết chiều cao màn hình thì trượt bao nhiêu đơn vị
        [SerializeField] private float tapThreshold = 12f;
        [SerializeField] private float damping = 4f;

        private float _z;            // điểm đang nhìn (độ sâu trên đường)
        private float _velocity;
        private bool _pressed, _dragging;
        private Vector2 _pressPos, _lastPos;

        private void Start()
        {
            if (cam == null) cam = Camera.main;
            var current = map.Nodes[Mathf.Min(map.CurrentIndex, map.Nodes.Count - 1)];
            _z = Mathf.Clamp(current.transform.position.z + focusOffset, MinZ, MaxZ);
            Apply();
        }

        private float MinZ => focusOffset;                 // không lùi quá level 1
        private float MaxZ => map.LastZ;

        private void Update()
        {
            HandlePointer();
            if (!_pressed)
            {
                _z += _velocity * Time.unscaledDeltaTime;
                _velocity *= Mathf.Exp(-damping * Time.unscaledDeltaTime);
            }
            // Ra ngoài giới hạn thì kéo về nhẹ nhàng.
            float clamped = Mathf.Clamp(_z, MinZ, MaxZ);
            if (!_pressed && !Mathf.Approximately(clamped, _z))
            {
                _z = Mathf.Lerp(_z, clamped, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
                _velocity = 0f;
            }
            Apply();
        }

        private void Apply()
        {
            float x = map.PathX(_z) * followX;
            cam.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            cam.transform.position = new Vector3(x, height, _z - back);
        }

        private void HandlePointer()
        {
            var pointer = Pointer.current;
            if (pointer == null) return;
            Vector2 pos = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;   // bấm lên UI
                _pressed = true;
                _dragging = false;
                _pressPos = _lastPos = pos;
                _velocity = 0f;
            }
            if (!_pressed) return;

            if (pointer.press.isPressed)
            {
                if (!_dragging && (pos - _pressPos).magnitude > tapThreshold) _dragging = true;
                if (_dragging)
                {
                    // Kéo ngón tay lên = đẩy mặt đất ra xa = camera lùi lại (và ngược lại).
                    float dz = -(pos.y - _lastPos.y) / Screen.height * unitsPerScreen;
                    // Cho kéo lố một chút ở hai đầu nhưng nặng dần.
                    if (_z < MinZ || _z > MaxZ) dz *= 0.35f;
                    _z += dz;
                    if (Time.unscaledDeltaTime > 0f) _velocity = Mathf.Lerp(_velocity, dz / Time.unscaledDeltaTime, 0.5f);
                }
                _lastPos = pos;
            }

            if (pointer.press.wasReleasedThisFrame)
            {
                if (!_dragging) Tap(pos);
                _pressed = false;
                _dragging = false;
            }
        }

        private void Tap(Vector2 screenPos)
        {
            if (!Physics.Raycast(cam.ScreenPointToRay(screenPos), out var hit, 200f)) return;
            var node = hit.collider.GetComponentInParent<MapNode3D>();
            if (node == null) return;
            if (node.State == MapNodeState.Locked)
            {
                node.Shake();
                Sfx.Play(SfxType.Blocked);
                return;
            }
            Sfx.Play(SfxType.Click);
            home.PlayLevel(node.Index);
        }
    }
}
