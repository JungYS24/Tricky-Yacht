using System.Collections.Generic;
using UnityEngine;

// 개발자 키(madhatter) 보스전 입장 모드의 고정 프리셋. 값만 담고 동작은 없다.
// 에셋 참조가 깨지지 않도록 이 데이터 클래스는 ENABLE_DEV_KEY로 감싸지 않는다(기능 코드는 DevKey* 클래스에서 감싼다).
// 에셋: Assets/Resources/DevBossPreset.asset
[CreateAssetMenu(fileName = "DevBossPreset", menuName = "DevKey/Boss Preset")]
public class DevBossPreset : ScriptableObject
{
    public const string ResourcePath = "DevBossPreset";

    [Header("캐릭터 / 바이옴")]
    public CharacterData character;
    public BiomeType biome = BiomeType.Void;
    [Tooltip("실제 진행에서 비차원이 나오는 바이옴 단계(Map_Table Biome_Count_To_Void). 몬스터 배율이 실제와 같아진다")]
    public int biomeIndex = 5;
    [Tooltip("지도 생성 고정 시드. 같은 시드면 같은 지도·같은 보스 직전 칸")]
    public int mapSeed = 20261129;
    [Tooltip("지도 표(Map_Table.json). 로비에는 DiceManager가 없어 프리셋이 직접 들고 있는다")]
    public TextAsset mapTable;

    [Header("체력 (0이면 원래 값)")]
    [Tooltip("개발자 런의 플레이어 최대·현재 체력. 0이면 캐릭터 기본 체력")]
    public int playerHP = 500;
    [Tooltip("악마주사위 1페이즈 체력. 0이면 원래 체력")]
    public int bossHP = 2000;
    [Tooltip("악마주사위 2페이즈(타락한 악마주사위) 체력. 0이면 1페이즈 체력 × BalanceConfig.devilPhase2HpMultiplier")]
    public int bossPhase2HP = 500;

    [Header("자원")]
    public int gold = 500;
    [Tooltip("스낵 칸 순서대로 넣는다(칸 수 4)")]
    public List<SnackItemSO> snacks = new List<SnackItemSO>();

    [Header("주사위 덱 (표시 순서 = 덱 순서). 여정 주사위는 게임 규칙대로 따로 붙는다")]
    public List<DevDiceEntry> dice = new List<DevDiceEntry>();
    [Tooltip("여정 주사위 에셋. 비워 두면 코드 기본형")]
    public DiceItemSO journeyDie;

    [Header("피규어 (고정 ID 배열, 순서 = 슬롯 표시 순서)")]
    public List<string> figureIds = new List<string>();
}

[System.Serializable]
public class DevDiceEntry
{
    [Tooltip("비워 두면 기본 주사위(1~6)")]
    public DiceItemSO source;
    [Tooltip("비워 두면 코팅 없음")]
    public CoatingItemSO coating;
    public List<SatelliteType> satellites = new List<SatelliteType>();
    public StampType stamp = StampType.None;
    [Tooltip("사람이 읽는 의도 메모")]
    public string note;
}
