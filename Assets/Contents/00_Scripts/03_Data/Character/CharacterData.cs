using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "CharacterData", menuName = "Playable/Character")]
public class CharacterData : ScriptableObject
{
    [Header("캐릭터 데이터")]
    [SerializeField] private string characterName;

    [SerializeField] private int initialHP;

    [SerializeField] private int initialGold = 100;

    [SerializeField] private Sprite characterSprite;

    [SerializeField] private UnlockFlag unlockCondition;
    [SerializeField] private UnlockFlag figure2UnlockCondition;

    [Header("전용 데이터")]
    [SerializeField] private DiceItemSO dedicateDice;
    [SerializeField] private DiceItemSO[] startingDeckSlots;

    [FormerlySerializedAs("dedicateFigure")]
    [SerializeField] private FigureItemSO dedicateFigure1;
    [SerializeField] private FigureItemSO dedicateFigure2;

    [Header("선택창 표시")]
    [SerializeField] private Sprite portrait;

    [SerializeField, TextArea] private string description;

    public string CharacterName => characterName;

    public int InitialHP => initialHP;

    public int InitialGold => initialGold;

    public Sprite CharacterSprite => characterSprite;

    public bool IsUnlocked => UnlockConditionManager.IsUnlocked(unlockCondition);
    // 비워 두면(None) UnlockConditionManager의 캐릭터별 기본 규칙(FigureB_{CHAR})을 쓴다.
    public UnlockFlag Figure2UnlockCondition => figure2UnlockCondition != UnlockFlag.None
        ? figure2UnlockCondition
        : UnlockConditionManager.GetFigureBFlag(this);

    public bool IsFigure2Unlocked => UnlockConditionManager.IsUnlocked(Figure2UnlockCondition);

    public DiceItemSO DedicateDiceData => dedicateDice;

    public IReadOnlyList<DiceItemSO> StartingDeckSlots => startingDeckSlots;

    [System.Obsolete(nameof(DedicateFigureDatas) + "를 사용하십시오.", false)]
    public FigureItemSO DedicateFigureData => dedicateFigure1;

    public FigureItemSO[] DedicateFigureDatas => new[] { dedicateFigure1, dedicateFigure2 };

    public Sprite Portrait => portrait;

    public string Description => description;
}
