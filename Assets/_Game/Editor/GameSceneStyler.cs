using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Bước V2: trang trí màn chơi (scene Game) theo phong cách đồ chơi.
    ///   1. Nền trời: một tấm Quad gắn sau camera, tô texture gradient xanh (trên đậm, dưới nhạt).
    ///   2. Ánh sáng: đèn chính trắng ấm chiếu chéo từ trên-trái-trước, bóng mềm; ánh sáng môi trường 3 màu (trời / ngang / đất)
    ///      để mặt khuất sáng vẫn tươi chứ không đen.
    ///   3. Bố cục: hộp xếp thành một hàng sát nhau ở trên, khay là hàng lỗ tròn ngay dưới (bỏ tấm nền tối của khay).
    ///   4. Bóng đổ trong URP: khoảng cách ngắn lại (vật chỉ cách camera ~12–20) để bóng nét hơn, bật bóng mềm cả trên điện thoại.
    ///
    /// Chạy lại bao nhiêu lần cũng được: chỉ đặt giá trị, không tạo trùng.
    /// </summary>
    public static class GameSceneStyler
    {
        private const string ScenePath = "Assets/_Game/Scenes/Game.unity";
        private const string TexturePath = "Assets/_Game/Textures/SkyGradient.png";
        private const string SkyMatPath = "Assets/_Game/Materials/Sky_Mat.mat";

        // Màu trời: trên đậm, dưới nhạt.
        public static readonly Color SkyTop = new Color(0.33f, 0.64f, 0.95f);
        public static readonly Color SkyBottom = new Color(0.80f, 0.92f, 1.00f);

        private const float SkyDistance = 90f;   // tấm nền nằm gần mặt phẳng xa (far = 100) của camera

        [MenuItem("Tools/Nut Away/Trang trí màn chơi (nền, ánh sáng, bố cục)")]
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var mat = BuildSkyMaterial();

            var cam = Camera.main;
            SetupSky(cam, mat);
            SetupLighting();
            SetupLayout(cam);
            SetupShadows();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Đã trang trí scene Game: nền trời, ánh sáng, bố cục hộp/khay.");
        }

        // ------------------------------------------------------------------
        // 1. Nền trời
        // ------------------------------------------------------------------

        private static Material BuildSkyMaterial()
        {
            // Texture 4×256: mỗi hàng một màu, nội suy từ dưới (SkyBottom) lên trên (SkyTop).
            // Dùng đường cong smoothstep để phần giữa chuyển màu êm.
            const int H = 256;
            var tex = new Texture2D(4, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
            {
                float t = y / (H - 1f);
                t = t * t * (3f - 2f * t);
                var c = Color.Lerp(SkyBottom, SkyTop, t);
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, c);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(TexturePath));
            File.WriteAllBytes(TexturePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(TexturePath);

            var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;   // nén làm gradient bị sọc
            importer.SaveAndReimport();

            var mat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, SkyMatPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SetupSky(Camera cam, Material mat)
        {
            var sky = cam.transform.Find("Sky");
            if (sky == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Sky";
                sky = go.transform;
                sky.SetParent(cam.transform, false);
            }
            // Quad primitive có sẵn MeshCollider: phải bỏ, không thì nó chặn tia bấm ốc và xoay vật.
            foreach (var c in sky.GetComponents<Collider>()) Object.DestroyImmediate(c);

            // Phủ kín khung hình ở khoảng cách SkyDistance; rộng gấp đôi chiều cao để màn hình ngang/tablet vẫn kín.
            float h = 2f * SkyDistance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.1f;
            sky.localPosition = new Vector3(0, 0, SkyDistance);
            sky.localRotation = Quaternion.identity;
            sky.localScale = new Vector3(h * 2f, h, 1f);

            var r = sky.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            // Phòng khi tấm nền không phủ hết: màu nền camera = màu trời phía dưới.
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SkyBottom;
        }

        // ------------------------------------------------------------------
        // 2. Ánh sáng
        // ------------------------------------------------------------------

        private static void SetupLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.86f, 1.00f);
            RenderSettings.ambientEquatorColor = new Color(0.66f, 0.70f, 0.78f);
            RenderSettings.ambientGroundColor = new Color(0.50f, 0.48f, 0.50f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;

            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                l.color = new Color(1f, 0.96f, 0.90f);
                l.intensity = 1.05f;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.55f;   // bóng nhạt, kiểu đồ chơi dưới đèn studio
                // Chiếu từ trên-trái-phía trước xuống: mặt trước và mặt trên sáng, cạnh phải hơi tối.
                l.transform.rotation = Quaternion.Euler(48f, 28f, 0f);
                EditorUtility.SetDirty(l);
            }
        }

        // ------------------------------------------------------------------
        // 3. Bố cục hộp và khay (toạ độ local của CameraRig, xem scene)
        // ------------------------------------------------------------------

        private static void SetupLayout(Camera cam)
        {
            var queue = Object.FindFirstObjectByType<BoxQueue>();
            var tray = Object.FindFirstObjectByType<HoldingTray>();

            if (queue != null)
            {
                // BoxQueue lệch x = -0.25 trong rig, nên cộng lại 0.25 để hàng hộp căn giữa màn hình.
                // Hộp rộng 1.9: hai hộp chính cách tâm 2.2, hộp phụ (nếu dùng) chen vào giữa.
                float off = -queue.transform.localPosition.x;
                SetX(queue.transform.Find("Anchor0"), off - 2.2f, 5.75f);
                SetX(queue.transform.Find("Anchor1"), off + 2.2f, 5.75f);
                SetX(queue.transform.Find("ExtraAnchor"), off, 5.75f);
            }

            if (tray != null)
            {
                var bar = tray.transform.Find("Base");
                if (bar != null) Object.DestroyImmediate(bar.gameObject);   // khay giờ chỉ là hàng lỗ trên nền trời

                // 6 ô cách đều 0.88, căn giữa cả hàng (5 ô thường + 1 ô booster).
                for (int i = 0; i < 6; i++)
                {
                    var s = tray.transform.Find("TraySlot" + i);
                    if (s == null) continue;
                    s.localPosition = new Vector3((i - 2.5f) * 0.88f, 0f, -0.1f);
                    // Tấm nền trắng cũ của ô booster: giờ ô khoá đã có dấu "+" riêng nên bỏ đi.
                    var extra = s.Find("ExtraBase");
                    if (extra != null) Object.DestroyImmediate(extra.gameObject);
                }
                tray.transform.localPosition = new Vector3(0f, 2.75f, 0f);
                EditorUtility.SetDirty(tray.transform);
            }
        }

        private static void SetX(Transform t, float x, float y)
        {
            if (t == null) return;
            t.localPosition = new Vector3(x, y, t.localPosition.z);
            EditorUtility.SetDirty(t);
        }

        // ------------------------------------------------------------------
        // 4. Cài đặt bóng đổ của URP (cả PC và Mobile)
        // ------------------------------------------------------------------

        private static void SetupShadows()
        {
            foreach (var path in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (asset == null) continue;
                var so = new SerializedObject(asset);
                so.FindProperty("m_ShadowDistance").floatValue = 30f;      // vật cách camera 12–20, 50 là thừa → bóng mờ
                so.FindProperty("m_SoftShadowsSupported").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }
    }
}
