using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class SatelliteSelectionPanel : MonoBehaviour
{
    public static bool IsPanelOpen { get; private set; } = false;

    public GameObject panelRoot;
    public Transform slotParent;
    public GameObject diceSlotPrefab;

    private SatelliteType pendingSatelliteType;
    private List<GameObject> activeSlots = new List<GameObject>();
    private DiceManager diceManager;
    private DiceChoiceWindow window;

    public void OpenSelection(DiceManager dm, SatelliteType type)
    {
        IsPanelOpen = true;
        diceManager = dm;
        pendingSatelliteType = type;

        List<DiceData1> validOptions = GetValidOptions();

        if (validOptions.Count == 0)
        {
            //필터링된 주사위가 없다면 돈을 돌려주거나 토스트 메시지 출력
            GameLog.Log("위성을 달 수 있는 주사위가 덱에 없습니다! (전부 4개이거나 이미 동일 위성 장착중)");
            if (ToastPopupController.Instance != null)
                ToastPopupController.Instance.ShowToast(LocalizationManager.GetSys("SYS_NO_EQUIPPABLE_DICE", "장착 가능한 주사위가 없습니다."));
            ClosePanel();
            return;
        }

        // 유효한 옵션 중 랜덤 5개 추출
        ShuffleList(validOptions);
        int maxShowCount = Mathf.Min(5, validOptions.Count);
        List<DiceData1> finalOptions = validOptions.GetRange(0, maxShowCount);

        panelRoot.SetActive(true);
        window = DiceChoiceWindow.Attach(panelRoot.transform as RectTransform);
        if (window != null)
        {
            // 덱 주사위 카드 + 리롤(지금 보이는 주사위를 빼고 위성을 달 수 있는 다른 주사위로 다시 보여 준다)
            window.Open(DiceChoiceWindow.SatelliteHeader(dm.shopManager, type), finalOptions, diceSlotPrefab, (dice, slot) => OnDiceSelected(dice),
                dm.shopManager, GetValidOptions);
        }
        else ShowOptions(finalOptions);
    }

    // 전체 덱에서 조건에 맞는 주사위만 고릅니다.
    private List<DiceData1> GetValidOptions()
    {
        List<DiceData1> validOptions = new List<DiceData1>();

        foreach (var dice in diceManager.masterDeck)
        {
            //위성이 4개 미만이어야 함
            //이미 같은 종류의 위성이 없어야 함 (중복 방지)
            if (dice.activeSatellites.Count < 4 && !dice.activeSatellites.Contains(pendingSatelliteType))
            {
                validOptions.Add(dice);
            }
        }
        return validOptions;
    }

    private void ShowOptions(List<DiceData1> options)
    {
        ClearSlots();

        foreach (var dice in options)
        {
            GameObject slotGo = Instantiate(diceSlotPrefab, slotParent);
            activeSlots.Add(slotGo);

            Button btn = slotGo.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.AddListener(() => OnDiceSelected(dice));
            }

            DeckSlot deckSlot = slotGo.GetComponent<DeckSlot>();
            if (deckSlot != null)
            {
                deckSlot.SetDice(dice, false);
            }
        }
    }

    private void OnDiceSelected(DiceData1 selectedDice)
    {
        selectedDice.activeSatellites.Add(pendingSatelliteType);
        Sfx.Play(SfxId.Coating_Apply);
        GameLog.Log($"{selectedDice.diceName}에 {pendingSatelliteType} 위성 장착! (현재 위성 갯수: {selectedDice.activeSatellites.Count})");

        ClosePanel();

        // 아이템 장착 직후 데미지 표기 갱신
        diceManager.ForceUpdateUI();
    }

    public System.Action onClosed;

    public void ClosePanel()
    {
        IsPanelOpen = false;
        if (panelRoot != null) panelRoot.SetActive(false);
        ClearSlots();
        System.Action callback = onClosed;
        onClosed = null;
        callback?.Invoke();
    }

    private void ClearSlots()
    {
        foreach (var slot in activeSlots) Destroy(slot);
        activeSlots.Clear();
        if (window != null) window.Clear();
    }

    private void ShuffleList<T>(List<T> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            int rnd = Random.Range(i, list.Count);
            T temp = list[i];
            list[i] = list[rnd];
            list[rnd] = temp;
        }
    }
}