using System.Collections.Generic;
using UnityEngine;

namespace CrashMates
{
    /// <summary>
    /// Small textures drawn in code (no image files needed): the crash-test target decal,
    /// yellow/black hazard stripes and yellow chevrons. Plus materials that use them.
    /// </summary>
    public static class Textures
    {
        static Texture2D decal, stripes, chevrons;
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { decal = stripes = chevrons = null; mats.Clear(); }

        static readonly Color Yellow = new Color(1f, 0.80f, 0.10f);
        static readonly Color Black = new Color(0.08f, 0.08f, 0.09f);

        /// <summary>Crash-test target: circle split into four quadrants, black/yellow, black ring. Transparent corners show the base colour.</summary>
        public static Texture2D Decal()
        {
            if (decal != null) return decal;
            const int n = 128;
            decal = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "CrashDecal" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c;
                    if (r > 1f) c = Yellow;
                    else if (r > 0.86f) c = Black;
                    else c = (dx > 0f) == (dy > 0f) ? Black : Yellow;
                    px[y * n + x] = c;
                }
            decal.SetPixels(px);
            decal.Apply(true);
            return decal;
        }

        /// <summary>Diagonal hazard stripes; tile it along long edges.</summary>
        public static Texture2D Stripes()
        {
            if (stripes != null) return stripes;
            const int n = 64;
            stripes = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Stripes" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = ((x + y) / (n / 2)) % 2 == 0 ? Yellow : Black;
            stripes.SetPixels(px);
            stripes.Apply(true);
            return stripes;
        }

        /// <summary>One yellow chevron pointing up the texture (+V), on transparent.</summary>
        public static Texture2D Chevron()
        {
            if (chevrons != null) return chevrons;
            const int n = 128;
            chevrons = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Chevron" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / n - 0.5f) * 2f;   // 0 centre .. 1 edge
                    float v = (y + 0.5f) / n;
                    float d = v + u * 0.55f;                            // V shape
                    bool on = d > 0.35f && d < 0.68f && u < 0.92f;
                    px[y * n + x] = on ? Yellow : new Color(0f, 0f, 0f, 0f);
                }
            chevrons.SetPixels(px);
            chevrons.Apply(true);
            return chevrons;
        }

        /// <summary>Lit material showing a texture, optionally alpha-clipped (for decals).</summary>
        public static Material Mat(string key, Texture2D tex, Vector2 tiling, float smoothness, bool cutout)
        {
            string k = key + tiling + cutout;
            if (mats.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Look.Mat(Color.white));
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tiling); }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); m.SetTextureScale("_MainTex", tiling); }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            mats[k] = m;
            return m;
        }

        /// <summary>Tileable ripple normal map for the sea (no image files: built in code).
        /// Stored as RGBA with alpha 1 so URP's normal unpacking reads x from red, y from green.</summary>
        public static Texture2D WaveNormals()
        {
            if (waveNormals != null) return waveNormals;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { name = "WaveNormals", wrapMode = TextureWrapMode.Repeat };
            float H(float x, float y)
            {
                float t = Mathf.PI * 2f / n, h = 0f;
                h += Mathf.Sin((x * 3f + y * 1f) * t) * 0.50f;
                h += Mathf.Sin((x * -2f + y * 5f) * t + 1.3f) * 0.35f;
                h += Mathf.Sin((x * 7f + y * -4f) * t + 2.1f) * 0.20f;
                h += Mathf.Sin((x * 11f + y * 9f) * t + 0.4f) * 0.12f;
                h += Mathf.Sin((x * -13f + y * 17f) * t + 4.0f) * 0.08f;
                return h;
            }
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (H(x + 1, y) - H(x - 1, y)) * 6f, dy = (H(x, y + 1) - H(x, y - 1)) * 6f;
                    var v = new Vector3(-dx, -dy, 1f).normalized;
                    px[y * n + x] = new Color32((byte)((v.x * 0.5f + 0.5f) * 255), (byte)((v.y * 0.5f + 0.5f) * 255), (byte)((v.z * 0.5f + 0.5f) * 255), 255);
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            return waveNormals = tex;
        }
        static Texture2D waveNormals;

        /// <summary>Glossy sea with rippling normals; <see cref="SeaScroll"/> moves the ripples.</summary>
        public static Material Sea(Color c, float tiling)
        {
            var m = new Material(Gloss(c, 0.9f));
            if (m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", WaveNormals());
                m.SetTextureScale("_BumpMap", new Vector2(tiling, tiling));
                m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.55f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);
            return m;
        }

        public static Material Gloss(Color c, float smoothness)
        {
            string k = "gloss" + c + smoothness;
            if (mats.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(Look.Mat(c));
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            mats[k] = m;
            return m;
        }
    }

    /// <summary>Slowly drifts the sea's ripple map so the water moves.</summary>
    public class SeaScroll : MonoBehaviour
    {
        public Vector2 speed = new Vector2(0.006f, 0.011f);
        Material m;
        void Start() { m = GetComponent<Renderer>().sharedMaterial; }
        void Update()
        {
            if (m == null || !m.HasProperty("_BumpMap")) return;
            m.SetTextureOffset("_BumpMap", speed * Time.time);
        }
    }
}
