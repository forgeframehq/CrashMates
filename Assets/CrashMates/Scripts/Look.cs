using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrashMates
{
    /// <summary>Colours and materials. Everything is built from the render pipeline's default
    /// material so it works in any pipeline without guessing shader names.</summary>
    public static class Look
    {
        public static readonly Color PlayerOne = new Color(0.10f, 0.78f, 0.95f);   // cyan-blue (Sudhi's mockups: P1 blue)
        public static readonly Color PlayerTwo = new Color(1.00f, 0.50f, 0.10f);   // orange
        public static readonly Color DummyBody = new Color(1.00f, 0.84f, 0.12f);   // crash-test yellow
        public static readonly Color DummyDark = new Color(0.10f, 0.10f, 0.12f);
        public static readonly Color Ground = new Color(0.74f, 0.76f, 0.78f);     // light concrete (not white: the floor blew out under the sun)
        public static readonly Color GroundAlt = new Color(0.78f, 0.79f, 0.78f);
        public static readonly Color Hazard = new Color(0.95f, 0.30f, 0.25f);
        public static readonly Color Metal = new Color(1.00f, 0.74f, 0.08f);      // construction yellow steel
        public static readonly Color Wood = new Color(0.86f, 0.55f, 0.28f);
        public static readonly Color Go = new Color(0.30f, 0.85f, 0.40f);
        public static readonly Color Sky = new Color(0.80f, 0.88f, 0.98f);        // daylight haze (fog)
        public static readonly Color White = new Color(0.95f, 0.95f, 0.95f);

        static Material baseMaterial;
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();

        // Play mode may start without a domain reload, so clear the cache explicitly.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            baseMaterial = null;
            cache.Clear();
            glowCache.Clear();
        }

        public static Material Mat(Color c)
        {
            if (cache.TryGetValue(c, out var m) && m != null) return m;
            if (baseMaterial == null)
            {
                // A real material asset in Resources: it ships in the player build with its shader
                // variants. (rp.defaultMaterial is editor-only and a primitive's default material is
                // the built-in pipeline one: both rendered PINK in Sudhi's Windows build.)
                var rp = GraphicsSettings.currentRenderPipeline;
                var asset = Resources.Load<Material>("Materials/LitBase");
                if (asset != null) baseMaterial = asset;
                else if (rp != null && rp.defaultMaterial != null) baseMaterial = rp.defaultMaterial;
                else
                {
                    // Fallback: borrow the material a primitive is created with.
                    var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    baseMaterial = probe.GetComponent<Renderer>().sharedMaterial;
                    Object.DestroyImmediate(probe);
                }
            }
            m = new Material(baseMaterial);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.42f);   // glossy toy plastic
            cache[c] = m;
            return m;
        }

        static readonly Dictionary<Color, Material> glowCache = new Dictionary<Color, Material>();

        /// <summary>Emissive material (floodlights, signs): bright enough for bloom to catch.</summary>
        public static Material Glow(Color c, float intensity = 3f)
        {
            var key = c * intensity;
            if (glowCache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Mat(c));
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            glowCache[key] = m;
            return m;
        }

        public static void Paint(GameObject go, Color c)
        {
            var r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = Mat(c);
        }

        /// <summary>A static, coloured box used for course pieces.</summary>
        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            Paint(go, c);
            return go;
        }

        /// <summary>A purely visual shape (no collider).</summary>
        public static GameObject Prop(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color c, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            Paint(go, c);
            return go;
        }

        /// <summary>
        /// A Meshy model from Resources/Meshy/&lt;name&gt;/&lt;name&gt; (pivot bottom centre, front +Z,
        /// longest side ~1.9 m). Returns null when the model isn't there, so callers keep a
        /// primitive fallback. Visual only: colliders are stripped.
        /// </summary>
        public static GameObject Meshy(string name, Transform parent, Vector3 pos, Quaternion rot, float scale)
        {
            var src = Resources.Load<GameObject>("Meshy/" + name + "/" + name);
            if (src == null) return null;
            var go = Object.Instantiate(src, pos, rot, parent);
            go.name = name;
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            return go;
        }

        /// <summary>The mockup font is already heavy italic: don't fake bold/italic on top of it.</summary>
        public static FontStyle Style(FontStyle wanted) =>
            UiFont != null && UiFont.name.StartsWith("Montserrat") ? FontStyle.Normal : wanted;

        static Font uiFont;
        /// <summary>Heavy italic sans like the mockups (Montserrat Black Italic, OFL), with the
        /// built-in font as a fallback.</summary>
        public static Font UiFont
        {
            get
            {
                if (uiFont == null) uiFont = Resources.Load<Font>("Fonts/Montserrat-BlackItalic");
                if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return uiFont;
            }
        }

        /// <summary>Mockup type style on every Text under root: the font is already black italic,
        /// so no faked bold/italic; dark outline plus a soft drop shadow.</summary>
        public static void StyleText(Transform root)
        {
            bool custom = UiFont != null && UiFont.name.StartsWith("Montserrat");
            foreach (var t in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                t.font = UiFont;
                if (custom) t.fontStyle = FontStyle.Normal;
                if (t.GetComponent<UnityEngine.UI.Shadow>() == null || t.GetComponents<UnityEngine.UI.Shadow>().Length < 2)
                {
                    var sh = t.gameObject.AddComponent<UnityEngine.UI.Shadow>();
                    sh.effectColor = new Color(0.02f, 0.04f, 0.12f, 0.55f);
                    sh.effectDistance = new Vector2(3f, -4f);
                }
            }
        }

        /// <summary>Asset Store extras live only on Sudhi's laptop (the repo is public, so they're
        /// gitignored): Resources/ThirdParty/AssetStore/&lt;path&gt;. Null when absent: callers fall back.</summary>
        public static T Store<T>(string path) where T : Object => Resources.Load<T>("ThirdParty/AssetStore/" + path);

        /// <summary>One-shot effect (Cartoon FX prefab) at a point; nothing if the pack isn't there.</summary>
        public static void Fx(string name, Vector3 pos, float scale = 1f)
        {
            var src = Store<GameObject>("FX/" + name);
            if (src == null) return;
            var go = Object.Instantiate(src, pos, Quaternion.identity);
            go.transform.localScale *= scale;
            Object.Destroy(go, 5f);
        }

        /// <summary>A CC0 model from Resources/ThirdParty/&lt;path&gt; (Kenney, Quaternius), visual only.
        /// Null when missing so callers can skip it.</summary>
        public static GameObject Model(string path, Transform parent, Vector3 pos, Quaternion rot, float scale)
        {
            var src = Resources.Load<GameObject>("ThirdParty/" + path);
            if (src == null) return null;
            var go = Object.Instantiate(src, pos, rot, parent);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
