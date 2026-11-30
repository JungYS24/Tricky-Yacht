using System;
using System.Collections.Generic;
using UnityEngine;

// 크레딧 내용을 한 곳에 둔다(Resources/CreditsData.asset). 엔딩 크레딧과 설정창 크레딧 버튼이 같이 쓴다(EndingCreditsRoll).
// 분류 제목·고정 문구는 UI 테이블 키로 번역하고, 사람 이름·에셋 이름은 번역하지 않는다.
// 확인하지 못한 이름·역할·라이선스는 추측해서 채우지 않고 "TODO"로 둔다(memo에 확인할 내용을 적는다).
[CreateAssetMenu(fileName = "CreditsData", menuName = "Studio 10&6/Credits Data")]
public class CreditsData : ScriptableObject
{
    public const string ResourcePath = "CreditsData";

    [Serializable]
    public class Entry
    {
        [Tooltip("이름(사람·에셋·도구). 번역하지 않는다.")]
        public string name;
        [Tooltip("한국어가 아닐 때 쓸 로마자 이름(선택). 비우면 name을 그대로 쓴다.")]
        public string latinName;
        [Tooltip("역할·보조 설명(선택)")]
        public string note;
        [Tooltip("라이선스·링크 표기(선택)")]
        public string license;

        [Tooltip("이름 대신 번역할 문구일 때만 UI 테이블 키(예: 플레이해 주신 모든 분들)")]
        public string nameKey;
        [Tooltip("역할·보조 설명을 번역할 때 UI 테이블 키(선택). 비우면 note를 그대로 쓴다.")]
        public string noteKey;

        public string Note => string.IsNullOrEmpty(noteKey) ? note : LocalizationManager.GetUi(noteKey, note);

        public string DisplayName(bool korean)
        {
            if (!string.IsNullOrEmpty(nameKey)) return LocalizationManager.GetUi(nameKey, name);
            return !korean && !string.IsNullOrEmpty(latinName) ? latinName : name;
        }
    }

    [Serializable]
    public class Section
    {
        [Tooltip("분류 제목 UI 테이블 키")]
        public string titleKey;
        public string titleFallback;
        public List<Entry> entries = new List<Entry>();
        [TextArea(1, 4), Tooltip("화면에 나오지 않는 확인 메모")]
        public string memo;

        public string Title => LocalizationManager.GetUi(titleKey, titleFallback);
    }

    [Header("머리")]
    public string gameTitle = "TRICKY YACHT";
    public string studio = "Studio 10&6";

    [Header("분류")]
    public List<Section> sections = new List<Section>();

    [Header("끝맺음")]
    public List<string> footerLines = new List<string>();
    public string thankYouKey = "UI_CREDITS_THANK_YOU";
    public string thankYouFallback = "Thank you for playing!";

    [Header("엔딩")]
    [Tooltip("엔딩 크레딧에서 틀 음악")]
    public AudioClip endingBgm;

    public string ThankYou => LocalizationManager.GetUi(thankYouKey, thankYouFallback);

    static CreditsData cached;

    public static CreditsData Load()
    {
        if (cached == null) cached = Resources.Load<CreditsData>(ResourcePath);
        return cached;
    }

    // 지금 언어가 한국어인지(로마자 이름을 고를 때 쓴다). 언어 관리자가 없으면 한국어로 본다.
    public static bool IsKorean
    {
        get
        {
            LocalizationManager manager = LocalizationManager.Instance;
            return manager == null || string.IsNullOrEmpty(manager.CurrentLanguageCode)
                || manager.CurrentLanguageCode.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
        }
    }
}
