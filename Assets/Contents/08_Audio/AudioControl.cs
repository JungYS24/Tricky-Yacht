using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

public class AudioControl : MonoBehaviour
{
    public static AudioControl Instance;

    [Header("Audio Mixer")]
    public AudioMixer masterMixer;

    [Header("재생 소스")]
    public AudioSource sfxSource;

    // 볼륨·피치 배율 재생(Sfx.Play(id, volumeScale, pitchScale))용. 겹쳐도 서로 끊지 않게 몇 개를 돌려 쓴다.
    const int ScaledSourceCount = 4;
    private AudioSource[] scaledSources;
    private int nextScaledSource;

    [Header("슬라이더 (비우면 이름 검색)")]
    public Slider masterSlider;
    public Slider bgmSlider;
    public Slider sfxSlider;

    private const float DefaultVolume = 0.7f;
    private const string MasterVolKey = "MasterVol";
    private const string BgmVolKey = "BGMVol";
    private const string SfxVolKey = "SFXVol";
    private static readonly string[] MasterSliderNames = { "MasterSlider", "VOLSlider", "VolSlider" };
    private static readonly string[] BgmSliderNames = { "BGMSlider" };
    private static readonly string[] SfxSliderNames = { "SFXSlider" };

    private static bool appliedLaunchVolume;
    private bool isReady;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        EnsureSfxSource();
        ApplyLaunchVolumes();
        ApplySavedVolumes();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
    }

    private void Start()
    {
        StartCoroutine(ApplyVolumeNextFrame());
        SyncAudioSettings();
    }

    private void OnSceneUnloaded(Scene scene)
    {
        isReady = false;
        UnbindIfFromScene(ref masterSlider, scene);
        UnbindIfFromScene(ref bgmSlider, scene);
        UnbindIfFromScene(ref sfxSlider, scene);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        StartCoroutine(ApplyVolumeNextFrame());
        SyncAudioSettings();
    }

    private IEnumerator ApplyVolumeNextFrame()
    {
        yield return new WaitForSecondsRealtime(0.05f);
        ApplySavedVolumes();
    }

    public void PlaySFX(AudioEvent audioEvent)
    {
        PlaySFX(audioEvent, 1f);
    }

    public void PlaySFX(AudioEvent audioEvent, float pitchMul)
    {
        EnsureSfxSource();
        if (audioEvent != null)
            audioEvent.PlayOneShot(sfxSource, pitchMul);
    }

    public void PlaySFX(AudioClip clip, float volume = 1f)
    {
        EnsureSfxSource();
        if (sfxSource != null && clip != null)
            sfxSource.PlayOneShot(clip, volume);
    }

    public AudioSource PlaySFXScaled(AudioEvent audioEvent, float volumeScale, float pitchScale)
    {
        if (audioEvent == null) return null;
        AudioSource source = NextScaledSource();
        return audioEvent.PlayScaled(source, volumeScale, pitchScale) ? source : null;
    }

    // 쉬고 있는 소스를 먼저, 모두 재생 중이면 가장 오래전에 쓴 소스를 쓴다.
    private AudioSource NextScaledSource()
    {
        EnsureSfxSource();
        if (scaledSources == null || scaledSources.Length != ScaledSourceCount)
            scaledSources = new AudioSource[ScaledSourceCount];

        AudioMixerGroup group = sfxSource != null ? sfxSource.outputAudioMixerGroup : FindMixerGroup("SFX");
        for (int i = 0; i < scaledSources.Length; i++)
        {
            if (scaledSources[i] != null) continue;
            var holder = new GameObject("SFXScaledSource_" + i);
            holder.transform.SetParent(transform, false);
            AudioSource created = holder.AddComponent<AudioSource>();
            created.playOnAwake = false;
            created.loop = false;
            scaledSources[i] = created;
        }

        int pick = -1;
        for (int k = 0; k < scaledSources.Length; k++)
        {
            int i = (nextScaledSource + k) % scaledSources.Length;
            if (!scaledSources[i].isPlaying) { pick = i; break; }
        }
        if (pick < 0) pick = nextScaledSource % scaledSources.Length;
        nextScaledSource = (pick + 1) % scaledSources.Length;

        AudioSource source = scaledSources[pick];
        source.Stop();
        source.outputAudioMixerGroup = group; // AudioEvent 에 믹서 그룹이 있으면 그쪽이 덮어쓴다
        return source;
    }

    private void ApplySavedVolumes()
    {
        SetMixerVolume("Master", GetSavedVolume(MasterVolKey));
        SetMixerVolume("BGM", GetSavedVolume(BgmVolKey));
        SetMixerVolume("SFX", GetSavedVolume(SfxVolKey));
    }

    // 앱 실행당 한 번만 70%로 덮어쓴다. 씬 전환에서는 호출하지 않는다.
    private static void ApplyLaunchVolumes()
    {
        if (appliedLaunchVolume)
            return;

        appliedLaunchVolume = true;
        PlayerPrefs.SetFloat(MasterVolKey, DefaultVolume);
        PlayerPrefs.SetFloat(BgmVolKey, DefaultVolume);
        PlayerPrefs.SetFloat(SfxVolKey, DefaultVolume);
        PlayerPrefs.Save();
    }

    private static float GetSavedVolume(string key)
    {
        if (!PlayerPrefs.HasKey(key))
            return DefaultVolume;

        return PlayerPrefs.GetFloat(key, DefaultVolume);
    }

    private void SyncAudioSettings()
    {
        isReady = false;

        BindSlider(ref masterSlider, MasterSliderNames, SetMasterVolume, MasterVolKey);
        BindSlider(ref bgmSlider, BgmSliderNames, SetBGMVolume, BgmVolKey);
        BindSlider(ref sfxSlider, SfxSliderNames, SetSFXVolume, SfxVolKey);

        isReady = true;
    }

    private void BindSlider(ref Slider slider, string[] fallbackNames, UnityEngine.Events.UnityAction<float> listener, string prefsKey)
    {
        if (slider == null)
            slider = FindSliderByNames(fallbackNames);
        if (slider == null)
            return;

        slider.onValueChanged.RemoveListener(listener);
        slider.minValue = 0.0001f;
        slider.maxValue = 1f;
        slider.value = GetSavedVolume(prefsKey);
        slider.onValueChanged.AddListener(listener);
    }

    private void UnbindIfFromScene(ref Slider slider, Scene scene)
    {
        if (slider == null || slider.gameObject.scene != scene)
            return;

        slider.onValueChanged.RemoveListener(SetMasterVolume);
        slider.onValueChanged.RemoveListener(SetBGMVolume);
        slider.onValueChanged.RemoveListener(SetSFXVolume);
        slider = null;
    }

    private Slider FindSliderByNames(string[] targetNames)
    {
        Slider[] allSliders = Resources.FindObjectsOfTypeAll<Slider>();
        foreach (string targetName in targetNames)
        {
            foreach (Slider slider in allSliders)
            {
                if (slider.gameObject.name == targetName &&
                    slider.gameObject.scene.IsValid() &&
                    slider.gameObject.scene.isLoaded)
                {
                    return slider;
                }
            }
        }

        return null;
    }

    public void SetMasterVolume(float volume)
    {
        if (!isReady)
            return;

        SetMixerVolume("Master", volume);
        SaveVolume(MasterVolKey, volume, masterSlider);
    }

    public void SetBGMVolume(float volume)
    {
        if (!isReady)
            return;

        SetMixerVolume("BGM", volume);
        SaveVolume(BgmVolKey, volume, bgmSlider);
    }

    public void SetSFXVolume(float volume)
    {
        if (!isReady)
            return;

        SetMixerVolume("SFX", volume);
        SaveVolume(SfxVolKey, volume, sfxSlider);
    }

    public static void ApplyMixerVolume(AudioMixer mixer, string parameter, float volume)
    {
        if (mixer == null)
            return;

        float dbValue;
        if (volume > 0f)
            dbValue = volume <= 0.0001f ? -80f : Mathf.Log10(Mathf.Clamp(volume, 0.0001f, 1f)) * 20f;
        else
            dbValue = volume <= -40f ? -80f : volume;

        mixer.SetFloat(parameter, dbValue);
    }

    private void SetMixerVolume(string parameter, float volume)
    {
        ApplyMixerVolume(masterMixer, parameter, volume);
    }

    private void SaveVolume(string key, float volume, Slider sourceSlider)
    {
        if (!isReady || sourceSlider == null || !sourceSlider.gameObject.activeInHierarchy)
            return;

        PlayerPrefs.SetFloat(key, volume);
        PlayerPrefs.Save();
    }

    private void EnsureSfxSource()
    {
        if (sfxSource == null)
        {
            var holder = new GameObject("SFXSource");
            holder.transform.SetParent(transform, false);
            sfxSource = holder.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.loop = false;
        }

        if (sfxSource.outputAudioMixerGroup == null)
            sfxSource.outputAudioMixerGroup = FindMixerGroup("SFX");
    }

    private AudioMixerGroup FindMixerGroup(string groupName)
    {
        if (masterMixer == null)
            return null;

        AudioMixerGroup[] groups = masterMixer.FindMatchingGroups(groupName);
        return groups != null && groups.Length > 0 ? groups[0] : null;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
