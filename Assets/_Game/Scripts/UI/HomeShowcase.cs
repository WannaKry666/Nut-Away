using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Trang trí màn Home: dựng vật thể của level sắp chơi rồi cho nó quay chậm.
    /// Dùng lại LevelLoader của màn chơi, nên level mới tạo bằng Level Editor cũng tự hiện ở đây.
    /// </summary>
    public class HomeShowcase : MonoBehaviour
    {
        [SerializeField] private LevelDatabase database;
        [SerializeField] private LevelLoader loader;
        [SerializeField] private PuzzleObject puzzle;
        [SerializeField] private Camera cam;
        [SerializeField] private float spinSpeed = 25f;     // độ mỗi giây
        [SerializeField] private float tilt = 18f;          // camera nhìn chếch xuống
        [Tooltip("Vật thể chiếm bao nhiêu phần chiều cao màn hình.")]
        [SerializeField, Range(0.2f, 0.8f)] private float screenFill = 0.42f;
        [Tooltip("Đẩy vật thể lên/xuống so với giữa màn hình (tỉ lệ chiều cao màn hình, dương = lên).")]
        [SerializeField] private float screenOffset = 0.02f;

        private void Start()
        {
            loader.Build(database.Get(LevelProgress.CurrentIndex), puzzle);
            FitCamera();
        }

        private void Update()
        {
            puzzle.transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        }

        private void FitCamera()
        {
            // Bán kính bao quanh vật thể (giống ObjectRotator.FitCamera).
            float radius = 0.5f;
            foreach (var r in puzzle.GetComponentsInChildren<Renderer>())
                radius = Mathf.Max(radius, Vector3.Distance(puzzle.transform.position, r.bounds.center) + r.bounds.extents.magnitude * 0.6f);

            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float distance = radius / (screenFill * tanV);
            float visibleHeight = 2f * distance * tanV;

            cam.transform.rotation = Quaternion.Euler(tilt, 0f, 0f);
            // Dịch camera xuống thì vật thể trông như dịch lên.
            cam.transform.position = puzzle.transform.position - cam.transform.forward * distance
                                     - cam.transform.up * visibleHeight * screenOffset;
        }
    }
}
