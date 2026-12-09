using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 티저 녹화 씬 만들기·검증 도구.
//  Tools/Teaser/Rebuild TeaserScene : MainScene_Map 을 TeaserScene 으로 다시 복제하고 TeaserDirector 를 붙인다(원본은 건드리지 않음).
//  Tools/Teaser/Verify Save Preservation : TeaserScene 을 Play 했다 끈 뒤 세이브 PlayerPrefs 가 그대로인지 비교한다.
// 배치모드: -executeMethod TeaserSceneBuilder.BuildFromCommandLine -quit
//           -executeMethod TeaserSceneBuilder.VerifyFromCommandLine   (-quit 없이. 끝나면 스스로 종료, 실패 시 종료 코드 1)
public static class TeaserSceneBuilder
{
    public const string SourceScene = "Assets/Contents/01_Scenes/MainScene_Map.unity";
    public const string TeaserScene = "Assets/Contents/01_Scenes/TeaserScene.unity";
    const string SequencePath = "Assets/Contents/05_DataSO/Teaser/TeaserSequence_Main.asset";
    const string BgmPath = "Assets/Contents/08_Audio/BGM/Lobby_BGM.mp3";
    const string VfxDir = "Assets/Contents/07_VFX/tricky-yacht-vfx-starter/png/";
    const string RollCuePath = "Assets/Contents/08_Audio/SFX/Dice/Cue_Rolling_Dice.asset";
    const string CoatingDir = "Assets/Contents/10_Resources/Data/DiceData/Cotting";
    const string VoidBiomePath = "Assets/Contents/10_Resources/Data/DiceData/Map/16_Void.asset";
    static readonly string[] BoardNames = { "DiceTable (1)", "ScorePanel" };
    static readonly string[] HudNames = { "CoinPanel", "HeartPanel", "FigureSlotArea", "Setting_BTN", "Book_Button", "Deck_BTN" };

    [MenuItem("Tools/Teaser/Rebuild TeaserScene")]
    static void RebuildMenu()
    {
        if (!EditorUtility.DisplayDialog("TeaserScene 다시 만들기",
                "MainScene_Map 을 TeaserScene 으로 다시 복제합니다.\nTeaserScene 에서 손으로 바꾼 내용은 사라집니다(시퀀스 에셋은 유지).", "다시 만들기", "취소"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void BuildFromCommandLine()
    {
        if (!Build()) EditorApplication.Exit(1);
    }

    public static bool Build()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScene) == null)
        {
            Debug.LogError($"[TeaserBuilder] 원본 씬 없음: {SourceScene}");
            return false;
        }

        TeaserSequenceSO sequence = EnsureSequence();

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TeaserScene) != null) AssetDatabase.DeleteAsset(TeaserScene);
        if (!AssetDatabase.CopyAsset(SourceScene, TeaserScene))
        {
            Debug.LogError("[TeaserBuilder] 씬 복제 실패");
            return false;
        }

        Scene scene = EditorSceneManager.OpenScene(TeaserScene, OpenSceneMode.Single);

        var go = new GameObject("TeaserDirector");
        SceneManager.MoveGameObjectToScene(go, scene);
        var director = go.AddComponent<TeaserDirector>();
        var stage = go.AddComponent<TeaserStage>();
        var rig = go.AddComponent<TeaserDiceRig>();
        var transitions = go.AddComponent<TeaserTransitions>();

        director.sequence = sequence;
        director.stage = stage;
        director.diceRig = rig;
        director.transitions = transitions;
        var voidBiome = AssetDatabase.LoadAssetAtPath<BiomeDataSO>(VoidBiomePath);
        director.bossMonster = voidBiome != null ? voidBiome.bossMonster : null;

        transitions.shockwaveSprite = AssetDatabase.LoadAssetAtPath<Sprite>(VfxDir + "shockwave_ring.png");
        transitions.vortexSheet = AssetDatabase.LoadAssetAtPath<Sprite>(VfxDir + "dark_vortex_8f_384x192.png");
        transitions.glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(VfxDir + "glow_soft.png");
        transitions.titleLogo = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Contents/06_UI/Sprites/Lobby/Title.png");
        transitions.titleLogoGlow = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Contents/06_UI/Sprites/Lobby/Title_Glow.png");

        rig.rollAudio = AssetDatabase.LoadAssetAtPath<AudioEvent>(RollCuePath);
        director.biomeCries = FindBiomeCries();
        director.keepClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Contents/08_Audio/SFX/Dice/Sources/Dice_Keeping.mp3");
        director.chipClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Contents/08_Audio/SFX/Dice/Sources/Chip_Plus.mp3");
        director.shopClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Contents/08_Audio/SFX/Item/Sources/Shop_Reroll.mp3");
        rig.coatingItems = AssetDatabase.FindAssets("t:CoatingItemSO", new[] { CoatingDir })
            .Select(g => AssetDatabase.LoadAssetAtPath<CoatingItemSO>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(c => c != null).ToList();

        stage.hudObjects = FindInScene(scene, HudNames);
        stage.boardObjects = FindInScene(scene, BoardNames);
        stage.monsterHomes = FindMonsterHomes();
        stage.snacks = AssetDatabase.FindAssets("t:SnackItemSO")
            .Select(g => AssetDatabase.LoadAssetAtPath<SnackItemSO>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(s => s != null).ToList();
        rig.specialDice = AssetDatabase.FindAssets("t:DiceItemSO")
            .Select(g => AssetDatabase.LoadAssetAtPath<DiceItemSO>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(d => d != null && d.debuffType == DebuffDiceType.None && !d.isJourneyDice && d.customFaces != null && d.customFaces.Length == 6)
            .ToList();

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Debug.LogError("[TeaserBuilder] 씬 저장 실패");
            return false;
        }

        // 빌드에 섞이지 않게 Build Settings 에서는 뺀다.
        var buildScenes = EditorBuildSettings.scenes.Where(s => s.path != TeaserScene).ToArray();
        if (buildScenes.Length != EditorBuildSettings.scenes.Length) EditorBuildSettings.scenes = buildScenes;

        AssetDatabase.SaveAssets();
        Debug.Log($"[TeaserBuilder] 완료: {TeaserScene} (컷 {sequence.cuts.Count}개, {sequence.TotalBeats}박 ≈ {sequence.TotalBeats * sequence.SecondsPerBeat:0.0}초, " +
                  $"보스={(director.bossMonster != null ? director.bossMonster.name : "없음")}, 코팅 {rig.coatingItems.Count}종, HUD {stage.hudObjects.Count}개, 보드 {stage.boardObjects.Count}개, 특수 주사위 {rig.specialDice.Count}종, 스낵 {stage.snacks.Count}종, 고유 몬스터 {stage.monsterHomes.Count}마리, " +
                  $"효과 재료 {(transitions.shockwaveSprite != null ? 1 : 0) + (transitions.vortexSheet != null ? 1 : 0) + (transitions.glowSprite != null ? 1 : 0)}/3, " +
                  $"굴림음={(rig.rollAudio != null ? "있음" : "없음")}, 울음소리 {director.biomeCries.Count}개, 킵/칩/상점음={(director.keepClip != null)}/{(director.chipClip != null)}/{(director.shopClip != null)}, 로고={(transitions.titleLogo != null ? "있음" : "없음")})");
        return true;
    }

    // 05_DataSO/MonstersSO/NN_바이옴/몬스터.asset 의 폴더 번호를 몬스터의 고유 바이옴으로 본다.
    static List<TeaserStage.MonsterHome> FindMonsterHomes()
    {
        var homes = new List<TeaserStage.MonsterHome>();
        foreach (string guid in AssetDatabase.FindAssets("t:MonsterDataSO", new[] { "Assets/Contents/05_DataSO/MonstersSO" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string folder = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path));
            if (folder == null || folder.Length < 2 || !int.TryParse(folder.Substring(0, 2), out int number)) continue;
            if (!System.Enum.IsDefined(typeof(BiomeType), number)) continue;
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDataSO>(path);
            if (monster != null) homes.Add(new TeaserStage.MonsterHome { monster = monster, home = (BiomeType)number });
        }
        return homes;
    }

    // 08_Audio/SFX/Teaser/Teaser_Cry_NN_바이옴.* 를 바이옴 번호로 연결한다. 파일이 없는 바이옴은 비슷한 소리를 빌려 쓴다.
    static readonly Dictionary<BiomeType, BiomeType> CryFallback = new Dictionary<BiomeType, BiomeType>
    {
        { BiomeType.Swamp, BiomeType.Forest },    // 마녀 웃음 ← 고블린 웃음
        { BiomeType.Beach, BiomeType.Jungle },    // 원숭이 소리
        { BiomeType.Ocean, BiomeType.Desert },    // 낮은 포효
        { BiomeType.Abyss, BiomeType.Temple },    // 낮은 신음
        { BiomeType.Snow, BiomeType.Cave },       // 메아리 비명
        { BiomeType.Grave, BiomeType.Meadow },    // 말 울음
        { BiomeType.Circus, BiomeType.Forest },   // 낄낄 웃음
    };

    static List<TeaserDirector.BiomeCry> FindBiomeCries()
    {
        var found = new Dictionary<BiomeType, AudioClip>();
        foreach (string guid in AssetDatabase.FindAssets("Teaser_Cry_ t:AudioClip", new[] { "Assets/Contents/08_Audio/SFX/Teaser" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(path); // Teaser_Cry_01_Forest
            string[] parts = name.Split('_');
            if (parts.Length < 3 || !int.TryParse(parts[2], out int number) || !System.Enum.IsDefined(typeof(BiomeType), number)) continue;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null) found[(BiomeType)number] = clip;
        }
        var list = new List<TeaserDirector.BiomeCry>();
        foreach (BiomeType b in System.Enum.GetValues(typeof(BiomeType)))
        {
            AudioClip clip = null;
            if (!found.TryGetValue(b, out clip) && CryFallback.TryGetValue(b, out var alt)) found.TryGetValue(alt, out clip);
            if (clip != null) list.Add(new TeaserDirector.BiomeCry { biome = b, clip = clip });
        }
        return list;
    }

    static TeaserSequenceSO EnsureSequence()
    {
        var seq = AssetDatabase.LoadAssetAtPath<TeaserSequenceSO>(SequencePath);
        if (seq == null)
        {
            string dir = System.IO.Path.GetDirectoryName(SequencePath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Contents/05_DataSO", "Teaser");
            seq = ScriptableObject.CreateInstance<TeaserSequenceSO>();
            seq.FillDefault();
            AssetDatabase.CreateAsset(seq, SequencePath);
        }
        else if (seq.defaultVersion < TeaserSequenceSO.CurrentDefaultVersion)
        {
            seq.FillDefault(); // 기본 타임라인이 바뀌었으면 새 기본값으로 다시 채운다
            Debug.Log("[TeaserBuilder] 시퀀스를 새 기본 타임라인으로 다시 채웠습니다.");
        }
        if (seq.teaserBGM == null) seq.teaserBGM = AssetDatabase.LoadAssetAtPath<AudioClip>(BgmPath);
        EditorUtility.SetDirty(seq);
        AssetDatabase.SaveAssets();
        return seq;
    }

    static List<GameObject> FindInScene(Scene scene, string[] names)
    {
        var found = new List<GameObject>();
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (names.Contains(t.name) && !found.Contains(t.gameObject)) found.Add(t.gameObject);
        return found;
    }

    // ───────────────────────── 세이브 보존 검증 ─────────────────────────

    const string VerifyPhaseKey = "TeaserVerify.Phase";      // 0 없음, 1 Play 대기, 2 Play 중
    const string VerifyBeforeKey = "TeaserVerify.Before";
    const string VerifyStartKey = "TeaserVerify.Start";
    const string VerifyErrorsKey = "TeaserVerify.Errors";
    const string VerifyBatchKey = "TeaserVerify.Batch";
    const string VerifySecondsKey = "TeaserVerify.Seconds";

    [MenuItem("Tools/Teaser/Verify Save Preservation")]
    static void VerifyMenu() => BeginVerify(false, 8f);

    public static void VerifyFromCommandLine() => BeginVerify(true, 70f);

    static void BeginVerify(bool batch, float seconds)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TeaserScene) == null)
        {
            Debug.LogError("[TeaserVerify] TeaserScene 이 없습니다. Tools/Teaser/Rebuild TeaserScene 을 먼저 실행하세요.");
            if (batch) EditorApplication.Exit(1);
            return;
        }
        SessionState.SetString(VerifyBeforeKey, Snapshot());
        SessionState.SetInt(VerifyErrorsKey, 0);
        SessionState.SetBool(VerifyBatchKey, batch);
        SessionState.SetFloat(VerifySecondsKey, seconds);
        SessionState.SetInt(VerifyPhaseKey, 1);
        EditorSceneManager.OpenScene(TeaserScene, OpenSceneMode.Single);
        Debug.Log($"[TeaserVerify] TeaserScene 을 {seconds:0}초 동안 Play 합니다.");
        Hook();
        EditorApplication.EnterPlaymode();
    }

    static string Snapshot()
    {
        return string.Join("\n", TeaserDirector.DefaultBackupKeys().Distinct().Select(k => k + "=" + TeaserDirector.DescribePref(k)));
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        if (SessionState.GetInt(VerifyPhaseKey, 0) == 0) return;
        EditorApplication.update -= VerifyUpdate;
        EditorApplication.update += VerifyUpdate;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        Application.logMessageReceived -= OnLog;
        Application.logMessageReceived += OnLog;
    }

    static void OnLog(string message, string stack, LogType type)
    {
        if (SessionState.GetInt(VerifyPhaseKey, 0) != 2) return;
        if (type == LogType.Exception || type == LogType.Error)
            SessionState.SetInt(VerifyErrorsKey, SessionState.GetInt(VerifyErrorsKey, 0) + 1);
    }

    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetInt(VerifyPhaseKey, 0) == 1)
        {
            SessionState.SetInt(VerifyPhaseKey, 2);
            SessionState.SetFloat(VerifyStartKey, (float)EditorApplication.timeSinceStartup);
        }
        else if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(VerifyPhaseKey, 0) == 2)
        {
            FinishVerify();
        }
    }

    static void VerifyUpdate()
    {
        if (SessionState.GetInt(VerifyPhaseKey, 0) != 2 || !EditorApplication.isPlaying) return;
        float started = SessionState.GetFloat(VerifyStartKey, 0f);
        if (EditorApplication.timeSinceStartup - started < SessionState.GetFloat(VerifySecondsKey, 8f)) return;
        EditorApplication.ExitPlaymode();
    }

    static void FinishVerify()
    {
        SessionState.SetInt(VerifyPhaseKey, 0);
        EditorApplication.update -= VerifyUpdate;
        bool batch = SessionState.GetBool(VerifyBatchKey, false);
        string before = SessionState.GetString(VerifyBeforeKey, "");
        string after = Snapshot();
        int errors = SessionState.GetInt(VerifyErrorsKey, 0);

        var beforeLines = before.Split('\n');
        var afterLines = after.Split('\n');
        var diffs = new List<string>();
        for (int i = 0; i < Mathf.Max(beforeLines.Length, afterLines.Length); i++)
        {
            string b = i < beforeLines.Length ? beforeLines[i] : "", a = i < afterLines.Length ? afterLines[i] : "";
            if (b != a) diffs.Add($"{Key(b, a)} 바뀜");
        }

        bool ok = diffs.Count == 0;
        if (ok) Debug.Log($"[TeaserVerify] 통과: 세이브 키 {afterLines.Length}개 모두 Play 전과 같음. Play 중 에러/예외 {errors}건.");
        else Debug.LogError($"[TeaserVerify] 실패: {string.Join(", ", diffs)}");
        if (batch) EditorApplication.Exit(ok ? 0 : 1);
    }

    static string Key(string b, string a)
    {
        string line = !string.IsNullOrEmpty(b) ? b : a;
        int eq = line.IndexOf('=');
        return eq > 0 ? line.Substring(0, eq) : line;
    }
}
