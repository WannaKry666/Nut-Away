namespace NutAway
{
    /// <summary>
    /// Người chơi đang ở level nào. Giá trị này nằm trong file lưu (SaveSystem).
    /// </summary>
    public static class LevelProgress
    {
        public static int CurrentIndex
        {
            get => SaveSystem.Data.levelIndex;
            set { SaveSystem.Data.levelIndex = value; SaveSystem.Save(); }
        }
    }
}
