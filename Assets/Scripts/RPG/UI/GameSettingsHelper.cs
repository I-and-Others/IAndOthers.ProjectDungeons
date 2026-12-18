using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectDungeons.UI
{
    [Serializable]
    public class GameSettingsSnapshot
    {
        public float sfxVolume = 0.6f;
        public float musicVolume = 0.28f;
        public bool muted;
        public int qualityLevel;
        public string[] qualityNames = new string[0];
        public bool fullscreen = true;
        public int resolutionIndex;
        public string[] resolutionLabels = new string[0];
        public int displayMode;     // 0=Borderless Fullscreen, 1=Exclusive Fullscreen, 2=Windowed
        public int msaaLevel = 4;   // 1, 2, 4
        public float renderScale = 1f; // 0.75, 1.0, 1.25
        public bool vsync = true;
    }

    /// <summary>
    /// Shared settings persistence + reliable Windows resolution, display mode
    /// (native-locked Borderless, refresh-matched Exclusive Fullscreen, desktop-fitted Windowed),
    /// MSAA, URP render scale, VSync, quality, and audio application for Battle & Town bridges.
    /// </summary>
    public static class GameSettingsHelper
    {
        private static readonly (int w, int h)[] Presets =
        {
            (3840, 2160),
            (2560, 1440),
            (1920, 1080),
            (1600, 900),
            (1366, 768),
            (1280, 720)
        };

        private static bool appliedOnLaunch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplySavedSettingsOnLaunch()
        {
            if (appliedOnLaunch) return;
            appliedOnLaunch = true;

            int mode = Mathf.Clamp(PlayerPrefs.GetInt("HexHeroes.DisplayMode", 0), 0, 2);
            int resIdx = PlayerPrefs.GetInt("HexHeroes.ResIdx", 0);
            int msaa = PlayerPrefs.GetInt("HexHeroes.Msaa", 4);
            float scale = PlayerPrefs.GetFloat("HexHeroes.RenderScale", 1f);
            bool vsync = PlayerPrefs.GetInt("HexHeroes.VSync", 1) == 1;

            ApplyDisplayAndPipeline(resIdx, mode, msaa, scale, vsync);
        }

        private static (int w, int h) GetNativeResolution()
        {
            int w = Display.main != null && Display.main.systemWidth > 0 ? Display.main.systemWidth : Screen.currentResolution.width;
            int h = Display.main != null && Display.main.systemHeight > 0 ? Display.main.systemHeight : Screen.currentResolution.height;
            if (w < 800 || h < 600) { w = 1920; h = 1080; }
            return (w, h);
        }

        private static List<(int w, int h, string label)> BuildResolutionOptions()
        {
            var list = new List<(int w, int h, string label)>();
            var (nativeW, nativeH) = GetNativeResolution();
            list.Add((nativeW, nativeH, $"{nativeW}x{nativeH} (Native)"));

            foreach (var p in Presets)
            {
                if (p.w <= nativeW && p.h <= nativeH && !list.Exists(x => x.w == p.w && x.h == p.h))
                    list.Add((p.w, p.h, $"{p.w}x{p.h}"));
            }
            return list;
        }

        public static string GetSettingsJson()
        {
            var sfx = SoundEffectsManager.HasInstance ? SoundEffectsManager.Instance : null;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var resList = BuildResolutionOptions();
            var labels = new string[resList.Count];
            for (int i = 0; i < resList.Count; i++) labels[i] = resList[i].label;

            int savedRes = Mathf.Clamp(PlayerPrefs.GetInt("HexHeroes.ResIdx", 0), 0, Mathf.Max(0, labels.Length - 1));
            int savedMode = Mathf.Clamp(PlayerPrefs.GetInt("HexHeroes.DisplayMode", Screen.fullScreen ? 0 : 2), 0, 2);
            int msaa = PlayerPrefs.GetInt("HexHeroes.Msaa", urp != null ? urp.msaaSampleCount : 4);
            float scale = PlayerPrefs.GetFloat("HexHeroes.RenderScale", urp != null ? urp.renderScale : 1f);
            bool vsync = PlayerPrefs.GetInt("HexHeroes.VSync", 1) == 1;

            var snap = new GameSettingsSnapshot
            {
                sfxVolume = sfx != null ? sfx.audioVolume : PlayerPrefs.GetFloat("HexHeroes.SfxVol", 0.6f),
                musicVolume = sfx != null ? sfx.musicVolume : PlayerPrefs.GetFloat("HexHeroes.MusicVol", 0.28f),
                muted = sfx != null ? sfx.IsMuted : PlayerPrefs.GetInt("HexHeroes.Muted", 0) == 1,
                qualityLevel = QualitySettings.GetQualityLevel(),
                qualityNames = QualitySettings.names,
                fullscreen = savedMode != 2,
                resolutionIndex = savedRes,
                resolutionLabels = labels,
                displayMode = savedMode,
                msaaLevel = msaa,
                renderScale = scale,
                vsync = vsync
            };
            return JsonUtility.ToJson(snap);
        }

        /// <summary>Legacy 5-arg entry point (kept backwards-compatible with existing bridges).</summary>
        public static void ApplySettings(float sfxVol, float musicVol, bool muted, int qualityIdx, int resIdx)
        {
            int mode = PlayerPrefs.GetInt("HexHeroes.DisplayMode", 0);
            int msaa = PlayerPrefs.GetInt("HexHeroes.Msaa", 4);
            float scale = PlayerPrefs.GetFloat("HexHeroes.RenderScale", 1f);
            bool vsync = PlayerPrefs.GetInt("HexHeroes.VSync", 1) == 1;
            ApplyFullSettings(sfxVol, musicVol, muted, qualityIdx, resIdx, mode, msaa, scale, vsync);
        }

        public static void ApplyFullSettings(
            float sfxVol,
            float musicVol,
            bool muted,
            int qualityIdx,
            int resIdx,
            int displayMode,
            int msaaLevel,
            float renderScale,
            bool vsync)
        {
            var sfx = SoundEffectsManager.Instance;
            if (sfx != null)
            {
                sfx.SetSfxVolume(sfxVol);
                sfx.SetMusicVolume(musicVol);
                sfx.SetMuted(muted);
                sfx.PlayUiClick();
            }

            if (qualityIdx >= 0 && qualityIdx < QualitySettings.names.Length)
                QualitySettings.SetQualityLevel(qualityIdx, true);

            int clampedMode = Mathf.Clamp(displayMode, 0, 2);
            int clampedMsaa = msaaLevel >= 4 ? 4 : (msaaLevel >= 2 ? 2 : 1);
            float clampedScale = Mathf.Clamp(renderScale, 0.75f, 1.5f);

            int savedResIdx = ApplyDisplayAndPipeline(resIdx, clampedMode, clampedMsaa, clampedScale, vsync);

            PlayerPrefs.SetInt("HexHeroes.ResIdx", savedResIdx);
            PlayerPrefs.SetInt("HexHeroes.DisplayMode", clampedMode);
            PlayerPrefs.SetInt("HexHeroes.Msaa", clampedMsaa);
            PlayerPrefs.SetFloat("HexHeroes.RenderScale", clampedScale);
            PlayerPrefs.SetInt("HexHeroes.VSync", vsync ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static int ApplyDisplayAndPipeline(int resIdx, int displayMode, int msaaLevel, float renderScale, bool vsync)
        {
            QualitySettings.vSyncCount = vsync ? 1 : 0;

            int clampedMsaa = msaaLevel >= 4 ? 4 : (msaaLevel >= 2 ? 2 : 1);
            float clampedScale = Mathf.Clamp(renderScale, 0.75f, 1.5f);
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.msaaSampleCount = clampedMsaa;
                urp.renderScale = clampedScale;
                urp.supportsCameraDepthTexture = true;
            }

            // Avoid double-AA shimmer (SMAA + MSAA together softens fine text/edges)
            var mainCam = Camera.main;
            if (mainCam != null)
            {
                var camData = mainCam.GetUniversalAdditionalCameraData();
                if (camData != null)
                    camData.antialiasing = clampedMsaa >= 2 ? AntialiasingMode.None : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }

            var resList = BuildResolutionOptions();
            int idx = Mathf.Clamp(resIdx, 0, resList.Count - 1);
            var chosen = resList[idx];
            var (nativeW, nativeH) = GetNativeResolution();

            int targetW = chosen.w;
            int targetH = chosen.h;
#if !UNITY_EDITOR
            FullScreenMode fsMode;

            if (displayMode == 0)
            {
                // Borderless Fullscreen: always match native desktop resolution so UI is pixel-crisp and never squished
                fsMode = FullScreenMode.FullScreenWindow;
                targetW = nativeW;
                targetH = nativeH;
            }
            else if (displayMode == 1)
            {
                fsMode = FullScreenMode.ExclusiveFullScreen;
            }
            else
            {
                // Windowed: keep clean 16:9 fit inside desktop height (prevents title bar from clipping/squishing edges)
                fsMode = FullScreenMode.Windowed;
                if (targetH >= nativeH - 64 && nativeH >= 720)
                {
                    targetH = Mathf.Min(nativeH - 96, Mathf.RoundToInt(targetW * 9f / 16f));
                    targetW = Mathf.RoundToInt(targetH * 16f / 9f);
                }
            }

            var refresh = Screen.currentResolution.refreshRateRatio;
            if (refresh.numerator > 0 && refresh.denominator > 0)
                Screen.SetResolution(targetW, targetH, fsMode, refresh);
            else
                Screen.SetResolution(targetW, targetH, fsMode);
#else
            _ = targetW;
            _ = targetH;
#endif
            return idx;
        }
    }
}
