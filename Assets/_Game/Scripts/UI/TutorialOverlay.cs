using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Lớp hướng dẫn phủ trên màn chơi: bong bóng chữ, bàn tay chỉ vào một nút (RectTransform),
    /// và (tuỳ chọn) nền tối chặn chạm, bấm vào nền thì báo <see cref="Tapped"/>.
    /// Muốn chỉ vào một con ốc 3D thì dùng <see cref="WorldPointer"/>, lớp này chỉ lo bong bóng chữ.
    ///
    /// Tạo bằng code ở lần dùng đầu (<see cref="For"/>), nằm trên cùng Canvas của GameUI.
    /// </summary>
    public class TutorialOverlay : MonoBehaviour, IPointerClickHandler
    {
        private const float BubbleWidth = 820f;
        private static TutorialOverlay _instance;

        private RectTransform _root, _bubble, _hand;
        private Image _dim;
        private TMP_Text _text;
        private RectTransform _target;   // nút đang được chỉ (null = không chỉ)
        private float _hideAt = -1f;

        /// <summary>Người chơi chạm vào nền tối (chỉ khi Show với block = true).</summary>
        public event Action Tapped;

        public bool IsShowing => _root != null && _root.gameObject.activeSelf;

        public static TutorialOverlay For()
        {
            if (_instance != null) return _instance;
            var ui = FindAnyObjectByType<GameUI>();
            if (ui == null) return null;
            var canvas = ui.GetComponentInParent<Canvas>().rootCanvas;
            var theme = UITheme.Current;

            var root = UIBuild.Rect(canvas.transform, "Tutorial");
            UIBuild.Stretch(root);
            root.SetAsLastSibling();
            _instance = root.gameObject.AddComponent<TutorialOverlay>();
            _instance._root = root;

            // Nền tối: bật raycast khi cần chặn chạm.
            _instance._dim = UIBuild.Image(root, "Dim", null, theme.dim, Vector2.zero, raycast: true);
            UIBuild.Stretch(_instance._dim.rectTransform);

            // Bong bóng chữ: thẻ kem bo góc, chữ tối.
            var bubble = UIBuild.Image(root, "Bubble", theme.round, theme.card, new Vector2(BubbleWidth, 200f));
            _instance._bubble = bubble.rectTransform;
            _instance._text = UIBuild.Text(bubble.transform, "Text", "", 46f, false, new Vector2(BubbleWidth - 80f, 180f));
            var fit = bubble.gameObject.AddComponent<ContentSizeFitter>();   // cao theo số dòng chữ
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var layout = bubble.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(40, 40, 34, 40);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;

            // Bàn tay: icon chỉ lên trên, xoay 180° để chỉ xuống vào nút nằm phía dưới.
            var hand = UIBuild.Image(root, "Hand", theme.hand, Color.white, Vector2.one * 150f);
            _instance._hand = hand.rectTransform;
            _instance._hand.pivot = new Vector2(0.40f, 0.94f);   // đầu ngón trỏ (icon_hand bản Meshy)
            _instance._hand.localRotation = Quaternion.Euler(0f, 0f, 180f);

            root.gameObject.SetActive(false);
            return _instance;
        }

        /// <summary>
        /// Hiện bong bóng <paramref name="text"/>. Có <paramref name="pointAt"/> thì bàn tay chỉ vào nút đó và
        /// bong bóng nằm ngay trên tay; không có thì bong bóng ở <paramref name="bubbleY"/> (tính từ giữa màn hình).
        /// block = true: nền tối chặn mọi chạm, chạm vào nền thì phát <see cref="Tapped"/>.
        /// seconds > 0: tự ẩn sau chừng đó giây (thời gian thực).
        /// </summary>
        public void Show(string text, RectTransform pointAt = null, bool block = false, float seconds = 0f, float bubbleY = 380f)
        {
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _text.text = text;
            _target = pointAt;
            _dim.enabled = block;
            // Nền tối nhạt hơn popup thường để vẫn nhìn rõ bàn chơi phía sau (khay, vật thể).
            var dc = UITheme.Current.dim; dc.a *= 0.55f; _dim.color = dc;
            _hand.gameObject.SetActive(pointAt != null);
            _hideAt = seconds > 0f ? Time.unscaledTime + seconds : -1f;

            if (pointAt == null) _bubble.anchoredPosition = new Vector2(0f, bubbleY);
            _bubble.localScale = Vector3.one * 0.7f;
            UITween.Scale(_bubble, Vector3.one, 0.3f, Ease.OutBack);
            LateUpdate();
        }

        /// <summary>
        /// Chọn độ cao bong bóng để không che vật 3D đang được chỉ (bàn tay nằm ngay dưới vật đó):
        /// vật ở xa vị trí ưa thích thì giữ nguyên; vật nằm gần thì đẩy bong bóng lên phía trên vật.
        /// </summary>
        public float BubbleYAvoiding(Vector3 world, float preferred)
        {
            var cam = Camera.main;
            Vector3 screen = cam.WorldToScreenPoint(world);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out var local);
            // Bàn tay (cao ~150) nằm dưới vật, bong bóng cao ~200: cần cách vật khoảng 280 về phía dưới.
            if (preferred < local.y - 280f) return preferred;
            return local.y + 230f;
        }

        public void Hide()
        {
            _target = null;
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (_dim.enabled) Tapped?.Invoke();
        }

        private void LateUpdate()
        {
            if (_hideAt > 0f && Time.unscaledTime >= _hideAt) { Hide(); return; }
            if (_target == null) return;

            // Đầu ngón tay ở mép trên giữa của nút, nhún lên xuống. Bong bóng nằm trên bàn tay.
            Vector3 top = _target.TransformPoint(new Vector3(_target.rect.center.x, _target.rect.yMax, 0f));
            Vector2 local = _root.InverseTransformPoint(top);
            float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f)) * 22f;
            _hand.anchoredPosition = local + new Vector2(0f, 10f + bob);
            // Bong bóng không tràn ra hai bên màn hình.
            float half = (_root.rect.width - BubbleWidth) * 0.5f - 20f;
            _bubble.anchoredPosition = new Vector2(Mathf.Clamp(local.x, -half, half), local.y + 190f + _bubble.rect.height * 0.5f);
        }
    }
}
