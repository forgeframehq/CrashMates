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

        static void Shot(Vector3 from, Vector3 at, string file)
        {
            var go = new GameObject("FrontShotCam");
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 40f; cam.nearClipPlane = 0.05f;
            go.transform.position = from; go.transform.LookAt(at);
            var rt = new RenderTexture(1200, 1200, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1200, 1200, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1200, 1200), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", "Logs", file), tex.EncodeToPNG());
            cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(go);
        }
    }
}
