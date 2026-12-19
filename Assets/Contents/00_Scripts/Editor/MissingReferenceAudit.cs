using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 빌드 씬(EditorBuildSettings에서 켜진 씬)과 그 씬이 쓰는 프리팹·ScriptableObject에서
/// Missing Script(사라진 스크립트)와 Missing Reference(지워진 에셋을 가리키는 칸)를 찾는다. 씬은 저장하지 않는다.
/// 메뉴: Tools/Release/Audit Missing References
/// 배치모드: -executeMethod MissingReferenceAudit.Run  (결과: Logs/missing_references.txt, 하나라도 있으면 종료 코드 1)
/// </summary>
public static class MissingReferenceAudit
{
    const string ReportPath = "Logs/missing_references.txt";

    [MenuItem("Tools/Release/Audit Missing References")]
    public static void RunFromMenu()
    {
        int count = Audit(out string report);
        Debug.Log(report);
        EditorUtility.DisplayDialog("Missing Reference Audit", $"문제 {count}건. 자세한 내용: {ReportPath}", "확인");
    }

    public static void Run()
    {
        int count = Audit(out string report);
        Debug.Log(report);
        if (Application.isBatchMode) EditorApplication.Exit(count == 0 ? 0 : 1);
    }

    static int Audit(out string report)
    {
        var sb = new StringBuilder();
        int issues = 0;
        var scenePaths = new List<string>();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (s.enabled) scenePaths.Add(s.path);

        // 1) 씬 안의 오브젝트
        foreach (string path in scenePaths)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int before = issues;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    issues += CheckGameObject(t.gameObject, $"{path} :: {HierarchyPath(t)}", sb);
            sb.AppendLine($"[씬] {path}: {issues - before}건");
        }

        // 2) 씬이 의존하는 프리팹·에셋 (씬 파일 자체는 1에서 봤으므로 뺀다)
        var seen = new HashSet<string>(scenePaths);
        int assetIssuesBefore = issues;
        foreach (string dep in AssetDatabase.GetDependencies(scenePaths.ToArray(), true))
        {
            if (!seen.Add(dep)) continue;
            if (dep.EndsWith(".prefab"))
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(dep);
                if (prefab == null) continue;
                foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                    issues += CheckGameObject(t.gameObject, $"{dep} :: {HierarchyPath(t)}", sb);
            }
            else if (dep.EndsWith(".asset"))
            {
                foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(dep))
                {
                    if (obj == null) { sb.AppendLine($"Missing Script(SO): {dep}"); issues++; continue; }
                    if (obj is ScriptableObject) issues += CheckObject(obj, dep, sb);
                }
            }
        }
        sb.AppendLine($"[의존 프리팹·에셋] {issues - assetIssuesBefore}건");
        sb.AppendLine($"[합계] {issues}건");

        report = "[MissingReferenceAudit]\n" + sb;
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, report, new UTF8Encoding(false));
        return issues;
    }

    static int CheckGameObject(GameObject go, string where, StringBuilder sb)
    {
        int issues = 0;
        int missingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
        if (missingScripts > 0)
        {
            sb.AppendLine($"Missing Script x{missingScripts}: {where}");
            issues += missingScripts;
        }
        foreach (Component c in go.GetComponents<Component>())
            if (c != null) issues += CheckObject(c, $"{where} ({c.GetType().Name})", sb);
        return issues;
    }

    // 값은 비었는데 원래 무언가를 가리키던 칸(instance ID 또는 파일 ID가 남은 칸)이 Missing Reference다.
    static int CheckObject(Object obj, string where, StringBuilder sb)
    {
        int issues = 0;
        var so = new SerializedObject(obj);
        SerializedProperty p = so.GetIterator();
        while (p.NextVisible(true))
        {
            if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
            if (p.objectReferenceValue != null) continue;
            if (p.objectReferenceInstanceIDValue == 0) continue;
            sb.AppendLine($"Missing Reference: {where} . {p.propertyPath}");
            issues++;
        }
        return issues;
    }

    static string HierarchyPath(Transform t)
    {
        string path = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) path = p.name + "/" + path;
        return path;
    }
}
