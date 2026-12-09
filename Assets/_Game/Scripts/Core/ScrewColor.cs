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
                // Tông đồ chơi nhựa: bão hoà cao, sáng; các màu cách xa nhau để nhìn nhanh vẫn phân biệt được.
                case ScrewColor.Red:    return new Color(0.94f, 0.20f, 0.22f);
                case ScrewColor.Blue:   return new Color(0.16f, 0.42f, 0.96f);
                case ScrewColor.Green:  return new Color(0.22f, 0.80f, 0.28f);
                case ScrewColor.Yellow: return new Color(1.00f, 0.84f, 0.10f);
                case ScrewColor.Purple: return new Color(0.58f, 0.28f, 0.94f);
                case ScrewColor.Orange: return new Color(1.00f, 0.52f, 0.08f);
                case ScrewColor.Pink:   return new Color(1.00f, 0.40f, 0.74f);
                case ScrewColor.Cyan:   return new Color(0.10f, 0.82f, 0.94f);
                default:                return Color.white;
            }
        }
    }
}
