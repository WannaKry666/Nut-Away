using TMPro;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Bảng màu và sprite chung cho toàn bộ UI. Mọi màn (Home, HUD, Shop, Settings) lấy màu từ đây
    /// thay vì tự ghi số màu trong code, nên muốn đổi tông cả game chỉ cần sửa một asset.
    ///
    /// Asset nằm ở Assets/_Game/Resources/UITheme.asset để code lúc chạy gọi được bằng UITheme.Current
    /// (Resources.Load chỉ tìm được file nằm trong thư mục tên "Resources").
    /// </summary>
    [CreateAssetMenu(menuName = "Nut Away/UI Theme", fileName = "UITheme")]
    public class UITheme : ScriptableObject
    {
        [Header("Nút theo vai trò")]
        [Tooltip("Nút chính: Chơi, Mua, Tiếp tục")]
        public Color primary = new Color(1.00f, 0.60f, 0.15f);    // cam đồ chơi
        [Tooltip("Nút xác nhận / đang bật: Dùng, BẬT")]
        public Color success = new Color(0.33f, 0.78f, 0.30f);    // xanh lá
        [Tooltip("Nút phụ: icon Shop, Settings, booster")]
        public Color secondary = new Color(0.26f, 0.55f, 0.98f);  // xanh dương
        [Tooltip("Nút nguy hiểm / đóng: X, Chơi lại")]
        public Color danger = new Color(0.94f, 0.30f, 0.32f);     // đỏ
        [Tooltip("Nút bị tắt / đã xong: TẮT, Đang dùng")]
        public Color neutral = new Color(0.62f, 0.66f, 0.76f);    // xám xanh

        [Header("Nền")]
        [Tooltip("Thẻ popup (Card)")]
        public Color card = new Color(1.00f, 0.97f, 0.90f);       // kem sáng
        [Tooltip("Ô bên trong thẻ: hàng shop, hàng setting")]
        public Color cardInner = new Color(0.95f, 0.89f, 0.78f);  // kem đậm hơn
        [Tooltip("Lớp tối phủ sau popup")]
        public Color dim = new Color(0.08f, 0.10f, 0.18f, 0.60f);
        [Tooltip("Viên thuốc tối mờ: ô xu, toast, gợi ý, badge")]
        public Color pill = new Color(0.10f, 0.12f, 0.22f, 0.60f);
        [Tooltip("Màu bóng đổ dưới thẻ/nút")]
        public Color shadow = new Color(0.10f, 0.12f, 0.22f, 0.35f);

        [Header("Chữ")]
        public Color textLight = Color.white;
        public Color textDark = new Color32(0x2B, 0x35, 0x50, 0xFF); // trùng màu viền icon
        [Tooltip("Màu viền chữ trắng trên nút")]
        public Color textOutline = new Color32(0x2B, 0x35, 0x50, 0xFF);

        [Header("Khác")]
        public Color coin = new Color(1.00f, 0.80f, 0.15f);       // vàng xu
        public Color badge = new Color(0.94f, 0.25f, 0.30f);      // chấm đỏ số lượng

        [Header("Sprite (sinh bằng Tools/Nut Away/Tạo sprite UI)")]
        [Tooltip("Thẻ bo tròn, 9-slice")]
        public Sprite round;
        [Tooltip("Nút có đáy dày kiểu nhựa, 9-slice")]
        public Sprite button;
        [Tooltip("Hình tròn 9-slice: kéo dài thành viên thuốc (pill)")]
        public Sprite circle;
        [Tooltip("Bóng mềm, 9-slice")]
        public Sprite shadowSprite;
        [Tooltip("Khung popup nhựa có viền (vẽ bằng Meshy), 9-slice. Trống thì dùng ô bo tròn round.")]
        public Sprite cardSprite;

        [Header("Icon (sinh bằng Tools/Nut Away/Tạo icon)")]
        public Sprite coinIcon;
        public Sprite star;
        [Tooltip("Nam châm móng ngựa: booster Nam châm")]
        public Sprite magnetIcon;
        [Tooltip("Bàn tay chỉ (hướng dẫn). Đầu ngón trỏ ở khoảng (0.42, 0.9) của ảnh.")]
        public Sprite hand;
        [Tooltip("Ổ khoá: booster chưa mở")]
        public Sprite lockIcon;
        [Tooltip("Icon booster Búa, +1 Ô khay, Hộp phụ (popup giới thiệu booster)")]
        public Sprite hammerIcon;
        public Sprite slotIcon;
        public Sprite boxIcon;
        [Tooltip("Chổi: booster Chổi")]
        public Sprite broomIcon;
        [Tooltip("Con ốc đứng nghiêng thấy thân (chụp từ Screw.prefab): ô đếm ốc")]
        public Sprite screwIcon;

        /// <summary>Icon của một booster (null nếu chưa sinh icon).</summary>
        public Sprite BoosterIcon(BoosterType t) => t switch
        {
            BoosterType.ExtraSlot => slotIcon,
            BoosterType.Hammer => hammerIcon,
            BoosterType.ExtraBox => boxIcon,
            BoosterType.Magnet => magnetIcon,
            BoosterType.Broom => broomIcon,
            _ => null,
        };

        [Header("Font (sinh bằng Tools/Nut Away/Tạo font UI)")]
        [Tooltip("Font tròn kiểu đồ chơi")]
        public TMP_FontAsset font;
        [Tooltip("Material chữ thường (chữ đậm, không viền): dùng trên nền sáng")]
        public Material fontPlain;
        [Tooltip("Material chữ có viền + bóng: dùng cho chữ trắng trên nút/nền màu")]
        public Material fontOutline;

        private static UITheme current;

        /// <summary>Theme đang dùng (nạp một lần từ Resources rồi giữ lại).</summary>
        public static UITheme Current
        {
            get
            {
                if (current == null) current = Resources.Load<UITheme>("UITheme");
                if (current == null)
                {
                    // Chưa tạo asset: dùng tạm giá trị mặc định để game không lỗi.
                    current = CreateInstance<UITheme>();
                    Debug.LogWarning("Chưa có Resources/UITheme.asset, chạy Tools/Nut Away/Tạo sprite UI.");
                }
                return current;
            }
        }
    }
}
