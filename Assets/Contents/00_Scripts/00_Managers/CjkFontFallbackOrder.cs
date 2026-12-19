using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/// <summary>
/// 한자를 어느 폰트에서 먼저 찾을지 언어에 맞춘다.
/// 기본 Fallback 순서는 JP → SC라서, 중국어 간체도 일본어와 같은 한자는 JP 폰트 자형으로 그려진다(Localization_Audit: 1066자).
/// 언어가 중국어(zh-*)면 SC → JP, 그 밖에는 원래 순서(JP → SC)로 둔다.
/// 바꾸는 곳: 기본 TMP 폰트(NotoSansKR)의 Fallback 목록과 TMP Settings 전역 Fallback 목록. 에셋 파일은 저장하지 않는다.
/// </summary>
public static class CjkFontFallbackOrder
{
    const string JpFontName = "NotoSansJP";
    const string ScFontName = "NotoSansSC";

    static bool s_chineseFirst;

    /// <summary>지금 중국어 우선(SC → JP) 순서인지.</summary>
    public static bool ChineseFirst => s_chineseFirst;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        s_chineseFirst = false;
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        Application.quitting -= RestoreDefault;
        Application.quitting += RestoreDefault; // 에디터 Play 종료 때 에셋 메모리 상태를 원래 순서로 돌린다.

        var init = LocalizationSettings.InitializationOperation;
        if (init.IsDone) OnLocaleChanged(LocalizationSettings.SelectedLocale);
        else init.Completed += _ => OnLocaleChanged(LocalizationSettings.SelectedLocale);
    }

    static void OnLocaleChanged(Locale locale)
    {
        string code = locale != null ? locale.Identifier.Code : string.Empty;
        Apply(code.StartsWith("zh"));
    }

    static void RestoreDefault() => Apply(false);

    static void Apply(bool chineseFirst)
    {
        s_chineseFirst = chineseFirst;

        bool changed = false;
        TMP_FontAsset main = TMP_Settings.defaultFontAsset;
        if (main != null) changed |= Reorder(main.fallbackFontAssetTable, chineseFirst);
        changed |= Reorder(TMP_Settings.fallbackFontAssets, chineseFirst);
        if (!changed) return;

        // 이미 그려진 글자도 새 순서로 다시 찾게 한다.
        foreach (TMP_Text text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            text.SetAllDirty();
    }

    // JP와 SC가 둘 다 목록에 있으면, 둘이 차지한 자리 안에서만 순서를 바꾼다(다른 폰트 위치는 그대로).
    static bool Reorder(List<TMP_FontAsset> list, bool chineseFirst)
    {
        if (list == null) return false;
        int jp = list.FindIndex(f => f != null && f.name.StartsWith(JpFontName));
        int sc = list.FindIndex(f => f != null && f.name.StartsWith(ScFontName));
        if (jp < 0 || sc < 0) return false;

        bool scBeforeJp = sc < jp;
        if (scBeforeJp == chineseFirst) return false;

        (list[jp], list[sc]) = (list[sc], list[jp]);
        return true;
    }
}
