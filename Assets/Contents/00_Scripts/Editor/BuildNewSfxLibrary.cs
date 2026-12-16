#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

// 새 mp3로 Cue_*.asset을 만들고 Resources/SfxLibrary.asset에 연결한다.
// 이미 있는 에셋은 덮어쓰지 않고 클립·볼륨·피치만 갱신한다.
public static class BuildNewSfxLibrary
{
    const string NewSfxFolder = "Assets/Contents/08_Audio/SFX/New";
    const string CueFolder = NewSfxFolder + "/Cues";
    const string LibraryPath = "Assets/Resources/SfxLibrary.asset";
    const string TemplateCuePath = "Assets/Contents/08_Audio/SFX/Dice/Cue_Chip_Plus.asset";

    [MenuItem("Tools/Audio/Build New SFX Library")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(CueFolder))
            AssetDatabase.CreateFolder(NewSfxFolder, "Cues");

        AudioMixerGroup mixer = null;
        AudioEvent template = AssetDatabase.LoadAssetAtPath<AudioEvent>(TemplateCuePath);
        if (template != null)
            mixer = template.customMixerGroup;

        SfxLibrary library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<SfxLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        Bind(library, mixer, SfxId.Score_Tick, "Cue_Score_Tick",
            new Vector2(0.35f, 0.45f), new Vector2(0.97f, 1.05f),
            "Score_Tick_1", "Score_Tick_2", "Score_Tick_3", "Score_Tick_4");
        Bind(library, mixer, SfxId.Gold_Count_Tick, "Cue_Gold_Count_Tick",
            new Vector2(0.35f, 0.45f), new Vector2(0.97f, 1.05f),
            "Gold_Count_Tick_1", "Gold_Count_Tick_2", "Gold_Count_Tick_3");
        Bind(library, mixer, SfxId.Mult_Pop, "Cue_Mult_Pop",
            new Vector2(0.45f, 0.55f), new Vector2(0.97f, 1.05f),
            "Mult_Pop_1", "Mult_Pop_2", "Mult_Pop_3");
        Bind(library, mixer, SfxId.Stage_Clear, "Cue_Stage_Clear",
            new Vector2(0.6f, 0.6f), new Vector2(1f, 1f),
            "Stage_Clear_1", "Stage_Clear_2", "Stage_Clear_3");

        BindSingle(library, mixer, SfxId.Hand_Confirm, "Cue_Hand_Confirm", 0.6f, "Hand_Confirm");
        BindSingle(library, mixer, SfxId.Hand_Jackpot_Straight, "Cue_Hand_Jackpot_Straight", 0.7f, "Hand_Jackpot_Straight");
        BindSingle(library, mixer, SfxId.Hand_Jackpot_Fullhouse, "Cue_Hand_Jackpot_Fullhouse", 0.7f, "Hand_Jackpot_Fullhouse");
        BindSingle(library, mixer, SfxId.Hand_Jackpot_FourofKind, "Cue_Hand_Jackpot_FourofKind", 0.7f, "Hand_Jackpot_FourofKind");
        BindSingle(library, mixer, SfxId.Hand_Jackpot_Yacht, "Cue_Hand_Jackpot_Yacht", 0.7f, "Hand_Jackpot_Yacht");
        BindSingle(library, mixer, SfxId.Player_Hurt, "Cue_Player_Hurt", 0.6f, "Player_Hurt");
        BindSingle(library, mixer, SfxId.Game_Over, "Cue_Game_Over", 0.6f, "Game_Over");
        BindSingle(library, mixer, SfxId.Shop_Purchase, "Cue_Shop_Purchase", 0.5f, "Shop_Purchase");
        BindSingle(library, mixer, SfxId.Coating_Apply, "Cue_Coating_Apply", 0.5f, "Coating_Apply");
        BindSingle(library, mixer, SfxId.Journey_Step, "Cue_Journey_Step", 0.5f, "Journey_Step");
        BindSingle(library, mixer, SfxId.Dice_Burn_Vanish, "Cue_Dice_Burn_Vanish", 0.35f, "Dice_Burn_Vanish");
        BindSingle(library, mixer, SfxId.Game_Start_Door, "Cue_Game_Start_Door", 0.6f, "Game_Start_Door");
        BindStampApply(library, mixer);
        BindExistingCue(library, SfxId.Journey_Roll,
            "Assets/Contents/08_Audio/SFX/Dice/Cue_Rolling_Dice.asset");
        BindSingle(library, mixer, SfxId.Devil_Curse_Cast,    "Cue_Devil_Curse_Cast",    0.6f,  "Devil_Curse_Cast");
        BindSingle(library, mixer, SfxId.Devil_Curse_Flicker, "Cue_Devil_Curse_Flicker", 0.45f, "Devil_Curse_Flicker");
        BindSingle(library, mixer, SfxId.Devil_Laugh,         "Cue_Devil_Laugh",         0.6f,  "Devil_Laugh");
        BindSingle(library, mixer, SfxId.Devil_Energy_Rise,   "Cue_Devil_Energy_Rise",   0.65f, "Devil_Energy_Rise");
        BindSingle(library, mixer, SfxId.Devil_Eye_Roll,      "Cue_Devil_Eye_Roll",      0.6f,  "Devil_Eye_Roll");
        Bind(library, mixer, SfxId.Bomb_Explode, "Cue_Bomb_Explode", new Vector2(0.55f, 0.65f), new Vector2(0.95f, 1.05f), "Bomb_Explode_1", "Bomb_Explode_2", "Bomb_Explode_3");

        // 몬스터 재질별 피격음
        Vector2 hitVolume = new Vector2(0.50f, 0.60f), hitPitch = new Vector2(0.92f, 1.08f);
        Bind(library, mixer, SfxId.Hit_Flesh,  "Cue_Hit_Flesh",  hitVolume, hitPitch, "Hit_Flesh");
        Bind(library, mixer, SfxId.Hit_Armor,  "Cue_Hit_Armor",  hitVolume, hitPitch, "Hit_Armor");
        Bind(library, mixer, SfxId.Hit_Stone,  "Cue_Hit_Stone",  hitVolume, hitPitch, "Hit_Stone");
        Bind(library, mixer, SfxId.Hit_Soft,   "Cue_Hit_Soft",   hitVolume, hitPitch, "Hit_Soft_1", "Hit_Soft_2");
        Bind(library, mixer, SfxId.Hit_Spirit, "Cue_Hit_Spirit", hitVolume, hitPitch, "Hit_Spirit");

        // 악마주사위 보스전
        Bind(library, mixer, SfxId.Boss_Devour,     "Cue_Boss_Devour",     new Vector2(0.75f, 0.85f), new Vector2(0.97f, 1.03f), "Boss_Devour");
        Bind(library, mixer, SfxId.Boss_CurseBrand, "Cue_Boss_CurseBrand", new Vector2(0.65f, 0.75f), new Vector2(0.97f, 1.03f), "Boss_CurseBrand");
        Bind(library, mixer, SfxId.Boss_Shatter,    "Cue_Boss_Shatter",    new Vector2(0.85f, 0.95f), new Vector2(1.0f, 1.0f),   "Boss_Shatter");

        // 몬스터 계열별 울음소리(등장·사망). 파일: Cry_NN_계열.mp3
        string[] cryClips =
        {
            "Cry_01_Goblin", "Cry_02_Hoof", "Cry_03_Spirit", "Cry_04_Ape", "Cry_05_Titan", "Cry_06_Stone",
            "Cry_07_Bat", "Cry_08_Dragon", "Cry_09_Slime", "Cry_10_Plant", "Cry_11_Undead", "Cry_12_Beast",
            "Cry_13_Reptile", "Cry_14_Bug", "Cry_15_Sea", "Cry_16_Caster", "Cry_17_Circus", "Cry_18_Bird"
        };
        Vector2 cryVolume = new Vector2(0.42f, 0.48f), cryPitch = new Vector2(0.96f, 1.04f);
        for (int i = 0; i < cryClips.Length; i++)
        {
            SfxId cryId = SfxId.Cry_Goblin + i;
            Bind(library, mixer, cryId, "Cue_" + cryId, cryVolume, cryPitch, cryClips[i]);
        }

        // 조우자 효과음(EncounterSfx): 예전 Cue를 그대로 묶는다
        BindExistingCue(library, SfxId.Wood_Impact, "Assets/Contents/08_Audio/SFX/Impact/Cue_Heavy_wood_impact.asset");
        BindExistingCue(library, SfxId.Snack_Use,   "Assets/Contents/08_Audio/SFX/Item/Cue_Coin_UseSnack.asset");

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Build New SFX Library] Cue와 SfxLibrary를 갱신했습니다.");
    }

    [MenuItem("Tools/Audio/Validate New SFX Library")]
    public static void Validate()
    {
        SfxLibrary library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(LibraryPath);
        if (library == null)
        {
            Debug.LogWarning("[Validate New SFX Library] Resources/SfxLibrary.asset이 없습니다.");
            return;
        }

        Debug.Log("[Validate New SFX Library] SfxLibrary.asset 있음");
        foreach (SfxId id in System.Enum.GetValues(typeof(SfxId)))
        {
            AudioEvent audioEvent = library.Get(id);
            if (audioEvent == null)
            {
                Debug.LogWarning("[Validate New SFX Library] 미연결: " + id);
                continue;
            }

            if (!HasClip(audioEvent))
            {
                Debug.LogWarning("[Validate New SFX Library] clips 비어 있음: " + id);
                continue;
            }

            Debug.Log("[Validate New SFX Library] OK: " + id + " → " + audioEvent.name);
        }
    }

    static void BindStampApply(SfxLibrary library, AudioMixerGroup mixer)
    {
        const string stampClip = "Stamp_Apply";
        string stampPath = NewSfxFolder + "/" + stampClip + ".mp3";
        string clipName = stampClip;
        if (AssetDatabase.LoadAssetAtPath<AudioClip>(stampPath) == null)
        {
            clipName = "Coating_Apply";
            Debug.LogWarning("[Build New SFX Library] Stamp_Apply.mp3가 없어 Coating_Apply 클립으로 임시 대체합니다.");
        }
        BindSingle(library, mixer, SfxId.Stamp_Apply, "Cue_Stamp_Apply", 0.6f, clipName);
    }

    static void BindExistingCue(SfxLibrary library, SfxId id, string assetPath)
    {
        AudioEvent cue = AssetDatabase.LoadAssetAtPath<AudioEvent>(assetPath);
        if (cue == null)
        {
            Debug.LogWarning("[Build New SFX Library] 기존 Cue를 찾지 못했습니다: " + assetPath);
            return;
        }
        library.Set(id, cue);
    }

    static bool HasClip(AudioEvent audioEvent)
    {
        if (audioEvent == null || audioEvent.clips == null || audioEvent.clips.Length == 0)
            return false;
        for (int i = 0; i < audioEvent.clips.Length; i++)
        {
            if (audioEvent.clips[i] != null) return true;
        }
        return false;
    }

    static void BindSingle(SfxLibrary library, AudioMixerGroup mixer, SfxId id, string cueName, float volume, string clipName)
    {
        Bind(library, mixer, id, cueName, new Vector2(volume, volume), new Vector2(1f, 1f), clipName);
    }

    static void Bind(SfxLibrary library, AudioMixerGroup mixer, SfxId id, string cueName, Vector2 volume, Vector2 pitch, params string[] clipNames)
    {
        AudioClip[] clips = LoadClips(clipNames);
        string cuePath = CueFolder + "/" + cueName + ".asset";
        AudioEvent cue = AssetDatabase.LoadAssetAtPath<AudioEvent>(cuePath);
        if (cue == null)
        {
            cue = ScriptableObject.CreateInstance<AudioEvent>();
            AssetDatabase.CreateAsset(cue, cuePath);
        }

        SerializedObject so = new SerializedObject(cue);
        SerializedProperty clipsProp = so.FindProperty("clips");
        clipsProp.arraySize = clips.Length;
        for (int i = 0; i < clips.Length; i++)
            clipsProp.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        so.FindProperty("volumeRange").vector2Value = volume;
        so.FindProperty("pitchRange").vector2Value = pitch;
        so.FindProperty("customMixerGroup").objectReferenceValue = mixer;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(cue);

        library.Set(id, cue);
    }

    static AudioClip[] LoadClips(string[] names)
    {
        var clips = new List<AudioClip>(names.Length);
        for (int i = 0; i < names.Length; i++)
        {
            string path = NewSfxFolder + "/" + names[i] + ".mp3";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null)
                clips.Add(clip);
            else
                Debug.LogWarning("[Build New SFX Library] 클립을 찾지 못했습니다: " + path);
        }
        return clips.ToArray();
    }
}
#endif
