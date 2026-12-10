using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Co RectTransform này vào "vùng an toàn" của màn hình: phần không bị tai thỏ, camera đục lỗ
    /// hay thanh vuốt Home che mất. Đặt trên một object phủ kín Canvas (tên SafeRoot), rồi để HUD làm con của nó.
    ///
    /// Screen.safeArea tính bằng điểm ảnh; chia cho kích thước màn hình ra tỉ lệ 0..1, đúng kiểu anchorMin/anchorMax.
    /// Chỉ chạy lúc Play (trong Editor không có tai thỏ, và sửa lúc Edit sẽ làm scene bị đánh dấu "đã thay đổi").
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        private RectTransform _rt;
        private Rect _lastSafe;
        private Vector2Int _lastSize;

        private void Awake()
        {
            _rt = (RectTransform)transform;
            Apply();
        }

        // Xoay màn hình hoặc đổi độ phân giải (Device Simulator) thì vùng an toàn đổi theo.
        private void Update()
        {
            if (Screen.safeArea != _lastSafe || Screen.width != _lastSize.x || Screen.height != _lastSize.y) Apply();
        }

        private void Apply()
        {
            Rect safe = Screen.safeArea;
            _lastSafe = safe;
            _lastSize = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;

            _rt.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            _rt.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;
        }
    }
}
