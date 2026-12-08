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
                if (Application.isPlaying)
                {
                    // Destroy chỉ xoá ở cuối frame: tách ra và tắt ngay để camera, skin... không thấy nó nữa.
                    child.SetActive(false);
                    child.transform.SetParent(null);
                    Destroy(child);
                }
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
                rotation = Angles((Quaternion.Inverse(root.rotation) * t.rotation).eulerAngles),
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

        // Làm tròn tới 0.001 để file level gọn. "+ 0f" đổi -0 thành 0, tránh file bị đổi vô ích mỗi lần lưu.
        private static float Round(float x) => Mathf.Round(x * 1000f) / 1000f + 0f;
        private static Vector3 Round(Vector3 v) => new Vector3(Round(v.x), Round(v.y), Round(v.z));
        // Góc 359.9996 làm tròn thành 360: đưa về 0 cho gọn.
        private static Vector3 Angles(Vector3 e) => new Vector3(Mathf.Repeat(Round(e.x), 360f), Mathf.Repeat(Round(e.y), 360f), Mathf.Repeat(Round(e.z), 360f));
    }
}
