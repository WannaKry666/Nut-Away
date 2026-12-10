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
        private static readonly Vector2 TipPivot = new Vector2(0.42f, 0.92f);   // đầu ngón trỏ trong ảnh icon_hand

        private static WorldPointer _instance;

        private RectTransform _canvasRect;
        private RectTransform _hand;
        private Image _image;
        private Camera _cam;
        private Screw _screw;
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
            _until = Time.unscaledTime + duration;
            Update();
        }

        public void Hide()
        {
            _screw = null;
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

        private void Update()
        {
            var gm = GameManager.Instance;
            bool alive = _screw != null && !_screw.IsRemoved && Time.unscaledTime < _until;
            if (!alive) { if (_screw != null) Hide(); return; }
            if (GameManager.Paused || (gm != null && gm.State != GameState.Playing)) { SetVisible(false); return; }

            // Điểm cần chỉ: đầu ốc (nhô ra khỏi mặt mảnh một chút theo hướng rút).
            Vector3 world = _screw.transform.position + _screw.Outward * 0.15f;
            Vector3 screen = _cam.WorldToScreenPoint(world);
            if (screen.z <= 0f) { SetVisible(false); return; }   // nằm sau camera

            // Canvas "Screen Space - Overlay" → camera truyền vào là null.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out var local);
            float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f)) * Bob;
            _hand.anchoredPosition = local + new Vector2(0f, -bob);
            SetVisible(true);
        }
    }
}
