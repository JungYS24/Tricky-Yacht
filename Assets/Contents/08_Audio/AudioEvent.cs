using UnityEngine;
using UnityEngine.Audio;

[CreateAssetMenu(menuName = "Audio Events/Simple")]
public class AudioEvent : ScriptableObject
{
    public AudioClip[] clips;

    public Vector2 volumeRange = new Vector2(0.5f, 0.5f);
    public Vector2 pitchRange = new Vector2(1f, 1f);

    [Header("선택 사항 (공란일 시 AudioSource 기본 믹서 준수)")]
    public AudioMixerGroup customMixerGroup;

    public void Play(AudioSource source)
    {
        AudioClip clip = PickClip();
        if (source == null || clip == null)
            return;

        ApplyMixer(source);
        source.clip = clip;
        source.volume = Random.Range(volumeRange.x, volumeRange.y);
        source.pitch = Random.Range(pitchRange.x, pitchRange.y);
        source.Play();
    }

    public void PlayOneShot(AudioSource source)
    {
        PlayOneShot(source, 1f);
    }

    public void PlayOneShot(AudioSource source, float pitchMul)
    {
        AudioClip clip = PickClip();
        if (source == null || clip == null)
            return;

        AudioMixerGroup previousGroup = source.outputAudioMixerGroup;
        ApplyMixer(source);
        float previousPitch = source.pitch;
        source.pitch = Random.Range(pitchRange.x, pitchRange.y) * pitchMul;
        source.PlayOneShot(clip, Random.Range(volumeRange.x, volumeRange.y));
        source.pitch = previousPitch;
        source.outputAudioMixerGroup = previousGroup;
    }

    // 전용 AudioSource 로 재생한다. PlayOneShot 은 소스의 pitch 를 바로 되돌려 배율이 먹지 않으므로 볼륨·피치 배율이 필요하면 이쪽을 쓴다.
    // 최종 볼륨은 1을 넘지 않는다.
    public bool PlayScaled(AudioSource source, float volumeScale, float pitchScale)
    {
        AudioClip clip = PickClip();
        if (source == null || clip == null)
            return false;

        ApplyMixer(source);
        source.clip = clip;
        source.volume = Mathf.Clamp01(Random.Range(volumeRange.x, volumeRange.y) * volumeScale);
        source.pitch = Random.Range(pitchRange.x, pitchRange.y) * pitchScale;
        source.Play();
        return true;
    }

    private AudioClip PickClip()
    {
        if (clips == null || clips.Length == 0)
            return null;

        return clips[Random.Range(0, clips.Length)];
    }

    private void ApplyMixer(AudioSource source)
    {
        if (customMixerGroup != null)
            source.outputAudioMixerGroup = customMixerGroup;
    }
}
