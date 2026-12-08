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

        [MenuItem("Tools/Nut Away/Mở thư mục chứa file lưu")]
        private static void Reveal() => EditorUtility.RevealInFinder(SaveSystem.FilePath);
    }
}
