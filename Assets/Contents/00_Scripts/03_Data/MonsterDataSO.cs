using UnityEngine;

//보스 능력을 정의하는 Enum 추가 (앞으로 다른 능력도 여기에 추가하면 됨)
public enum BossAbilityType
{
    None,       // 일반 몬스터 또는 능력 없음
    FakeDice,   // 가짜 주사위 변이 능력
    DevilDice   // 최종보스 악마주사위 (DevilDiceBoss)
}

// 몬스터가 공격당할 때 내는 재질별 피격음 종류
public enum MonsterHitSound
{
    Flesh,  // 살·짐승
    Armor,  // 갑옷·금속·해골
    Stone,  // 돌·골렘·석상·껍질
    Soft,   // 식물·버섯·슬라임
    Spirit  // 유령·정령
}

// 몬스터가 등장·사망할 때 내는 계열별 울음소리. 값은 뒤에만 추가한다(에셋에 숫자로 저장됨).
public enum MonsterCry
{
    None,     // 울음소리 없음(악마주사위 등 전용 연출이 있는 몬스터)
    Goblin,   // 고블린·소인족
    Hoof,     // 말·발굽 짐승
    Spirit,   // 유령·영혼·사원
    Ape,      // 원숭이·영장류
    Titan,    // 거대 괴수
    Stone,    // 석상·골렘·갑옷
    Bat,      // 박쥐·날짐승
    Dragon,   // 드래곤·화염
    Slime,    // 슬라임·젤리
    Plant,    // 버섯·식물
    Undead,   // 해골·언데드
    Beast,    // 맹수·개과
    Reptile,  // 뱀·파충류·거북
    Bug,      // 벌레·갑각류·미믹
    Sea,      // 바다생물
    Caster,   // 주술사·인간형
    Circus,   // 광대·서커스
    Bird      // 작은 새
}

[CreateAssetMenu(fileName = "NewMonsterData", menuName = "ScriptableObjects/MonsterData")]


public class MonsterDataSO : ScriptableObject
{
    [Header("Monster Base Info")]
    public string monsterID;
    public string monsterName = "몬스터 이름";
    [TextArea(2, 5)] public string description;

    [Header("Visual Resources")]
    public Sprite monsterSprite;
    public RuntimeAnimatorController animatorController;

    [Header("Boss BGM (보스 전용, 비우면 바이옴 BGM 유지)")]
    public AudioClip bossBGM;
    public AudioClip bossPhase2BGM;

    [Header("Monster Stats")]
    public MonsterGrade monsterGrade = MonsterGrade.Normal;
    public int maxHp;
    public int baseAtk;
    public float evasionRate;

    [Header("Hit Sound (공격당할 때 재질별 피격음)")]
    public MonsterHitSound hitSound = MonsterHitSound.Flesh;

    [Header("Cry (등장·사망 때 계열별 울음소리)")]
    public MonsterCry cry = MonsterCry.None;

    [Header("Rewards & Drops")]
    public int dropGold;
    [Range(0f, 1f)] public float dropRate = 0.5f;

    public FigureItemSO dropFigureData;

    // dropFigureData 와 함께 균등 확률로 뽑히는 추가 드롭 후보 (JSON extraDropFigureIds)
    public FigureItemSO[] extraDropFigures = new FigureItemSO[0];

    // 보스 능력 변수 추가
    [Header("Boss Ability (보스 전용 능력)")]
    public BossAbilityType bossAbility = BossAbilityType.None;
}