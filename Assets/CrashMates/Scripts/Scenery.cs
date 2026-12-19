using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CrashMates
{
    /// <summary>Light, sky colour, fog and a gentle post-processing pass (URP).</summary>
    public static class Scenery
    {
        public static void Setup()
        {
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                Object.Destroy(l.gameObject);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.74f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.30f, 0.33f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Look.Sky;
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 140f;

            var volumeGo = new GameObject("Post Processing");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.6f);
            bloom.threshold.Override(0.95f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(12f);
            color.postExposure.Override(0.15f);
            volume.sharedProfile = profile;
        }

        public static void SetupCamera(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.renderShadows = true;
        }
    }
}
