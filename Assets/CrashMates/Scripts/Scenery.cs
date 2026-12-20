using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CrashMates
{
    /// <summary>
    /// Lighting, sky, fog and post-processing (URP). The look follows Sudhi's mockups: crisp,
    /// saturated, high-contrast daylight: blue sky, white-grey concrete, strong yellow and black.
    /// </summary>
    public static class Scenery
    {
        static Material sky;

        public static void Setup()
        {
            foreach (var l in Object.FindObjectsByType<Light>())
                Object.Destroy(l.gameObject);

            // High sun behind the camera's left shoulder: the dummy's back and the decks are lit,
            // and the sun disc stays out of the default view.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.84f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
            sun.transform.rotation = Quaternion.Euler(52f, 28f, 0f);
            RenderSettings.sun = sun;

            // Soft sky-blue fill from the other side so shaded faces stay readable.
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.75f, 0.85f, 1f);
            fill.intensity = 0.3f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(30f, -150f, 0f);

            sky = null;
            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                sky = new Material(skyShader);
                sky.SetFloat("_SunSize", 0.035f);
                sky.SetFloat("_SunSizeConvergence", 6f);
                sky.SetFloat("_AtmosphereThickness", 1.05f);
                sky.SetColor("_SkyTint", new Color(0.50f, 0.70f, 1f));
                sky.SetColor("_GroundColor", new Color(0.45f, 0.62f, 0.78f));
                sky.SetFloat("_Exposure", 1.35f);
                RenderSettings.skybox = sky;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.80f, 1.0f);
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.77f, 0.84f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.40f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Look.Sky;
            RenderSettings.fogStartDistance = 160f;
            RenderSettings.fogEndDistance = 1400f;
            // Laptop builds: a hand-painted sunny skybox from the Asset Store replaces the dome.
            var storeSky = Look.Store<Material>("Sky/SunnySky");
            if (storeSky != null) { RenderSettings.skybox = sky = storeSky; dome = false; DynamicGI.UpdateEnvironment(); }
            else SkyDome();

            var volumeGo = new GameObject("Post Processing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.6f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.6f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.5f);
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(30f);
            color.contrast.Override(22f);
            color.postExposure.Override(-0.15f);
            volume.sharedProfile = profile;

            Backdrop.Build();
        }

        public static readonly Color Horizon = new Color(0.86f, 0.93f, 1f);
        static readonly Color Zenith = new Color(0.22f, 0.52f, 0.95f);
        static bool dome;

        /// <summary>
        /// The visible sky: a big inside-out sphere with a clean pale-horizon-to-deep-blue gradient
        /// (the mockups' sunny sky). The procedural skybox stays set for reflections and ambient.
        /// </summary>
        static void SkyDome()
        {
            dome = false;
            var unlit = Resources.Load<Material>("Materials/UnlitBase");
            var shader = unlit != null ? unlit.shader : Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return;
            const int n = 256;
            var tex = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SkyGradient" };
            for (int i = 0; i < n; i++)
            {
                float v = i / (n - 1f);                 // 0 bottom .. 1 top of the sphere
                float up = Mathf.Clamp01((v - 0.5f) * 2f);
                Color c = v < 0.5f ? Horizon : Color.Lerp(Horizon, Zenith, Mathf.Pow(up, 0.55f));
                tex.SetPixel(0, i, c);
            }
            tex.Apply();
            var m = unlit != null ? new Material(unlit) : new Material(shader);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 1f);   // draw the inside
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f); // everything else draws over it
            m.renderQueue = 1000;                                   // behind everything
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Sky Dome";
            go.transform.position = new Vector3(0f, -20f, 80f);
            go.transform.localScale = Vector3.one * 700f;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            dome = true;
        }

        public static void SetupCamera(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.renderShadows = true;
            // Stylized water shaders read the depth (shore foam) and opaque (refraction) textures.
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;
            if (sky != null && !dome) cam.clearFlags = CameraClearFlags.Skybox;
            else { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Horizon; }
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 1600f);
        }
    }
}
