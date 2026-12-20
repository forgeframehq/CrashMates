using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CrashMates.EditorTools
{
    /// <summary>In Play mode: what the course dressing actually made (counts, materials, heights). Writes Logs/dress-probe.txt.</summary>
    static class DressProbe
    {
        [MenuItem("Two Brains One Dummy/Probe course dressing (Play mode)")]
        static void Run()
        {
            var sb = new StringBuilder();
            var dress = GameObject.Find("Dressing");
            if (dress == null) { sb.AppendLine("No 'Dressing' object found."); }
            else
            {
                var rs = dress.GetComponentsInChildren<Renderer>(true);
                sb.AppendLine($"Dressing under '{dress.transform.parent?.name}', {rs.Length} renderers, active {dress.activeInHierarchy}");
                foreach (var g in rs.GroupBy(r => (r.sharedMaterial ? r.sharedMaterial.name : "null") + " | " + (r.sharedMaterial ? r.sharedMaterial.shader.name : "")))
                {
                    var first = g.First();
                    var m = first.sharedMaterial;
                    string col = m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString("F2") : "?";
                    string tex = m != null && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "-";
                    sb.AppendLine($"  {g.Count()} x mat {g.Key}  colour {col}  tex {tex}  enabled {g.Count(r => r.enabled && r.gameObject.activeInHierarchy)}  e.g. {first.name} at {first.transform.position.ToString("F2")} scale {first.transform.lossyScale.ToString("F3")}");
                }
            }
            // Deck tops for comparison: static non-trigger box colliders of the course.
            var course = GameObject.Find("Course");
            if (course != null)
                foreach (var box in course.GetComponentsInChildren<BoxCollider>().Where(b => b.attachedRigidbody == null && !b.isTrigger && b.bounds.size.x >= 2.8f && b.bounds.size.z >= 0.9f).Take(12))
                {
                    var r = box.GetComponent<Renderer>();
                    sb.AppendLine($"  deck {box.name} top {box.bounds.max.y:F3} z {box.bounds.min.z:F1}-{box.bounds.max.z:F1}  mat {(r && r.sharedMaterial ? r.sharedMaterial.name : "-")}");
                }
            File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "dress-probe.txt"), sb.ToString());
            Debug.Log("Dress probe written");
        }
    }
}
