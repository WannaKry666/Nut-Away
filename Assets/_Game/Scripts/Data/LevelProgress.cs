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

        /// <summary>
        /// Level cao nhất đã mở khoá. Nằm trong [0, LevelCount]:
        /// bằng LevelCount nghĩa là đã thắng hết mọi level (không còn level nào để mở).
        /// </summary>
        public static int CurrentIndex
        {
            get => SaveSystem.Data.levelIndex;
            set { SaveSystem.Data.levelIndex = value; SaveSystem.Save(); }
        }

        /// <summary>Số level trong LevelDatabase; 0 = chưa biết (chưa scene nào báo).</summary>
        public static int LevelCount { get; private set; }

        /// <summary>
        /// Scene có LevelDatabase (Game, Home) gọi hàm này trong Awake để báo số level.
        /// Save cũ có tiến độ vượt quá số level (từ thời level còn quay vòng) sẽ bị kéo về LevelCount.
        /// </summary>
        public static void SetLevelCount(int count)
        {
            LevelCount = count;
            if (count > 0 && CurrentIndex > count) CurrentIndex = count;
        }

        /// <summary>Đã thắng hết mọi level.</summary>
        public static bool AllCompleted => LevelCount > 0 && CurrentIndex >= LevelCount;

        /// <summary>Level được chọn ở màn Home; -1 = chơi level mới nhất.</summary>
        public static int PlayIndex = -1;

        /// <summary>Level sẽ được chơi khi vào màn Game (không vượt quá level cuối).</summary>
        public static int PlayingIndex
        {
            get
            {
                int i = PlayIndex >= 0 ? Mathf.Min(PlayIndex, CurrentIndex) : CurrentIndex;
                return LevelCount > 0 ? Mathf.Min(i, LevelCount - 1) : i;
            }
        }

        public static bool IsUnlocked(int index) => index <= CurrentIndex;

        /// <summary>
        /// Thắng level <paramref name="index"/>: mở khoá level kế tiếp nếu đây là level mới nhất.
        /// Thắng level cuối thì tiến độ dừng ở LevelCount (= đã hoàn thành), không tăng tiếp.
        /// </summary>
        public static void Complete(int index)
        {
            if (index < CurrentIndex) return;
            int next = index + 1;
            CurrentIndex = LevelCount > 0 ? Mathf.Min(next, LevelCount) : next;
        }

        /// <summary>Level <paramref name="index"/> có phải level cuối không.</summary>
        public static bool IsLast(int index) => LevelCount > 0 && index >= LevelCount - 1;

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
