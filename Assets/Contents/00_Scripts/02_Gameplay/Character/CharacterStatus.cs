using System.Collections.Generic;

public class CharacterStatus
{
    // 캐릭터 선택에서 확정한 새 게임의 시작 정보.
    public static CharacterStatus Selected { get; set; }

    public string CharacterName { get; private set; }

    public int HP { get; private set; }

    public int Gold { get; private set; }

    public DiceItemSO Dice { get; private set; }

    public FigureItemSO Figure { get; private set; }

    public IReadOnlyList<DiceItemSO> StartingDeckSlots { get; }

    public CharacterStatus(string name, int initialHP, int initialGold, DiceItemSO dice, FigureItemSO figure,
        IReadOnlyList<DiceItemSO> startingDeckSlots = null)
    {
        CharacterName = name;
        HP            = initialHP;
        Gold          = initialGold;
        Dice          = dice;
        Figure        = figure;
        StartingDeckSlots = startingDeckSlots;
    }
}
