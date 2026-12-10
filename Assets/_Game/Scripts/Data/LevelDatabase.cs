using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>Danh sách level theo thứ tự chơi.</summary>
    [CreateAssetMenu(menuName = "Nut Away/Level Database", fileName = "LevelDatabase")]
    public class LevelDatabase : ScriptableObject
    {
        public List<LevelData> levels = new List<LevelData>();

        /// <summary>Lấy level theo số thứ tự. Số ngoài khoảng thì lấy level đầu/cuối (không quay vòng).</summary>
        public LevelData Get(int index) => levels[Mathf.Clamp(index, 0, levels.Count - 1)];

#if UNITY_EDITOR
        /// <summary>
        /// Cảnh báo khi danh sách có ô trống (file level bị xoá hoặc "Missing").
        /// Ô trống vẫn được tính vào số level nên bản đồ sẽ có nút dẫn tới level không tồn tại.
        /// </summary>
        private void OnValidate()
        {
            for (int i = 0; i < levels.Count; i++)
                if (levels[i] == null)
                    Debug.LogWarning($"LevelDatabase: ô số {i + 1} đang trống (level bị xoá?). Hãy xoá ô này.", this);
        }
#endif
    }
}
