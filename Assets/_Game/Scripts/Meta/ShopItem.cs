using UnityEngine;

namespace NutAway
{
    public enum ShopItemType { Booster, Skin }
    public enum SkinTarget { Screw, Piece }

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
        [Min(0)] public int price;
        public ShopItemType type;

        [Header("Booster")]
        public BoosterType booster;
        [Min(1)] public int amount = 1;

        [Header("Skin")]
        public SkinTarget skinTarget;
        public Material material;

        [Tooltip("Màu ô xem trước trong shop.")]
        public Color previewColor = Color.white;
    }
}
