using System.Collections.Generic;
using UnityEngine;

// 티저 컷 종류. 컷 하나가 화면에 무엇을 보여 줄지 정한다.
public enum TeaserCutKind
{
    Black,          // 검은 화면(정적·숨 고르기)
    Biome,          // 바이옴 배경 교체 + 천천히 줌인
    MonsterIntro,   // 바이옴 배경 + 몬스터 등장(스케일 팝)
    DiceRoll,       // 주사위 굴림 → 지정 눈 정지
    CoatingBurst,   // 코팅 주사위 등장 + 코팅 VFX + 코팅 효과음
    Satellite,      // 위성이 붙은 주사위 공전
    HandHit,        // 족보 VFX + 몬스터 피격 + 흔들림(+슬로)
    Encounter,      // 조우자 미리보기(대사 1줄, 선택지 버튼 잠금)
    Shop,           // 상점 패널(상인 지정)
    Rest,           // 휴식 패널
    Title,          // 카피 문구(엔딩 카드는 편집 툴에서 넣는 것을 권장)
    WhiteOut,       // 하얀 화면으로 덮기
    BossSilhouette, // 보스 실루엣(검은 몸 + 붉은 눈) — 스포일러 최소화
    FigureWall,     // 여러 피규어 아이콘이 하나둘 나타나 점점 빨라지며 화면을 가득 채움
    Montage,        // 피날레: 후보 풀에서 바이옴/몬스터/주사위/조우자/상점·휴식을 빠르게 교차
}

// 컷이 시작될 때 덮는 전환 효과
public enum TeaserTransition
{
    None,
    Flash,      // 흰 플래시 1~2프레임
    ZoomPunch,  // 카메라 줌 펀치
    FlashZoom,  // 플래시 + 줌 펀치(같은 구간 안 기본값)
    Wipe,       // 사선 와이프(구간이 바뀔 때)
    Shockwave,  // 충격파 링 확대
    Vortex,     // 소용돌이 시트 재생
    BlackFrame, // 검은 1프레임 + 흔들림(피날레)
}

[System.Serializable]
public class TeaserCut
{
    [Tooltip("인스펙터·디버그 표시용 이름")]
    public string label;
    [Tooltip("숫자 키(1~9)로 점프할 구간 번호. 0이면 앞 컷과 같은 구간")]
    public int section;
    public TeaserCutKind kind = TeaserCutKind.Biome;
    [Tooltip("컷 길이(박). 실제 초 = 박 × 60 / BPM ÷ tempoScale")]
    public float beats = 2f;
    public TeaserTransition transitionIn = TeaserTransition.FlashZoom;
    [Tooltip("0보다 크면 검은 화면에서 이 박 수에 걸쳐 서서히 밝아지며 시작")]
    public float fadeInBeats;

    [Header("무대")]
    public BiomeType biome = BiomeType.Forest;
    [Tooltip("비우면 바이옴의 일반 몬스터 중에서 고른다(보스 제외)")]
    public MonsterDataSO monster;
    [Tooltip("monster 가 비었을 때 엘리트 등급을 우선 고른다")]
    public bool elite;
    [Tooltip("Biome 컷: 그 바이옴의 몬스터들을 한 줄로 함께 세운다(보스 제외)")]
    public bool showMonsters = true;

    [Header("주사위")]
    [Range(1, 5)] public int diceCount = 5;
    [Tooltip("멈출 눈(1~6). 비거나 짧으면 6")]
    public int[] diceFaces = { 6, 6, 6, 6, 6 };
    [Tooltip("주사위별 코팅. 비거나 짧으면 일반")]
    public DiceType[] diceCoatings = new DiceType[0];
    [Tooltip("가운데 주사위에 붙일 위성")]
    public List<SatelliteType> satellites = new List<SatelliteType>();
    public HandRank handRank = HandRank.Yacht;
    [Tooltip("공격 컷: 주사위 종류·코팅·위성·도장을 매번 무작위로 섞는다(끄면 diceCoatings/satellites 그대로)")]
    public bool randomDice = true;
    [Tooltip("공격 컷: 굴림 → 아래에서 위로 하나씩 킵 → 5개 킵되면 공격. 끄면 바로 공격")]
    public bool keepSequence = true;

    [Header("조우자 / 상점")]
    public EncounterType encounter = EncounterType.Clown;
    [Tooltip("데블 다이스 거래 종류(0~2). 다른 조우자는 무시")]
    public int variant;
    [Tooltip("조우자를 검은 실루엣으로 보여 준다")]
    public bool silhouette;
    public ShopManager.MapMerchant merchant = ShopManager.MapMerchant.Nyaon;

    [Header("연출")]
    [Tooltip("컷 시작 시 화면 흔들림 세기(0이면 없음)")]
    public float shake;
    [Tooltip("1보다 작으면 컷 시작 시 슬로모션(Time.timeScale)")]
    [Range(0.05f, 1f)] public float slowScale = 1f;
    [Tooltip("슬로모션 유지 시간(실제 초)")]
    public float slowSeconds;
    [Tooltip("컷 동안 카메라 줌 배율(1 = 그대로, 0.92 = 8% 줌인)")]
    public float zoomTo = 1f;
    [Tooltip("Title 컷 문구")]
    public string caption;

    [Header("몽타주(kind = Montage)")]
    [Tooltip("첫 하위 컷 길이(박)")]
    public float montageStartBeats = 1f;
    [Tooltip("마지막 하위 컷 길이(박). 작을수록 끝으로 갈수록 빨라진다")]
    public float montageEndBeats = 0.5f;

    public TeaserCut Clone()
    {
        var c = (TeaserCut)MemberwiseClone();
        c.diceFaces = (int[])diceFaces?.Clone();
        c.diceCoatings = (DiceType[])diceCoatings?.Clone();
        c.satellites = satellites != null ? new List<SatelliteType>(satellites) : new List<SatelliteType>();
        return c;
    }

    public int FaceAt(int i) => diceFaces != null && i < diceFaces.Length ? Mathf.Clamp(diceFaces[i], 1, 6) : 6;
    public DiceType CoatingAt(int i) => diceCoatings != null && i < diceCoatings.Length ? diceCoatings[i] : DiceType.Normal;
}
