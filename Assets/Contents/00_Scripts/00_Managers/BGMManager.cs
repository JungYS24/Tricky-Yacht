using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

public class BGMManager : MonoBehaviour
{
    public static BGMManager Instance;

    private AudioSource audioSource;
    private Coroutine fadeCoroutine;

    [Header("Audio Mixer Settings")]
    public AudioMixerGroup bgmMixerGroup;

    public float maxVolume = 1.0f;
    public float fadeSpeed = 0.5f;

    [Header("Lobby BGM Settings")]
    // 로비 씬으로 돌아왔을 때 재생할 로비 브금 에셋 슬롯
    public AudioClip lobbyBGM;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            audioSource = GetComponent<AudioSource>();

            if (audioSource != null && bgmMixerGroup != null)
            {
                audioSource.outputAudioMixerGroup = bgmMixerGroup;
            }
            if (SceneManager.GetActiveScene().name == "Lobby" && lobbyBGM != null)
                ChangeBGM(lobbyBGM);
        }
        else
        {
            if (Instance.lobbyBGM == null && lobbyBGM != null)
                Instance.lobbyBGM = lobbyBGM;
            Destroy(this);
        }
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "Lobby")
        {
            if (lobbyBGM != null)
                ChangeBGM(lobbyBGM);
            else
            {
                StopBGM();
            }
        }
    }

    // 씬 슬라이더 onValueChanged가 여기로 연결되어 있어도 믹서는 AudioControl만 적용한다.
    public void SetMasterVolume(float volume)
    {
    }

    public void SetBGMVolume(float volume)
    {
    }

    public void SetSFXVolume(float volume)
    {
    }


    // 외부에서 BGMManager.Instance.ChangeBGM(클립); 으로 호출
    public void ChangeBGM(AudioClip nextClip)
    {
        if (nextClip == null) return;
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) return;

        //같은 클립이더라도 현재 재생 중이 아니거나 볼륨이 0이면 무시하지 않고 다시 틈
        if (audioSource.clip == nextClip && audioSource.isPlaying && audioSource.volume > 0)
            return;

        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);

        fadeCoroutine = StartCoroutine(FadeAndPlay(nextClip));
    }

    public void StopBGM()
    {
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.volume = 0f;
            audioSource.clip = null; // 클립을 완전히 비워둬서 다음번 재생 시 무시되는 걸 방지
        }
    }

    // 지금 음악을 seconds초에 걸쳐 0으로 줄이고 멈춘다(실제 시간 기준). 엔딩 연출에서 쓴다.
    public void FadeOut(float seconds)
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) return;
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(FadeVolume(audioSource.volume, 0f, seconds, stopAtEnd: true));
    }

    // 새 음악을 0에서 시작해 seconds초에 걸쳐 키운다(실제 시간 기준).
    public void PlayWithFadeIn(AudioClip clip, float seconds)
    {
        if (clip == null) return;
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) return;
        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        audioSource.clip = clip;
        audioSource.volume = 0f;
        audioSource.Play();
        fadeCoroutine = StartCoroutine(FadeVolume(0f, maxVolume, seconds, stopAtEnd: false));
    }

    IEnumerator FadeVolume(float from, float to, float seconds, bool stopAtEnd)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            audioSource.volume = Mathf.Lerp(from, to, Mathf.Clamp01(t / Mathf.Max(0.0001f, seconds)));
            yield return null;
        }
        audioSource.volume = to;
        if (stopAtEnd)
        {
            audioSource.Stop();
            audioSource.clip = null;
        }
        fadeCoroutine = null;
    }

    IEnumerator FadeAndPlay(AudioClip nextClip)
    {
        if (audioSource == null)
            yield break;

        // 1. 기존 음악 페이드 아웃
        while (audioSource.volume > 0)
        {
            audioSource.volume -= Time.unscaledDeltaTime * fadeSpeed;
            yield return null;
        }

        // 2. 음악 교체 및 재생
        audioSource.clip = nextClip;
        audioSource.Play();

        // 3. 새 음악 페이드 인
        while (audioSource.volume < maxVolume)
        {
            audioSource.volume += Time.unscaledDeltaTime * fadeSpeed;
            yield return null;
        }

        audioSource.volume = maxVolume;
    }
}