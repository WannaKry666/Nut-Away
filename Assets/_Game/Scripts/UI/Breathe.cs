using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Phồng lên xẹp xuống chậm rãi như đang "thở", để mắt người chơi chú ý tới nút quan trọng (nút Chơi).
    ///
    /// Khi nút đang lún / bật lại (ButtonPress dùng UITween) thì nhường cho tween đó, xong mới thở tiếp.
    /// Dùng Lerp về kích thước đích thay vì gán thẳng, để lúc quay lại thở không bị giật.
    /// </summary>
    public class Breathe : MonoBehaviour
    {
        [SerializeField] private float amount = 0.04f;   // phồng thêm 4%
        [SerializeField] private float speed = 2.2f;     // nhịp (rad/giây)

        private void Update()
        {
            if (UITween.IsScaling(transform)) return;
            float target = 1f + Mathf.Sin(Time.unscaledTime * speed) * amount;
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target,
                                                1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
        }
    }
}
