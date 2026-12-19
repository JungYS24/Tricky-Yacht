using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 출시 빌드에 들어가지 않는(어디서도 쓰지 않는) 에셋 목록을 만든다. 아무것도 지우지 않는다.
/// 빌드에 들어가는 것 = 아래 시작점들의 의존성 전체(AssetDatabase.GetDependencies 재귀)
///  - EditorBuildSettings에서 켜진 씬
///  - 모든 Resources 폴더 안의 에셋 (Resources.Load 문자열 경로는 폴더째 포함되므로 따로 추적하지 않는다)
///  - Addressables 그룹 항목 (Localization 테이블 등)
///  - PlayerSettings(아이콘·커서·스플래시 로고·Preloaded Assets), 렌더 파이프라인, EditorBuildSettings 설정 오브젝트
/// 메뉴: Tools/Release/Orphan Asset Report
/// 배치모드: -executeMethod OrphanAssetReport.Run → Logs/orphan_assets_raw.tsv (경로, 크기, 종류, 분류, 사유, 참조하는 미사용 에셋 수)
/// 마지막 커밋일 추가와 CSV 변환은 Docs/Release/orphan_report.py가 한다.
/// </summary>
public static class OrphanAssetReport
{
    const string RawPath = "Logs/orphan_assets_raw.tsv";

    static readonly string[] SkipExtensions = { ".cs", ".asmdef", ".asmref", ".dll", ".so", ".dylib", ".rsp", ".meta" };

    [MenuItem("Tools/Release/Orphan Asset Report")]
    public static void RunFromMenu()
    {
        string summary = Build();
        EditorUtility.DisplayDialog("Orphan Asset Report", summary, "확인");
    }

    public static void Run() => Debug.Log("[OrphanAssetReport] " + Build());

    static string Build()
    {
        var roots = new HashSet<string>();
        var rootNotes = new List<string>();

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        roots.UnionWith(scenes);
        rootNotes.Add($"빌드 씬 {scenes.Length}");

        string[] resources = AssetDatabase.GetAllAssetPaths()
            .Where(p => p.StartsWith("Assets/") && IsInResourcesFolder(p) && !AssetDatabase.IsValidFolder(p)).ToArray();
        roots.UnionWith(resources);
        rootNotes.Add($"Resources 폴더 에셋 {resources.Length}");

        int addressableCount = 0;
        AddressableAssetSettings aas = AddressableAssetSettingsDefaultObject.Settings;
        if (aas != null)
        {
            var entries = new List<AddressableAssetEntry>();
            foreach (AddressableAssetGroup g in aas.groups)
                if (g != null) g.GatherAllAssets(entries, true, true, true);
            foreach (AddressableAssetEntry e in entries)
                if (!string.IsNullOrEmpty(e.AssetPath) && roots.Add(e.AssetPath)) addressableCount++;
        }
        rootNotes.Add($"Addressables 항목 {addressableCount}");

        int settingsCount = 0;
        void AddObj(UnityEngine.Object o)
        {
            if (o == null) return;
            string p = AssetDatabase.GetAssetPath(o);
            if (!string.IsNullOrEmpty(p) && p.StartsWith("Assets/") && roots.Add(p)) settingsCount++;
        }
        foreach (Texture2D t in PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, IconKind.Any)) AddObj(t);
        foreach (Texture2D t in PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Standalone, IconKind.Any)) AddObj(t);
        AddObj(PlayerSettings.defaultCursor);
        if (PlayerSettings.SplashScreen.logos != null)
            foreach (var logo in PlayerSettings.SplashScreen.logos) AddObj(logo.logo);
        AddObj(PlayerSettings.SplashScreen.background);
        foreach (UnityEngine.Object o in PlayerSettings.GetPreloadedAssets()) AddObj(o);
        AddObj(GraphicsSettings.defaultRenderPipeline);
        for (int i = 0; i < QualitySettings.names.Length; i++) AddObj(QualitySettings.GetRenderPipelineAssetAt(i));
        foreach (string name in EditorBuildSettings.GetConfigObjectNames())
            if (EditorBuildSettings.TryGetConfigObject(name, out UnityEngine.Object cfg)) AddObj(cfg);
        AddObj(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("Assets/UniversalRenderPipelineGlobalSettings.asset"));
        rootNotes.Add($"설정 참조 {settingsCount}");

        var used = new HashSet<string>(AssetDatabase.GetDependencies(roots.ToArray(), true));
        used.UnionWith(roots);

        // 에디터 스크립트가 문자열 경로로 쓰는 파일·폴더 (빌드에는 안 들어가지만 도구가 깨질 수 있다)
        var editorPaths = EditorPathLiterals();

        var candidates = AssetDatabase.GetAllAssetPaths()
            .Where(p => p.StartsWith("Assets/") && !AssetDatabase.IsValidFolder(p) && !used.Contains(p))
            .Where(p => !SkipExtensions.Contains(Path.GetExtension(p).ToLowerInvariant()))
            .OrderBy(p => p, StringComparer.Ordinal).ToList();

        // 미사용 에셋끼리의 참조 수 (같이 지워야 하는 묶음 파악용)
        var candidateSet = new HashSet<string>(candidates);
        var referencedBy = candidates.ToDictionary(p => p, _ => 0);
        foreach (string c in candidates)
            foreach (string d in AssetDatabase.GetDependencies(c, false))
                if (d != c && candidateSet.Contains(d)) referencedBy[d]++;

        var sb = new StringBuilder();
        sb.AppendLine("path\tbytes\ttype\tclass\treason\treferenced_by_orphans");
        long total = 0, recommended = 0;
        int nRecommend = 0, nCheck = 0, nHold = 0;
        foreach (string p in candidates)
        {
            long bytes = File.Exists(p) ? new FileInfo(p).Length : 0;
            Type type = AssetDatabase.GetMainAssetTypeAtPath(p);
            Classify(p, type, editorPaths, out string cls, out string reason);
            total += bytes;
            if (cls == "삭제 권장") { recommended += bytes; nRecommend++; }
            else if (cls == "확인 필요") nCheck++;
            else nHold++;
            sb.AppendLine($"{p}\t{bytes}\t{(type != null ? type.Name : "?")}\t{cls}\t{reason}\t{referencedBy[p]}");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(RawPath));
        File.WriteAllText(RawPath, sb.ToString(), new UTF8Encoding(false));

        return $"시작점: {string.Join(", ", rootNotes)} / 빌드 포함 {used.Count}개 / 미사용 {candidates.Count}개 {total / 1048576f:F1}MB"
               + $" (삭제 권장 {nRecommend}개 {recommended / 1048576f:F1}MB, 확인 필요 {nCheck}, 보류 {nHold}) → {RawPath}";
    }

    static bool IsInResourcesFolder(string path) =>
        path.Split('/').Take(path.Count(c => c == '/')).Any(seg => seg == "Resources");

    static void Classify(string p, Type type, List<string> editorPaths, out string cls, out string reason)
    {
        string lower = p.ToLowerInvariant();
        string[] segs = p.Split('/');

        if (lower.Contains("/dotween") || lower.Contains("/demigiant/")) { cls = "보류"; reason = "DOTween (지우거나 옮기지 않음)"; return; }
        if (p.StartsWith("Assets/Contents/11_Localization/")) { cls = "보류"; reason = "11_Localization (보류 폴더)"; return; }
        if (segs.Contains("Editor")) { cls = "보류"; reason = "Editor 폴더 (빌드 제외, 에디터 전용)"; return; }
        if (p.StartsWith("Assets/Plugins/")) { cls = "보류"; reason = "Plugins"; return; }
        if (p.StartsWith("Assets/AddressableAssetsData/")) { cls = "보류"; reason = "Addressables 설정"; return; }
        if (p.StartsWith("Assets/TextMesh Pro/") && !p.StartsWith("Assets/TextMesh Pro/Examples & Extras/"))
        { cls = "보류"; reason = "TMP 기본 에셋"; return; }

        // 05_DataSO로 옮기기 전의 옛 피규어·몬스터 SO (12/14 분석의 FigureItemSO 71·MonsterDataSO 49)
        if (p.StartsWith("Assets/Contents/10_Resources/Data/DiceData/") &&
            (type == typeof(FigureItemSO) || type == typeof(MonsterDataSO)))
        {
            cls = "삭제 권장";
            reason = "10_Resources/DiceData 옛 " + type.Name + ": 빌드·05_DataSO 어디서도 GUID 참조 없음"
                     + (DataSoNames.Contains(Path.GetFileNameWithoutExtension(p).ToLowerInvariant()) ? " (05_DataSO에 같은 이름 있음)" : "");
            return;
        }

        foreach (string e in editorPaths)
        {
            if (p == e) { cls = "보류"; reason = "에디터 도구가 이 파일 경로를 직접 씀"; return; }
        }
        foreach (string e in editorPaths)
        {
            if (p.StartsWith(e.TrimEnd('/') + "/")) { cls = "확인 필요"; reason = $"에디터 도구가 폴더를 읽음({e})"; return; }
        }

        if (p.EndsWith(".unity")) { cls = "확인 필요"; reason = "빌드에 없는 씬 (테스트·홍보용인지 팀 확인)"; return; }
        if (p.StartsWith("Assets/Contents/09_Developers/")) { cls = "확인 필요"; reason = "개인 작업 폴더 (담당자 확인)"; return; }
        if (type == typeof(TextAsset)) { cls = "확인 필요"; reason = "데이터·텍스트 원본 (임포터·문서 원본일 수 있음)"; return; }
        if (type == typeof(Shader) || p.EndsWith(".shadergraph")) { cls = "확인 필요"; reason = "셰이더 (머티리얼 런타임 생성 여부 확인)"; return; }

        cls = "삭제 권장";
        reason = "빌드 씬·Resources·Addressables·설정 어디에서도 참조 없음";
    }

    static HashSet<string> s_dataSoNames;
    static HashSet<string> DataSoNames => s_dataSoNames ??= new HashSet<string>(
        AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/Contents/05_DataSO" })
            .Select(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)).ToLowerInvariant()));

    static List<string> EditorPathLiterals()
    {
        var list = new HashSet<string>();
        var rx = new Regex("\"(Assets/[^\"{}]+)\"");
        foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.Split('/').Contains("Editor") || !path.EndsWith(".cs")) continue;
            if (path.EndsWith("OrphanAssetReport.cs")) continue;
            foreach (Match m in rx.Matches(File.ReadAllText(path))) list.Add(m.Groups[1].Value.TrimEnd('/'));
        }
        return list.OrderBy(s => s.Length).ToList();
    }
}
