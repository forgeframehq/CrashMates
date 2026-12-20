using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CrashMates.EditorTools
{
    /// <summary>In Play mode: what every "Dressing" object under the course actually holds (counts, materials, heights). Writes Logs/dress-probe.txt.</summary>
    static class DressProbe
    {
        [MenuItem("Two Brains One Dummy/Probe course dressing (Play mode)")]
        static void Run()
        {
            var sb = new StringBuilder();
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name == "Dressing").ToList();
            sb.AppendLine($"{all.Count} object(s) named Dressing");
            foreach (var dress in all)
            {
                var rs = dress.GetComponentsInChildren<Renderer>(true);
                sb.AppendLine($"Dressing under '{(dress.parent ? dress.parent.name : "-")}', {rs.Length} renderers, active {dress.gameObject.activeInHierarchy}");
                foreach (var g in rs.GroupBy(r => (r.sharedMaterial ? r.sharedMaterial.name : "null") + " | " + (r.sharedMaterial ? r.sharedMaterial.shader.name : "")))
                {
                    var first = g.First();
                    var m = first.sharedMaterial;
                    string col = m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString("F2") : "?";
                    string tex = m != null && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "-";
                    sb.AppendLine($"  {g.Count()} x mat {g.Key}  colour {col}  tex {tex}  enabled {g.Count(r => r.enabled && r.gameObject.activeInHierarchy)}  e.g. {first.name} at {first.transform.position.ToString("F3")} scale {first.transform.lossyScale.ToString("F3")}");
                }
            }
            // Anything yellow and flat near deck height = chevrons, wherever they are.
            var flat = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include)
                .Where(r => r.bounds.size.y < 0.05f && r.bounds.size.x > 0.2f && r.sharedMaterial && r.sharedMaterial.HasProperty("_BaseColor") && r.sharedMaterial.GetColor("_BaseColor").b < 0.3f && r.sharedMaterial.GetColor("_BaseColor").r > 0.8f).ToList();
            sb.AppendLine($"Flat yellow renderers anywhere: {flat.Count}");
            foreach (var r in flat.Take(6)) sb.AppendLine($"  {r.name} parent {(r.transform.parent ? r.transform.parent.name : "-")} at {r.transform.position.ToString("F3")} active {r.gameObject.activeInHierarchy} enabled {r.enabled}");
            var course = GameObject.Find("Course");
            if (course != null)
                foreach (var box in course.GetComponentsInChildren<BoxCollider>().Where(b => b.attachedRigidbody == null && !b.isTrigger && b.bounds.size.x >= 2.8f && b.bounds.size.z >= 0.9f).Take(14))
                {
                    var r = box.GetComponent<Renderer>();
                    sb.AppendLine($"  deck {box.name} size {box.bounds.size.ToString("F2")} top {box.bounds.max.y:F3} z {box.bounds.min.z:F1}-{box.bounds.max.z:F1}  mat {(r && r.sharedMaterial ? r.sharedMaterial.name : "-")}");
                }
            File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "dress-probe.txt"), sb.ToString());
            Debug.Log("Dress probe written");
        }
    }
}
