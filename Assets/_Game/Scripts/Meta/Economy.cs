using System;

namespace NutAway
{
    /// <summary>
    /// Mọi thay đổi về xu, booster, vật phẩm đều đi qua đây, rồi lưu và phát sự kiện.
    /// UI chỉ cần lắng nghe sự kiện, không cần biết ai đã làm thay đổi.
    /// (Đây là mẫu "observer": nhiều nơi lắng nghe một nguồn dữ liệu.)
    /// </summary>
    public static class Economy
    {
        public static event Action<int> CoinsChanged;
        public static event Action BoostersChanged;
        public static event Action ItemsChanged;

        private static PlayerData D => SaveSystem.Data;

        // ---------------- Xu ----------------
        public static int Coins => D.coins;

        public static void AddCoins(int amount)
        {
            D.coins += amount;
            SaveSystem.Save();
            CoinsChanged?.Invoke(D.coins);
        }

        /// <summary>Trừ xu nếu đủ. Trả về false (và không trừ) nếu không đủ.</summary>
        public static bool TrySpend(int amount)
        {
            if (D.coins < amount) return false;
            D.coins -= amount;
            SaveSystem.Save();
            CoinsChanged?.Invoke(D.coins);
            return true;
        }

        // ---------------- Booster ----------------
        public static int GetBoosters(BoosterType t) => D.boosters[(int)t];

        public static void AddBoosters(BoosterType t, int amount)
        {
            D.boosters[(int)t] += amount;
            SaveSystem.Save();
            BoostersChanged?.Invoke();
        }

        public static bool TryConsumeBooster(BoosterType t)
        {
            if (D.boosters[(int)t] <= 0) return false;
            D.boosters[(int)t]--;
            SaveSystem.Save();
            BoostersChanged?.Invoke();
            return true;
        }

        // ---------------- Vật phẩm (skin) ----------------
        public static bool Owns(ShopItem item) => item.price == 0 || D.ownedItems.Contains(item.id);

        public static bool IsEquipped(ShopItem item) =>
            item.skinTarget == SkinTarget.Screw ? D.screwSkinId == item.id : D.plateSkinId == item.id;

        /// <summary>Mua một món trong shop. Booster: cộng số lượng. Skin: thêm vào danh sách đã sở hữu.</summary>
        public static bool TryBuy(ShopItem item)
        {
            if (item.IsRealMoney) return false;   // gói nạp đi qua PaymentService, không mua bằng xu
            if (item.type == ShopItemType.Skin && Owns(item)) return false;
            if (!TrySpend(item.price)) return false;

            if (item.type == ShopItemType.Booster)
            {
                AddBoosters(item.booster, item.amount);
            }
            else
            {
                D.ownedItems.Add(item.id);
                SaveSystem.Save();
                ItemsChanged?.Invoke();
            }
            return true;
        }

        /// <summary>
        /// Trao thưởng của một gói nạp (xu + booster). Chỉ PaymentService gọi, sau khi thanh toán thành công.
        /// </summary>
        public static void GrantPack(ShopItem item)
        {
            if (item == null || !item.IsRealMoney) return;

            if (item.boosters != null)
            {
                bool any = false;
                foreach (var b in item.boosters)
                {
                    if (b.amount <= 0) continue;
                    D.boosters[(int)b.booster] += b.amount;
                    any = true;
                }
                if (any) BoostersChanged?.Invoke();
            }

            if (item.coins > 0)
            {
                D.coins += item.coins;
                CoinsChanged?.Invoke(D.coins);
            }

            D.purchaseCount++;
            SaveSystem.Save();
        }

        public static void Equip(ShopItem item)
        {
            if (item.type != ShopItemType.Skin || !Owns(item)) return;
            if (item.skinTarget == SkinTarget.Screw) D.screwSkinId = item.id;
            else D.plateSkinId = item.id;
            SaveSystem.Save();
            ItemsChanged?.Invoke();
        }
    }
}
