using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Người chơi đang ở level nào. Từ bước 6, giá trị này nằm trong file lưu (SaveSystem).
    /// </summary>
    public static class LevelProgress
    {
        /// <summary>
        /// Nếu khác null, GameManager chơi level này thay vì level theo tiến độ.
        /// Level Editor (bước 5) dùng nó cho nút "Test Play".
        /// </summary>
        public static LevelData TestLevel;

        public static int CurrentIndex
        {
            get => SaveSystem.Data.levelIndex;
            set { SaveSystem.Data.levelIndex = value; SaveSystem.Save(); }
        }

#if UNITY_EDITOR
        // Phần này chỉ có trong Editor, không được đưa vào bản build.
        //
        // Vì sao không gán TestLevel thẳng từ Level Editor? Khi bấm Play, Unity "reload domain":
        // mọi biến static bị xoá về mặc định. Nên Level Editor ghi đường dẫn level vào SessionState
        // (bộ nhớ của Editor, không bị xoá khi reload). Hàm dưới đây chạy ngay khi vào Play, trước khi
        // scene được nạp, và đọc lại đường dẫn đó.
        public const string TestLevelSessionKey = "NutAway.TestLevelPath";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadTestLevelFromEditor()
        {
            TestLevel = null;
            string path = UnityEditor.SessionState.GetString(TestLevelSessionKey, "");
            if (string.IsNullOrEmpty(path)) return;

            UnityEditor.SessionState.EraseString(TestLevelSessionKey);   // chỉ dùng cho lần Play này
            TestLevel = UnityEditor.AssetDatabase.LoadAssetAtPath<LevelData>(path);
        }
#endif
    }
}
