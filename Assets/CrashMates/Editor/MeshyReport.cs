using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CrashMates.EditorTools
{
    /// <summary>
    /// Checks the Meshy models under Resources/Meshy: triangle count, size, pivot, materials and textures.
    /// Runs from the menu, or once after a reload when a file "meshy.report" sits next to Assets.
    /// Writes Logs/meshy-report.txt.
    /// </summary>
    [InitializeOnLoad]
    static class MeshyReport
    {
        static MeshyReport()
        {
            string flag = Path.Combine(Application.dataPath, "..", "meshy.report");
            if (File.Exists(flag)) { File.Delete(flag); EditorApplication.delayCall += () => { Run(); Lineup(); }; }
        }

        /// <summary>
        /// Each model folder holds Name.obj, Name_albedo.jpg, Name_normal.png and Name_metal_smooth.png
        /// (metallic in R, smoothness in A). Make Name.mat (URP Lit) from them and put it on the model.
        /// </summary>
        static void SetUpMaterials()
        {
            const string root = "Assets/CrashMates/Resources/Meshy";
            foreach (var dir in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(dir), p = root + "/" + name + "/" + name;
                if (!File.Exists(p + ".obj")) continue;
                SetTexture(p + "_normal.png", true, false);
                SetTexture(p + "_metal_smooth.png", false, false);
                SetTexture(p + "_albedo.jpg", false, true);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(p + ".mat");
                if (mat == null)
                {
                    var shader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultMaterial.shader;
                    mat = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(mat, p + ".mat");
                }
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(p + "_albedo.jpg"));
                mat.SetColor("_BaseColor", Color.white);
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(p + "_normal.png"));
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(p + "_metal_smooth.png"));
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Smoothness", 1f);
                mat.SetFloat("_Metallic", 1f);
                EditorUtility.SetDirty(mat);
                var mi = (ModelImporter)AssetImporter.GetAtPath(p + ".obj");
                bool changed = false;
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p + ".obj"))
                    if (o is Material m && m != mat) { mi.AddRemap(new AssetImporter.SourceAssetIdentifier(m), mat); changed = true; }
                if (changed) mi.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }

        static void SetTexture(string path, bool normal, bool srgb)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType == type && ti.sRGBTexture == srgb && ti.maxTextureSize == 1024) return;
            ti.textureType = type;
            if (!normal) ti.sRGBTexture = srgb;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
        }

        [MenuItem("Two Brains One Dummy/Meshy model report")]
        static void Run()
        {
            SetUpMaterials();
            var sb = new StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/CrashMates/Resources/Meshy" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                int tris = 0;
                var b = new Bounds();
                bool first = true;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh;
                    if (m == null) continue;
                    tris += m.triangles.Length / 3;
                    var wb = TransformBounds(mf.transform, m.bounds);
                    if (first) { b = wb; first = false; } else b.Encapsulate(wb);
                }
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr.sharedMesh != null) tris += smr.sharedMesh.triangles.Length / 3;
                sb.AppendLine($"{path}");
                sb.AppendLine($"  tris {tris}  size {b.size.x:F2} x {b.size.y:F2} x {b.size.z:F2} m  center {b.center.x:F2},{b.center.y:F2},{b.center.z:F2}  min y {b.min.y:F2}");
                sb.AppendLine($"  root rotation {go.transform.localEulerAngles}  scale {go.transform.localScale}");
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    foreach (var mat in r.sharedMaterials)
                    {
                        if (mat == null) { sb.AppendLine("  material: none"); continue; }
                        sb.Append($"  material {mat.name} shader {mat.shader.name}");
                        foreach (var p in mat.GetTexturePropertyNames())
                        {
                            var t = mat.GetTexture(p);
                            if (t != null) sb.Append($"  {p}={t.name}({t.width})");
                        }
                        sb.AppendLine();
                    }
            }
            string outPath = Path.Combine(Application.dataPath, "..", "Logs", "meshy-report.txt");
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log("Meshy report written to " + outPath);
        }

        /// <summary>All models in a row, seen from +Z (their front) and from +X, into Logs/meshy-lineup.png.</summary>
        [MenuItem("Two Brains One Dummy/Meshy lineup picture")]
        static void Lineup()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var rootGo = new GameObject("Lineup");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rootGo, scene);
            float x = 0f;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/CrashMates/Resources/Meshy" }))
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var a = Object.Instantiate(src, rootGo.transform); a.transform.position = new Vector3(x, 0, 0);
                var b = Object.Instantiate(src, rootGo.transform); b.transform.position = new Vector3(x, 0, -3.5f); b.transform.rotation = Quaternion.Euler(0, -90, 0);
                x += 2.3f;
            }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.SetParent(rootGo.transform); floor.transform.localScale = new Vector3(5, 1, 3); floor.transform.position = new Vector3(x / 2f, 0, -3f);
            var lg = new GameObject("Sun"); lg.transform.SetParent(rootGo.transform); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; lg.transform.rotation = Quaternion.Euler(40, 200, 0);
            var cg = new GameObject("Cam"); cg.transform.SetParent(rootGo.transform); var cam = cg.AddComponent<Camera>();
            cam.scene = scene; cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f); cam.clearFlags = CameraClearFlags.SolidColor;
            cam.orthographic = true; cam.orthographicSize = 2.2f; cam.aspect = 2f;
            cg.transform.position = new Vector3((x - 2.3f) / 2f, 9f, 14f); cg.transform.rotation = Quaternion.Euler(30, 180, 0); cam.orthographicSize = Mathf.Max(3.2f, x / 4f);
            var rt = new RenderTexture(2000, 1000, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(2000, 1000, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 2000, 1000), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", "Logs", "meshy-lineup.png"), tex.EncodeToPNG());
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            Debug.Log("Meshy lineup written");
        }

        static Bounds TransformBounds(Transform t, Bounds lb)
        {
            var c = lb.center; var e = lb.extents;
            var wb = new Bounds(t.TransformPoint(c), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = c + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                wb.Encapsulate(t.TransformPoint(corner));
            }
            return wb;
        }
    }
}
