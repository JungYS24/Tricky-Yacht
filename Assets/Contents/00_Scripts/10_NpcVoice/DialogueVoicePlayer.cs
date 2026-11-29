using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// 대사가 한 글자씩 나올 때 NPC 목소리(모음 매칭)를 낸다. 효과음 믹서 그룹(SFX)으로 나가 효과음 볼륨을 따른다.
// 대사창은 Shared 하나를 같이 쓴다: Begin(프로필) → 글자가 늘 때마다 OnCharRevealed/OnTextRevealed → 건너뛰기·창 닫힘에 Stop.
public class DialogueVoicePlayer : MonoBehaviour
{
    public const string EnabledPrefsKey = "DialogueVoiceOn";
    public const string DefaultProfileName = "Voice_Default";
    const string ProfileFolder = "NpcVoice/";

    static DialogueVoicePlayer shared;
    static NpcVoiceProfile defaultProfile;

    AudioSource source;
    NpcVoiceProfile profile;
    readonly NpcVoiceCounter counter = new NpcVoiceCounter();

    public static DialogueVoicePlayer Shared
    {
        get
        {
            if (shared == null)
            {
                var holder = new GameObject("DialogueVoicePlayer");
                DontDestroyOnLoad(holder);
                shared = holder.AddComponent<DialogueVoicePlayer>();
            }
            return shared;
        }
    }

    // 설정 팝업의 "대사 소리" 켜기/끄기. 기존 옵션처럼 PlayerPrefs 에 바로 저장한다.
    public static bool Enabled
    {
        get => PlayerPrefs.GetInt(EnabledPrefsKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(EnabledPrefsKey, value ? 1 : 0);
            PlayerPrefs.Save();
            if (!value && shared != null) shared.Stop();
        }
    }

    public static NpcVoiceProfile DefaultProfile
    {
        get
        {
            if (defaultProfile == null)
                defaultProfile = Resources.Load<NpcVoiceProfile>(ProfileFolder + DefaultProfileName);
            return defaultProfile;
        }
    }

    // 비어 있으면 Voice_Default
    public static NpcVoiceProfile Resolve(NpcVoiceProfile profile) => profile != null ? profile : DefaultProfile;

    // Resources/NpcVoice/ 의 프로필(데이터 필드로 넘기기 어려운 정적 연출용). 없으면 Voice_Default.
    public static NpcVoiceProfile Load(string profileName)
    {
        NpcVoiceProfile loaded = string.IsNullOrEmpty(profileName) ? null : Resources.Load<NpcVoiceProfile>(ProfileFolder + profileName);
        return Resolve(loaded);
    }

    public NpcVoiceProfile CurrentProfile => profile;

    void Awake()
    {
        if (shared != null && shared != this)
        {
            Destroy(this);
            return;
        }
        shared = this;
        EnsureSource();
    }

    void OnEnable() => SceneManager.sceneUnloaded += OnSceneUnloaded;
    void OnDisable() => SceneManager.sceneUnloaded -= OnSceneUnloaded;

    void OnDestroy()
    {
        if (shared == this) shared = null;
    }

    void OnSceneUnloaded(Scene scene) => Stop();

    // 새 대사 줄을 시작한다. 이전 소리를 끊고 글자 수 세기를 처음부터 한다.
    public void Begin(NpcVoiceProfile voiceProfile)
    {
        Stop();
        profile = Resolve(voiceProfile);
        counter.Reset();
    }

    // 글자 하나가 새로 보였을 때. 한 프레임에 여러 글자가 보이면 마지막 글자만 넘긴다.
    public void OnCharRevealed(char c)
    {
        if (profile == null) return;
        int group = counter.Next(c, profile.everyNChars);
        if (group < 0 || !Enabled) return;
        PlayGroup(group);
    }

    // TMP maxVisibleCharacters 가 previousVisible → visible 로 늘었을 때 마지막으로 보인 글자를 넘긴다.
    public void OnTextRevealed(TMP_Text text, int previousVisible, int visible)
    {
        if (text == null || visible <= previousVisible || visible <= 0) return;
        TMP_TextInfo info = text.textInfo;
        if (info == null || info.characterInfo == null) return;
        int index = Mathf.Min(visible, info.characterCount) - 1;
        if (index < 0 || index >= info.characterInfo.Length) return;
        OnCharRevealed(info.characterInfo[index].character);
    }

    // 창 닫힘·파괴 중에도 부를 수 있게, 없으면 만들지 않고 넘어간다.
    public static void StopShared()
    {
        if (shared != null) shared.Stop();
    }

    public void Stop()
    {
        if (source != null && source.isPlaying) source.Stop();
    }

    void PlayGroup(int group)
    {
        AudioClip[] clips = profile.GetClips(group);
        if (clips == null || clips.Length == 0) return;
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;

        EnsureSource();
        float jitter = profile.pitchJitter;
        source.Stop();
        source.clip = clip;
        source.pitch = profile.basePitch * (1f + Random.Range(-jitter, jitter));
        source.volume = profile.volume;
        source.Play();
    }

    void EnsureSource()
    {
        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
        }

        if (source.outputAudioMixerGroup == null)
            source.outputAudioMixerGroup = FindSfxGroup();
    }

    // 기존 효과음과 같은 SFX 믹서 그룹(AudioControl)
    static AudioMixerGroup FindSfxGroup()
    {
        AudioControl control = AudioControl.Instance;
        if (control == null) return null;
        if (control.sfxSource != null && control.sfxSource.outputAudioMixerGroup != null)
            return control.sfxSource.outputAudioMixerGroup;
        if (control.masterMixer == null) return null;
        AudioMixerGroup[] groups = control.masterMixer.FindMatchingGroups("SFX");
        return groups != null && groups.Length > 0 ? groups[0] : null;
    }
}
