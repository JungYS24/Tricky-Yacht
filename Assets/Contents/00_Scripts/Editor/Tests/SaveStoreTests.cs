using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

// 진행 데이터 파일 저장소(SaveStore): 저장·복구·마이그레이션.
// 임시 폴더를 쓰고, 건드린 에디터 PlayerPrefs 키는 테스트 뒤에 원래대로 돌려 놓는다.
public class SaveStoreTests
{
    const string MigratedPrefsKey = "TrickYacht_SaveMigrated_v1";

    string dir;
    readonly Dictionary<string, (bool has, string s, int i)> prefsBackup = new Dictionary<string, (bool, string, int)>();

    string MainPath => Path.Combine(dir, SaveStore.FileName);
    string BakPath => MainPath + ".bak";

    [SetUp]
    public void SetUp()
    {
        dir = Path.Combine(Path.GetTempPath(), "TrickyYacht_SaveStoreTests_" + System.Guid.NewGuid().ToString("N"));
        SaveStore.DirectoryOverrideForTests = dir;
        SaveStore.ReloadForTests();

        prefsBackup.Clear();
        BackupPref(MigratedPrefsKey, false);
        foreach (string k in SaveStore.MigrationStringKeys) BackupPref(k, true);
        foreach (string k in SaveStore.MigrationIntKeys) BackupPref(k, false);
    }

    [TearDown]
    public void TearDown()
    {
        SaveStore.ReloadForTests();
        SaveStore.DirectoryOverrideForTests = null;
        SaveStore.ReloadForTests();
        if (Directory.Exists(dir)) Directory.Delete(dir, true);

        foreach (var kv in prefsBackup)
        {
            PlayerPrefs.DeleteKey(kv.Key);
            if (!kv.Value.has) continue;
            if (kv.Value.s != null) PlayerPrefs.SetString(kv.Key, kv.Value.s);
            else PlayerPrefs.SetInt(kv.Key, kv.Value.i);
        }
        PlayerPrefs.Save();
    }

    void BackupPref(string key, bool isString)
    {
        bool has = PlayerPrefs.HasKey(key);
        prefsBackup[key] = (has, isString && has ? PlayerPrefs.GetString(key) : null, !isString && has ? PlayerPrefs.GetInt(key) : 0);
    }

    // 마이그레이션 없이 시작하도록 표시해 둔다.
    void SkipMigration()
    {
        PlayerPrefs.SetInt(MigratedPrefsKey, 1);
    }

    [Test]
    public void SaveAndReload_KeepsValues()
    {
        SkipMigration();
        SaveStore.SetString("s", "{\"a\":1}");
        SaveStore.SetInt("i", 42);
        SaveStore.SetFloat("f", 0.1f);
        SaveStore.Save();

        SaveStore.ReloadForTests();
        Assert.AreEqual("{\"a\":1}", SaveStore.GetString("s"));
        Assert.AreEqual(42, SaveStore.GetInt("i"));
        Assert.AreEqual(0.1f, SaveStore.GetFloat("f"));
        Assert.IsTrue(SaveStore.HasKey("i"));

        SaveStore.DeleteKey("i");
        SaveStore.Save();
        SaveStore.ReloadForTests();
        Assert.IsFalse(SaveStore.HasKey("i"));
        Assert.AreEqual(7, SaveStore.GetInt("i", 7));
    }

    [Test]
    public void SecondSave_LeavesPreviousAsBak_NoTmp()
    {
        SkipMigration();
        SaveStore.SetInt("v", 1);
        SaveStore.Save();
        SaveStore.SetInt("v", 2);
        SaveStore.Save();

        Assert.IsTrue(File.Exists(MainPath));
        Assert.IsTrue(File.Exists(BakPath));
        Assert.IsFalse(File.Exists(MainPath + ".tmp"));
        StringAssert.Contains("\"1\"", File.ReadAllText(BakPath));
        StringAssert.Contains("\"2\"", File.ReadAllText(MainPath));
    }

    [Test]
    public void CorruptMain_RecoversFromBak()
    {
        SkipMigration();
        SaveStore.SetInt("v", 1);
        SaveStore.Save();
        SaveStore.SetInt("v", 2);
        SaveStore.Save();
        File.WriteAllText(MainPath, "{ broken");

        SaveStore.ReloadForTests();
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        Assert.AreEqual(1, SaveStore.GetInt("v"));

        SaveStore.Save(); // 본 파일을 다시 만든다.
        Assert.IsTrue(File.Exists(MainPath));
        Assert.AreEqual(1, Directory.GetFiles(dir, SaveStore.FileName + ".corrupt-*").Length);
    }

    [Test]
    public void MainDeleted_BakOnly_Recovers()
    {
        SkipMigration();
        SaveStore.SetInt("v", 1);
        SaveStore.Save();
        SaveStore.SetInt("v", 2);
        SaveStore.Save();
        File.Delete(MainPath);

        SaveStore.ReloadForTests();
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        Assert.AreEqual(1, SaveStore.GetInt("v"));
    }

    [Test]
    public void BothCorrupt_StartsEmpty()
    {
        SkipMigration();
        Directory.CreateDirectory(dir);
        File.WriteAllText(MainPath, "x");
        File.WriteAllText(BakPath, "y");

        SaveStore.ReloadForTests();
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        Assert.IsFalse(SaveStore.HasKey("v"));
    }

    [Test]
    public void Migration_CopiesProgressKeys_KeepsPlayerPrefs_RunsOnce()
    {
        PlayerPrefs.DeleteKey(MigratedPrefsKey);
        PlayerPrefs.SetString("TrickYacht_Save", "{\"stage\":3}");
        PlayerPrefs.SetString("TrickYacht_CollectionData", "Fig_Ball:2,");
        PlayerPrefs.SetInt("unlock", 5);
        PlayerPrefs.SetInt("unlock_progress_PAWN", 321);
        PlayerPrefs.SetInt("TrickYacht_TutorialSeen", 1);

        SaveStore.ReloadForTests();
        Assert.AreEqual("{\"stage\":3}", SaveStore.GetString("TrickYacht_Save"));
        Assert.AreEqual("Fig_Ball:2,", SaveStore.GetString("TrickYacht_CollectionData"));
        Assert.AreEqual(5, SaveStore.GetInt("unlock"));
        Assert.AreEqual(321, SaveStore.GetInt("unlock_progress_PAWN"));
        Assert.AreEqual(1, SaveStore.GetInt("TrickYacht_TutorialSeen"));
        Assert.AreEqual(1, SaveStore.GetInt(SaveStore.MigratedKey));
        Assert.IsTrue(File.Exists(MainPath));

        // 원본 PlayerPrefs는 남는다.
        Assert.AreEqual("{\"stage\":3}", PlayerPrefs.GetString("TrickYacht_Save"));
        Assert.AreEqual(1, PlayerPrefs.GetInt(MigratedPrefsKey));

        // 파일을 지우면 옛 PlayerPrefs로 되살아나지 않고 새로 시작한다.
        File.Delete(MainPath);
        if (File.Exists(BakPath)) File.Delete(BakPath);
        SaveStore.ReloadForTests();
        Assert.IsFalse(SaveStore.HasKey("TrickYacht_Save"));
        Assert.AreEqual(0, SaveStore.GetInt("unlock"));
    }

    [Test]
    public void DeleteAll_ClearsProgress_KeepsMigratedFlag()
    {
        SkipMigration();
        SaveStore.SetString("TrickYacht_Save", "x");
        SaveStore.Save();
        SaveStore.DeleteAll();

        SaveStore.ReloadForTests();
        Assert.IsFalse(SaveStore.HasKey("TrickYacht_Save"));
        Assert.AreEqual(1, SaveStore.GetInt(SaveStore.MigratedKey));
    }
}
