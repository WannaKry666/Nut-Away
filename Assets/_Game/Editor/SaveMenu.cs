using UnityEditor;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>Menu tiện ích khi test phần lưu dữ liệu.</summary>
    public static class SaveMenu
    {
        [MenuItem("Tools/Nut Away/Xoá dữ liệu lưu")]
        private static void ResetSave()
        {
            if (!EditorUtility.DisplayDialog("Xoá dữ liệu lưu", "Xoá xu, booster, skin và tiến độ level?", "Xoá", "Huỷ"))
                return;
            SaveSystem.Reset();
            Debug.Log("Đã xoá dữ liệu lưu: " + SaveSystem.FilePath);
        }

        /// <summary>Đặt tiến độ = level cuối trong LevelDatabase: chọn chơi được mọi màn trên bản đồ Home.</summary>
        [MenuItem("Tools/Nut Away/Mở khoá tất cả màn")]
        public static void UnlockAll()
        {
            var db = AssetDatabase.LoadAssetAtPath<LevelDatabase>("Assets/_Game/Levels/LevelDatabase.asset");
            SaveSystem.Load();   // đọc lại file, tránh ghi đè bằng dữ liệu cũ trong bộ nhớ
            LevelProgress.CurrentIndex = db.levels.Count - 1;   // setter tự gọi SaveSystem.Save()
            Debug.Log($"Đã mở khoá {db.levels.Count} màn ({SaveSystem.FilePath}).");
        }

        [MenuItem("Tools/Nut Away/Mở thư mục chứa file lưu")]
        private static void Reveal() => EditorUtility.RevealInFinder(SaveSystem.FilePath);
    }
}
