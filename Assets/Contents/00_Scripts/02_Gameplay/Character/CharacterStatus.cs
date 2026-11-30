using System.Collections.Generic;

public class CharacterStatus
{
    // 캐릭터 선택에서 확정한 새 게임의 시작 정보.
    public static CharacterStatus Selected { get; set; }

    public string CharacterName { get; private set; }

    // 캐릭터 ID(에셋 이름 CHAR_PAWN → PAWN). 지도 말 아이콘 키(Icon_Map_Player_{Id}) 등에 쓴다. 모르면 빈 문자열.
    public string Id { get; private set; }

    public int HP { get; private set; }

    public int Gold { get; private set; }

    public DiceItemSO Dice { get; private set; }

    public FigureItemSO Figure { get; private set; }

    public IReadOnlyList<DiceItemSO> StartingDeckSlots { get; }

    public CharacterStatus(string name, int initialHP, int initialGold, DiceItemSO dice, FigureItemSO figure,
        IReadOnlyList<DiceItemSO> startingDeckSlots = null, string id = null)
    {
        CharacterName = name;
        Id = id ?? string.Empty;
        HP            = initialHP;
        Gold          = initialGold;
        Dice          = dice;
        Figure        = figure;
        StartingDeckSlots = startingDeckSlots;
    }
}
