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
            sun.color = new Color(1f, 0.97f, 0.90f);
            sun.intensity = 1.7f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(52f, 28f, 0f);
            RenderSettings.sun = sun;

            // Soft sky-blue fill from the other side so shaded faces stay readable.
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.75f, 0.85f, 1f);
            fill.intensity = 0.35f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(30f, -150f, 0f);

            sky = null;
            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                sky = new Material(skyShader);
                sky.SetFloat("_SunSize", 0.035f);
                sky.SetFloat("_SunSizeConvergence", 6f);
                sky.SetFloat("_AtmosphereThickness", 0.75f);
                sky.SetColor("_SkyTint", new Color(0.35f, 0.58f, 1f));
                sky.SetColor("_GroundColor", new Color(0.45f, 0.62f, 0.78f));
                sky.SetFloat("_Exposure", 1.15f);
                RenderSettings.skybox = sky;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.80f, 1.0f);
            RenderSettings.ambientEquatorColor = new Color(0.78f, 0.82f, 0.86f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.40f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Look.Sky;
            RenderSettings.fogStartDistance = 140f;
            RenderSettings.fogEndDistance = 520f;

            var volumeGo = new GameObject("Post Processing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.45f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.6f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.5f);
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(20f);
            color.contrast.Override(18f);
            color.postExposure.Override(0.1f);
            volume.sharedProfile = profile;

            Backdrop.Build();
        }

        public static void SetupCamera(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.renderShadows = true;
            if (sky != null) cam.clearFlags = CameraClearFlags.Skybox;
            else { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Look.Sky; }
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 600f);
        }
    }
}
