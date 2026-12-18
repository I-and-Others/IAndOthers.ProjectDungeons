using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectDungeons.RPG.EditorTools
{
    /// <summary>
    /// Configures URP Post-Processing (ACES Tonemapping, controlled HDR Bloom, balanced
    /// Color Grading, subtle Vignette), custom StylizedSky_URP skybox & seamless horizon fog,
    /// dramatic 3/4 Directional Lighting, lush Town Sanctuary diorama, and Splash Screen.
    /// </summary>
    public static class VisualPolishSetup
    {
        private const string VolumeProfilePath = "Assets/Settings/DefaultVolumeProfile.asset";
        private const string PcVolumeProfilePath = "Assets/Settings/PC_RPAsset_VolumeProfile.asset";
        private const string TownSkyMatPath = "Assets/Materials/StylizedSky_Town.mat";
        private const string BattleSkyMatPath = "Assets/Materials/StylizedSky_Battle.mat";
        private const string SplashLogoPath = "Assets/Art/Branding/IAndOthersSplashLogo.png";
        private const string RawGameLogoPath = "Assets/Art/Branding/HexHeroesGameLogo.jpg";
        public const string CleanGameLogoPath = "Assets/Art/Branding/HexHeroesGameLogo.png";
        public const string ResourceGameLogoPath = "Assets/Resources/Branding/HexHeroesGameLogo.png";

        [MenuItem("Tools/Project Dungeons/Apply URP Visual & Audio Polish")]
        public static void ApplyAll()
        {
            HexTileCatalogBuilder.RebuildCatalog();
            var terrainMat = HexTileCatalogBuilder.GetOrCreateLushTerrainMaterial();
            var waterMat = HexTileCatalogBuilder.GetOrCreateWaterMaterial();
            var profile = ConfigureVolumeProfile(VolumeProfilePath);
            ConfigureVolumeProfile(PcVolumeProfilePath);
            SanitizeAllVolumeProfiles();
            ApplySplashScreen();
            PrepareGameLogoAndIcons();
            ApplyScenePolish("Assets/Scenes/Battle.unity", profile, terrainMat, waterMat, isTown: false);
            ApplyScenePolish("Assets/Scenes/Town.unity", profile, terrainMat, waterMat, isTown: true);

            EditorSceneManager.OpenScene("Assets/Scenes/Battle.unity", OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            Debug.Log("[VisualPolishSetup] URP PostFX, StylizedSky, Fog, Lighting, Town Diorama, Game Logo & SplashScreen applied.");
        }

        /// <summary>
        /// Strips the solid black outer background from HexHeroesGameLogo.jpg via border flood-fill
        /// with smooth anti-aliased edge feathering (preserving dark interior strokes), writes
        /// transparent HexHeroesGameLogo.png (Art + Resources), and assigns the Windows App Icon.
        /// </summary>
        [MenuItem("Tools/Project Dungeons/Prepare Game Logo & Windows Icon")]
        public static void PrepareGameLogoAndIcons()
        {
            if (!System.IO.File.Exists(RawGameLogoPath))
            {
                Debug.LogWarning($"[VisualPolishSetup] Raw game logo not found at {RawGameLogoPath}");
                return;
            }

            var rawImp = AssetImporter.GetAtPath(RawGameLogoPath) as TextureImporter;
            if (rawImp != null && (!rawImp.isReadable || rawImp.textureCompression != TextureImporterCompression.Uncompressed))
            {
                rawImp.isReadable = true;
                rawImp.textureCompression = TextureImporterCompression.Uncompressed;
                rawImp.SaveAndReimport();
            }

            var srcTex = AssetDatabase.LoadAssetAtPath<Texture2D>(RawGameLogoPath);
            if (srcTex == null) return;

            int w = srcTex.width;
            int h = srcTex.height;
            Color32[] src = srcTex.GetPixels32();
            bool[] isBg = new bool[w * h];
            var queue = new Queue<int>();

            bool IsDarkBg(Color32 c) => c.r < 28 && c.g < 28 && c.b < 32;

            void TrySeed(int x, int y)
            {
                int idx = y * w + x;
                if (!isBg[idx] && IsDarkBg(src[idx]))
                {
                    isBg[idx] = true;
                    queue.Enqueue(idx);
                }
            }

            for (int x = 0; x < w; x++) { TrySeed(x, 0); TrySeed(x, h - 1); }
            for (int y = 0; y < h; y++) { TrySeed(0, y); TrySeed(w - 1, y); }

            int[] dx = { -1, 1, 0, 0 };
            int[] dy = { 0, 0, -1, 1 };
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int cx = cur % w;
                int cy = cur / w;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d];
                    int ny = cy + dy[d];
                    if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                    int nIdx = ny * w + nx;
                    if (!isBg[nIdx] && IsDarkBg(src[nIdx]))
                    {
                        isBg[nIdx] = true;
                        queue.Enqueue(nIdx);
                    }
                }
            }

            // Compute tight bounding box of foreground emblem + smooth anti-aliased edge alpha
            int minX = w, maxX = 0, minY = h, maxY = 0;
            Color32[] cleaned = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    Color32 c = src[idx];
                    if (isBg[idx])
                    {
                        cleaned[idx] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Check if adjacent to background -> softly feather dark edge pixels
                    int bgNeighbors = 0;
                    for (int oy = -2; oy <= 2; oy++)
                    {
                        for (int ox = -2; ox <= 2; ox++)
                        {
                            int nx = x + ox, ny = y + oy;
                            if (nx >= 0 && nx < w && ny >= 0 && ny < h && isBg[ny * w + nx])
                                bgNeighbors++;
                        }
                    }

                    byte alpha = 255;
                    if (bgNeighbors > 0)
                    {
                        int maxCh = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        if (maxCh < 58)
                        {
                            float t = Mathf.Clamp01((maxCh - 18f) / 40f);
                            alpha = (byte)Mathf.RoundToInt(t * 255f);
                        }
                    }

                    cleaned[idx] = new Color32(c.r, c.g, c.b, alpha);
                    if (alpha > 16)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            // Crop cleanly to square centered emblem with crisp 3% breathing margin
            int fgW = Mathf.Max(1, maxX - minX + 1);
            int fgH = Mathf.Max(1, maxY - minY + 1);
            int side = Mathf.CeilToInt(Mathf.Max(fgW, fgH) * 1.06f);
            int cxCrop = (minX + maxX) / 2;
            int cyCrop = (minY + maxY) / 2;
            int startX = cxCrop - side / 2;
            int startY = cyCrop - side / 2;

            var outTex = new Texture2D(side, side, TextureFormat.RGBA32, false);
            var outPixels = new Color32[side * side];
            for (int y = 0; y < side; y++)
            {
                int sy = startY + y;
                for (int x = 0; x < side; x++)
                {
                    int sx = startX + x;
                    if (sx >= 0 && sx < w && sy >= 0 && sy < h)
                        outPixels[y * side + x] = cleaned[sy * w + sx];
                    else
                        outPixels[y * side + x] = new Color32(0, 0, 0, 0);
                }
            }
            outTex.SetPixels32(outPixels);
            outTex.Apply();
            byte[] pngBytes = outTex.EncodeToPNG();
            Object.DestroyImmediate(outTex);

            System.IO.Directory.CreateDirectory("Assets/Art/Branding");
            System.IO.Directory.CreateDirectory("Assets/Resources/Branding");
            System.IO.File.WriteAllBytes(CleanGameLogoPath, pngBytes);
            System.IO.File.WriteAllBytes(ResourceGameLogoPath, pngBytes);

            AssetDatabase.ImportAsset(CleanGameLogoPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(ResourceGameLogoPath, ImportAssetOptions.ForceUpdate);

            ConfigureLogoImporter(CleanGameLogoPath, readable: true);
            ConfigureLogoImporter(ResourceGameLogoPath, readable: false);

            // Set Windows Standalone App & Taskbar Icon via PlayerSettings.SetIcons
            var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(CleanGameLogoPath);
            if (iconTex != null)
            {
                var standaloneTarget = UnityEditor.Build.NamedBuildTarget.Standalone;
                int[] sizes = PlayerSettings.GetIconSizes(standaloneTarget, IconKind.Application);
                if (sizes != null && sizes.Length > 0)
                {
                    var icons = new Texture2D[sizes.Length];
                    for (int i = 0; i < icons.Length; i++) icons[i] = iconTex;
                    PlayerSettings.SetIcons(standaloneTarget, icons, IconKind.Application);
                }
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);
                AssetDatabase.SaveAssets();
                Debug.Log($"[VisualPolishSetup] Transparent HexHeroesGameLogo.png generated ({side}x{side}) and wired to Windows App/Taskbar icon.");
            }
        }

        private static void ConfigureLogoImporter(string path, bool readable)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 1024;
            imp.isReadable = readable;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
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

        private static T GetOrAddPersistent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out var comp) || comp == null)
            {
                comp = profile.Add<T>(true);
            }
            if (!AssetDatabase.Contains(comp))
            {
                comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(comp, profile);
            }
            return comp;
        }

        public static void SanitizeAllVolumeProfiles()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:VolumeProfile", new[] { "Assets/Settings" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(p);
                if (prof == null) continue;
                bool dirty = false;
                for (int i = prof.components.Count - 1; i >= 0; i--)
                {
                    var c = prof.components[i];
                    if (c == null)
                    {
                        prof.components.RemoveAt(i);
                        dirty = true;
                    }
                    else if (!AssetDatabase.Contains(c))
                    {
                        c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                        AssetDatabase.AddObjectToAsset(c, prof);
                        dirty = true;
                    }
                }
                if (dirty) EditorUtility.SetDirty(prof);
            }
            AssetDatabase.SaveAssets();
        }

        public static VolumeProfile ConfigureVolumeProfile(string path = VolumeProfilePath)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            for (int i = profile.components.Count - 1; i >= 0; i--)
            {
                var comp = profile.components[i];
                if (comp == null || comp.GetType().Name.Contains("CopyPasteTest"))
                {
                    if (comp != null) Object.DestroyImmediate(comp, true);
                    profile.components.RemoveAt(i);
                }
            }

            var tone = GetOrAddPersistent<Tonemapping>(profile);
            tone.active = true;
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            var bloom = GetOrAddPersistent<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.42f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;

            var color = GetOrAddPersistent<ColorAdjustments>(profile);
            color.active = true;
            color.postExposure.overrideState = true;
            color.postExposure.value = 0.06f;
            color.contrast.overrideState = true;
            color.contrast.value = 12f;
            color.saturation.overrideState = true;
            color.saturation.value = 10f;

            var vignette = GetOrAddPersistent<Vignette>(profile);
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.22f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.48f;

            var wb = GetOrAddPersistent<WhiteBalance>(profile);
            wb.active = true;
            wb.temperature.overrideState = true;
            wb.temperature.value = 1.5f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void ApplyScenePolish(string scenePath, VolumeProfile profile, Material terrainMat, Material waterMat, bool isTown)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            int removedScripts = 0;
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
                removedScripts += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
            if (removedScripts > 0)
                Debug.Log($"[VisualPolishSetup] Removed {removedScripts} missing script component(s) in {scenePath}");

            var mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.allowHDR = true;
                mainCam.clearFlags = CameraClearFlags.Skybox;
                var camData = mainCam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    // Avoid double-AA blur with 4x MSAA so silhouettes & hex edges stay razor sharp
                    camData.antialiasing = AntialiasingMode.None;
                    EditorUtility.SetDirty(camData);
                }
            }

            var worldGen = Object.FindAnyObjectByType<WorldGenerator>();
            if (worldGen != null)
            {
                worldGen.useRandomSeed = true;
                worldGen.mapRadius = 12;
                worldGen.hexSize = 1.1547f;
                EditorUtility.SetDirty(worldGen);
            }

            // Tune Battle CameraController defaults for grand 3/4 diorama framing
            var camCtrl = Object.FindAnyObjectByType<CameraController>();
            if (camCtrl != null)
            {
                var so = new SerializedObject(camCtrl);
                var pDist = so.FindProperty("cameraDistance");
                var pAngle = so.FindProperty("cameraAngle");
                var pYaw = so.FindProperty("cameraYaw");
                if (pDist != null) pDist.floatValue = 15f;
                if (pAngle != null) pAngle.floatValue = 40f;
                if (pYaw != null) pYaw.floatValue = 22f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(camCtrl);
            }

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

            // Dramatic 3/4 fantasy key lighting with crisp soft shadows
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (light.type == LightType.Directional)
                {
                    light.transform.rotation = isTown
                        ? Quaternion.Euler(42f, -32f, 0f)
                        : Quaternion.Euler(46f, -38f, 0f);
                    light.color = isTown
                        ? new Color(1.0f, 0.94f, 0.84f)
                        : new Color(1.0f, 0.95f, 0.88f);
                    light.intensity = isTown ? 1.45f : 1.38f;
                    light.shadows = LightShadows.Soft;
                    light.shadowStrength = 0.72f;
                    light.shadowBias = 0.03f;
                    light.shadowNormalBias = 0.35f;
                    EditorUtility.SetDirty(light);
                }
            }

            // Custom painted StylizedSky_URP skybox with sunlit airy horizon fog (felixturner diorama clarity!)
            Color horizonCol = isTown
                ? new Color(0.62f, 0.72f, 0.80f, 1f)
                : new Color(0.60f, 0.68f, 0.76f, 1f);

            var skyMat = GetOrCreateStylizedSky(isTown, horizonCol);
            if (skyMat != null)
                RenderSettings.skybox = skyMat;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = isTown
                ? new Color(0.56f, 0.66f, 0.78f)
                : new Color(0.52f, 0.62f, 0.74f);
            RenderSettings.ambientEquatorColor = isTown
                ? new Color(0.42f, 0.46f, 0.48f)
                : new Color(0.38f, 0.42f, 0.46f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.21f, 0.22f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = horizonCol;
            RenderSettings.fogDensity = isTown ? 0.0068f : 0.0055f;

            if (isTown)
                SanctuaryDioramaBuilder.Build(terrainMat, waterMat);

            if (Object.FindAnyObjectByType<SoundEffectsManager>() == null)
                new GameObject("SoundEffectsManager").AddComponent<SoundEffectsManager>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void PolishTownDiorama(Material terrainMat, Material waterMat)
        {
            var hub = GameObject.Find("TownHub3D");
            if (hub == null) return;

            // Apply lush matte terrain material to all KayKit tiles & buildings in TownHub3D
            foreach (var r in hub.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.gameObject.name.Contains("Ocean") || r.gameObject.name.Contains("Water"))
                {
                    if (waterMat != null) r.sharedMaterial = waterMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    var pos = r.transform.localPosition;
                    pos.y = -0.18f;
                    r.transform.localPosition = pos;
                    continue;
                }
                if (terrainMat != null)
                    r.sharedMaterial = terrainMat;
            }

            // Ensure opaque seabed below TownOceanSea so shoreline foam depth works cleanly
            var oldBed = hub.transform.Find("TownOceanSeabed");
            if (oldBed != null) Object.DestroyImmediate(oldBed.gameObject);
            var bed = GameObject.CreatePrimitive(PrimitiveType.Plane);
            bed.name = "TownOceanSeabed";
            bed.transform.SetParent(hub.transform, false);
            bed.transform.localPosition = new Vector3(0f, -1.10f, 0f);
            bed.transform.localScale = new Vector3(22f, 1f, 22f);
            var bedCol = bed.GetComponent<Collider>();
            if (bedCol != null) Object.DestroyImmediate(bedCol);
            var bedRen = bed.GetComponent<Renderer>();
            if (bedRen != null)
            {
                var bedMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Environment/OceanSeabed.mat");
                if (bedMat == null)
                {
                    bedMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
                    if (bedMat.HasProperty("_BaseColor")) bedMat.SetColor("_BaseColor", new Color(0.03f, 0.13f, 0.24f, 1f));
                    AssetDatabase.CreateAsset(bedMat, "Assets/Materials/Environment/OceanSeabed.mat");
                }
                bedRen.sharedMaterial = bedMat;
                bedRen.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Add curated environmental dressing (once, under TownPolishProps)
            var existingProps = hub.transform.Find("TownPolishProps");
            if (existingProps != null)
                Object.DestroyImmediate(existingProps.gameObject);

            var propsRoot = new GameObject("TownPolishProps");
            propsRoot.transform.SetParent(hub.transform, false);

            var decoItems = new (string fbx, Vector3 pos, float yaw, float scale)[]
            {
                ("Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/buildings/blue/building_windmill_blue.fbx", new Vector3(-5.0f, 0.0f, 1.73f), 30f, 1.0f),
                ("Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/buildings/blue/building_home_A_blue.fbx", new Vector3(-2.0f, 0.0f, 3.46f), 120f, 0.95f),
                ("Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/buildings/blue/building_tower_A_blue.fbx", new Vector3(4.0f, 0.0f, 3.46f), -60f, 0.95f),
                ("Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/decoration/nature/trees_B_large.fbx", new Vector3(-6.0f, 0.0f, -1.73f), 45f, 1.05f),
                ("Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/decoration/nature/trees_A_large.fbx", new Vector3(5.0f, 0.0f, 1.73f), 160f, 1.05f),
                ("Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/decoration/nature/hills_A_trees.fbx", new Vector3(-5.2f, 0.0f, 3.8f), 0f, 1.0f),
                ("Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/decoration/nature/rock_single_A.fbx", new Vector3(-4.0f, 0.0f, -3.46f), 25f, 1.25f),
                ("Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/decoration/nature/rock_single_B.fbx", new Vector3(4.5f, 0.0f, -3.46f), 110f, 1.2f),
                ("Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/decoration/nature/trees_B_medium.fbx", new Vector3(-1.5f, 0.0f, -4.8f), 80f, 1.0f),
                ("Assets/AssetPacks/KayKit_Medieval_Hexagon_Pack_1.0_FREE/decoration/nature/trees_A_medium.fbx", new Vector3(1.8f, 0.0f, -4.8f), 210f, 1.0f),
            };

            foreach (var item in decoItems)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(item.fbx);
                if (prefab == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetParent(propsRoot.transform, false);
                go.transform.localPosition = item.pos;
                go.transform.localRotation = Quaternion.Euler(0f, item.yaw, 0f);
                go.transform.localScale = Vector3.one * item.scale;
                if (terrainMat != null)
                {
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterial = terrainMat;
                }
            }

            // Warm hearth point lights near Town Square, Tavern, and Citadel
            AddWarmLantern(propsRoot.transform, "SquareLantern", new Vector3(0f, 1.8f, 0.2f), new Color(1f, 0.76f, 0.38f), 3.2f, 9f);
            AddWarmLantern(propsRoot.transform, "CitadelLantern", new Vector3(3.2f, 2.2f, -1.0f), new Color(1f, 0.80f, 0.45f), 2.8f, 8f);
            AddWarmLantern(propsRoot.transform, "TavernLantern", new Vector3(-3.0f, 1.8f, 2.4f), new Color(1f, 0.72f, 0.34f), 2.6f, 8f);

            // Frame Town Camera for a scenic heroic sanctuary shot
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.transform.position = new Vector3(0.4f, 8.8f, -11.8f);
                mainCam.transform.rotation = Quaternion.Euler(33f, -2f, 0f);
                mainCam.fieldOfView = 42f;
                EditorUtility.SetDirty(mainCam.transform);
            }
        }

        private static void AddWarmLantern(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = col;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        private static Material GetOrCreateStylizedSky(bool isTown, Color horizonCol)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");

            var shader = Shader.Find("ProjectDungeons/StylizedSky_URP") ?? Shader.Find("Skybox/Procedural");
            if (shader == null) return null;

            string path = isTown ? TownSkyMatPath : BattleSkyMatPath;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;

            if (shader.name == "ProjectDungeons/StylizedSky_URP")
            {
                mat.SetColor("_ZenithColor", isTown ? new Color(0.24f, 0.42f, 0.66f, 1f) : new Color(0.20f, 0.36f, 0.58f, 1f));
                mat.SetColor("_MidSkyColor", isTown ? new Color(0.42f, 0.58f, 0.76f, 1f) : new Color(0.38f, 0.52f, 0.68f, 1f));
                mat.SetColor("_HorizonColor", horizonCol);
                mat.SetColor("_GroundColor", isTown ? new Color(0.46f, 0.52f, 0.58f, 1f) : new Color(0.44f, 0.49f, 0.55f, 1f));
                mat.SetColor("_SunGlowColor", new Color(1.0f, 0.90f, 0.70f, 1f));
                mat.SetFloat("_SunGlowSize", 16f);
                mat.SetColor("_CloudTint", new Color(0.95f, 0.96f, 0.99f, 0.38f));
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
