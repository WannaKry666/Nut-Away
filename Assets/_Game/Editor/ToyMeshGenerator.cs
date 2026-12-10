using UnityEditor;
using UnityEngine;

namespace NutAway.EditorTools
{
    /// <summary>
    /// Bước V1 (phong cách đồ chơi): sinh mesh + material rồi dựng lại 3 prefab Screw, ScrewBox, TraySlot.
    ///
    /// Vì sao lưu mesh thành asset? Mesh sinh lúc chạy không được ghi vào prefab (prefab chỉ trỏ tới asset),
    /// nên phải lưu ra file .asset trước rồi prefab mới tham chiếu được.
    ///
    /// Chạy lại menu bao nhiêu lần cũng được: asset cũ được ghi đè nội dung (giữ GUID), prefab được dựng lại từ đầu phần hình.
    /// </summary>
    public static class ToyMeshGenerator
    {
        private const string MeshFolder = "Assets/_Game/Meshes/Toy";
        private const string MatFolder = "Assets/_Game/Materials";
        private const string PrefabFolder = "Assets/_Game/Prefabs";

        // Kích thước đầu ốc. Đế đầu ốc nằm trên mặt mảnh (z = -Screw.SurfaceDepth so với gốc ốc).
        public const float HeadRadius = 0.2f;
        public const float HeadHeight = 0.09f;

        // Hộp: khối vuông bo tròn màu đậm, mặt trước có ô vuông sáng màu, 3 lỗ xếp tam giác (1 trên 2 dưới).
        private static readonly Vector3 BodySize = new Vector3(1.5f, 1.5f, 0.6f);
        private static readonly Vector3 BodyCenter = new Vector3(0f, 0.05f, 0f);
        // Đế: khối cùng cỡ, tối màu, lệch xuống và ra sau, nhìn như cạnh dưới dày của đồ chơi.
        private static readonly Vector3 BaseSize = new Vector3(1.5f, 1.5f, 0.5f);
        private static readonly Vector3 BaseCenter = new Vector3(0f, -0.05f, 0.08f);
        // Ô vuông sáng màu: khối dày lún vào thân hộp, chỉ nhô ra PanelProtrude ở mặt trước, để góc ô được bo tròn.
        private static readonly Vector3 PanelSize = new Vector3(1.04f, 1.04f, 0.4f);
        private const float PanelProtrude = 0.02f;
        private const float SlotScale = 0.6f;   // lỗ nhỏ lại cho vừa ô vuông; ốc bay vào tự co theo scale này
        private static readonly Vector2[] BoxSlots = { new Vector2(0f, 0.18f), new Vector2(-0.21f, -0.16f), new Vector2(0.21f, -0.16f) };

        [MenuItem("Tools/Nut Away/Tạo mesh đồ chơi + dựng prefab ốc, hộp, khay")]
        public static void GenerateAll()
        {
            var meshes = GenerateMeshes();
            var mats = GenerateMaterials();
            BuildScrew(meshes, mats);
            BuildBox(meshes, mats);
            BuildTraySlot(meshes, mats);
            AssetDatabase.SaveAssets();
            Debug.Log("Đã tạo mesh đồ chơi và dựng lại prefab Screw, ScrewBox, TraySlot.");
        }

        // ------------------------------------------------------------------
        private struct Meshes { public Mesh head, plus, body, boxBase, boxPanel, boxWell, trayWell; }
        private struct Mats { public Material screw, slot, shaft, box, wellRim, wellInner, plus; }

        private static Meshes GenerateMeshes()
        {
            EnsureFolder(MeshFolder);
            return new Meshes
            {
                head = SaveMesh(ToyMeshes.ScrewHead(HeadRadius, HeadHeight), "ScrewHead"),
                plus = SaveMesh(ToyMeshes.Plus(), "Plus"),
                body = SaveMesh(ToyMeshes.RoundedBox(BodySize, 0.22f, 6), "BoxBody"),
                boxBase = SaveMesh(ToyMeshes.RoundedBox(BaseSize, 0.22f, 6), "BoxBase"),
                boxPanel = SaveMesh(ToyMeshes.RoundedBox(PanelSize, 0.2f, 6), "BoxPanel"),
                boxWell = SaveMesh(ToyMeshes.Well(0.31f, 0.235f, 0.06f), "BoxWell"),
                trayWell = SaveMesh(ToyMeshes.Well(0.30f, 0.225f, 0.06f), "TrayWell"),
            };
        }

        private static Mats GenerateMaterials()
        {
            return new Mats
            {
                // Đầu ốc: nhựa bóng (ít kim loại để màu tươi, không bị tối).
                screw = Mat("Screw_Mat", Color.white, 0.1f, 0.82f),
                slot = Mat("ScrewSlot_Mat", new Color(0.15f, 0.15f, 0.18f), 0f, 0.5f),
                shaft = Mat("Shaft_Mat", new Color(0.78f, 0.80f, 0.84f), 0.8f, 0.6f),
                box = Mat("Box_Mat", Color.white, 0f, 0.5f),
                wellRim = Mat("WellRim_Mat", new Color(0.96f, 0.97f, 1f), 0f, 0.55f),
                wellInner = Mat("WellInner_Mat", new Color(0.40f, 0.44f, 0.53f), 0f, 0.3f),
                plus = Mat("Plus_Mat", new Color(1f, 1f, 1f), 0f, 0.5f),
            };
        }

        // ------------------------------------------------------------------
        // Prefab
        // ------------------------------------------------------------------

        private static void BuildScrew(Meshes m, Mats mt)
        {
            EditPrefab("Screw", root =>
            {
                float baseZ = -Screw.SurfaceDepth;   // đế đầu ốc nằm đúng trên mặt mảnh

                var head = Child(root, "Head");
                SetVisual(head, m.head, mt.screw, new Vector3(0, 0, baseZ), Quaternion.identity, Vector3.one);

                // Dấu "+" lún một nửa vào đỉnh vòm.
                var slot = Child(root, "Slot");
                SetVisual(slot, m.plus, mt.slot, new Vector3(0, 0, baseZ - HeadHeight + 0.008f), Quaternion.identity, Vector3.one * 0.2f);

                var shaft = Child(root, "Shaft");
                shaft.GetComponent<MeshRenderer>().sharedMaterial = mt.shaft;

                var so = new SerializedObject(root.GetComponent<Screw>());
                so.FindProperty("headRenderer").objectReferenceValue = head.GetComponent<Renderer>();
                so.FindProperty("slotRenderer").objectReferenceValue = slot.GetComponent<Renderer>();
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void BuildBox(Meshes m, Mats mt)
        {
            EditPrefab("ScrewBox", root =>
            {
                var body = Child(root, "Body");
                SetVisual(body, m.body, mt.box, BodyCenter, Quaternion.identity, Vector3.one);

                var bas = Child(root, "Base");
                SetVisual(bas, m.boxBase, mt.box, BaseCenter, Quaternion.identity, Vector3.one);
                bas.SetSiblingIndex(1);

                float bodyFront = BodyCenter.z - BodySize.z * 0.5f;    // mặt trước thân hộp
                float front = bodyFront - PanelProtrude;                // mặt trước ô vuông sáng màu
                var panel = Child(root, "Panel");
                SetVisual(panel, m.boxPanel, mt.box, new Vector3(BodyCenter.x, BodyCenter.y, front + PanelSize.z * 0.5f),
                          Quaternion.identity, Vector3.one);
                panel.SetSiblingIndex(2);

                var slots = new Transform[BoxSlots.Length];
                for (int i = 0; i < BoxSlots.Length; i++)
                {
                    var s = Child(root, "Slot" + i);
                    // Gốc ốc lùi sau mặt trước một đoạn SurfaceDepth (nhân scale của lỗ), để đế đầu ốc nằm ngay trên lòng lỗ.
                    s.localPosition = new Vector3(BodyCenter.x + BoxSlots[i].x, BodyCenter.y + BoxSlots[i].y,
                                                  front + (Screw.SurfaceDepth - 0.017f) * SlotScale);
                    s.localRotation = Quaternion.identity;
                    s.localScale = Vector3.one * SlotScale;
                    RemoveChild(s, "Hole");
                    var well = Child(s, "Well");
                    SetVisual(well, m.boxWell, new[] { mt.wellRim, mt.wellInner },
                              new Vector3(0, 0, -Screw.SurfaceDepth + 0.017f), Quaternion.identity, Vector3.one);
                    slots[i] = s;
                }

                var so = new SerializedObject(root.GetComponent<ScrewBox>());
                so.FindProperty("bodyRenderer").objectReferenceValue = body.GetComponent<Renderer>();
                so.FindProperty("baseRenderer").objectReferenceValue = bas.GetComponent<Renderer>();
                so.FindProperty("panelRenderer").objectReferenceValue = panel.GetComponent<Renderer>();
                var arr = so.FindProperty("slots");
                arr.arraySize = slots.Length;
                for (int i = 0; i < slots.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void BuildTraySlot(Meshes m, Mats mt)
        {
            EditPrefab("TraySlot", root =>
            {
                RemoveChild(root, "Hole");
                var well = Child(root, "Well");
                // Lòng lỗ nằm ngay sau đế đầu ốc.
                SetVisual(well, m.trayWell, new[] { mt.wellRim, mt.wellInner },
                          new Vector3(0, 0, -Screw.SurfaceDepth + 0.017f), Quaternion.identity, Vector3.one);

                var locked = Child(root, "Locked");
                SetVisual(locked, m.plus, mt.plus, new Vector3(0, 0, -Screw.SurfaceDepth - 0.02f), Quaternion.identity, Vector3.one * 0.26f);
                locked.gameObject.SetActive(false);

                var view = root.GetComponent<TraySlotView>();
                if (view == null) view = root.gameObject.AddComponent<TraySlotView>();
                var so = new SerializedObject(view);
                so.FindProperty("wellRenderer").objectReferenceValue = well.GetComponent<Renderer>();
                so.FindProperty("lockedIcon").objectReferenceValue = locked.gameObject;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        // ------------------------------------------------------------------
        // Hàm phụ
        // ------------------------------------------------------------------

        private static void EditPrefab(string name, System.Action<Transform> edit)
        {
            string path = $"{PrefabFolder}/{name}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Lấy con tên <paramref name="name"/>, chưa có thì tạo mới.</summary>
        private static Transform Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) return t;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void RemoveChild(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        private static void SetVisual(Transform t, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale) =>
            SetVisual(t, mesh, new[] { mat }, pos, rot, scale);

        private static void SetVisual(Transform t, Mesh mesh, Material[] mats, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            t.localPosition = pos;
            t.localRotation = rot;
            t.localScale = scale;
            // Không dùng "??" với component Unity: trong Editor, GetComponent trả về "null giả" mà ?? không nhận ra.
            var mf = t.GetComponent<MeshFilter>();
            if (mf == null) mf = t.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = t.GetComponent<MeshRenderer>();
            if (mr == null) mr = t.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            // Hình trang trí: không cần collider (collider cũ của primitive sẽ làm sai việc bấm ốc).
            foreach (var c in t.GetComponents<Collider>()) Object.DestroyImmediate(c, true);
        }

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{MeshFolder}/{name}.asset";
            mesh.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            // Ghi đè nội dung, giữ nguyên GUID để prefab vẫn trỏ đúng.
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = name;
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static Material Mat(string name, Color color, float metallic, float smoothness)
        {
            string path = $"{MatFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            int i = folder.LastIndexOf('/');
            EnsureFolder(folder.Substring(0, i));
            AssetDatabase.CreateFolder(folder.Substring(0, i), folder.Substring(i + 1));
        }
    }
}
