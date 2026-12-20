using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CrashMates
{
    /// <summary>
    /// Lighting, sky, fog and post-processing (URP). The look follows Sudhi's mockups: a warm
    /// sunset over a construction site, saturated colours, soft bloom on the floodlights.
    /// </summary>
    public static class Scenery
    {
        static Material sky;

        public static void Setup()
        {
            foreach (var l in Object.FindObjectsByType<Light>())
                Object.Destroy(l.gameObject);

            // Low golden sun ahead and a little to the left, so it sits in the sky the dummy runs towards.
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.78f, 0.55f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(24f, 155f, 0f);
            RenderSettings.sun = sun;

            // Cool lavender fill from behind the camera so faces turned away from the sun aren't muddy.
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.72f, 0.70f, 1f);
            fill.intensity = 0.45f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(35f, -20f, 0f);

            sky = null;
            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                sky = new Material(skyShader);
                sky.SetFloat("_SunSize", 0.06f);
                sky.SetFloat("_SunSizeConvergence", 4f);
                sky.SetFloat("_AtmosphereThickness", 1.55f);
                sky.SetColor("_SkyTint", new Color(0.62f, 0.50f, 0.78f));
                sky.SetColor("_GroundColor", new Color(0.55f, 0.45f, 0.55f));
                sky.SetFloat("_Exposure", 1.35f);
                RenderSettings.skybox = sky;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.66f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.98f, 0.70f, 0.58f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.30f, 0.36f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Look.Sky;
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 260f;

            var volumeGo = new GameObject("Post Processing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.9f);
            bloom.threshold.Override(0.9f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.85f, 0.7f));
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.5f);
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(24f);
            color.contrast.Override(12f);
            color.postExposure.Override(0.25f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(8f);
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(new Color(0.42f, 0.36f, 0.68f));
            split.highlights.Override(new Color(1f, 0.78f, 0.55f));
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
