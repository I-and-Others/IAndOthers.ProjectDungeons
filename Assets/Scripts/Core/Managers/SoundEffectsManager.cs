using System.Collections.Generic;
using ProjectDungeons.RPG;
using Scripts.Core;
using Scripts.Entities.Class;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SoundEffectsManager : Singleton<SoundEffectsManager>
{
    [Header("Settings")]
    [Range(0f, 1f)] public float audioVolume = 0.6f;
    [Range(0f, 1f)] public float musicVolume = 0.28f;
    [SerializeField] private List<AudioClip> soundEffects = new List<AudioClip>();

    private readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
    private AudioSource sfxSource;
    private AudioSource musicSource;
    private string currentMusicKey;
    private bool isMuted;

    public bool IsMuted => isMuted;

    private void Awake()
    {
        EnsureAudioSources();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        if (EventManager.Instance != null)
            EventManager.Instance.AddListener<OnSoundEffectsPlayEventArgs>(GameEvents.ON_PLAY_SFX, PlaySoundEffects);

        PlaySceneMusic(SceneManager.GetActiveScene().name);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlaySceneMusic(scene.name);
    }

    private void EnsureAudioSources()
    {
        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
        }
        if (musicSource == null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
        }
    }

    public void ToggleMute()
    {
        isMuted = !isMuted;
        EnsureAudioSources();
        sfxSource.mute = isMuted;
        musicSource.mute = isMuted;
    }

    public void PlaySceneMusic(string sceneName)
    {
        string key = !string.IsNullOrEmpty(sceneName) && sceneName.IndexOf("Town", System.StringComparison.OrdinalIgnoreCase) >= 0
            ? "bgm_town"
            : "bgm_battle";
        PlayMusic(key);
    }

    public void PlayMusic(string musicKey)
    {
        if (string.IsNullOrEmpty(musicKey) || currentMusicKey == musicKey) return;
        var clip = LoadClip($"Audio/Music/{musicKey}");
        if (clip == null) return;

        EnsureAudioSources();
        currentMusicKey = musicKey;
        musicSource.clip = clip;
        musicSource.volume = musicVolume;
        musicSource.mute = isMuted;
        musicSource.Play();
    }

    public void PlayKey(string sfxKey, float volumeScale = 1f)
    {
        if (string.IsNullOrEmpty(sfxKey) || isMuted) return;
        var clip = LoadClip($"Audio/SFX/{sfxKey}");
        if (clip == null) return;

        EnsureAudioSources();
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(audioVolume * volumeScale));
    }

    public void PlayElement(SkillElement element)
    {
        switch (element)
        {
            case SkillElement.Fire: PlayKey("sfx_fire"); break;
            case SkillElement.Water: PlayKey("sfx_water"); break;
            case SkillElement.Air: PlayKey("sfx_thunder"); break;
            case SkillElement.Earth: PlayKey("sfx_explosion", 0.7f); break;
            case SkillElement.Poison: PlayKey("sfx_water", 0.85f); break;
            case SkillElement.Holy: PlayKey("sfx_heal"); break;
            case SkillElement.Shadow: PlayKey("sfx_dark"); break;
            default: PlayKey("sfx_sword"); break;
        }
    }

    public void PlayExplosion() => PlayKey("sfx_explosion", 1.1f);
    public void PlayUiClick() => PlayKey("sfx_ui_click", 0.65f);
    public void PlayCoin() => PlayKey("sfx_coin", 0.8f);
    public void PlayPotion() => PlayKey("sfx_potion", 0.85f);
    public void PlayLevelUp() => PlayKey("sfx_levelup", 0.9f);

    private AudioClip LoadClip(string resourcePath)
    {
        if (clipCache.TryGetValue(resourcePath, out var cached)) return cached;
        var clip = Resources.Load<AudioClip>(resourcePath);
        if (clip != null) clipCache[resourcePath] = clip;
        return clip;
    }

    private void PlaySoundEffects(object sender, OnSoundEffectsPlayEventArgs e)
    {
        if (soundEffects != null)
        {
            foreach (var clip in soundEffects)
            {
                if (clip != null && clip.name == e.SoundEffectsType.GetDescription())
                {
                    EnsureAudioSources();
                    sfxSource.PlayOneShot(clip, audioVolume);
                    return;
                }
            }
        }
        PlayKey("sfx_sword", 0.85f);
    }
}
