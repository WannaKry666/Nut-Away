using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Hoạt ảnh cho gợi ý "kéo để xoay": trượt qua lại theo chiều ngang và nhấp nháy nhẹ.
    /// Dùng Time.unscaledTime để vẫn chạy kể cả khi game bị tạm dừng (timeScale = 0).
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class DragHint : MonoBehaviour
    {
        [SerializeField] private RectTransform mover;    // phần trượt qua lại (ví dụ biểu tượng ngón tay)
        [SerializeField] private float distance = 120f;  // biên độ trượt (đơn vị UI)
        [SerializeField] private float speed = 2.2f;

        private CanvasGroup _group;
        private Vector2 _start;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            if (mover != null) _start = mover.anchoredPosition;
        }

        private void Update()
        {
            float t = Time.unscaledTime * speed;
            if (mover != null) mover.anchoredPosition = _start + Vector2.right * Mathf.Sin(t) * distance;
            _group.alpha = 0.75f + 0.25f * Mathf.Sin(t * 2f);
        }
    }
}
