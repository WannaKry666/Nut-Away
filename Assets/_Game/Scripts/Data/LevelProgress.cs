using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Tiến độ của người chơi.
    ///   CurrentIndex: level cao nhất đã mở khoá (lưu trong file save).
    ///   PlayIndex   : level đang chọn để chơi (chỉ trong phiên chơi, không lưu).
    ///                 Màn Home cho chơi lại level cũ bằng cách đặt PlayIndex.
    /// </summary>
    public static class LevelProgress
    {
        /// <summary>
        /// Nếu khác null, GameManager chơi level này thay vì level theo tiến độ.
        /// Level Editor (bước 3D-4) dùng nó cho nút "Test Play".
        /// </summary>
        public static LevelData TestLevel;

        /// <summary>Level cao nhất đã mở khoá.</summary>
        public static int CurrentIndex
        {
            get => SaveSystem.Data.levelIndex;
            set { SaveSystem.Data.levelIndex = value; SaveSystem.Save(); }
        }

        /// <summary>Level được chọn ở màn Home; -1 = chơi level mới nhất.</summary>
        public static int PlayIndex = -1;

        /// <summary>Level sẽ được chơi khi vào màn Game.</summary>
        public static int PlayingIndex => PlayIndex >= 0 ? Mathf.Min(PlayIndex, CurrentIndex) : CurrentIndex;

        public static bool IsUnlocked(int index) => index <= CurrentIndex;

        /// <summary>Thắng level <paramref name="index"/>: mở khoá level kế tiếp nếu đây là level mới nhất.</summary>
        public static void Complete(int index)
        {
            if (index >= CurrentIndex) CurrentIndex = index + 1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => PlayIndex = -1;

#if UNITY_EDITOR
        // Khi bấm Play, Unity "reload domain" nên mọi biến static bị xoá. Vì vậy Level Editor ghi đường dẫn level
        // vào SessionState (bộ nhớ của Editor, không bị xoá khi reload), và hàm dưới đây đọc lại ngay khi vào Play,
        // trước khi scene được nạp.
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
