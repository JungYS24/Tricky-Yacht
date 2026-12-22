using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;

public class DeckUI : MonoBehaviour
{
    public static bool IsPanelOpen { get; private set; } = false;

    public DiceManager diceManager;
    public GameObject deckPanel;

    [Header("인벤토리 UI 설정")]
    public Transform slotParent;
    public GameObject deckSlotPrefab;

    [Header("버튼 설정")]
    public Button closeButton;
    public Button sortButton;

    private readonly List<DeckSlot> slotList = new List<DeckSlot>();
    private DeckPanelSkin skin;
    private bool isInitialized;
    private int lastToggleFrame = -1;

    private void Awake()
    {
        if (closeButton != null) closeButton.onClick.AddListener(CloseDeckPanel);
        if (sortButton != null) sortButton.onClick.AddListener(SortDeck);

        // 버튼으로 연 직후 첫 활성화라면 닫지 않는다.
        if (lastToggleFrame != Time.frameCount)
            ForceClosed();
    }

    private void OnEnable()
    {
        DiceManager.OnDeckUpdateNeeded += RefreshDeckVisuals;
        AlignPanelWithOpenState();
    }

    private void OnDisable()
    {
        DiceManager.OnDeckUpdateNeeded -= RefreshDeckVisuals;
        DeckDiceInfoPopup.Close();
    }

    private void EnsureSlots(int count)
    {
        while (slotList.Count < count)
        {
            GameObject go = Instantiate(deckSlotPrefab, slotParent);
            // 덱 화면 칸만 누르면 주사위 설명 팝업이 뜬다(선택창이 쓰는 같은 프리팹에는 붙이지 않는다).
            if (go.GetComponent<DeckSlotInfoClick>() == null) go.AddComponent<DeckSlotInfoClick>();
            slotList.Add(go.GetComponent<DeckSlot>());
        }
    }

    public void OnClickDeckButton()
    {
        if (lastToggleFrame == Time.frameCount)
            return;
        lastToggleFrame = Time.frameCount;

        if (IsPanelOpen)
        {
            CloseDeckPanel();
            return;
        }

        if (deckPanel == null || slotParent == null || deckSlotPrefab == null || diceManager?.masterDeck == null)
            return;

        if (!isInitialized)
        {
            skin = DeckPanelSkin.Build(deckPanel, slotParent, closeButton, sortButton);
            isInitialized = true;
        }

        IsPanelOpen = true;
        UpdateDeckUI();
        deckPanel.SetActive(true);
        deckPanel.transform.SetAsLastSibling();
        // 패널을 덱 버튼 바로 옆에 두고, 열린 채로 덱 버튼을 다시 누르면 닫히게 버튼 자리 클릭은 어둠을 통과시킨다
        skin?.PlaceBeside(diceManager.HudRect("Deck_BTN"));
        skin?.ScrollToStart();
    }

    private void RefreshDeckVisuals()
    {
        if (IsPanelOpen)
            UpdateDeckUI();
    }

    private void UpdateDeckUI()
    {
        List<DiceData1> myDeck = diceManager.masterDeck;
        List<DiceData1> currentDrawPile = diceManager.drawPile;
        List<Dice> activeDice = diceManager.activeDiceList;
        EnsureSlots(myDeck.Count);

        for (int i = 0; i < slotList.Count; i++)
        {
            DeckSlot slot = slotList[i];
            if (i < myDeck.Count)
            {
                if (!slot.gameObject.activeSelf)
                    slot.gameObject.SetActive(true);

                DiceData1 diceData = myDeck[i];
                bool isUsed = false;

                if (currentDrawPile != null)
                {
                    isUsed = !currentDrawPile.Contains(diceData);
                }

                int exactValue = -1;
                int exactFaceIndex = -1;
                if (isUsed && activeDice != null)
                {
                    Dice fieldDice = activeDice.FirstOrDefault(d => d != null && d.myData == diceData);
                    if (fieldDice != null)
                    {
                        exactValue = fieldDice.currentValue;
                        exactFaceIndex = fieldDice.currentFaceIndex;
                    }
                }

                slot.SetDice(diceData, isUsed, exactValue, exactFaceIndex);
            }
            else if (slot.gameObject.activeSelf)
            {
                slot.SetEmpty();
                slot.gameObject.SetActive(false);
            }
        }

        skin?.Layout(myDeck.Count);
    }

    public void CloseDeckPanel()
    {
        IsPanelOpen = false;
        DeckDiceInfoPopup.Close();
        if (deckPanel != null)
            deckPanel.SetActive(false);
    }

    public void SortDeck()
    {
        if (diceManager == null || diceManager.masterDeck == null) return;

        diceManager.masterDeck = diceManager.masterDeck
            .OrderByDescending(d => d.isCoated)
            .ThenBy(d => d.type)
            .ThenBy(d => d.diceName)
            .ToList();

        UpdateDeckUI();
    }

    private void ForceClosed()
    {
        IsPanelOpen = false;
        if (deckPanel != null && deckPanel.activeSelf)
            deckPanel.SetActive(false);
    }

    // 꺼져 있다 켜져도 플래그와 패널 활성 상태를 맞춘다.
    private void AlignPanelWithOpenState()
    {
        if (deckPanel == null)
            return;

        if (IsPanelOpen)
        {
            if (!deckPanel.activeSelf)
                deckPanel.SetActive(true);
            return;
        }

        if (lastToggleFrame != Time.frameCount && deckPanel.activeSelf)
            deckPanel.SetActive(false);
    }
}
