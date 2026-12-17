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
        private const string PcVolumeProfilePath = "Assets/Settings/PC_RPAsset_VolumeProfile.asset";
        private const string SkyboxNightMatPath = "Assets/BOXOPHOBIC/Skybox Cubemap Extended/Demo/Materials/Skybox Cubemap Extended Night.mat";
        private const string SkyboxDayMatPath = "Assets/BOXOPHOBIC/Skybox Cubemap Extended/Demo/Materials/Skybox Cubemap Extended Day.mat";
        private const string SplashLogoPath = "Assets/Art/Branding/IAndOthersSplashLogo.png";

        [MenuItem("Tools/Project Dungeons/Apply URP Visual & Audio Polish")]
        public static void ApplyAll()
        {
            var profile = ConfigureVolumeProfile(VolumeProfilePath);
            ConfigureVolumeProfile(PcVolumeProfilePath);
            ApplySplashScreen();
            ApplyScenePolish("Assets/Scenes/Battle.unity", profile, isTown: false);
            ApplyScenePolish("Assets/Scenes/Town.unity", profile, isTown: true);

            // Re-open Battle scene as default workspace view
            EditorSceneManager.OpenScene("Assets/Scenes/Battle.unity", OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            Debug.Log("[VisualPolishSetup] URP PostFX, Skybox, Fog, SplashScreen, Audio & Missing-Script cleanup applied.");
        }

        [MenuItem("Tools/Project Dungeons/Apply Splash Screen")]
        public static void ApplySplashScreen()
        {
            var importer = AssetImporter.GetAtPath(SplashLogoPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    dirty = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    dirty = true;
                }
                if (!importer.alphaIsTransparency)
                {
                    importer.alphaIsTransparency = true;
                    dirty = true;
                }
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    dirty = true;
                }
                if (importer.maxTextureSize < 1024)
                {
                    importer.maxTextureSize = 1024;
                    dirty = true;
                }
                if (dirty) importer.SaveAndReimport();
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SplashLogoPath);
            if (sprite == null)
            {
                Debug.LogWarning($"[VisualPolishSetup] Splash logo sprite not found at {SplashLogoPath}");
                return;
            }

            PlayerSettings.companyName = "I & Others";
            PlayerSettings.productName = "Hex Heroes";
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.91f, 0.87f, 0.78f, 1f);
            PlayerSettings.SplashScreen.overlayOpacity = 0f;
            PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
            PlayerSettings.SplashScreen.logos = new[]
            {
                PlayerSettings.SplashScreenLogo.Create(2.5f, sprite)
            };
            AssetDatabase.SaveAssets();
            Debug.Log($"[VisualPolishSetup] Splash screen configured with '{sprite.name}' (showUnityLogo={PlayerSettings.SplashScreen.showUnityLogo}).");
        }

        public static VolumeProfile ConfigureVolumeProfile(string path = VolumeProfilePath)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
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
            bloom.threshold.value = 0.85f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.65f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.70f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;

            if (!profile.TryGet<ColorAdjustments>(out var color))
                color = profile.Add<ColorAdjustments>(true);
            color.active = true;
            color.postExposure.overrideState = true;
            color.postExposure.value = 0.08f;
            color.contrast.overrideState = true;
            color.contrast.value = 16f;
            color.saturation.overrideState = true;
            color.saturation.value = 14f;

            if (!profile.TryGet<Vignette>(out var vignette))
                vignette = profile.Add<Vignette>(true);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.28f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;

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

            // Ensure Main Camera enables URP post-processing + HDR + SMAA
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.allowHDR = true;
                var camData = mainCam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    EditorUtility.SetDirty(camData);
                }
            }

            // Ensure WorldGenerator uses random seed on every Battle start
            var worldGen = Object.FindAnyObjectByType<WorldGenerator>();
            if (worldGen != null)
            {
                worldGen.useRandomSeed = true;
                worldGen.hexSize = 1.1547f;
                EditorUtility.SetDirty(worldGen);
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

            // Skybox & Atmospheric Fog using BOXOPHOBIC Polyverse Skies Cubemap
            var skyMat = GetOrCreateAtmosphereSkybox(isTown);
            if (skyMat != null)
                RenderSettings.skybox = skyMat;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = isTown ? new Color(0.36f, 0.44f, 0.56f) : new Color(0.28f, 0.36f, 0.48f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.23f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.11f, 0.11f, 0.14f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = isTown ? new Color(0.18f, 0.24f, 0.35f) : new Color(0.12f, 0.17f, 0.26f);
            RenderSettings.fogDensity = isTown ? 0.006f : 0.0055f;

            // Ensure SoundEffectsManager exists in scene
            if (Object.FindAnyObjectByType<SoundEffectsManager>() == null)
                new GameObject("SoundEffectsManager").AddComponent<SoundEffectsManager>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static Material GetOrCreateAtmosphereSkybox(bool isTown)
        {
            // Prefer BOXOPHOBIC Polyverse Skies cubemap materials already present in Assets/BOXOPHOBIC
            var mat = AssetDatabase.LoadAssetAtPath<Material>(isTown ? SkyboxDayMatPath : SkyboxNightMatPath);
            if (mat != null) return mat;

            const string fallbackPath = "Assets/Materials/FantasyTwilightSkybox.mat";
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");

            var shader = Shader.Find("Skybox/Procedural");
            if (shader == null) return null;

            mat = AssetDatabase.LoadAssetAtPath<Material>(fallbackPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, fallbackPath);
            }
            mat.shader = shader;
            mat.SetFloat("_SunSize", 0.04f);
            mat.SetFloat("_SunSizeConvergence", 6f);
            mat.SetFloat("_AtmosphereThickness", 1.0f);
            mat.SetColor("_SkyTint", new Color(0.22f, 0.34f, 0.52f));
            mat.SetColor("_GroundColor", new Color(0.09f, 0.12f, 0.18f));
            mat.SetFloat("_Exposure", 0.85f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
