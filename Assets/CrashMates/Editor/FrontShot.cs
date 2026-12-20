using System.IO;
using UnityEditor;
using UnityEngine;

namespace CrashMates.EditorTools
{
    /// <summary>In Play mode: renders the dummy from the front (and a 3/4 view) to Logs/dummy-front.png and Logs/dummy-34.png.</summary>
    static class FrontShot
    {
        [MenuItem("Two Brains One Dummy/Dummy front shot (Play mode)")]
        static void Run()
        {
            var d = Object.FindAnyObjectByType<CrashMates.Dummy>();
            if (d == null) { Debug.Log("No dummy"); return; }
            Vector3 c = d.Center;
            Vector3 fwd = Vector3.forward;   // the course runs along +Z, so the dummy faces +Z
            Shot(c + fwd * 2.4f + Vector3.up * 0.3f, c + Vector3.up * 0.1f, "dummy-front.png");
            Shot(c + (fwd + Vector3.right).normalized * 2.4f + Vector3.up * 0.5f, c, "dummy-34.png");
        }

        [MenuItem("Two Brains One Dummy/Finish arch shot (Play mode)")]
        static void Arch()
        {
            var c = Object.FindAnyObjectByType<CrashMates.Course>();
            if (c == null) { Debug.Log("No course"); return; }
            foreach (var s in c.sections)
                if (s.kind == CrashMates.Course.SectionKind.Finish)
                {
                    float y = s.entryY;
                    Shot(new Vector3(0.6f, y + 2.0f, s.z0 - 1.5f), new Vector3(0f, y + 1.4f, s.z0 + 6f), "finish-arch.png", 1600, 900, 55f);
                }
        }

        static void Shot(Vector3 from, Vector3 at, string file, int w = 1200, int h = 1200, float fov = 40f)
        {
            var go = new GameObject("FrontShotCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov; cam.nearClipPlane = 0.05f; cam.farClipPlane = 2000f;
            go.transform.position = from; go.transform.LookAt(at);
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", "Logs", file), tex.EncodeToPNG());
            cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(go);
        }
    }
}
