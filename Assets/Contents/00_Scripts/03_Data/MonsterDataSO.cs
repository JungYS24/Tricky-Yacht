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