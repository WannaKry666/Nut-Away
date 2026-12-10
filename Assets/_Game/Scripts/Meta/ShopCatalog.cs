using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Danh sách mọi món trong shop, kèm giá mua lẻ booster ngay trong màn chơi.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopCatalog", menuName = "Nut Away/Shop Catalog")]
    public class ShopCatalog : ScriptableObject
    {
        public List<ShopItem> items = new List<ShopItem>();

        [Tooltip("Giá mua 1 booster ngay trong màn chơi khi đã hết (theo thứ tự BoosterType).")]
        public int[] boosterUnitPrice = { 60, 80, 100, 40 };

        /// <summary>Giá mua lẻ 1 booster. Asset cũ thiếu giá cho booster mới thì lấy giá mặc định.</summary>
        public int UnitPrice(BoosterType t)
        {
            int i = (int)t;
            if (boosterUnitPrice != null && i < boosterUnitPrice.Length) return boosterUnitPrice[i];
            return t == BoosterType.Hint ? 40 : 80;
        }

        [Tooltip("Xu thưởng khi thắng level.")]
        public int winReward = 20;

        [Tooltip("Thưởng thêm nếu thắng mà không phải dùng khay chờ.")]
        public int noTrayBonus = 10;

        public IEnumerable<ShopItem> Boosters => items.Where(i => i.type == ShopItemType.Booster);
        public IEnumerable<ShopItem> Skins => items.Where(i => i.type == ShopItemType.Skin);

        /// <summary>Skin đang dùng cho ốc hoặc ván. Chưa chọn skin nào thì lấy skin miễn phí đầu tiên.</summary>
        public ShopItem EquippedSkin(SkinTarget target)
        {
            string id = target == SkinTarget.Screw ? SaveSystem.Data.screwSkinId : SaveSystem.Data.plateSkinId;
            var skins = Skins.Where(s => s.skinTarget == target).ToList();
            return skins.FirstOrDefault(s => s.id == id) ?? skins.FirstOrDefault(s => s.price == 0);
        }
    }
}
