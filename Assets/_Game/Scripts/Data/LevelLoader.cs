using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Dựng vật thể 3D từ LevelData: tạo từng mảnh (Piece) dưới PuzzleObject, rồi tạo ốc trên mỗi mảnh.
    /// </summary>
    public class LevelLoader : MonoBehaviour
    {
        [SerializeField] private Piece piecePrefab;
        [SerializeField] private Screw screwPrefab;

        public Piece PiecePrefab => piecePrefab;
        public Screw ScrewPrefab => screwPrefab;

        public void Build(LevelData level, PuzzleObject puzzle)
        {
            Clear(puzzle.transform);
            foreach (var pd in level.pieces)
                CreatePiece(pd, piecePrefab, screwPrefab, puzzle.transform);
            puzzle.SetBoxOrder(level.boxOrder);
        }

        public static void Clear(Transform root)
        {
            // Duyệt ngược vì xoá phần tử làm thay đổi danh sách con.
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        /// <summary>
        /// Tạo một mảnh kèm các ốc của nó. Hàm static để công cụ trong Editor dùng lại được.
        /// </summary>
        public static Piece CreatePiece(PieceData pd, Piece piecePrefab, Screw screwPrefab, Transform parent)
        {
            var piece = Instantiate(piecePrefab, parent);
            piece.name = pd.name;
            piece.transform.localPosition = pd.position;
            piece.transform.localRotation = Quaternion.Euler(pd.rotation);
            piece.Setup(pd.shape, pd.size, pd.color, pd.isCore);

            foreach (var sd in pd.screws)
            {
                // Truyền parent ngay khi Instantiate để Screw.Awake tìm được mảnh của nó.
                var screw = Instantiate(screwPrefab, piece.transform);
                screw.transform.localPosition = sd.localPosition;
                screw.transform.localRotation = ScrewRotation(sd.localDirection);
                screw.name = $"Screw_{sd.color}";
                screw.Setup(sd.color);
            }
            return piece;
        }

        /// <summary>Góc xoay (local) để đầu ốc (-forward) quay theo hướng rút <paramref name="outward"/>.</summary>
        public static Quaternion ScrewRotation(Vector3 outward)
        {
            outward = outward.sqrMagnitude > 0f ? outward.normalized : Vector3.back;
            var up = Mathf.Abs(Vector3.Dot(outward, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            return Quaternion.LookRotation(-outward, up);
        }

        /// <summary>Đọc một mảnh trong scene thành PieceData (toạ độ local của <paramref name="root"/>).</summary>
        public static PieceData ToData(Piece piece, Transform root)
        {
            var t = piece.transform;
            var pd = new PieceData
            {
                name = piece.name,
                shape = piece.Shape,
                position = Round(root.InverseTransformPoint(t.position)),
                rotation = Round((Quaternion.Inverse(root.rotation) * t.rotation).eulerAngles),
                size = piece.Size,
                color = piece.Color,
                isCore = piece.IsCore,
            };
            foreach (var s in piece.GetComponentsInChildren<Screw>())
                pd.screws.Add(new ScrewData
                {
                    localPosition = Round(t.InverseTransformPoint(s.transform.position)),
                    localDirection = Round(t.InverseTransformDirection(s.Outward)),
                    color = s.Color,
                });
            return pd;
        }

        private static Vector3 Round(Vector3 v) =>
            new Vector3(Mathf.Round(v.x * 1000f) / 1000f, Mathf.Round(v.y * 1000f) / 1000f, Mathf.Round(v.z * 1000f) / 1000f);
    }
}
