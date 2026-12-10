using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NutAway
{
    /// <summary>Một con ốc, tính trong toạ độ local của mảnh chứa nó.</summary>
    [Serializable]
    public class ScrewData
    {
        [Tooltip("Vị trí gốc ốc (nằm sâu trong mảnh Screw.SurfaceDepth so với mặt mảnh).")]
        public Vector3 localPosition;

        [Tooltip("Hướng rút ốc ra (local của mảnh), thường là pháp tuyến của mặt mảnh.")]
        public Vector3 localDirection = Vector3.back;

        public ScrewColor color;
    }

    /// <summary>Một mảnh của vật thể, tính trong toạ độ local của PuzzleObject.</summary>
    [Serializable]
    public class PieceData
    {
        public string name = "Piece";
        public PieceShape shape = PieceShape.Box;
        public Vector3 position;
        [Tooltip("Góc xoay Euler (độ).")]
        public Vector3 rotation;
        public Vector3 size = Vector3.one;
        public Color color = Color.white;
        public bool isCore;
        public List<ScrewData> screws = new List<ScrewData>();

        [Tooltip("Chỉ dùng cho hình Voxel: các ô (local của mảnh), ô (x, y, z) có tâm tại (x, y, z) × CellSize. " +
                 "Level cũ không có trường này vẫn đọc được (danh sách rỗng).")]
        public List<Vector3Int> cells = new List<Vector3Int>();

        /// <summary>Cạnh một ô voxel (bằng <see cref="Piece.CellSize"/>).</summary>
        public const float CellSize = Piece.CellSize;
    }

    /// <summary>
    /// Dữ liệu một level: các mảnh (kèm ốc) của vật thể 3D và thứ tự hộp màu.
    /// Đây là ScriptableObject: một file .asset trong Project, sửa trong Inspector hoặc Level Editor.
    /// </summary>
    [CreateAssetMenu(menuName = "Nut Away/Level Data", fileName = "Level_XX")]
    public class LevelData : ScriptableObject
    {
        public List<PieceData> pieces = new List<PieceData>();
        public List<ScrewColor> boxOrder = new List<ScrewColor>();

        [Tooltip("Lời giải của Solver (dùng cho booster Gợi ý): chỉ số ốc theo thứ tự tháo. " +
                 "Ốc đánh số lần lượt theo pieces[i].screws[j]. Editor tự ghi; rỗng = chưa có, Gợi ý sẽ đoán theo hộp đang mở.")]
        public List<int> solution = new List<int>();

        /// <summary>Lời giải còn khớp với level không (đủ số ốc). Sửa hình mà quên chạy lại Solver thì không khớp.</summary>
        public bool HasSolution => solution != null && solution.Count == ScrewCount;

        public int ScrewCount
        {
            get
            {
                int n = 0;
                foreach (var p in pieces) n += p.screws.Count;
                return n;
            }
        }

        public Dictionary<ScrewColor, int> CountScrews()
        {
            var counts = new Dictionary<ScrewColor, int>();
            foreach (var p in pieces)
                foreach (var s in p.screws)
                {
                    counts.TryGetValue(s.color, out int n);
                    counts[s.color] = n + 1;
                }
            return counts;
        }

        /// <summary>Số ốc mỗi màu chia hết cho 3 và khớp số hộp màu đó.</summary>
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
                if (s % PuzzleObject.BoxCapacity != 0)
                    sb.AppendLine($"Màu {c}: có {s} ốc, không chia hết cho {PuzzleObject.BoxCapacity}.");
                if (b * PuzzleObject.BoxCapacity != s)
                    sb.AppendLine($"Màu {c}: có {s} ốc nhưng {b} hộp (cần {s / PuzzleObject.BoxCapacity}).");
            }

            message = sb.ToString();
            return message.Length == 0;
        }
    }
}
