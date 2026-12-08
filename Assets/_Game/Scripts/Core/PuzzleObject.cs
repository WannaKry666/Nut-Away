using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Vật thể 3D của level: gốc chứa mọi mảnh (Piece), được ObjectRotator xoay.
    /// Nó cũng giữ thứ tự hộp màu của level.
    ///
    /// Lúc chạy game, LevelLoader dựng các mảnh của level vào đây.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PuzzleObject : MonoBehaviour
    {
        /// <summary>Mỗi hộp chứa bao nhiêu ốc.</summary>
        public const int BoxCapacity = 3;

        [Tooltip("Thứ tự các hộp màu xuất hiện. Mỗi màu cần (số ốc màu đó) / 3 hộp.")]
        [SerializeField] private List<ScrewColor> boxOrder = new List<ScrewColor>();

        public IReadOnlyList<ScrewColor> BoxOrder => boxOrder;
        public Rigidbody Body => GetComponent<Rigidbody>();

        /// <summary>LevelLoader gọi khi dựng level.</summary>
        public void SetBoxOrder(IEnumerable<ScrewColor> order) => boxOrder = new List<ScrewColor>(order);

        /// <summary>Đếm số ốc mỗi màu đang gắn trên vật thể.</summary>
        public Dictionary<ScrewColor, int> CountScrews()
        {
            var counts = new Dictionary<ScrewColor, int>();
            foreach (var s in GetComponentsInChildren<Screw>(true))
            {
                counts.TryGetValue(s.Color, out int n);
                counts[s.Color] = n + 1;
            }
            return counts;
        }

        /// <summary>
        /// Level hợp lệ khi số ốc mỗi màu chia hết cho 3 và khớp với số hộp màu đó trong <see cref="boxOrder"/>.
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

        /// <summary>
        /// Áp skin cho mọi mảnh và ốc trong scene, kể cả ốc đã nằm trong hộp hoặc khay.
        /// Truyền null thì giữ nguyên material hiện tại.
        /// </summary>
        public static void ApplySkins(Material screwMaterial, Material pieceMaterial)
        {
            foreach (var s in FindObjectsByType<Screw>(FindObjectsSortMode.None)) s.SetSkin(screwMaterial);
            foreach (var p in FindObjectsByType<Piece>(FindObjectsSortMode.None)) p.SetSkin(pieceMaterial);
        }
    }
}
