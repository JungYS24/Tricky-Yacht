using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Steam 정식 출시용 PlayerSettings 값을 에디터 API로 적용한다 (YAML 직접 편집 금지).
/// 메뉴: Tools/Release/Apply Release Settings
/// 배치모드: Unity.exe -batchmode -quit -projectPath "..." -executeMethod ReleaseSettingsApplier.Apply -logFile Logs\release_settings.log
/// 결정 대기 항목은 아래 상수 한 곳에서 바꾼다.
/// </summary>
public static class ReleaseSettingsApplier
{
    // D2: productName 유지(권장). 바꾸면 PlayerPrefs 레지스트리 경로와 persistentDataPath가 바뀐다.
    public const string ProductName = "TrickyYacht";
    public const string CompanyName = "Studio 10&6";
    public const string ApplicationIdentifier = "com.Studio106.TrickyYacht";
    public const string BundleVersion = "1.0.0";

    // D7: IL2CPP(권장). Mono로 출시하려면 false.
    public const bool UseIL2CPP = true;

    // IL2CPP일 때 Low. 높이면 JsonUtility/Localization 리플렉션이 깨질 수 있다.
    public const ManagedStrippingLevel StrippingLevel = ManagedStrippingLevel.Low;

    [MenuItem("Tools/Release/Apply Release Settings")]
    public static void ApplyFromMenu()
    {
        Apply();
        EditorUtility.DisplayDialog("Release Settings", "정식 출시 설정을 적용했습니다. Console 로그를 확인하세요.", "확인");
    }

    /// <summary>배치모드 진입점. 실패 시 예외를 던져 종료 코드 1로 끝난다.</summary>
    public static void Apply()
    {
        var standalone = NamedBuildTarget.Standalone;

        Set("companyName", PlayerSettings.companyName, CompanyName, v => PlayerSettings.companyName = v);
        Set("productName", PlayerSettings.productName, ProductName, v => PlayerSettings.productName = v);
        Set("bundleVersion", PlayerSettings.bundleVersion, BundleVersion, v => PlayerSettings.bundleVersion = v);
        Set("applicationIdentifier.Standalone", PlayerSettings.GetApplicationIdentifier(standalone), ApplicationIdentifier,
            v => PlayerSettings.SetApplicationIdentifier(standalone, v));

        Set("forceSingleInstance", PlayerSettings.forceSingleInstance, true, v => PlayerSettings.forceSingleInstance = v);

        // 유지 항목: 값이 다르면 경고만 남기고 바꾸지 않는다.
        Expect("fullScreenMode", PlayerSettings.fullScreenMode, FullScreenMode.FullScreenWindow);
        Expect("defaultScreenWidth", PlayerSettings.defaultScreenWidth, 1920);
        Expect("defaultScreenHeight", PlayerSettings.defaultScreenHeight, 1080);
        Expect("resizableWindow", PlayerSettings.resizableWindow, true);
        Expect("runInBackground", PlayerSettings.runInBackground, false);
        Expect("usePlayerLog", PlayerSettings.usePlayerLog, true);

        var backend = UseIL2CPP ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x;
        Set("scriptingBackend.Standalone", PlayerSettings.GetScriptingBackend(standalone), backend,
            v => PlayerSettings.SetScriptingBackend(standalone, v));

        if (UseIL2CPP)
        {
            Set("managedStrippingLevel.Standalone", PlayerSettings.GetManagedStrippingLevel(standalone), StrippingLevel,
                v => PlayerSettings.SetManagedStrippingLevel(standalone, v));
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[ReleaseSettings] 적용 완료. 스플래시·아이콘은 사람이 확인해야 합니다.");
    }

    static void Set<T>(string key, T current, T target, Action<T> apply)
    {
        if (Equals(current, target))
        {
            Debug.Log($"[ReleaseSettings] {key}: {current} (유지)");
            return;
        }
        apply(target);
        Debug.Log($"[ReleaseSettings] {key}: {current} -> {target}");
    }

    static void Expect<T>(string key, T current, T expected)
    {
        if (Equals(current, expected))
            Debug.Log($"[ReleaseSettings] {key}: {current} (유지)");
        else
            Debug.LogWarning($"[ReleaseSettings] {key}: 현재 {current}, 기대값 {expected}. 자동으로 바꾸지 않았습니다.");
    }
}
