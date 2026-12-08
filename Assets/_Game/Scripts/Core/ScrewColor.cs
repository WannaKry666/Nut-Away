using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Các màu ốc có trong game. Hộp (bước 2) cũng dùng enum này để biết nhận ốc màu nào.
    /// </summary>
    public enum ScrewColor
    {
        Red,
        Blue,
        Green,
        Yellow,
        Purple,
        Orange,
        Pink,
        Cyan,
    }

    /// <summary>
    /// "Extension method": viết <c>color.ToColor()</c> thay vì <c>ScrewColorUtil.ToColor(color)</c>.
    /// Class phải là static, tham số đầu có chữ <c>this</c>.
    /// </summary>
    public static class ScrewColorExtensions
    {
        public static Color ToColor(this ScrewColor c)
        {
            switch (c)
            {
                case ScrewColor.Red:    return new Color(0.92f, 0.26f, 0.26f);
                case ScrewColor.Blue:   return new Color(0.25f, 0.50f, 0.95f);
                case ScrewColor.Green:  return new Color(0.30f, 0.80f, 0.35f);
                case ScrewColor.Yellow: return new Color(0.98f, 0.82f, 0.20f);
                case ScrewColor.Purple: return new Color(0.62f, 0.36f, 0.90f);
                case ScrewColor.Orange: return new Color(0.98f, 0.55f, 0.18f);
                case ScrewColor.Pink:   return new Color(0.98f, 0.50f, 0.75f);
                case ScrewColor.Cyan:   return new Color(0.25f, 0.85f, 0.90f);
                default:                return Color.white;
            }
        }
    }
}
