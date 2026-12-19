using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// 진행 데이터(이어하기·해금·도감·튜토리얼) 파일 저장소. PlayerPrefs와 같은 형태의 정적 API.
/// PlayerPrefs는 Windows 레지스트리에 저장돼 Steam Auto-Cloud로 동기화할 수 없어서 파일로 옮긴다.
/// 설정값(볼륨·언어·NPC 음성·화면)은 PlayerPrefs에 그대로 둔다.
///
/// 위치: {persistentDataPath}/save/progress.json  (에디터는 save_editor/ — 빌드 세이브와 섞이지 않게)
/// 쓰기: progress.json.tmp에 쓴 뒤 File.Replace로 교체하고, 이전 파일은 progress.json.bak로 남긴다.
/// 읽기: 본 파일이 깨졌으면 .bak에서 읽는다. 둘 다 실패하면 빈 데이터로 시작한다.
/// Set*만 하고 Save()를 부르지 않은 값은 PlayerPrefs와 같게 게임 종료 시(Application.quitting) 저장한다.
/// </summary>
public static class SaveStore
{
    public const string FileName = "progress.json";
    public const string MigratedKey = "__migrated_v1";

    // 마이그레이션을 끝냈다는 표시. 파일 쪽(MigratedKey)과 별도로 PlayerPrefs에도 남겨,
    // progress.json을 지운 뒤 실행하면 옛 PlayerPrefs로 되살아나지 않고 새 게임으로 시작하게 한다.
    const string MigratedPrefsKey = "TrickYacht_SaveMigrated_v1";

    // 옛 PlayerPrefs 진행 데이터 키. 원본은 지우지 않는다(롤백 대비).
    public static readonly string[] MigrationStringKeys =
    {
        "TrickYacht_Save",            // 이어하기 (GameSaveManager)
        "TrickYacht_Save_DevBackup",  // 개발자 키 적용 전 이어하기 백업 (DevKeyService, 에디터·개발 빌드)
        "TrickYacht_CollectionData",  // 도감 (CollectionDataManager)
    };

    public static readonly string[] MigrationIntKeys =
    {
        "unlock",                     // 해금 플래그 (UnlockConditionManager)
        "unlock_progress_PAWN",       // 고유 피규어 B 진행도
        "unlock_progress_BURNTHEAD",
        "unlock_progress_CHRISTINA",
        "unlock_progress_CLOVIS",
        "unlock_progress_COBICO",
        "TrickYacht_TutorialSeen",    // 첫 판 안내 본 여부 (TutorialMode)
    };

    [Serializable] class Entry { public string k; public string v; }
    [Serializable] class FileData { public int version = 1; public List<Entry> entries = new List<Entry>(); }

    static Dictionary<string, string> s_data;
    static bool s_dirty;

    /// <summary>EditMode 테스트 전용. null이면 기본 위치를 쓴다.</summary>
    public static string DirectoryOverrideForTests { get; set; }

    /// <summary>EditMode 테스트 전용. 메모리 캐시를 버려 다음 접근 때 디스크에서 다시 읽게 한다.</summary>
    public static void ReloadForTests()
    {
        s_data = null;
        s_dirty = false;
    }

    public static string Directory => DirectoryOverrideForTests ??
#if UNITY_EDITOR
        Path.Combine(Application.persistentDataPath, "save_editor");
#else
        Path.Combine(Application.persistentDataPath, "save");
#endif

    public static string FilePath => Path.Combine(Directory, FileName);
    static string BackupPath => FilePath + ".bak";
    static string TempPath => FilePath + ".tmp";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        s_data = null;
        s_dirty = false;
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
    }

    static void OnQuitting() => Save();

    // ================= PlayerPrefs 형태 API =================

    public static bool HasKey(string key) => Data.ContainsKey(key);

    public static string GetString(string key, string defaultValue = "") =>
        Data.TryGetValue(key, out string v) ? v : defaultValue;

    public static int GetInt(string key, int defaultValue = 0) =>
        Data.TryGetValue(key, out string v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? i : defaultValue;

    public static float GetFloat(string key, float defaultValue = 0f) =>
        Data.TryGetValue(key, out string v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : defaultValue;

    public static void SetString(string key, string value) => Put(key, value ?? string.Empty);
    public static void SetInt(string key, int value) => Put(key, value.ToString(CultureInfo.InvariantCulture));
    public static void SetFloat(string key, float value) => Put(key, value.ToString("R", CultureInfo.InvariantCulture));

    public static void DeleteKey(string key)
    {
        if (Data.Remove(key)) s_dirty = true;
    }

    /// <summary>진행 데이터를 모두 지우고 바로 저장한다. 마이그레이션 표시는 남긴다.</summary>
    public static void DeleteAll()
    {
        Data.Clear();
        s_data[MigratedKey] = "1";
        s_dirty = true;
        Save();
    }

    /// <summary>바뀐 값이 있으면 즉시 디스크에 쓴다.</summary>
    public static void Save()
    {
        if (s_data == null || !s_dirty) return;
        try
        {
            WriteFile();
            s_dirty = false;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveStore] 저장 실패: {FilePath}\n{e}");
        }
    }

    static void Put(string key, string value)
    {
        if (string.IsNullOrEmpty(key)) return;
        if (Data.TryGetValue(key, out string old) && old == value) return;
        s_data[key] = value;
        s_dirty = true;
    }

    // ================= 파일 입출력 =================

    static Dictionary<string, string> Data
    {
        get
        {
            if (s_data == null) Load();
            return s_data;
        }
    }

    static void Load()
    {
        s_data = new Dictionary<string, string>();
        s_dirty = false;

        bool hasMain = File.Exists(FilePath);
        bool hasBackup = File.Exists(BackupPath);

        if (hasMain && TryRead(FilePath, s_data)) return;

        if (hasBackup && TryRead(BackupPath, s_data))
        {
            Debug.LogWarning($"[SaveStore] {FileName}을 읽지 못해 .bak에서 복구했습니다.");
            if (hasMain) PreserveCorrupt();
            s_dirty = true; // 다음 Save()에서 본 파일을 다시 만든다.
            return;
        }

        if (hasMain || hasBackup)
        {
            PreserveCorrupt();
            Debug.LogError($"[SaveStore] {FileName}과 .bak를 모두 읽지 못했습니다. 빈 진행 데이터로 시작합니다. ({Directory})");
            return;
        }

        MigrateFromPlayerPrefs();
    }

    static bool TryRead(string path, Dictionary<string, string> into)
    {
        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return false;
            FileData file = JsonUtility.FromJson<FileData>(json);
            if (file == null || file.entries == null) return false;

            into.Clear();
            foreach (Entry e in file.entries)
                if (e != null && !string.IsNullOrEmpty(e.k)) into[e.k] = e.v ?? string.Empty;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveStore] 읽기 실패: {path}\n{e.Message}");
            into.Clear();
            return false;
        }
    }

    static void WriteFile()
    {
        System.IO.Directory.CreateDirectory(Directory);

        var file = new FileData();
        var keys = new List<string>(s_data.Keys);
        keys.Sort(StringComparer.Ordinal);
        foreach (string k in keys) file.entries.Add(new Entry { k = k, v = s_data[k] });

        File.WriteAllText(TempPath, JsonUtility.ToJson(file, true));

        if (File.Exists(FilePath))
        {
            try
            {
                // 원자적 교체 + 이전 파일을 .bak로 보관.
                File.Replace(TempPath, FilePath, BackupPath, true);
                return;
            }
            catch (Exception e) when (e is IOException || e is PlatformNotSupportedException || e is UnauthorizedAccessException)
            {
                // File.Replace를 못 쓰는 환경이면 복사 후 교체.
                File.Copy(FilePath, BackupPath, true);
                File.Delete(FilePath);
            }
        }
        File.Move(TempPath, FilePath);
    }

    // 깨진 파일은 덮어쓰지 않고 옆에 남겨 둔다(버그 리포트·수동 복구용).
    static void PreserveCorrupt()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            string dest = FilePath + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            File.Move(FilePath, dest);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SaveStore] 깨진 파일 보관 실패: {e.Message}");
        }
    }

    // ================= 1회 마이그레이션 =================

    static void MigrateFromPlayerPrefs()
    {
        if (PlayerPrefs.GetInt(MigratedPrefsKey, 0) == 1) return;

        int copied = 0;
        foreach (string key in MigrationStringKeys)
        {
            if (!PlayerPrefs.HasKey(key)) continue;
            s_data[key] = PlayerPrefs.GetString(key, string.Empty);
            copied++;
        }
        foreach (string key in MigrationIntKeys)
        {
            if (!PlayerPrefs.HasKey(key)) continue;
            s_data[key] = PlayerPrefs.GetInt(key, 0).ToString(CultureInfo.InvariantCulture);
            copied++;
        }

        s_data[MigratedKey] = "1";
        s_dirty = true;
        Save();

        // 파일에 실제로 쓰였을 때만 표시한다(실패하면 다음 실행에서 다시 시도).
        if (!s_dirty)
        {
            PlayerPrefs.SetInt(MigratedPrefsKey, 1);
            PlayerPrefs.Save();
        }

        if (copied > 0)
            GameLog.Log($"[SaveStore] PlayerPrefs 진행 데이터 {copied}개를 {FilePath}로 옮겼습니다. (원본은 남겨 둠)");
    }
}
