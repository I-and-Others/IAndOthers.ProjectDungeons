using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Configures URP Post-Processing (ACES Tonemapping, HDR Bloom, Color Grading, Vignette),
    /// Skybox & Atmospheric Fog, SoundEffectsManager, and cleans missing script components
    /// across Battle.unity and Town.unity.
    /// </summary>
    public static class VisualPolishSetup
    {
        private const string VolumeProfilePath = "Assets/Settings/DefaultVolumeProfile.asset";
        private const string SkyboxPath = "Assets/AssetPacks/BOXOPHOBIC 1/Utils/Scene/Scene Skybox.mat";

        [MenuItem("Tools/Project Dungeons/Apply URP Visual & Audio Polish")]
        public static void ApplyAll()
        {
            var profile = ConfigureVolumeProfile();
            ApplyScenePolish("Assets/Scenes/Battle.unity", profile, isTown: false);
            ApplyScenePolish("Assets/Scenes/Town.unity", profile, isTown: true);

            // Re-open Battle scene as default workspace view
            EditorSceneManager.OpenScene("Assets/Scenes/Battle.unity", OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            Debug.Log("[VisualPolishSetup] URP PostFX, Skybox, Fog, Audio & Missing-Script cleanup applied to Battle & Town.");
        }

        public static VolumeProfile ConfigureVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            // Strip any stale/unknown test components (e.g. CopyPasteTestComponent2)
            for (int i = profile.components.Count - 1; i >= 0; i--)
            {
                var comp = profile.components[i];
                if (comp == null || comp.GetType().Name.Contains("CopyPasteTest"))
                {
                    if (comp != null) Object.DestroyImmediate(comp, true);
                    profile.components.RemoveAt(i);
                }
            }

            if (!profile.TryGet<Tonemapping>(out var tone))
                tone = profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            if (!profile.TryGet<Bloom>(out var bloom))
                bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.42f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;

            if (!profile.TryGet<ColorAdjustments>(out var color))
                color = profile.Add<ColorAdjustments>(true);
            color.active = true;
            color.postExposure.overrideState = true;
            color.postExposure.value = 0.0f;
            color.contrast.overrideState = true;
            color.contrast.value = 12f;
            color.saturation.overrideState = true;
            color.saturation.value = 12f;

            if (!profile.TryGet<Vignette>(out var vignette))
                vignette = profile.Add<Vignette>(true);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.24f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.42f;

            if (!profile.TryGet<WhiteBalance>(out var wb))
                wb = profile.Add<WhiteBalance>(true);
            wb.active = true;
            wb.temperature.overrideState = true;
            wb.temperature.value = 5f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void ApplyScenePolish(string scenePath, VolumeProfile profile, bool isTown)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // Clean any missing script warnings (like the stale missing component on Battle)
            int removedScripts = 0;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
                removedScripts += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            if (removedScripts > 0)
                Debug.Log($"[VisualPolishSetup] Removed {removedScripts} missing script component(s) in {scenePath}");

            // Ensure Main Camera enables URP post-processing
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                var camData = mainCam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                    EditorUtility.SetDirty(camData);
                }
            }

            // Ensure PostFX Volume uses our calibrated DefaultVolumeProfile
            Volume vol = Object.FindAnyObjectByType<Volume>();
            if (vol == null)
            {
                var volGo = new GameObject("Global Volume");
                vol = volGo.AddComponent<Volume>();
            }
            vol.isGlobal = true;
            vol.priority = 1;
            vol.weight = 1f;
            vol.sharedProfile = profile;
            EditorUtility.SetDirty(vol);

            // Directional Light & Shadows
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (light.type == LightType.Directional)
                {
                    light.color = isTown ? new Color(1.0f, 0.92f, 0.78f) : new Color(1.0f, 0.95f, 0.88f);
                    light.intensity = isTown ? 1.35f : 1.25f;
                    light.shadows = LightShadows.Soft;
                    EditorUtility.SetDirty(light);
                }
            }

            // Skybox & Atmospheric Fog (balanced dark-fantasy twilight procedural skybox)
            var skyMat = GetOrCreateTwilightSkybox();
            if (skyMat != null)
                RenderSettings.skybox = skyMat;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.28f, 0.34f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.21f, 0.25f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.10f, 0.13f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = isTown ? new Color(0.14f, 0.17f, 0.24f) : new Color(0.10f, 0.14f, 0.20f);
            RenderSettings.fogDensity = isTown ? 0.008f : 0.007f;

            // Ensure SoundEffectsManager exists in scene
            if (Object.FindAnyObjectByType<SoundEffectsManager>() == null)
                new GameObject("SoundEffectsManager").AddComponent<SoundEffectsManager>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static Material GetOrCreateTwilightSkybox()
        {
            const string path = "Assets/Materials/FantasyTwilightSkybox.mat";
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");

            var shader = Shader.Find("Skybox/Procedural");
            if (shader == null) return AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetFloat("_SunSize", 0.03f);
            mat.SetFloat("_SunSizeConvergence", 5f);
            mat.SetFloat("_AtmosphereThickness", 0.85f);
            mat.SetColor("_SkyTint", new Color(0.16f, 0.22f, 0.35f));
            mat.SetColor("_GroundColor", new Color(0.08f, 0.10f, 0.15f));
            mat.SetFloat("_Exposure", 0.65f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
