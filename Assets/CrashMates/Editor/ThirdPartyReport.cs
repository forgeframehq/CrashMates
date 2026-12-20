using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CrashMates.EditorTools
{
    /// <summary>
    /// Sets up the CC0 models under Resources/ThirdParty (Read/Write on, materials extracted as URP Lit,
    /// leaf materials alpha-cut and double-sided, the HDRI as a 2K cubemap) and writes Logs/thirdparty-report.txt
    /// with each model's triangles, size and pivot, plus Logs/thirdparty-lineup.png.
    /// Runs from the menu, or once after a reload when a file "thirdparty.report" sits next to Assets.
    /// </summary>
    [InitializeOnLoad]
    static class ThirdPartyReport
    {
        const string Root = "Assets/CrashMates/Resources/ThirdParty";

        static ThirdPartyReport()
        {
            string flag = Path.Combine(Application.dataPath, "..", "thirdparty.report");
            if (File.Exists(flag)) { File.Delete(flag); EditorApplication.delayCall += Run; }
        }

        [MenuItem("Two Brains One Dummy/Third-party model report")]
        static void Run()
        {
            SetUp();
            Report();
            Lineup();
        }

        static void SetUp()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool hdr = path.EndsWith(".hdr");
                if (hdr && ti.textureShape != TextureImporterShape.TextureCube)
                {
                    ti.textureShape = TextureImporterShape.TextureCube;
                    ti.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                    ti.maxTextureSize = 2048;
                    ti.mipmapEnabled = true;
                    ti.SaveAndReimport();
                }
                else if (!hdr && ti.maxTextureSize > 1024) { ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
            }

            var shader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultMaterial.shader;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                bool changed = false;
                if (!mi.isReadable) { mi.isReadable = true; changed = true; }
                if (changed) mi.SaveAndReimport();

                // Give every embedded material a URP Lit copy next to the model (Materials/<name>.mat) and remap to it.
                string dir = Path.GetDirectoryName(path).Replace('\\', '/') + "/Materials";
                if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), "Materials");
                bool remapped = false;
                foreach (var src in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                {
                    if (AssetDatabase.IsMainAsset(src) || AssetDatabase.GetAssetPath(src) != path) continue;
                    string matPath = dir + "/" + Safe(src.name) + ".mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null)
                    {
                        mat = new Material(shader) { name = src.name };
                        Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
                        if (tex == null && src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
                        Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                        if (tex != null) mat.SetTexture("_BaseMap", tex);
                        mat.SetColor("_BaseColor", tex != null ? Color.white : col);
                        mat.SetFloat("_Smoothness", 0.35f);
                        string n = src.name.ToLowerInvariant();
                        if (n.Contains("leaf") || n.Contains("leaves"))
                        {
                            mat.SetFloat("_AlphaClip", 1f);
                            mat.SetFloat("_Cutoff", 0.5f);
                            mat.EnableKeyword("_ALPHATEST_ON");
                            mat.SetFloat("_Cull", 0f);
                            mat.SetFloat("_Smoothness", 0.1f);
                        }
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                    mi.AddRemap(new AssetImporter.SourceAssetIdentifier(src), mat);
                    remapped = true;
                }
                if (remapped) mi.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }

        static string Safe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        static void Report()
        {
            var sb = new StringBuilder();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root }).OrderBy(g => AssetDatabase.GUIDToAssetPath(g)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                var inst = (GameObject)Object.Instantiate(go);
                inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity;
                int tris = 0; Bounds b = new Bounds(); bool first = true;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
                }
                var matsX = inst.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name + (m.GetTexture("_BaseMap") != null ? "(tex)" : "")).Distinct();
                var mats = matsX.ToList();
                Object.DestroyImmediate(inst);
                sb.AppendLine($"{path.Substring(Root.Length + 1)}  tris {tris}  size {b.size.x:F2} x {b.size.y:F2} x {b.size.z:F2}  centre {b.center.x:F2},{b.center.y:F2},{b.center.z:F2}  minY {b.min.y:F2}  mats {string.Join(",", mats)}");
            }
            File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "thirdparty-report.txt"), sb.ToString());
            Debug.Log("Third-party report written");
        }

        /// <summary>Every model in a grid seen from the front (+Z toward the camera), scaled to fit a 2 m cell.</summary>
        static void Lineup()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Lineup");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            var guids = AssetDatabase.FindAssets("t:Model", new[] { Root }).OrderBy(g => AssetDatabase.GUIDToAssetPath(g)).ToArray();
            int cols = 9; float cell = 2.6f;
            for (int i = 0; i < guids.Length; i++)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guids[i]));
                var a = Object.Instantiate(src, root.transform);
                var rs = a.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float s = 2f / Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);
                a.transform.localScale *= s;
                Vector3 target = new Vector3((i % cols) * cell, -(i / cols) * cell, 0);
                a.transform.position += target - (b.center * s) + Vector3.zero;
            }
            var lg = new GameObject("Sun"); lg.transform.SetParent(root.transform); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.4f; lg.transform.rotation = Quaternion.Euler(35, 160, 0);
            var cg = new GameObject("Cam"); cg.transform.SetParent(root.transform); var cam = cg.AddComponent<Camera>();
            cam.scene = scene; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            int rows = (guids.Length + cols - 1) / cols;
            cam.orthographic = true; cam.aspect = 2f; cam.orthographicSize = Mathf.Max(rows * cell / 2f + 0.3f, cols * cell / 4f + 0.3f);
            cg.transform.position = new Vector3((cols - 1) * cell / 2f, -(rows - 1) * cell / 2f, 30f); cg.transform.rotation = Quaternion.Euler(0, 180, 0);
            var rt = new RenderTexture(2400, 1200, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(2400, 1200, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 2400, 1200), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", "Logs", "thirdparty-lineup.png"), tex.EncodeToPNG());
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
