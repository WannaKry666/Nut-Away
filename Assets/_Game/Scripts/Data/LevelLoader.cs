using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Dựng level từ LevelData: tạo ván và ốc từ prefab.
    /// Tách riêng khỏi GameManager để Level Editor (bước 5) dùng lại được, kể cả khi không ở Play mode.
    /// </summary>
    public class LevelLoader : MonoBehaviour
    {
        [SerializeField] private Plate platePrefab;
        [SerializeField] private Screw screwPrefab;

        [Tooltip("Ván được tạo làm con của object này.")]
        [SerializeField] private Transform levelRoot;

        public Plate PlatePrefab => platePrefab;
        public Screw ScrewPrefab => screwPrefab;
        public Transform LevelRoot => levelRoot;

        /// <summary>Xoá level cũ (nếu có) rồi dựng level mới.</summary>
        public void Build(LevelData level)
        {
            Clear();
            foreach (var pd in level.plates)
                CreatePlate(pd, platePrefab, screwPrefab, levelRoot);
        }

        /// <summary>
        /// Áp skin cho mọi ván và ốc đang có trong scene, kể cả ốc đã nằm trong hộp hoặc khay.
        /// Truyền null thì giữ nguyên material hiện tại.
        /// </summary>
        public static void ApplySkins(Material screwMaterial, Material plateMaterial)
        {
            foreach (var s in FindObjectsByType<Screw>(FindObjectsSortMode.None)) s.SetSkin(screwMaterial);
            foreach (var p in FindObjectsByType<Plate>(FindObjectsSortMode.None)) p.SetSkin(plateMaterial);
        }

        public void Clear()
        {
            // Duyệt ngược vì xoá phần tử làm thay đổi danh sách con.
            for (int i = levelRoot.childCount - 1; i >= 0; i--)
            {
                var child = levelRoot.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        /// <summary>
        /// Tạo một ván kèm các ốc của nó. Hàm static để Editor tool gọi được mà không cần object LevelLoader.
        /// </summary>
        public static Plate CreatePlate(PlateData pd, Plate platePrefab, Screw screwPrefab, Transform parent)
        {
            var pos = new Vector3(pd.position.x, pd.position.y, -pd.layer * Plate.LayerSpacing);
            var rot = Quaternion.Euler(0f, 0f, pd.rotation);
            var plate = Instantiate(platePrefab, pos, rot, parent);
            plate.name = $"Plate_L{pd.layer}";
            plate.Setup(pd.size, pd.color);

            foreach (var sd in pd.screws)
            {
                // Truyền parent ngay khi Instantiate để Screw.Awake tìm được ván của nó.
                var screw = Instantiate(screwPrefab, plate.transform);
                screw.transform.localPosition = new Vector3(sd.localPosition.x, sd.localPosition.y, 0f);
                screw.transform.localRotation = Quaternion.identity;
                screw.name = $"Screw_{sd.color}";
                screw.Setup(sd.color);
            }
            return plate;
        }
    }
}
