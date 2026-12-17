using System;
using UnityEngine;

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
    }

    /// <summary>Shared settings persistence + quality/display/audio application for Battle & Town bridges.</summary>
    public static class GameSettingsHelper
    {
        public static string GetSettingsJson()
        {
            var sfx = SoundEffectsManager.HasInstance ? SoundEffectsManager.Instance : null;
            var snap = new GameSettingsSnapshot
            {
                sfxVolume = sfx != null ? sfx.audioVolume : PlayerPrefs.GetFloat("HexHeroes.SfxVol", 0.6f),
                musicVolume = sfx != null ? sfx.musicVolume : PlayerPrefs.GetFloat("HexHeroes.MusicVol", 0.28f),
                muted = sfx != null ? sfx.IsMuted : PlayerPrefs.GetInt("HexHeroes.Muted", 0) == 1,
                qualityLevel = QualitySettings.GetQualityLevel(),
                qualityNames = QualitySettings.names,
                fullscreen = Screen.fullScreen,
                resolutionIndex = PlayerPrefs.GetInt("HexHeroes.ResIdx", Screen.fullScreen ? 0 : 1)
            };
            return JsonUtility.ToJson(snap);
        }

        public static void ApplySettings(float sfxVol, float musicVol, bool muted, int qualityIdx, int resIdx)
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

            PlayerPrefs.SetInt("HexHeroes.ResIdx", resIdx);
            switch (resIdx)
            {
                case 0:
                    var native = Screen.currentResolution;
                    Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
                    break;
                case 1:
                    Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                    break;
                default:
                    Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
                    break;
            }
            PlayerPrefs.Save();
        }
    }
}
