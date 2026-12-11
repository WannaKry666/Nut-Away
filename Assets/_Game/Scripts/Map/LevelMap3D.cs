using System.Collections.Generic;
using UnityEngine;

namespace NutAway
{
    /// <summary>
    /// Bản đồ lộ trình 3D ở màn Home, chủ đề "Thị trấn khối gỗ", dựng hoàn toàn bằng code mỗi lần vào scene:
    ///   - mặt đất là bãi cỏ trơn, hai bên xa có đồi;
    ///   - các nút level đặt dọc trục +Z (càng xa camera càng là level sau), lệch trái/phải theo hình sin;
    ///   - con đường đất nối các nút: đường cong Catmull-Rom, dựng thành một Mesh dạng dải (ribbon);
    ///   - đồ chơi (<see cref="ToyProps"/>) và vài con ốc khổng lồ trang trí, rải ngẫu nhiên với seed cố định.
    /// Thêm level vào LevelDatabase thì bản đồ tự dài ra.
    /// </summary>
    public class LevelMap3D : MonoBehaviour
    {
        [SerializeField] private LevelDatabase database;
        [SerializeField] private MapNode3D nodePrefab;
        [SerializeField] private GameObject bigScrewPrefab;
        [SerializeField] private Material material;      // URP Lit trắng; màu từng vật qua MaterialPropertyBlock

        [Header("Bố cục")]
        [SerializeField] private float spacing = 3.8f;     // khoảng cách giữa 2 level theo Z
        [SerializeField] private float amplitude = 2.2f;   // độ lệch trái/phải của đường
        [SerializeField] private float frequency = 0.75f;  // đường uốn nhanh hay chậm
        [SerializeField] private float pathWidth = 2.4f;   // bề ngang "vùng đường" (cây cối tránh ra ngoài vùng này)
        [SerializeField] private int seed = 2024;

        [Header("Màu")]
        [SerializeField] private Color grass = new Color(0.47f, 0.78f, 0.33f);
        [SerializeField] private Color dirt = new Color(0.93f, 0.76f, 0.45f);
        [SerializeField] private Color dirtEdge = new Color(0.78f, 0.58f, 0.3f);

        [Header("Không khí")]
        [SerializeField] private Color sky = new Color(0.66f, 0.85f, 0.97f);

        private readonly List<MapNode3D> _nodes = new List<MapNode3D>();

        public IReadOnlyList<MapNode3D> Nodes => _nodes;
        public int CurrentIndex { get; private set; }
        public float LastZ => (_nodes.Count - 1) * spacing;

        /// <summary>Tâm đường tại vị trí level thứ i (cho phép i lẻ, dùng để lấy điểm giữa hai level).</summary>
        public Vector3 PointAt(float i) => new Vector3(Mathf.Sin(i * frequency) * amplitude, 0f, i * spacing);

        /// <summary>Toạ độ X của tâm đường tại độ sâu z.</summary>
        public float PathX(float z) => PointAt(z / spacing).x;

        private void Awake()
        {
            // Sương mù màu trời: phần xa của bản đồ nhạt dần vào nền.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = sky;
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 55f;
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = sky; }

            Build();
        }

        private void Build()
        {
            // Bản đồ chỉ có đúng số level trong LevelDatabase. CurrentIndex == count nghĩa là đã xong hết.
            int count = database.levels.Count;
            LevelProgress.SetLevelCount(count);
            CurrentIndex = LevelProgress.CurrentIndex;
            var rng = new System.Random(seed);

            BuildGround(count);
            BuildPath(count);

            for (int i = 0; i < count; i++)
            {
                var node = Instantiate(nodePrefab, transform);
                node.transform.localPosition = PointAt(i);
                var state = i < CurrentIndex ? MapNodeState.Done : i == CurrentIndex ? MapNodeState.Current : MapNodeState.Locked;
                node.Setup(i, state);
                _nodes.Add(node);
            }

            BuildCastle(count);
            Decorate(count, rng);
        }

        // ------------------------------------------------------------------
        // Mặt đất (bãi cỏ trơn) và đồi
        // ------------------------------------------------------------------
        private void BuildGround(int count)
        {
            float length = count * spacing + 80f;
            var ground = Primitive(PrimitiveType.Cube, "Ground", grass);
            ground.transform.localPosition = new Vector3(0f, -0.5f, length * 0.5f - 25f);
            ground.transform.localScale = new Vector3(80f, 1f, length);
        }

        // ------------------------------------------------------------------
        // Con đường đất: Catmull-Rom qua các điểm level → Mesh dải
        // ------------------------------------------------------------------
        private void BuildPath(int count)
        {
            // Đường kéo dài thêm 3 điểm phía trước level 1 (ra sau camera) và tới cổng lâu đài sau level cuối.
            var points = new List<Vector3>();
            for (int i = -3; i <= count + 2; i++) points.Add(PointAt(i));

            var samples = new List<Vector3>();
            const int perSegment = 10;
            for (int s = 1; s < points.Count - 2; s++)
                for (int k = 0; k < perSegment; k++)
                    samples.Add(CatmullRom(points[s - 1], points[s], points[s + 1], points[s + 2], k / (float)perSegment));
            samples.Add(points[points.Count - 2]);

            // Viền sẫm rộng hơn nằm dưới, mặt đường sáng nằm trên: trông như đường có bờ.
            AddRibbon("PathEdge", samples, pathWidth + 0.5f, 0.01f, dirtEdge);
            AddRibbon("Path", samples, pathWidth, 0.03f, dirt);
        }

        /// <summary>
        /// Dựng Mesh dải: mỗi điểm mẫu sinh 2 đỉnh (trái, phải) cách tâm nửa bề rộng,
        /// mỗi đoạn giữa 2 điểm mẫu là 2 tam giác.
        /// </summary>
        private void AddRibbon(string name, List<Vector3> centers, float width, float height, Color color)
        {
            var vertices = new Vector3[centers.Count * 2];
            var normals = new Vector3[vertices.Length];
            var triangles = new int[(centers.Count - 1) * 6];
            for (int i = 0; i < centers.Count; i++)
            {
                Vector3 forward = (centers[Mathf.Min(i + 1, centers.Count - 1)] - centers[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                Vector3 c = centers[i] + Vector3.up * height;
                vertices[i * 2] = c - right * width * 0.5f;
                vertices[i * 2 + 1] = c + right * width * 0.5f;
                normals[i * 2] = normals[i * 2 + 1] = Vector3.up;
            }
            for (int i = 0; i < centers.Count - 1; i++)
            {
                int v = i * 2, t = i * 6;
                // Thứ tự đỉnh theo chiều kim đồng hồ khi nhìn từ trên xuống → mặt quay lên trên.
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = name, vertices = vertices, normals = normals, triangles = triangles };
            mesh.RecalculateBounds();

            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            Tint(r, color);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            // Đường cong đi qua p1 → p2, độ cong lấy theo p0 và p3.
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        // ------------------------------------------------------------------
        // Lâu đài đồ chơi: đích cuối đường, ngay sau level cuối
        // ------------------------------------------------------------------
        private Vector3 _castlePos;

        /// <summary>
        /// Cổng lâu đài đặt đúng chỗ con đường kết thúc (sau level cuối 2 khoảng level), quay theo hướng đường
        /// để đường đất chạy thẳng vào cổng. Thêm level thì lâu đài tự lùi ra cuối đường mới.
        /// </summary>
        private void BuildCastle(int count)
        {
            _castlePos = PointAt(count + 1);   // cách level cuối 2 khoảng level để không che level cuối
            Vector3 dir = PointAt(count + 1.2f) - PointAt(count + 0.8f);
            var castle = ToyProps.Castle(transform, material);
            castle.localPosition = _castlePos;
            castle.localScale = Vector3.one * 0.8f;   // vừa khung hình: mái không che tiêu đề
            castle.localRotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z), Vector3.up);
        }

        /// <summary>Điểm (x, z) có nằm trong khoảng đất của lâu đài không (để đồ chơi trang trí né ra).</summary>
        private bool InCastleZone(float x, float z) =>
            z > _castlePos.z - 2.5f && z < _castlePos.z + 6f && Mathf.Abs(x - _castlePos.x) < 6f;

        // ------------------------------------------------------------------
        // Trang trí: đồi cỏ ở xa, đồ chơi quanh đường ray, vài con ốc khổng lồ
        // ------------------------------------------------------------------
        private void Decorate(int count, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            float zMin = -12f, zMax = count * spacing + 25f;

            // Đồi: hình cầu dẹt to ở hai bên, xa đường.
            for (float z = zMin; z < zMax; z += R(6f, 10f))
                for (int side = -1; side <= 1; side += 2)
                {
                    var hill = Primitive(PrimitiveType.Sphere, "Hill", Color.Lerp(grass, new Color(0.3f, 0.6f, 0.25f), R(0f, 0.6f)));
                    float x = PathX(z) + side * R(amplitude + 7f, amplitude + 16f);
                    hill.transform.localPosition = new Vector3(x, -R(0.5f, 1.5f), z);
                    hill.transform.localScale = new Vector3(R(8f, 14f), R(4f, 8f), R(8f, 14f));
                }

            // Đồ chơi: rải ngẫu nhiên hai bên, bỏ những chỗ quá gần đường.
            // Hai món liền nhau không trùng loại để nhìn đa dạng.
            int lastKind = -1;
            for (float z = zMin; z < zMax; z += R(1.3f, 2.4f))
            {
                int kind;
                do kind = ToyProps.RandomKind(rng); while (kind == lastKind);
                lastKind = kind;
                float x = PathX(z) + (rng.NextDouble() < 0.5 ? -1f : 1f) * R(pathWidth * 0.5f + 1.3f, amplitude + 7f);
                if (InCastleZone(x, z)) continue;   // chừa chỗ cho lâu đài cuối đường
                var toy = ToyProps.Make(kind, transform, material, rng);
                toy.localPosition = new Vector3(x, 0f, z);
                toy.localRotation = Quaternion.Euler(0f, R(-50f, 50f), 0f);   // vẫn quay mặt trước về phía camera
                toy.localScale = Vector3.one * R(0.85f, 1.25f);
            }

            // Ốc khổng lồ cắm nghiêng: khoảng 4 level một con, xen kẽ hai bên.
            for (int i = 1, side = 1; i < count; i += 4, side = -side)
            {
                var go = Instantiate(bigScrewPrefab, transform);
                float z = i * spacing + R(-1f, 1f);
                go.transform.localPosition = new Vector3(PathX(z) + side * R(3.2f, 5f), 0f, z);
                go.transform.localRotation = Quaternion.Euler(R(-25f, 25f), R(0f, 360f), R(15f, 35f) * side);
                go.transform.localScale = Vector3.one * R(1.4f, 2.2f);
                Color c = Color.HSVToRGB(R(0f, 1f), 0.5f, 0.95f);
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                    Tint(r, r.name.StartsWith("Slot") ? Color.Lerp(c, Color.black, 0.35f) : c);
            }
        }

        // ------------------------------------------------------------------
        // Tiện ích
        // ------------------------------------------------------------------
        private GameObject Primitive(PrimitiveType type, string name, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());   // trang trí không cần va chạm (chạm chỉ trúng nút level)
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            Tint(r, color);
            return go;
        }


        /// <summary>Đổi màu một Renderer mà không tạo material mới (dùng chung material, khác MaterialPropertyBlock).</summary>
        public static void Tint(Renderer r, Color color)
        {
            if (r == null) return;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            r.SetPropertyBlock(block);
        }
    }
}
