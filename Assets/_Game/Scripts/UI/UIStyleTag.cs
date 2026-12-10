using UnityEngine;

namespace NutAway
{
    /// <summary>Vai trò của một object UI, quyết định sprite, màu và kiểu chữ khi chạy "Trang trí UI".</summary>
    public enum UIRole
    {
        // --- Ảnh nền ---
        Card,          // thẻ popup lớn (kem, bo tròn)
        CardInner,     // ô bên trong thẻ (hàng shop)
        Dim,           // nền tối phủ sau popup
        Pill,          // viên thuốc tối mờ: ô xu, toast, gợi ý, badge
        ButtonPrimary, // nút nhựa màu cam
        ButtonSuccess, // xanh lá
        ButtonSecondary, // xanh dương
        ButtonDanger,  // đỏ
        ButtonNeutral, // xám
        // --- Chữ ---
        TextLight,     // chữ trắng có viền + bóng (trên nút, trên nền màu, trên màn 3D)
        TextDark,      // chữ tối không viền (trên thẻ kem)
        TextCoin,      // chữ vàng có viền (số xu, giá)
        Skip,          // để nguyên, Styler không đụng tới
    }

    /// <summary>
    /// Nhãn đánh dấu vai trò cho một object UI. Menu Tools/Nut Away/Trang trí UI đọc nhãn này để tô màu,
    /// thay vì đoán theo tên object. Lần chạy đầu, Styler tự gắn nhãn theo quy tắc tên; sau đó bạn có thể
    /// đổi Role trong Inspector rồi chạy lại menu, Styler sẽ tôn trọng lựa chọn của bạn.
    ///
    /// Lúc chạy game, nhãn này không làm gì cả: nó chỉ là dữ liệu cho công cụ trong Editor.
    /// </summary>
    [DisallowMultipleComponent]
    public class UIStyleTag : MonoBehaviour
    {
        public UIRole role;

        /// <summary>Màu nút theo vai trò (dùng chung cho Styler và script đổi màu lúc chạy).</summary>
        public static Color ButtonColor(UIRole role, UITheme t)
        {
            switch (role)
            {
                case UIRole.ButtonPrimary: return t.primary;
                case UIRole.ButtonSuccess: return t.success;
                case UIRole.ButtonDanger: return t.danger;
                case UIRole.ButtonNeutral: return t.neutral;
                default: return t.secondary;
            }
        }

        public static bool IsButton(UIRole r) => r >= UIRole.ButtonPrimary && r <= UIRole.ButtonNeutral;
    }
}
