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
    /// Shared settings persistence + real Windows resolution, display mode, MSAA,
    /// URP render scale, VSync, quality, and audio application for Battle & Town bridges.
    /// </summary>
    public static class GameSettingsHelper
    {
        private static readonly (int w, int h)[] Presets =
        {
            (2560, 1440),
            (1920, 1080),
            (1600, 900),
            (1366, 768),
            (1280, 720)
        };

        private static List<(int w, int h, string label)> BuildResolutionOptions()
        {
            var list = new List<(int w, int h, string label)>();
            int nativeW = Display.main != null && Display.main.systemWidth > 0 ? Display.main.systemWidth : Screen.currentResolution.width;
            int nativeH = Display.main != null && Display.main.systemHeight > 0 ? Display.main.systemHeight : Screen.currentResolution.height;
            if (nativeW >= 800 && nativeH >= 600)
                list.Add((nativeW, nativeH, $"{nativeW}x{nativeH} (Native)"));

            foreach (var p in Presets)
            {
                if (p.w <= nativeW + 16 && p.h <= nativeH + 16 && !list.Exists(x => x.w == p.w && x.h == p.h))
                    list.Add((p.w, p.h, $"{p.w}x{p.h}"));
            }
            if (list.Count == 0)
                list.Add((1920, 1080, "1920x1080"));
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

            var resList = BuildResolutionOptions();
            int idx = Mathf.Clamp(resIdx, 0, resList.Count - 1);
            var chosen = resList[idx];
            var fsMode = displayMode == 0
                ? FullScreenMode.FullScreenWindow
                : (displayMode == 1 ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.Windowed);

            Screen.SetResolution(chosen.w, chosen.h, fsMode);

            PlayerPrefs.SetInt("HexHeroes.ResIdx", idx);
            PlayerPrefs.SetInt("HexHeroes.DisplayMode", Mathf.Clamp(displayMode, 0, 2));
            PlayerPrefs.SetInt("HexHeroes.Msaa", clampedMsaa);
            PlayerPrefs.SetFloat("HexHeroes.RenderScale", clampedScale);
            PlayerPrefs.SetInt("HexHeroes.VSync", vsync ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
