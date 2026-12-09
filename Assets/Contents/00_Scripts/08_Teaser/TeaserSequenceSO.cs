using System.Collections.Generic;
using UnityEngine;

// 티저 한 편(컷 목록 + 박자 + BGM). 30초/60초 등 버전별로 에셋을 여러 개 만들어 TeaserDirector 에 갈아끼운다.
[CreateAssetMenu(fileName = "TeaserSequence", menuName = "ScriptableObjects/Teaser Sequence")]
public class TeaserSequenceSO : ScriptableObject
{
    [Header("박자")]
    [Tooltip("모든 컷 길이가 '박 수 × 60 / bpm' 으로 계산된다")]
    public float bpm = 117.5f;

    [Header("BGM")]
    [Tooltip("티저 전체를 덮는 단일 BGM. 바이옴 BGM 전환은 TeaserMode 에서 꺼진다")]
    public AudioClip teaserBGM;
    [Tooltip("BGM 재생 시작 위치(초). Lobby_BGM 1:52 = 112")]
    public float bgmStartTime = 112f;
    [Tooltip("bgmStartTime 에서 첫 박까지의 거리(초). 파형에서 다시 잡아 미세 조정")]
    public float bgmFirstBeatOffset = 0f;
    [Tooltip("마지막 컷이 끝나기 전 BGM 페이드아웃 시간(초)")]
    public float bgmFadeOutSeconds = 0.5f;
    [Range(0f, 1f)] public float bgmVolume = 1f;

    [Header("컷")]
    public List<TeaserCut> cuts = new List<TeaserCut>();

    [Header("몽타주 후보")]
    public List<BiomeType> montageBiomes = new List<BiomeType>();
    public List<EncounterType> montageEncounters = new List<EncounterType>();
    [Tooltip("피날레 섞기 시드. 같은 값이면 같은 영상이 다시 나온다")]
    public int randomSeed = 20261209;

    [Header("스포일러")]
    [Tooltip("켜면 몽타주 후보에 보스·공허(Void) 바이옴을 넣는다")]
    public bool includeSpoilers;

    public float SecondsPerBeat => 60f / Mathf.Max(1f, bpm);

    public float TotalBeats
    {
        get
        {
            float sum = 0f;
            foreach (var c in cuts) if (c != null) sum += Mathf.Max(0f, c.beats);
            return sum;
        }
    }

    [ContextMenu("기본 타임라인으로 다시 채우기 (Lobby_BGM 1:52~2:40)")]
    void ResetToDefault()
    {
        FillDefault();
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    // 기본 타임라인 버전. 바뀌면 TeaserSceneBuilder 가 기존 에셋을 새 기본값으로 다시 채운다.
    public const int CurrentDefaultVersion = 4;
    [HideInInspector] public int defaultVersion;

    // 기본 타임라인(111.5박 ≈ 56.9초, 117.5 BPM, Lobby_BGM 1:52~2:49). 마지막 10박은 로고 엔딩 + BGM 페이드아웃.
    public void FillDefault()
    {
        defaultVersion = CurrentDefaultVersion;
        bpm = 117.5f;
        bgmStartTime = 112f;
        bgmFirstBeatOffset = 0f;
        bgmFadeOutSeconds = 10f * 60f / bpm; // 로고 엔딩(10박) 동안 BGM 이 잦아든다
        cuts = new List<TeaserCut>();

        // 1. 브레이크(32박): 검은 화면에서 숲이 서서히 밝아지며 시작 → 바이옴 15종을 그 바이옴 몬스터들과 함께
        BiomeType[] biomes = { BiomeType.Forest, BiomeType.Meadow, BiomeType.Temple, BiomeType.Jungle, BiomeType.Desert,
                               BiomeType.Ruins, BiomeType.Cave, BiomeType.Volcano, BiomeType.Swamp, BiomeType.Beach,
                               BiomeType.Ocean, BiomeType.Abyss, BiomeType.Snow, BiomeType.Grave, BiomeType.Circus };
        for (int i = 0; i < biomes.Length; i++)
        {
            bool first = i == 0;
            var b = Add(first ? 1 : 0, "바이옴 " + biomes[i], TeaserCutKind.Biome, first ? 4f : 2f,
                        first ? TeaserTransition.None : TeaserTransition.FlashZoom);
            b.biome = biomes[i];
            b.showMonsters = true;
            b.zoomTo = 0.95f;
            if (first) b.fadeInBeats = 4f;
        }

        // 2~4. 드롭: 전투 3회. 굴림 → 아래에서 위로 하나씩 킵 → 5개 킵되면 공격. 주사위는 매번 무작위로 다채롭게.
        AddFight(2, BiomeType.Forest, false, HandRank.Triple, new[] { 4, 4, 4, 2, 6 }, 0.35f, 1f, 0f);
        AddFight(3, BiomeType.Volcano, true, HandRank.Straight, new[] { 2, 3, 4, 5, 6 }, 0.45f, 1f, 0f);
        AddFight(4, BiomeType.Circus, true, HandRank.Yacht, new[] { 6, 6, 6, 6, 6 }, 0.65f, 0.3f, 0.6f);

        // 5. 조우자: 광대 실루엣(밝은 후광) → 퍼레이드 (14박)
        var clown = Add(5, "광대 실루엣", TeaserCutKind.Encounter, 2f, TeaserTransition.Vortex);
        clown.encounter = EncounterType.Clown; clown.silhouette = true;
        EncounterType[] parade = { EncounterType.Clown, EncounterType.AbyssDealer, EncounterType.BlindFortuneTeller,
                                   EncounterType.MadHatter, EncounterType.DevilDice, EncounterType.Alchemist };
        for (int i = 0; i < parade.Length; i++)
        {
            var e = Add(0, "조우자 " + parade[i], TeaserCutKind.Encounter, 2f, i == 0 ? TeaserTransition.Flash : TeaserTransition.FlashZoom);
            e.encounter = parade[i];
        }

        // 6. 상점 냐옹 → 로난 → 오펠 → 휴식 (8박)
        ShopManager.MapMerchant[] merchants = { ShopManager.MapMerchant.Nyaon, ShopManager.MapMerchant.Ronan, ShopManager.MapMerchant.Opel };
        for (int i = 0; i < merchants.Length; i++)
        {
            var s = Add(i == 0 ? 6 : 0, "상점 " + merchants[i], TeaserCutKind.Shop, 2f, i == 0 ? TeaserTransition.Wipe : TeaserTransition.FlashZoom);
            s.merchant = merchants[i];
        }
        Add(0, "휴식 모닥불", TeaserCutKind.Rest, 2f, TeaserTransition.FlashZoom);

        // 7. 피규어 벽: 여러 피규어 아이콘이 하나둘 나타나다 점점 빨라져 화면을 가득 채움 (8박)
        Add(7, "피규어 벽", TeaserCutKind.FigureWall, 8f, TeaserTransition.Wipe);

        // 8. 피날레 몽타주: 1박 → 0.5박으로 가속 (12박)
        var montage = Add(8, "피날레 몽타주", TeaserCutKind.Montage, 12f, TeaserTransition.Shockwave);
        montage.montageStartBeats = 1f; montage.montageEndBeats = 0.5f; montage.shake = 0.15f;

        // 9. 야추 최종 히트 → 화이트아웃 → 보스 실루엣 → 서서히 암전 + 타이틀 로고 페이드 인/아웃 (13.5박)
        var fin = Add(9, "최종 야추", TeaserCutKind.HandHit, 1.5f, TeaserTransition.BlackFrame);
        fin.biome = BiomeType.Circus; fin.handRank = HandRank.Yacht; fin.diceFaces = new[] { 6, 6, 6, 6, 6 }; fin.shake = 0.8f;
        Add(0, "화이트아웃", TeaserCutKind.WhiteOut, 1f, TeaserTransition.None);
        Add(0, "보스 실루엣", TeaserCutKind.BossSilhouette, 1f, TeaserTransition.None);
        Add(0, "타이틀 로고", TeaserCutKind.Title, 10f, TeaserTransition.None); // caption 이 비면 로고 엔딩

        montageBiomes = new List<BiomeType>
        {
            BiomeType.Forest, BiomeType.Meadow, BiomeType.Temple, BiomeType.Jungle, BiomeType.Desert, BiomeType.Ruins,
            BiomeType.Cave, BiomeType.Volcano, BiomeType.Swamp, BiomeType.Beach, BiomeType.Ocean, BiomeType.Abyss,
            BiomeType.Snow, BiomeType.Grave, BiomeType.Circus,
        };
        montageEncounters = new List<EncounterType>
        {
            EncounterType.Clown, EncounterType.AbyssDealer, EncounterType.BlindFortuneTeller, EncounterType.Poacher,
            EncounterType.Alchemist, EncounterType.MadHatter, EncounterType.RustyCaptain, EncounterType.DevilDice,
        };
    }

    // 몬스터 등장(2박) + 공격(6박)
    void AddFight(int section, BiomeType biome, bool elite, HandRank rank, int[] faces, float shake, float slowScale, float slowSeconds)
    {
        var m = Add(section, biome + (elite ? " 엘리트" : " 몬스터"), TeaserCutKind.MonsterIntro, 2f, section == 2 ? TeaserTransition.Shockwave : TeaserTransition.Wipe);
        m.biome = biome; m.elite = elite; m.shake = 0.3f;
        var h = Add(0, biome + " " + rank, TeaserCutKind.HandHit, 6f, TeaserTransition.FlashZoom);
        h.biome = biome; h.elite = elite; h.handRank = rank; h.diceFaces = faces;
        h.shake = shake; h.slowScale = slowScale; h.slowSeconds = slowSeconds;
    }

    TeaserCut Add(int section, string label, TeaserCutKind kind, float beats, TeaserTransition transition)
    {
        var cut = new TeaserCut { section = section, label = label, kind = kind, beats = beats, transitionIn = transition };
        cuts.Add(cut);
        return cut;
    }
}
