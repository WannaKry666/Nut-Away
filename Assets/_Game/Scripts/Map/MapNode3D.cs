using System.Collections;
using TMPro;
using UnityEngine;

namespace NutAway
{
    public enum MapNodeState { Done, Current, Locked }

    /// <summary>
    /// Một nút level trên bản đồ 3D: bệ tròn, trên là con ốc, kèm số level.
    ///   Done    : đầu ốc vàng nằm sát bệ (đã vặn vào).
    ///   Current : con ốc màu xanh dựng cao, nhún lên xuống và xoay chậm, có vòng sáng dưới chân.
    ///   Locked  : mọi thứ màu xám, số mờ.
    /// Cấu trúc prefab (Prefabs/Map/MapNode3D):
    ///   MapNode3D (script này + SphereCollider để chạm)
    ///     Pedestal, Hole        — bệ và lỗ ốc
    ///     Glow                  — vòng sáng (chỉ bật ở level hiện tại)
    ///     Screw                 — điểm xoay của con ốc
    ///       Head, Shaft, SlotA, SlotB
    ///     Label (TextMeshPro 3D)
    /// </summary>
    public class MapNode3D : MonoBehaviour
    {
        [SerializeField] private Transform screw;
        [SerializeField] private Renderer[] screwBody;   // đầu + thân ốc (tô màu chính)
        [SerializeField] private Renderer[] screwSlot;   // rãnh chữ thập (tô màu sẫm)
        [SerializeField] private Renderer pedestal;
        [SerializeField] private Renderer glow;
        [SerializeField] private TMP_Text label;

        [Header("Màu")]
        [SerializeField] private Color doneColor = new Color(1f, 0.78f, 0.24f);
        [SerializeField] private Color currentColor = new Color(0.27f, 0.55f, 0.95f);
        [SerializeField] private Color lockedColor = new Color(0.66f, 0.68f, 0.72f);
        [SerializeField] private Color pedestalColor = new Color(0.96f, 0.84f, 0.6f);
        [SerializeField] private Color lockedPedestal = new Color(0.82f, 0.8f, 0.76f);

        [Header("Dáng ốc hiện tại")]
        [SerializeField] private float raise = 0.9f;      // ốc hiện tại nhô cao bao nhiêu
        [SerializeField] private float bob = 0.15f;       // biên độ nhún
        [SerializeField] private float spin = 60f;        // độ/giây

        public int Index { get; private set; }
        public MapNodeState State { get; private set; }

        private Vector3 _screwBase;
        private Camera _cam;
        private bool _shaking;
        private float _glowHeight;
        private Color _labelColor = Color.white;

        public void Setup(int index, MapNodeState state)
        {
            Index = index;
            State = state;
            name = $"Node_{index + 1}";
            label.text = (index + 1).ToString();
            _screwBase = screw.localPosition;
            _glowHeight = glow.transform.localScale.y;

            Color body = state == MapNodeState.Done ? doneColor : state == MapNodeState.Current ? currentColor : lockedColor;
            foreach (var r in screwBody) LevelMap3D.Tint(r, body);
            foreach (var r in screwSlot) LevelMap3D.Tint(r, Color.Lerp(body, Color.black, 0.35f));
            LevelMap3D.Tint(pedestal, state == MapNodeState.Locked ? lockedPedestal : pedestalColor);
            LevelMap3D.Tint(glow, new Color(1f, 0.95f, 0.6f));
            glow.gameObject.SetActive(state == MapNodeState.Current);

            if (state == MapNodeState.Current)
            {
                screw.localScale = Vector3.one * 1.25f;
                label.fontSize *= 1.3f;
            }
            _labelColor = state == MapNodeState.Locked ? new Color(1f, 1f, 1f, 0.6f) : Color.white;
            label.color = _labelColor;
        }

        /// <summary>
        /// Shader TextMeshPro không nhận fog, nên tự tính hệ số fog tuyến tính theo độ sâu camera
        /// (giống cách bệ/ốc bị fog) rồi hoà màu chữ vào màu fog và giảm alpha.
        /// </summary>
        private void ApplyFogToLabel()
        {
            if (!RenderSettings.fog || RenderSettings.fogMode != FogMode.Linear)
            {
                label.color = _labelColor;
                return;
            }
            float depth = Vector3.Dot(label.transform.position - _cam.transform.position, _cam.transform.forward);
            float start = RenderSettings.fogStartDistance, end = RenderSettings.fogEndDistance;
            float f = end > start ? Mathf.Clamp01((depth - start) / (end - start)) : 0f;
            Color c = Color.Lerp(_labelColor, RenderSettings.fogColor, f);
            c.a = _labelColor.a * (1f - f);
            label.color = c;
        }

        private void Update()
        {
            if (_cam == null) _cam = Camera.main;
            // Chữ số luôn quay mặt về camera (kiểu "billboard").
            if (_cam != null)
            {
                label.transform.rotation = _cam.transform.rotation;
                ApplyFogToLabel();
            }

            if (State != MapNodeState.Current) return;
            float t = Time.unscaledTime;
            screw.localPosition = _screwBase + Vector3.up * (raise + Mathf.Sin(t * 3f) * bob);
            screw.Rotate(Vector3.up, spin * Time.unscaledDeltaTime, Space.Self);
            float g = 1f + Mathf.Sin(t * 3f) * 0.08f;
            glow.transform.localScale = new Vector3(2f * g, _glowHeight, 2f * g);   // chỉ phồng theo mặt đất
        }

        /// <summary>Lắc nhẹ khi chạm vào level chưa mở.</summary>
        public void Shake()
        {
            if (!_shaking) StartCoroutine(ShakeRoutine());
        }

        private IEnumerator ShakeRoutine()
        {
            _shaking = true;
            Quaternion start = screw.localRotation;
            for (float t = 0; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                float a = Mathf.Sin(t * 50f) * 12f * (1f - t / 0.35f);
                screw.localRotation = start * Quaternion.Euler(0f, 0f, a);
                yield return null;
            }
            screw.localRotation = start;
            _shaking = false;
        }
    }
}
