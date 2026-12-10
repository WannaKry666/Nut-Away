using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Nút "lún" xuống khi ngón tay chạm và bật lại khi thả ra, như ấn một phím đồ chơi bằng nhựa.
    ///
    /// Dùng các interface của EventSystem: IPointerDownHandler (vừa chạm), IPointerUpHandler (thả ra).
    /// EventSystem tự gọi các hàm này khi con trỏ / ngón tay tương tác với object có Graphic nhận raycast.
    /// Menu Tools/Nut Away/Trang trí UI tự gắn component này vào mọi nút.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class ButtonPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float pressedScale = 0.92f;

        private Button _button;
        private Vector3 _baseScale = Vector3.one;
        private bool _down;

        private void Awake() => _button = GetComponent<Button>();

        public void OnPointerDown(PointerEventData e)
        {
            if (!_button.IsInteractable()) return;
            // Ghi lại kích thước lúc bấm: có nút vốn đã to hơn 1 (tab Shop đang chọn phóng 1.08).
            if (!_down) _baseScale = transform.localScale;
            _down = true;
            UITween.Scale(transform, _baseScale * pressedScale, 0.06f, Ease.OutQuad);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!_down) return;
            _down = false;
            // OutBack: vượt quá kích thước gốc một chút rồi về, nút như bật lên.
            UITween.Scale(transform, _baseScale, 0.22f, Ease.OutBack);
        }

        // Nút bị tắt giữa lúc đang lún (popup đóng lại) thì trả kích thước về ngay.
        private void OnDisable()
        {
            if (!_down) return;
            _down = false;
            UITween.Kill(transform);
            transform.localScale = _baseScale;
        }
    }
}
