using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NutAway
{
    /// <summary>Dữ liệu một con ốc: vị trí trên ván (toạ độ local của ván) và màu.</summary>
    [Serializable]
    public class ScrewData
    {
        public Vector2 localPosition;
        public ScrewColor color;
    }

    /// <summary>Dữ liệu một tấm ván.</summary>
    [Serializable]
    public class PlateData
    {
        public Vector2 position;
        [Tooltip("Góc xoay quanh trục Z (độ).")]
        public float rotation;
        [Tooltip("Lớp: 0 nằm sau cùng, số càng lớn càng gần camera.")]
        public int layer;
        public Vector2 size = new Vector2(3f, 1f);
        public Color color = new Color(0.85f, 0.70f, 0.50f);
        public List<ScrewData> screws = new List<ScrewData>();
    }

    /// <summary>
    /// Một level, lưu dưới dạng ScriptableObject (file .asset trong project).
    /// ScriptableObject là "dữ liệu thuần": không gắn vào GameObject, chỉnh được trong Inspector,
    /// và dùng chung được giữa nhiều scene. Code (LevelLoader) đọc dữ liệu này để dựng level.
    /// Tạo bằng chuột phải trong Project: Create > Nut Away > Level.
    /// </summary>
    [CreateAssetMenu(fileName = "Level_00", menuName = "Nut Away/Level")]
    public class LevelData : ScriptableObject
    {
        public const int BoxCapacity = 3;

        public List<PlateData> plates = new List<PlateData>();

        [Tooltip("Thứ tự màu của các hộp sẽ xuất hiện.")]
        public List<ScrewColor> boxOrder = new List<ScrewColor>();

        /// <summary>Đếm số ốc của từng màu.</summary>
        public Dictionary<ScrewColor, int> CountScrews()
        {
            var counts = new Dictionary<ScrewColor, int>();
            foreach (var p in plates)
                foreach (var s in p.screws)
                {
                    counts.TryGetValue(s.color, out int n);
                    counts[s.color] = n + 1;
                }
            return counts;
        }

        /// <summary>
        /// Kiểm tra level có hợp lệ không:
        /// - Số ốc mỗi màu phải chia hết cho 3 (mỗi hộp chứa 3 ốc).
        /// - Số hộp mỗi màu trong boxOrder phải bằng (số ốc màu đó) / 3.
        /// </summary>
        public bool Validate(out string message)
        {
            var sb = new StringBuilder();
            var screws = CountScrews();

            var boxes = new Dictionary<ScrewColor, int>();
            foreach (var c in boxOrder)
            {
                boxes.TryGetValue(c, out int n);
                boxes[c] = n + 1;
            }

            foreach (ScrewColor c in Enum.GetValues(typeof(ScrewColor)))
            {
                screws.TryGetValue(c, out int s);
                boxes.TryGetValue(c, out int b);
                if (s % BoxCapacity != 0)
                    sb.AppendLine($"Màu {c}: có {s} ốc, không chia hết cho {BoxCapacity}.");
                if (b * BoxCapacity != s)
                    sb.AppendLine($"Màu {c}: có {s} ốc nhưng {b} hộp (cần {s / BoxCapacity}).");
            }

            message = sb.ToString();
            return message.Length == 0;
        }

        // Báo lỗi ngay trong Console mỗi khi sửa level trong Inspector.
        private void OnValidate()
        {
            if (!Validate(out var msg))
                Debug.LogWarning($"[{name}] Level chưa hợp lệ:\n{msg}", this);
        }
    }
}
