using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CrashMates.EditorTools
{
    /// <summary>
    /// Laptop-only: copies the chosen Asset Store bits (they stay where the packs put them, gitignored) to the
    /// Resources/ThirdParty/AssetStore names the game loads, checks their shaders, and reports the Human Dummy
    /// rig to Logs/assetstore-report.txt. Runs from the menu or once when "assetstore.setup" sits next to Assets.
    /// </summary>
    [InitializeOnLoad]
    static class AssetStoreSetup
    {
        const string Dst = "Assets/CrashMates/Resources/ThirdParty/AssetStore";

        static AssetStoreSetup()
        {
            string flag = Path.Combine(Application.dataPath, "..", "assetstore.setup");
            if (File.Exists(flag)) { File.Delete(flag); EditorApplication.delayCall += Run; }
        }

        static readonly (string src, string dst)[] Copies =
        {
            ("Assets/Houidisoft technology/Simple water/Resources/water material sample.mat", "Water/SeaWater.mat"),
            ("Assets/PolyOne/Water URP/Materials/M_Shader Water.mat", "Water/SeaWaterRealistic.mat"),
            ("Packages/xyz.staggartcreations.skyboxes/Skyboxes/Sky_Noon.mat", "Sky/SunnySky.mat"),
            ("Packages/xyz.staggartcreations.skyboxes/Skyboxes/Sky_Noon (Cloudy).mat", "Sky/CloudySky.mat"),
            ("Packages/xyz.staggartcreations.skyboxes/Skyboxes/Sky_Sunset.mat", "Sky/SunsetSky.mat"),
            ("Packages/xyz.staggartcreations.skyboxes/Skyboxes/Sky_Sunrise.mat", "Sky/SunriseSky.mat"),
            ("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Impacts/CFXR Hit D 3D (Yellow).prefab", "FX/Hit.prefab"),
            ("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Liquids/CFXR Water Splash (Smaller).prefab", "FX/Splash.prefab"),
            ("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Misc/CFXR4 Falling Stars.prefab", "FX/Stars.prefab"),
            ("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Fire/CFXR4 Firework 1 Cyan-Purple (HDR).prefab", "FX/Confetti.prefab"),
            ("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Texts/CFXR _POW_.prefab", "FX/Pow.prefab"),
            ("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Texts/CFXR _BOING_.prefab", "FX/Boing.prefab"),
            ("Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Liquids/CFXR Water Ripples.prefab", "FX/Ripples.prefab"),
            ("Assets/Kevin Iglesias/Human Character Dummy/Prefabs/HumanDummy_M White.prefab", "HumanDummy/HumanDummy.prefab"),
            ("Assets/PolyOne/Free Stickman/Prefabs/Free Pack - Stick Man.prefab", "StickMan/StickMan.prefab"),
            ("Assets/Belevich/Hyper casual mobile GUI/Sprites/buttons.png", "GUI/buttons.png"),
            ("Assets/Belevich/Hyper casual mobile GUI/Sprites/popups.png", "GUI/popups.png"),
            ("Assets/Belevich/Hyper casual mobile GUI/Sprites/icons.png", "GUI/icons.png"),
            ("Assets/Belevich/Hyper casual mobile GUI/Sprites/additional controls.png", "GUI/controls.png"),
        };

        static string Find(string wanted)
        {
            if (AssetDatabase.LoadMainAssetAtPath(wanted) != null) return wanted;
            // Folder layouts differ between pack versions: fall back to a search by file name.
            string name = Path.GetFileNameWithoutExtension(wanted);
            string root = wanted.StartsWith("Packages/") ? string.Join("/", wanted.Split('/').Take(2)) : string.Join("/", wanted.Split('/').Take(2));
            foreach (var g in AssetDatabase.FindAssets("\"" + name + "\"", new[] { root }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileName(p) == Path.GetFileName(wanted)) return p;
            }
            return null;
        }

        static void Folder(string path)
        {
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent)) { Folder(parent); }
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        [MenuItem("Two Brains One Dummy/Asset Store setup + report")]
        static void Run()
        {
            var sb = new StringBuilder();
            foreach (var (src, dst) in Copies)
            {
                string from = Find(src), to = Dst + "/" + dst;
                if (from == null) { sb.AppendLine($"MISSING {src}"); continue; }
                Folder(Path.GetDirectoryName(to).Replace('\\', '/'));
                AssetDatabase.DeleteAsset(to);
                bool ok = AssetDatabase.CopyAsset(from, to);
                sb.AppendLine($"{(ok ? "copied" : "FAILED")} {from} -> {to}");
            }
            // Rocks: SM_Rocks_01..10 -> Rock01..Rock10
            for (int i = 1; i <= 10; i++)
            {
                string from = Find($"Assets/PolyOne/Rocks Stylized/Prefabs/SM_Rocks_{i:00}.prefab"), to = $"{Dst}/Rocks/Rock{i:00}.prefab";
                if (from == null) { sb.AppendLine($"MISSING rock {i}"); continue; }
                Folder(Dst + "/Rocks");
                AssetDatabase.DeleteAsset(to);
                AssetDatabase.CopyAsset(from, to);
            }
            // Read/Write on the dummy model so it can be recoloured from code.
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Kevin Iglesias", "Assets/PolyOne/Free Stickman" }))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g));
                if (!mi.isReadable) { mi.isReadable = true; mi.SaveAndReimport(); }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            sb.AppendLine();
            sb.AppendLine("== Shaders (supported = renders, not pink)");
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Dst }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                sb.AppendLine($"  {AssetDatabase.GUIDToAssetPath(g).Substring(Dst.Length + 1)}  shader '{m.shader.name}' supported {m.shader.isSupported}");
            }
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { Dst }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var rs = go.GetComponentsInChildren<Renderer>(true);
                var bad = rs.SelectMany(r => r.sharedMaterials).Where(m => m == null || !m.shader.isSupported || m.shader.name.Contains("Error")).Select(m => m == null ? "null" : m.name + "/" + m.shader.name).Distinct().ToList();
                Bounds b = new Bounds(); bool first = true;
                foreach (var r in rs.Where(r => !(r is ParticleSystemRenderer))) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                string shaders = string.Join(",", rs.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.shader.name).Distinct());
                sb.AppendLine($"  {p.Substring(Dst.Length + 1)}  renderers {rs.Length}  particle systems {go.GetComponentsInChildren<ParticleSystem>(true).Length}  " +
                              (first ? "" : $"size {b.size.x:F2}x{b.size.y:F2}x{b.size.z:F2} centre {b.center.x:F2},{b.center.y:F2},{b.center.z:F2} minY {b.min.y:F2}  ") +
                              $"shaders [{shaders}]" + (bad.Count > 0 ? "  BAD " + string.Join(";", bad) : ""));
            }

            // Human Dummy rig.
            sb.AppendLine();
            foreach (var rig in new[] { "HumanDummy/HumanDummy.prefab", "StickMan/StickMan.prefab" })
            {
            sb.AppendLine("== " + rig);
            var dummy = AssetDatabase.LoadAssetAtPath<GameObject>(Dst + "/" + rig);
            if (dummy != null)
            {
                var inst = (GameObject)Object.Instantiate(dummy);
                inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity;
                var anim = inst.GetComponentInChildren<Animator>();
                sb.AppendLine($"Animator {(anim != null)}  avatar {(anim && anim.avatar ? anim.avatar.name + " human " + anim.avatar.isHuman : "none")}");
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = smr.sharedMesh;
                    sb.AppendLine($"SkinnedMeshRenderer '{smr.name}' mesh '{mesh.name}' verts {mesh.vertexCount} tris {mesh.triangles.Length / 3} submeshes {mesh.subMeshCount} bones {smr.bones.Length} root '{(smr.rootBone ? smr.rootBone.name : "-")}' readable {mesh.isReadable}");
                    sb.AppendLine($"  materials: {string.Join(", ", smr.sharedMaterials.Select(m => m ? m.name + " (" + m.shader.name + ", tex " + (m.mainTexture ? m.mainTexture.name : "-") + ")" : "null"))}");
                    sb.AppendLine($"  bounds {smr.bounds.size.x:F3} x {smr.bounds.size.y:F3} x {smr.bounds.size.z:F3}  min y {smr.bounds.min.y:F3}  max y {smr.bounds.max.y:F3}");
                }
                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true)) sb.AppendLine($"MeshRenderer '{mr.name}'");
                if (anim != null && anim.isHuman)
                {
                    sb.AppendLine("Humanoid bone map (HumanBodyBones -> transform, world pos, local rot euler, world fwd/up of bone):");
                    foreach (HumanBodyBones hb in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
                        HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                        HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
                        HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder })
                    {
                        var t = anim.GetBoneTransform(hb);
                        if (t == null) { sb.AppendLine($"  {hb}: -"); continue; }
                        var child = t.childCount > 0 ? t.GetChild(0) : null;
                        string dir = child ? (child.position - t.position).normalized.ToString("F2") : "-";
                        sb.AppendLine($"  {hb}: '{t.name}' pos {t.position.ToString("F3")} localRot {t.localEulerAngles.ToString("F1")} toChild {dir}");
                    }
                }
                sb.AppendLine("Hierarchy:");
                void Walk(Transform t, int d) { sb.AppendLine(new string(' ', 2 + d * 2) + t.name); foreach (Transform c in t) Walk(c, d + 1); }
                Walk(inst.transform, 0);
                Object.DestroyImmediate(inst);
            }
            }
            // GUI sprite sheets: list the sliced sprites (name, rect, border) so code can pick them.
            sb.AppendLine();
            sb.AppendLine("== GUI sprites");
            foreach (var sheet in new[] { "buttons", "popups", "icons", "controls" })
            {
                var sprites = AssetDatabase.LoadAllAssetsAtPath(Dst + "/GUI/" + sheet + ".png").OfType<Sprite>().ToList();
                sb.AppendLine($"  {sheet}: {sprites.Count} sprites");
                foreach (var s in sprites) sb.AppendLine($"    {s.name}  rect {s.rect.x:F0},{s.rect.y:F0} {s.rect.width:F0}x{s.rect.height:F0}  border {s.border}");
            }
            File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "assetstore-report.txt"), sb.ToString());
            Debug.Log("Asset Store report written");
        }
    }
}
