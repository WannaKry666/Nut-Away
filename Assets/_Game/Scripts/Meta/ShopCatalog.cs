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

        [Tooltip("Booster mở khoá ở level nào (số level tính từ 1, theo thứ tự BoosterType: Ô khay, Búa, Hộp phụ, Gợi ý). " +
                 "Trước level đó nút booster bị khoá; tới đúng level đó thì có popup giới thiệu và được tặng 1 cái.")]
        public int[] boosterUnlockLevel = { 7, 5, 9, 3 };

        /// <summary>Level (từ 1) mở khoá booster. Asset cũ thiếu số cho booster mới thì coi như mở từ đầu.</summary>
        public int UnlockLevel(BoosterType t)
        {
            int i = (int)t;
            return boosterUnlockLevel != null && i < boosterUnlockLevel.Length ? boosterUnlockLevel[i] : 1;
        }

        /// <summary>
        /// Người chơi đã mở khoá booster này chưa: level cao nhất đã mở ≥ level mở khoá.
        /// Đang Test Play từ Level Editor thì mở hết để thử cho tiện.
        /// </summary>
        public bool IsUnlocked(BoosterType t) =>
            LevelProgress.TestLevel != null || LevelProgress.CurrentIndex + 1 >= UnlockLevel(t);

        /// <summary>Tên ngắn của booster (nút, popup giới thiệu).</summary>
        public static string BoosterName(BoosterType t) => t switch
        {
            BoosterType.ExtraSlot => "+1 Ô khay",
            BoosterType.Hammer => "Búa",
            BoosterType.ExtraBox => "Hộp phụ",
            BoosterType.Hint => "Gợi ý",
            _ => t.ToString(),
        };

        /// <summary>Mô tả một dòng cho popup giới thiệu.</summary>
        public static string BoosterDescription(BoosterType t) => t switch
        {
            BoosterType.ExtraSlot => "Mở thêm 1 ô khay chờ. Dùng khi khay sắp đầy.",
            BoosterType.Hammer => "Đập bay một con ốc dù nó đang bị mảnh khác che.",
            BoosterType.ExtraBox => "Mở thêm một hộp cho màu đang cần nhất.",
            BoosterType.Hint => "Chỉ ra con ốc nên tháo tiếp theo.",
            _ => "",
        };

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
