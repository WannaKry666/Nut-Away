using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>Danh sách level theo thứ tự chơi.</summary>
    [CreateAssetMenu(fileName = "LevelDatabase", menuName = "Nut Away/Level Database")]
    public class LevelDatabase : ScriptableObject
    {
        public List<LevelData> levels = new List<LevelData>();

        /// <summary>
        /// Lấy level theo số thứ tự (bắt đầu từ 0). Chơi hết danh sách thì quay vòng lại từ đầu,
        /// nhưng số level hiển thị vẫn tiếp tục tăng.
        /// </summary>
        public LevelData Get(int index) => levels.Count == 0 ? null : levels[index % levels.Count];
    }
}
