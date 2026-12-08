using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>Danh sách level theo thứ tự chơi.</summary>
    [CreateAssetMenu(menuName = "Nut Away/Level Database", fileName = "LevelDatabase")]
    public class LevelDatabase : ScriptableObject
    {
        public List<LevelData> levels = new List<LevelData>();

        /// <summary>Lấy level theo số thứ tự. Chơi hết thì quay vòng lại từ đầu.</summary>
        public LevelData Get(int index) => levels[((index % levels.Count) + levels.Count) % levels.Count];
    }
}
