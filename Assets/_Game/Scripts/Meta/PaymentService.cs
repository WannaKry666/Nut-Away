using System;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Thanh toán bằng tiền thật cho các gói nạp (CoinPack, BoosterCombo).
    ///
    /// Hiện project chưa cài Unity IAP (com.unity.purchasing), nên đây là bản GIẢ LẬP:
    /// bấm mua là coi như thanh toán thành công ngay, không trừ tiền thật.
    /// Khi tích hợp IAP thật, chỉ cần thay phần thân của <see cref="Purchase"/>:
    /// gọi cửa hàng với item.ProductId, đợi kết quả rồi mới gọi <paramref name="done"/>.
    /// Phần trao thưởng nằm ở Economy.GrantPack nên UI không phải sửa.
    /// </summary>
    public static class PaymentService
    {
        /// <summary>true khi đang dùng bản giả lập (UI có thể ghi chú cho người test).</summary>
        public static bool IsSimulated => true;

        /// <summary>
        /// Mua một gói nạp. <paramref name="done"/> nhận true nếu thanh toán thành công (đã trao thưởng).
        /// </summary>
        public static void Purchase(ShopItem item, Action<bool> done)
        {
            if (item == null || !item.IsRealMoney)
            {
                done?.Invoke(false);
                return;
            }

            Debug.Log($"[PaymentService] (giả lập) Thanh toán {item.ProductId} - {item.RealPriceLabel}");
            Economy.GrantPack(item);
            done?.Invoke(true);
        }
    }
}
