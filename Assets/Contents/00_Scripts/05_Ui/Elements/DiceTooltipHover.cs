using UnityEngine;
using UnityEngine.EventSystems;

// 테이블 위 주사위에 붙어 마우스가 올라오면 DiceInfoTooltip을 띄우고, 나가면 내린다.
// 굴리는 중·움직이는 중이거나 다른 창이 열려 있으면 띄우지 않는다. 킵한 주사위도 똑같이 위로 띄운다.
// Dice.Awake에서 붙인다(마우스 흔들림 UiHoverIdleJuice와 같은 방식). 킵하면 꺼지는 흔들림과 달리 이건 항상 켜 둔다.
[DisallowMultipleComponent]
public class DiceTooltipHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    Dice die;
    bool hovered;

    void Awake()
    {
        die = GetComponent<Dice>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        DiceInfoTooltip.Hide(die);
    }

    void LateUpdate()
    {
        if (!hovered) return;
        if (Blocked())
        {
            DiceInfoTooltip.Hide(die);
            return;
        }
        DiceInfoTooltip.Show(die); // 처음이면 내용을 만들고, 이미 떠 있으면 주사위를 따라 위치만 맞춘다
    }

    void OnDisable()
    {
        hovered = false;
        DiceInfoTooltip.Hide(die);
    }

    // 주사위 클릭을 막는 조건(Dice.OnPointerDown)과 같은 창들 + 위성·스탬프 선택 창
    bool Blocked()
    {
        if (die == null || die.myData == null) return true;
        if (die.IsRollAnimating || die.IsMoving) return true;
        if (ShopManager.IsShopOpen || FigureDetailPanel.IsPanelOpen || DebuffDetailPanel.IsPanelOpen || LootSelectionPanel.IsPanelOpen
            || DeckUI.IsPanelOpen || CoatingSelectionPanel.IsPanelOpen || SatelliteSelectionPanel.IsPanelOpen || StampSelectionPanel.IsPanelOpen
            || UIManager.IsSettingsOpen)
            return true;

        DiceManager manager = DiceManager.Instance;
        if (manager != null)
        {
            if (manager.ui != null && manager.ui.shopChoicePanel != null && manager.ui.shopChoicePanel.activeInHierarchy) return true;
            if (manager.biomeSelectionPanel != null && manager.biomeSelectionPanel.panelRoot != null && manager.biomeSelectionPanel.panelRoot.activeInHierarchy) return true;
        }
        return false;
    }
}
