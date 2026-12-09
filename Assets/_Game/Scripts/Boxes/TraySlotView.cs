using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Hình của một ô khay. Ô đang dùng được: lỗ tròn bình thường.
    /// Ô phụ chưa mở (booster "Thêm ô khay"): lỗ mờ đi và hiện dấu "+" để người chơi biết có thể mở thêm.
    ///
    /// Cấu trúc prefab TraySlot:
    ///   TraySlot (script này; ốc bay tới đúng gốc của nó)
    ///     └ Well   (lỗ tròn có gờ)
    ///     └ Locked (dấu "+", chỉ hiện khi ô còn khoá)
    /// </summary>
    public class TraySlotView : MonoBehaviour
    {
        [SerializeField] private Renderer wellRenderer;
        [SerializeField] private GameObject lockedIcon;

        [Tooltip("Độ đậm của lỗ khi ô còn khoá (0 = trong suốt, 1 = bình thường).")]
        [SerializeField, Range(0f, 1f)] private float lockedTint = 0.55f;

        public void SetLocked(bool locked)
        {
            if (lockedIcon != null) lockedIcon.SetActive(locked);
            if (wellRenderer == null) return;

            // Ô khoá: pha màu lỗ về phía màu nền cho nhạt đi (không cần material trong suốt).
            var block = new MaterialPropertyBlock();
            wellRenderer.GetPropertyBlock(block);
            if (locked) block.SetColor("_BaseColor", new Color(1f, 1f, 1f) * lockedTint + new Color(0.7f, 0.85f, 1f) * (1f - lockedTint));
            else block.Clear();
            wellRenderer.SetPropertyBlock(block);
        }
    }
}
