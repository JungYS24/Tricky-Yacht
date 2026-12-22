using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// 출시용 Windows 64비트 릴리스 빌드 (T10). Steam·STOVE 두 가지.
/// 메뉴: Tools/Release/Build Steam Windows, Tools/Release/Build STOVE Windows
/// 배치모드: Unity.exe -batchmode -quit -projectPath ... -executeMethod ReleaseBuild.BuildSteamWindows (또는 BuildStoveWindows) -logFile Logs\build_release.log
///  - 정의 기호: ENABLE_DEV_KEY 제거. Steam은 STEAM_BUILD 추가, STOVE는 STEAM_BUILD를 빼서 Steam 초기화 없이 실행된다 (빌드 후 원래 값으로 되돌린다)
///  - 출력: Builds/Steam/Windows · Builds/Stove/Windows 의 TrickyYacht.exe, 심볼은 각 폴더의 Symbols/ (배포하지 않음)
///  - 실패하면 배치모드 종료 코드 1
/// </summary>
public static class ReleaseBuild
{
    sealed class Variant
    {
        public string Name, OutputDir, SymbolsDir;
        public string[] RemoveDefines, AddDefines;
    }

    static readonly Variant Steam = new Variant
    {
        Name = "Steam",
        OutputDir = "Builds/Steam/Windows",
        SymbolsDir = "Builds/Steam/Symbols",
        RemoveDefines = new[] { "ENABLE_DEV_KEY" },
        AddDefines = new[] { "STEAM_BUILD" },
    };

    static readonly Variant Stove = new Variant
    {
        Name = "STOVE",
        OutputDir = "Builds/Stove/Windows",
        SymbolsDir = "Builds/Stove/Symbols",
        RemoveDefines = new[] { "ENABLE_DEV_KEY", "STEAM_BUILD" },
        AddDefines = new string[0],
    };

    const string ExeName = "TrickyYacht.exe";
    const string NoticesPath = "Docs/Release/THIRD_PARTY_NOTICES.txt";

    static readonly string[] ExpectedScenes =
    {
        "Assets/Contents/01_Scenes/Lobby.unity",
        "Assets/Contents/01_Scenes/PlayableTest/Playable.unity",
        "Assets/Contents/01_Scenes/MainScene_Map.unity",
    };

    [MenuItem("Tools/Release/Build Steam Windows")]
    public static void BuildFromMenu() => BuildWithDialog(Steam);

    [MenuItem("Tools/Release/Build STOVE Windows")]
    public static void BuildStoveFromMenu() => BuildWithDialog(Stove);

    public static void BuildSteamWindows() => BuildBatch(Steam);

    public static void BuildStoveWindows() => BuildBatch(Stove);

    static void BuildWithDialog(Variant v)
    {
        bool ok = Build(v, out string summary);
        EditorUtility.DisplayDialog($"Build {v.Name} Windows", summary, "확인");
        if (ok) EditorUtility.RevealInFinder(Path.Combine(v.OutputDir, ExeName));
    }

    static void BuildBatch(Variant v)
    {
        bool ok = false;
        try { ok = Build(v, out _); }
        catch (Exception e) { Debug.LogError("[ReleaseBuild] 예외: " + e); }
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    static bool Build(Variant v, out string summary)
    {
        string OutputDir = v.OutputDir, SymbolsDir = v.SymbolsDir;
        string[] RemoveDefines = v.RemoveDefines, AddDefines = v.AddDefines;
        NamedBuildTarget target = NamedBuildTarget.Standalone;
        string originalDefines = PlayerSettings.GetScriptingDefineSymbols(target);
        var defines = originalDefines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(d => d.Trim()).Where(d => d.Length > 0 && !RemoveDefines.Contains(d)).ToList();
        foreach (string d in AddDefines) if (!defines.Contains(d)) defines.Add(d);
        string releaseDefines = string.Join(";", defines);

        // 정의 기호를 바꾸면 ProjectSettings가 잠시 바뀌므로 커밋 정보는 그 전에 읽는다.
        string commit = Git("rev-parse --short HEAD");
        string dirty = string.IsNullOrEmpty(Git("status --porcelain --untracked-files=no")) ? "" : " (+dirty)";

        try
        {
            // 1) 빌드 씬 확인
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Any(s => s.IndexOf("Teaser", StringComparison.OrdinalIgnoreCase) >= 0))
                return Fail("TeaserScene이 빌드 씬에 들어 있다. 빌드를 중단한다.", out summary);
            if (!scenes.SequenceEqual(ExpectedScenes))
                return Fail("빌드 씬이 예상과 다르다: " + string.Join(", ", scenes), out summary);

            // 2) 정의 기호 교체
            PlayerSettings.SetScriptingDefineSymbols(target, releaseDefines);
            Log($"[{v.Name}] 정의 기호: {originalDefines} → {releaseDefines}");

            // 3) Addressables(Localization 테이블) 빌드. 설정상 플레이어 빌드 때 자동으로 만들지 않는다.
            AddressableAssetSettings.CleanPlayerContent();
            AddressableAssetSettings.BuildPlayerContent(out var aaResult);
            if (!string.IsNullOrEmpty(aaResult.Error))
                return Fail("Addressables 빌드 실패: " + aaResult.Error, out summary);

            // 4) 깨끗한 폴더에 플레이어 빌드
            if (Directory.Exists(OutputDir)) Directory.Delete(OutputDir, true);
            Directory.CreateDirectory(OutputDir);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                locationPathName = Path.Combine(OutputDir, ExeName),
                options = BuildOptions.None,
            };
            const BuildOptions forbidden = BuildOptions.Development | BuildOptions.AllowDebugging | BuildOptions.ConnectWithProfiler;
            if ((options.options & forbidden) != 0)
                return Fail("개발용 빌드 옵션이 켜져 있다.", out summary);

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary s = report.summary;
            int warnings = report.steps.SelectMany(st => st.messages).Count(m => m.type == LogType.Warning);
            if (s.result != BuildResult.Succeeded)
                return Fail($"빌드 결과 {s.result}, 에러 {s.totalErrors}개", out summary);

            // 5) 후처리
            var removed = new List<string>();
            foreach (string dir in Directory.GetDirectories(OutputDir, "*_BurstDebugInformation_DoNotShip"))
            {
                Directory.Delete(dir, true);
                removed.Add(Path.GetFileName(dir));
            }
            foreach (string dir in Directory.GetDirectories(OutputDir, "*_BackUpThisFolder_ButDontShipItWithYourGame"))
            {
                Directory.CreateDirectory(SymbolsDir);
                string dest = Path.Combine(SymbolsDir, Path.GetFileName(dir));
                if (Directory.Exists(dest)) Directory.Delete(dest, true);
                Directory.Move(dir, dest);
                removed.Add(Path.GetFileName(dir) + " → " + SymbolsDir);
            }
            string appIdFile = Path.Combine(OutputDir, "steam_appid.txt");
            if (File.Exists(appIdFile)) { File.Delete(appIdFile); removed.Add("steam_appid.txt"); }

            var info = new StringBuilder();
            info.AppendLine($"platform: {v.Name}");
            info.AppendLine($"product: {PlayerSettings.productName}");
            info.AppendLine($"version: {PlayerSettings.bundleVersion}");
            info.AppendLine($"commit: {commit}{dirty}");
            info.AppendLine($"built: {DateTime.Now:yyyy-MM-dd HH:mm:ss zzz}");
            info.AppendLine($"unity: {Application.unityVersion}");
            info.AppendLine($"backend: {PlayerSettings.GetScriptingBackend(target)}");
            info.AppendLine($"defines: {releaseDefines}");
            File.WriteAllText(Path.Combine(OutputDir, "build_info.txt"), info.ToString(), new UTF8Encoding(false));

            // 서드파티 라이선스 고지문(MIT·OFL)을 게임과 함께 배포한다 (T08)
            if (!File.Exists(NoticesPath))
                return Fail(NoticesPath + "가 없다.", out summary);
            File.Copy(NoticesPath, Path.Combine(OutputDir, "THIRD_PARTY_NOTICES.txt"), true);

            long bytes = Directory.GetFiles(OutputDir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
            summary = $"[{v.Name}] 성공 / {bytes / 1048576f:F1}MB / 경고 {warnings}개 / 빌드 시간 {s.totalTime:mm\\:ss}"
                      + $" / commit {commit}{dirty} / 정리: {(removed.Count > 0 ? string.Join(", ", removed) : "없음")}";
            Log(summary);
            return true;
        }
        finally
        {
            PlayerSettings.SetScriptingDefineSymbols(target, originalDefines);
            AssetDatabase.SaveAssets();
            Log("정의 기호 복원: " + originalDefines);
        }
    }

    static bool Fail(string message, out string summary)
    {
        summary = "실패: " + message;
        Debug.LogError("[ReleaseBuild] " + summary);
        return false;
    }

    static void Log(string message) => Debug.Log("[ReleaseBuild] " + message);

    static string Git(string args)
    {
        try
        {
            var psi = new ProcessStartInfo("git", args)
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Directory.GetCurrentDirectory(),
            };
            using Process p = Process.Start(psi);
            string output = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit();
            return output;
        }
        catch (Exception)
        {
            return "unknown";
        }
    }
}
