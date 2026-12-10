using UnityEngine;
using UnityEngine.UI;

namespace NutAway
{
    /// <summary>
    /// Chọn cách co giãn Canvas theo tỉ lệ màn hình, để UI thiết kế ở 1080x1920 (9:16) vừa mọi máy.
    ///
    /// CanvasScaler "Match Width Or Height":
    ///  - 0 = giữ đúng chiều RỘNG 1080. Hợp với điện thoại dài hơn 9:16 (9:19.5, 9:21): rộng không đổi,
    ///    màn chỉ cao thêm, nên các nút trên cùng không bị bóp lại chồng lên nhau.
    ///  - 1 = giữ đúng chiều CAO 1920. Hợp với máy bè hơn 9:16 (tablet 3:4): cao không đổi, chỉ rộng thêm,
    ///    nên popup cao (Shop 1500) vẫn lọt màn hình.
    /// Giá trị cũ 0.5 lấy trung bình hai cách, làm điện thoại dài bị hẹp chiều ngang đi.
    /// </summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class CanvasAspect : MonoBehaviour
    {
        private CanvasScaler _scaler;
        private Vector2Int _lastSize;

        private void Awake()
        {
            _scaler = GetComponent<CanvasScaler>();
            Apply();
        }

        private void Update()
        {
            if (Screen.width != _lastSize.x || Screen.height != _lastSize.y) Apply();
        }

        private void Apply()
        {
            _lastSize = new Vector2Int(Screen.width, Screen.height);
            if (Screen.height <= 0) return;
            float screenAspect = (float)Screen.width / Screen.height;
            float designAspect = _scaler.referenceResolution.x / _scaler.referenceResolution.y;
            _scaler.matchWidthOrHeight = screenAspect < designAspect ? 0f : 1f;
        }
    }
}
