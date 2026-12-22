using UnityEngine;
using UnityEngine.EventSystems;

// 덱 화면의 주사위 칸에만 붙인다(DeckUI). 같은 칸 프리팹을 쓰는 코팅·도장 선택창에는 붙지 않는다.
// 스크롤로 끌었을 때는 EventSystem이 클릭을 보내지 않으므로 끌기와 겹치지 않는다.
public class DeckSlotInfoClick : MonoBehaviour, IPointerClickHandler
{
    DeckSlot slot;

    void Awake()
    {
        slot = GetComponent<DeckSlot>();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (slot == null || slot.CurrentData == null) return;
        DeckDiceInfoPopup.Show(slot.CurrentData, slot.diceIcon);
    }
}
