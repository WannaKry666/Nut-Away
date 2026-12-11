using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Bàn tay UI chỉ vào một con ốc trong thế giới 3D (booster Gợi ý, hướng dẫn chạm ốc).
    /// Mỗi frame đổi vị trí 3D của ốc ra toạ độ màn hình rồi đặt đầu ngón tay ngay dưới ốc, nhún lên xuống cho dễ thấy.
    ///
    /// Tạo bằng code lúc chạy (không cần dựng sẵn trong scene): <see cref="For"/> tìm Canvas của GameUI rồi
    /// thêm một Image "Pointer" làm con cuối cùng để nằm trên HUD.
    /// Tự ẩn khi: ốc đã tháo, hết thời gian, game tạm dừng / thắng / thua, hoặc ốc ra sau camera.
    /// </summary>
    public class WorldPointer : MonoBehaviour
    {
        private const float HandSize = 150f;
        private const float Bob = 22f;            // biên độ nhún (đơn vị canvas)
        private static readonly Vector2 TipPivot = new Vector2(0.40f, 0.94f);   // đầu ngón trỏ trong ảnh icon_hand (bản Meshy)

        private static WorldPointer _instance;

        private RectTransform _canvasRect;
        private RectTransform _hand;
        private Image _image;
        private Camera _cam;
        private Screw _screw;          // đang chỉ một con ốc trên vật thể (tự ẩn khi ốc bị tháo)
        private Transform _target;     // hoặc chỉ một vật bất kỳ: mảnh, ốc trong khay...
        private float _until;

        /// <summary>Bàn tay của scene hiện tại (tạo ở lần gọi đầu). Null nếu scene không có GameUI.</summary>
        public static WorldPointer For()
        {
            if (_instance != null) return _instance;
            var ui = FindAnyObjectByType<GameUI>();
            if (ui == null) return null;
            var canvas = ui.GetComponentInParent<Canvas>().rootCanvas;

            var go = new GameObject("Pointer", typeof(RectTransform), typeof(Image), typeof(WorldPointer));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas.transform, false);
            rt.SetAsLastSibling();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = TipPivot;
            rt.sizeDelta = Vector2.one * HandSize;
            rt.localRotation = Quaternion.Euler(0f, 0f, 18f);   // nghiêng nhẹ trông tự nhiên hơn

            _instance = go.GetComponent<WorldPointer>();
            _instance._canvasRect = (RectTransform)canvas.transform;
            _instance._hand = rt;
            _instance._image = go.GetComponent<Image>();
            _instance._image.sprite = UITheme.Current.hand;
            _instance._image.raycastTarget = false;   // không chặn chạm
            _instance._cam = Camera.main;
            _instance.SetVisible(false);
            return _instance;
        }

        /// <summary>Chỉ vào <paramref name="screw"/> trong <paramref name="duration"/> giây (thời gian thực).</summary>
        public void Point(Screw screw, float duration)
        {
            _screw = screw;
            _target = null;
            _until = Time.unscaledTime + duration;
            transform.SetAsLastSibling();   // nằm trên lớp hướng dẫn (nếu có)
            Update();
        }

        public void Hide()
        {
            _screw = null;
            _target = null;
            SetVisible(false);
        }

        /// <summary>Đang chỉ vào ốc này.</summary>
        public bool IsPointing(Screw screw) => _screw != null && _screw == screw;

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void SetVisible(bool on)
        {
            if (_image.enabled != on) _image.enabled = on;
        }

        /// <summary>
        /// Chỉ vào một vật bất kỳ (mảnh, ốc đang nằm trong khay...). Với mảnh thì chỉ vào tâm khung hình của nó.
        /// Đưa bàn tay lên trên cùng Canvas để không bị lớp hướng dẫn che.
        /// </summary>
        public void PointAt(Transform target, float duration)
        {
            _screw = null;
            _target = target;
            _until = Time.unscaledTime + duration;
            transform.SetAsLastSibling();
            Update();
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            bool alive = Time.unscaledTime < _until &&
                         ((_screw != null && !_screw.IsRemoved) || (_screw == null && _target != null));
            if (!alive) { if (_screw != null || _target != null) Hide(); return; }
            if (GameManager.Paused || (gm != null && gm.State != GameState.Playing)) { SetVisible(false); return; }

            // Điểm cần chỉ: đầu ốc (nhô ra khỏi mặt mảnh một chút theo hướng rút), hoặc tâm vật được chỉ.
            Vector3 world = _screw != null ? _screw.transform.position + _screw.Outward * 0.15f : Center(_target);
            Vector3 screen = _cam.WorldToScreenPoint(world);
            if (screen.z <= 0f) { SetVisible(false); return; }   // nằm sau camera

            // Canvas "Screen Space - Overlay" → camera truyền vào là null.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out var local);
            float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f)) * Bob;
            _hand.anchoredPosition = local + new Vector2(0f, -bob);
            SetVisible(true);
        }

        /// <summary>Tâm khung hình (bounds) của vật: mảnh voxel có gốc toạ độ lệch khỏi tâm nên không dùng position.</summary>
        private static Vector3 Center(Transform t)
        {
            var r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }
    }
}
