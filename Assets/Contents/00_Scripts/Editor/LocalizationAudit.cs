using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// 다국어 최종 QA. 모든 String Table Collection × ko/en/ja/zh-Hans 를 검사한다. 에셋은 바꾸지 않는다.
///  1) 빈 값  2) {0}·{name} 인자 불일치(ko 기준), 중괄호 짝  3) 폰트 글리프 누락
/// 글리프: 기본 TMP 폰트(TMP Settings)에서 시작해 폰트별 Fallback → 전역 Fallback 순서로 찾는다.
///         정적 폰트는 글자 표, 동적 폰트는 원본 폰트 파일(FontEngine)로 확인한다(아틀라스에 글자를 추가하지 않음).
/// 메뉴: Tools/Release/Localization Audit
/// 배치모드: -executeMethod LocalizationAudit.Run  → Docs/Release/Localization_Audit.md (+ 누락 글자 txt)
/// </summary>
public static class LocalizationAudit
{
    static readonly string[] Locales = { "ko", "en", "ja", "zh-Hans" };
    const string ReferenceLocale = "ko";
    const string OutDir = "Docs/Release";
    const string ReportPath = OutDir + "/Localization_Audit.md";

    static readonly Regex Placeholder = new Regex(@"\{([^{}:,]+)[^{}]*\}");
    static readonly Regex RichTag = new Regex(@"<[^<>]+>");

    [MenuItem("Tools/Release/Localization Audit")]
    public static void RunFromMenu()
    {
        string summary = Audit();
        EditorUtility.DisplayDialog("Localization Audit", summary + $"\n\n{ReportPath}", "확인");
    }

    public static void Run()
    {
        Debug.Log("[LocalizationAudit] " + Audit());
    }

    class Issue { public string table, key, locale, detail; }

    static string Audit()
    {
        var empty = new List<Issue>();
        var args = new List<Issue>();
        var chars = Locales.ToDictionary(l => l, _ => new SortedSet<int>());
        var charSamples = new Dictionary<(string, int), string>(); // (locale, 글자) → 처음 나온 키
        int entryCount = 0;
        var tableNames = new List<string>();

        foreach (StringTableCollection collection in LocalizationEditorSettings.GetStringTableCollections()
                     .OrderBy(c => c.TableCollectionName))
        {
            string tableName = collection.TableCollectionName;
            tableNames.Add(tableName);
            foreach (var shared in collection.SharedData.Entries)
            {
                entryCount++;
                var values = new Dictionary<string, string>();
                foreach (string locale in Locales)
                {
                    var table = collection.GetTable(locale) as UnityEngine.Localization.Tables.StringTable;
                    string value = table != null ? table.GetEntry(shared.Id)?.Value : null;
                    values[locale] = value;
                    if (table == null)
                    {
                        empty.Add(new Issue { table = tableName, key = shared.Key, locale = locale, detail = "로케일 테이블 없음" });
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        empty.Add(new Issue { table = tableName, key = shared.Key, locale = locale, detail = "빈 값" });
                        continue;
                    }

                    string braceProblem = CheckBraces(value);
                    if (braceProblem != null)
                        args.Add(new Issue { table = tableName, key = shared.Key, locale = locale, detail = braceProblem });

                    foreach (int cp in VisibleCodePoints(value))
                    {
                        if (chars[locale].Add(cp)) charSamples[(locale, cp)] = $"{tableName}/{shared.Key}";
                    }
                }

                if (string.IsNullOrWhiteSpace(values[ReferenceLocale])) continue;
                var reference = Placeholders(values[ReferenceLocale]);
                foreach (string locale in Locales)
                {
                    if (locale == ReferenceLocale || string.IsNullOrWhiteSpace(values[locale])) continue;
                    var other = Placeholders(values[locale]);
                    if (reference.SetEquals(other)) continue;
                    args.Add(new Issue
                    {
                        table = tableName, key = shared.Key, locale = locale,
                        detail = $"인자 불일치: ko {{{string.Join("}{", reference)}}} / {locale} {{{string.Join("}{", other)}}}"
                    });
                }
            }
        }

        // 글리프
        List<TMP_FontAsset> chain = BuildFallbackChain(out string chainText);
        var coverage = new Dictionary<TMP_FontAsset, HashSet<int>>();
        var allChars = new SortedSet<int>(chars.Values.SelectMany(s => s));
        foreach (TMP_FontAsset font in chain) coverage[font] = Covered(font, allChars);

        var missing = Locales.ToDictionary(l => l, _ => new List<int>());
        var servedBy = Locales.ToDictionary(l => l, _ => new Dictionary<string, int>());
        var notInPrimary = Locales.ToDictionary(l => l, _ => new List<int>()); // 기본 폰트에 없어 Fallback으로 그리는 글자
        foreach (string locale in Locales)
        {
            // 중국어는 런타임(CjkFontFallbackOrder)과 같게 SC를 JP보다 먼저 찾는다.
            List<TMP_FontAsset> order = locale.StartsWith("zh") ? ChineseFirst(chain) : chain;
            foreach (int cp in chars[locale])
            {
                TMP_FontAsset first = order.FirstOrDefault(f => coverage[f].Contains(cp));
                if (first == null) { missing[locale].Add(cp); continue; }
                if (first != chain[0]) notInPrimary[locale].Add(cp);
                servedBy[locale].TryGetValue(first.name, out int n);
                servedBy[locale][first.name] = n + 1;
            }
        }

        // 보고서
        Directory.CreateDirectory(OutDir);
        foreach (string locale in Locales)
        {
            string txtPath = $"{OutDir}/Localization_MissingGlyphs_{locale}.txt";
            if (missing[locale].Count == 0) { if (File.Exists(txtPath)) File.Delete(txtPath); continue; }
            File.WriteAllText(txtPath, string.Concat(missing[locale].Select(char.ConvertFromUtf32)), new UTF8Encoding(false));
        }

        var md = new StringBuilder();
        md.AppendLine("# 다국어 최종 QA 결과 (LocalizationAudit)");
        md.AppendLine();
        md.AppendLine($"- 생성: {System.DateTime.Now:yyyy-MM-dd HH:mm} · `Tools/Release/Localization Audit` / `-executeMethod LocalizationAudit.Run`");
        md.AppendLine($"- 테이블 {tableNames.Count}개 ({string.Join(", ", tableNames)}), 키 {entryCount}개 × 로케일 {Locales.Length}개");
        md.AppendLine($"- 글리프 검사 순서: {chainText}");
        md.AppendLine();
        md.AppendLine("| 항목 | 결과 |");
        md.AppendLine("|---|---|");
        md.AppendLine($"| 빈 값 | {empty.Count} |");
        md.AppendLine($"| 인자 불일치·중괄호 오류 | {args.Count} |");
        foreach (string locale in Locales)
            md.AppendLine($"| 누락 글리프 ({locale}) | {missing[locale].Count} / 사용 글자 {chars[locale].Count} |");
        md.AppendLine();

        AppendIssues(md, "빈 값", empty);
        AppendIssues(md, "인자 불일치·중괄호 오류", args);

        md.AppendLine("## 누락 글리프");
        md.AppendLine();
        bool anyMissing = false;
        foreach (string locale in Locales)
        {
            if (missing[locale].Count == 0) continue;
            anyMissing = true;
            md.AppendLine($"### {locale} ({missing[locale].Count}자) — `Localization_MissingGlyphs_{locale}.txt`");
            md.AppendLine();
            md.AppendLine("| 글자 | 코드 | 처음 나온 키 |");
            md.AppendLine("|---|---|---|");
            foreach (int cp in missing[locale].Take(200))
                md.AppendLine($"| {Escape(char.ConvertFromUtf32(cp))} | U+{cp:X4} | {charSamples[(locale, cp)]} |");
            if (missing[locale].Count > 200) md.AppendLine($"| … | | 외 {missing[locale].Count - 200}자 |");
            md.AppendLine();
        }
        if (!anyMissing) md.AppendLine("없음.").AppendLine();

        md.AppendLine("## 로케일별로 글자를 그리는 폰트 (처음 찾은 폰트 기준, 참고)");
        md.AppendLine();
        md.AppendLine("중국어(zh-*)는 런타임 CjkFontFallbackOrder와 같게 SC를 JP보다 먼저 찾은 결과다. 기본 폰트(KR)에 있는 한자는 그래도 KR 자형으로 그려진다.");
        md.AppendLine();
        md.AppendLine("| 로케일 | 폰트별 글자 수 |");
        md.AppendLine("|---|---|");
        foreach (string locale in Locales)
            md.AppendLine($"| {locale} | {string.Join(", ", servedBy[locale].OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}"))} |");
        md.AppendLine();

        md.AppendLine($"### 기본 폰트({chain[0].name})에 없어 Fallback으로 그리는 글자 (ko·en)");
        md.AppendLine();
        foreach (string locale in new[] { "ko", "en" })
        {
            string list = string.Join(" ", notInPrimary[locale].Select(cp => $"`{Escape(char.ConvertFromUtf32(cp))}`(U+{cp:X4}, {charSamples[(locale, cp)]})"));
            md.AppendLine($"- {locale}: {(list.Length > 0 ? list : "없음")}");
        }
        md.AppendLine();

        AppendPerFontCoverage(md, chars, allChars);

        File.WriteAllText(ReportPath, md.ToString(), new UTF8Encoding(false));

        return $"빈 값 {empty.Count}, 인자 불일치 {args.Count}, 누락 글리프 "
               + string.Join(", ", Locales.Select(l => $"{l} {missing[l].Count}"));
    }

    // 빌드 씬이 쓰는 TMP 폰트마다(자기 → 자기 Fallback → 전역 Fallback) 로케일별 누락 글자 수.
    // 숫자 전용 폰트처럼 일부 글자에만 쓰는 폰트는 누락이 많아도 문제가 아닐 수 있다.
    static void AppendPerFontCoverage(StringBuilder md, Dictionary<string, SortedSet<int>> chars, SortedSet<int> allChars)
    {
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var fonts = AssetDatabase.GetDependencies(scenes, true)
            .Select(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>)
            .Where(f => f != null).Distinct().OrderBy(f => f.name).ToList();

        var coverageCache = new Dictionary<TMP_FontAsset, HashSet<int>>();
        HashSet<int> Cov(TMP_FontAsset f)
        {
            if (!coverageCache.TryGetValue(f, out var c)) coverageCache[f] = c = Covered(f, allChars);
            return c;
        }

        md.AppendLine("## 빌드 씬이 쓰는 TMP 폰트별 누락 글자 수 (참고)");
        md.AppendLine();
        md.AppendLine("각 폰트에서 시작했을 때(자기 → 자기 Fallback → TMP Settings 전역 Fallback) 그릴 수 없는 글자 수. 숫자·로고 전용 폰트는 많아도 괜찮다. 본문 글자를 쓰는 폰트에서 0이 아니면 확인이 필요하다.");
        md.AppendLine();
        md.AppendLine("| 폰트 | 방식 | Fallback | " + string.Join(" | ", Locales) + " |");
        md.AppendLine("|---|---|---|" + string.Concat(Locales.Select(_ => "---|")));
        foreach (TMP_FontAsset font in fonts)
        {
            var chain = new List<TMP_FontAsset>();
            void Add(TMP_FontAsset f)
            {
                if (f == null || chain.Contains(f)) return;
                chain.Add(f);
                if (f.fallbackFontAssetTable != null) foreach (var x in f.fallbackFontAssetTable) Add(x);
            }
            Add(font);
            if (TMP_Settings.fallbackFontAssets != null) foreach (var x in TMP_Settings.fallbackFontAssets) Add(x);
            var union = new HashSet<int>();
            foreach (var f in chain) union.UnionWith(Cov(f));
            string mode = font.atlasPopulationMode == AtlasPopulationMode.Static ? "정적" : "동적";
            string fb = string.Join(", ", chain.Skip(1).Select(f => f.name));
            md.AppendLine($"| {font.name} | {mode} | {fb} | " + string.Join(" | ", Locales.Select(l => chars[l].Count(cp => !union.Contains(cp)).ToString())) + " |");
        }
        md.AppendLine();
    }

    static void AppendIssues(StringBuilder md, string title, List<Issue> issues)
    {
        md.AppendLine($"## {title}");
        md.AppendLine();
        if (issues.Count == 0) { md.AppendLine("없음.").AppendLine(); return; }
        md.AppendLine("| 테이블 | 키 | 로케일 | 내용 |");
        md.AppendLine("|---|---|---|---|");
        foreach (Issue i in issues) md.AppendLine($"| {i.table} | {i.key} | {i.locale} | {Escape(i.detail)} |");
        md.AppendLine();
    }

    static string Escape(string s) => s.Replace("|", "\\|").Replace("\n", " ").Replace("`", "\\`");

    static HashSet<string> Placeholders(string value)
    {
        var set = new HashSet<string>();
        foreach (Match m in Placeholder.Matches(value)) set.Add(m.Groups[1].Value.Trim());
        return set;
    }

    static string CheckBraces(string value)
    {
        int depth = 0;
        foreach (char c in value)
        {
            if (c == '{') depth++;
            else if (c == '}' && --depth < 0) return "중괄호 짝 오류: 여는 괄호 없는 '}'";
        }
        return depth != 0 ? "중괄호 짝 오류: 닫히지 않은 '{'" : null;
    }

    // 리치 텍스트 태그와 {인자}를 뺀, 화면에 실제로 그려질 글자.
    static IEnumerable<int> VisibleCodePoints(string value)
    {
        string text = Placeholder.Replace(RichTag.Replace(value, string.Empty), string.Empty);
        for (int i = 0; i < text.Length; i++)
        {
            int cp;
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                cp = char.ConvertToUtf32(text[i], text[i + 1]);
                i++;
            }
            else cp = text[i];

            if (cp < 0x20 || cp == 0x7F) continue;                       // 제어 문자
            if (cp == 0x200B || cp == 0x200C || cp == 0x200D || cp == 0xFEFF) continue; // 폭 없는 문자
            UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(char.ConvertFromUtf32(cp), 0);
            if (cat == UnicodeCategory.SpaceSeparator) continue;            // 공백류는 TMP가 따로 처리
            yield return cp;
        }
    }

    // 기본 폰트 → 그 폰트의 Fallback(깊이 우선) → TMP Settings 전역 Fallback.
    static List<TMP_FontAsset> BuildFallbackChain(out string description)
    {
        var chain = new List<TMP_FontAsset>();
        void Add(TMP_FontAsset font)
        {
            if (font == null || chain.Contains(font)) return;
            chain.Add(font);
            if (font.fallbackFontAssetTable != null)
                foreach (TMP_FontAsset f in font.fallbackFontAssetTable) Add(f);
        }

        Add(TMP_Settings.defaultFontAsset);
        if (TMP_Settings.fallbackFontAssets != null)
            foreach (TMP_FontAsset f in TMP_Settings.fallbackFontAssets) Add(f);

        description = string.Join(" → ", chain.Select(f =>
            $"{f.name}({(f.atlasPopulationMode == AtlasPopulationMode.Static ? "정적" : "동적")})"));
        return chain;
    }

    static List<TMP_FontAsset> ChineseFirst(List<TMP_FontAsset> chain)
    {
        var list = new List<TMP_FontAsset>(chain);
        int jp = list.FindIndex(f => f.name.StartsWith("NotoSansJP"));
        int sc = list.FindIndex(f => f.name.StartsWith("NotoSansSC"));
        if (jp >= 0 && sc > jp) (list[jp], list[sc]) = (list[sc], list[jp]);
        return list;
    }

    static HashSet<int> Covered(TMP_FontAsset font, IEnumerable<int> wanted)
    {
        var covered = new HashSet<int>();
        var table = new HashSet<uint>(font.characterTable.Select(c => c.unicode));
        bool dynamic = font.atlasPopulationMode != AtlasPopulationMode.Static && font.sourceFontFile != null;
        bool faceLoaded = dynamic && FontEngine.LoadFontFace(font.sourceFontFile, 90) == FontEngineError.Success;

        foreach (int cp in wanted)
        {
            if (table.Contains((uint)cp)) { covered.Add(cp); continue; }
            if (faceLoaded && FontEngine.TryGetGlyphIndex((uint)cp, out uint index) && index != 0) covered.Add(cp);
        }
        return covered;
    }
}
