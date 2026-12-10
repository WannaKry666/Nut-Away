using System;
using System.Collections.Generic;

namespace NutAway
{
    public enum BoosterType
    {
        ExtraSlot = 0,   // thêm 1 ô khay
        Hammer = 1,      // tháo ốc đang bị che
        ExtraBox = 2,    // thêm 1 hộp phụ
        Hint = 3,        // gợi ý ốc nên tháo (thêm vào cuối: thứ tự số phải giữ nguyên vì file lưu dùng chỉ số)
    }

    /// <summary>
    /// Toàn bộ dữ liệu của người chơi cần lưu lại.
    /// [Serializable] + field public để JsonUtility chuyển được qua lại với JSON.
    /// Lưu ý: JsonUtility không hỗ trợ Dictionary, nên số booster được lưu bằng mảng (chỉ số = BoosterType).
    /// </summary>
    [Serializable]
    public class PlayerData
    {
        public int version = 1;
        public int coins = 100;
        public int levelIndex;            // level cao nhất đã mở khoá (chơi tới đâu)
        public int[] boosters = { 1, 1, 1, 1 };
        public List<string> ownedItems = new List<string>();
        public string screwSkinId = "";
        public string plateSkinId = "";   // skin của mảnh (Piece). Giữ tên cũ để file lưu cũ vẫn đọc được.
        public bool soundOn = true;       // file lưu cũ không có field này thì JsonUtility giữ giá trị mặc định true
        public bool musicOn = true;       // nhạc nền
        public bool vibrationOn = true;   // rung điện thoại
        public bool vfxOn = true;         // hạt nổ, pháo giấy, rung camera
        public List<string> tutorialsDone = new List<string>();   // các hướng dẫn đã xem (mỗi cái chỉ hiện một lần)
    }
}
