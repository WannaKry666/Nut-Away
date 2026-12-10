using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Loại món hàng. Giữ nguyên số của Booster (0) và Skin (1) để asset cũ vẫn đọc đúng.
    ///   Booster      : (cũ) mua booster bằng xu. Shop không còn bày loại này.
    ///   Skin         : mua bằng xu.
    ///   CoinPack     : gói xu, mua bằng tiền nạp.
    ///   BoosterCombo : combo booster (có thể kèm xu), mua bằng tiền nạp.
    /// </summary>
    public enum ShopItemType { Booster = 0, Skin = 1, CoinPack = 2, BoosterCombo = 3 }
    public enum SkinTarget { Screw, Piece }

    /// <summary>Một dòng trong combo: loại booster và số lượng.</summary>
    [Serializable]
    public struct BoosterAmount
    {
        public BoosterType booster;
        [Min(1)] public int amount;
    }

    /// <summary>
    /// Một món trong shop, định nghĩa bằng ScriptableObject để thêm/sửa món hàng mà không cần sửa code.
    /// Tạo bằng chuột phải: Create > Nut Away > Shop Item.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopItem", menuName = "Nut Away/Shop Item")]
    public class ShopItem : ScriptableObject
    {
        [Tooltip("Mã duy nhất, được lưu vào file save. Đừng đổi sau khi đã phát hành game.")]
        public string id;
        public string displayName;
        [TextArea] public string description;
        [Tooltip("Giá bằng xu (Skin). Gói nạp dùng Real Price bên dưới.")]
        [Min(0)] public int price;
        public ShopItemType type;

        [Header("Booster (cũ, mua bằng xu)")]
        public BoosterType booster;
        [Min(1)] public int amount = 1;

        [Header("Skin")]
        public SkinTarget skinTarget;
        public Material material;

        [Header("Gói nạp (CoinPack / BoosterCombo)")]
        [Tooltip("Giá bằng tiền thật (VND).")]
        [Min(0)] public int realPrice;
        [Tooltip("Mã sản phẩm trên Google Play / App Store. Để trống thì dùng id.")]
        public string storeProductId;
        [Tooltip("Số xu nhận được.")]
        [Min(0)] public int coins;
        [Tooltip("Các booster nhận được.")]
        public BoosterAmount[] boosters = Array.Empty<BoosterAmount>();
        [Tooltip("Nhãn nổi bật, ví dụ \"Phổ biến\", \"Lời nhất\". Để trống nếu không cần.")]
        public string badge;

        [Tooltip("Màu ô xem trước trong shop.")]
        public Color previewColor = Color.white;

        /// <summary>Món này mua bằng tiền nạp (không phải xu).</summary>
        public bool IsRealMoney => type == ShopItemType.CoinPack || type == ShopItemType.BoosterCombo;

        public string ProductId => string.IsNullOrEmpty(storeProductId) ? id : storeProductId;

        /// <summary>Giá dạng "49.000đ".</summary>
        public string RealPriceLabel =>
            realPrice.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.') + "đ";

        /// <summary>Liệt kê phần thưởng, ví dụ "500 xu · Búa x2 · Nam châm x2".</summary>
        public string RewardSummary()
        {
            var parts = new List<string>();
            if (coins > 0) parts.Add($"{coins} xu");
            if (boosters != null)
                foreach (var b in boosters)
                    if (b.amount > 0) parts.Add($"{ShopCatalog.BoosterName(b.booster)} x{b.amount}");
            return string.Join(" · ", parts);
        }
    }
}
