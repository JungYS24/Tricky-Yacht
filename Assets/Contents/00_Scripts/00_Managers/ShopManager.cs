using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.Events;

public class ShopManager : MonoBehaviour
{
    public static bool IsShopOpen { get; private set; } = false;

    [Header("참조 설정")]
    public DiceManager diceManager;
    public List<BaseItemDataSO> allItemsPool;
    public TextAsset shopStockTable;
    public ShopSlot[] shopSlots;
    public GameObject shopUI;

    [Header("테스트")]
    [Tooltip("켜 두면 모든 상점(상인과 상관없이)에 폭탄 주사위를 1개 이상 진열합니다. 테스트가 끝나면 끄세요.")]
    public bool testAlwaysShowBombDice = true;

    [Header("설명창(Tooltip) UI")]
    public GameObject tooltipPanel;
    public RectTransform tooltipRect;
    public TextMeshProUGUI descText;
    private ItemTooltipLayout tooltipLayout;

    [Header("리롤 및 재화 설정")]
    public int currentGold = 3000;
    public Button shopRerollButton;
    public TextMeshProUGUI rerollCostText;
    public TextMeshProUGUI rerollCostLabel;
    public Image rerollCostIcon;
    public Sprite coinIconSprite; // 리롤 비용 옆 코인 아이콘. 빌드에서도 보이도록 씬에서 연결한다. 코인 날아가기 연출도 이 스프라이트를 쓴다.
    public AudioEvent coinArriveSound; // 코인 날아가기 연출에서 코인이 골드 패널에 닿을 때 나는 소리(비워 두면 소리 없음)
    // 상점 리롤 기본 비용. BalanceConfig 에서 받아 오고, 시너지 효과가 여기에 더한다.
    [HideInInspector] public int rerollCost = 100;
    // 이번 상점 방문에서 리롤한 횟수. 리롤할 때마다 비용이 BalanceConfig.rerollCostStep 만큼 오른다.
    int rerollsThisVisit;
    // 이번 상점 방문에서 세일 중인 진열 칸. 리롤해도 같은 칸이 세일을 유지한다.
    int saleSlotIndex = -1;
    public int CurrentRerollCost => Mathf.Max(0, rerollCost + BalanceConfig.Current.rerollCostStep * rerollsThisVisit);

    [Header("주사위 선택창 리롤 (코팅·스탬프·위성·주사위 삭제)")]
    public int diceChoiceRerollCost = 200;
    public int diceChoiceRerollLimit = 1;                // 선택창을 한 번 열 때마다 쓸 수 있는 횟수

    [Header("상점 제어 버튼")]
    public Button nextStageButton;

    [Header("코팅 선택 UI")]
    public CoatingSelectionPanel coatingSelectionPanel;

    [Header("티켓 시스템 설정")]
    public GameObject ticketSelectionPanel;
    public List<TicketItemSO> allTicketsPool; // 8개의 티켓을 미리 넣어둘 리스트
    public TicketChoiceSlot[] ticketChoiceSlots; // 화면에 보일 3개의 버튼 슬롯

    [Header("주사위 파괴 선택 UI")]
    public DiceDestructionPanel diceDestructionPanel;

    [Header("위성 선택 UI")]
    public SatelliteSelectionPanel satelliteSelectionPanel;

    public enum MapMerchant
    {
        Nyaon = 0,
        Ronan = 1,
        Opel = 2
    }

    public MapMerchant currentMerchant = MapMerchant.Nyaon;
    public RuntimeAnimatorController nyaonAnimator;
    public RuntimeAnimatorController ronanAnimator;
    public RuntimeAnimatorController opelAnimator;
    public MerchantShopSkin merchantSkin; // 상인별 판·카드·버튼 그림과 배치 (비워 두면 원래 상점 모습 그대로)
    bool mapMerchantActive;
    ShopStockTable stockTable;
    bool stockTableLogged;
    readonly Dictionary<BaseItemDataSO, int> listedPrices = new Dictionary<BaseItemDataSO, int>();

    [Header("스탬프 선택 UI")]
    public StampSelectionPanel stampSelectionPanel;

    private void Awake()
    {
        if (tooltipRect == null && tooltipPanel != null)
            tooltipRect = tooltipPanel.GetComponent<RectTransform>();

        HideTooltip();
        if (allItemsPool == null) allItemsPool = new List<BaseItemDataSO>();
        SnackItemSO.RegisterResourceSnacks(allItemsPool);
        BindShopStock();
        rerollCost = BalanceConfig.Current.rerollBaseCost;

        if (shopRerollButton != null)
            shopRerollButton.onClick.AddListener(RerollShop);

        UpdateRerollUI();

        if (nextStageButton != null)
            nextStageButton.onClick.AddListener(CloseShopAndGoNext);

        if (ticketSelectionPanel != null)
            ticketSelectionPanel.SetActive(false);

        IsShopOpen = false;
    }

    // 티저(TeaserScene) 전용: 다음 노드로 넘어가는 흐름 없이 상점 화면만 닫는다.
    public void HideForTeaser()
    {
        IsShopOpen = false;
        mapMerchantActive = false;
        if (shopUI != null) shopUI.SetActive(false);
    }

    private void Start()
    {
        if (diceManager?.ui != null) diceManager.ui.UpdateGoldUI(currentGold);
        if (GoldCounter.Instance != null) GoldCounter.Instance.SetInstant(currentGold);
    }

    public void OpenShop()
    {
        OpenShopInternal(false);
    }

    public void OpenMapShop(MapMerchant merchant)
    {
        currentMerchant = merchant;
        OpenShopInternal(true);
    }

    void OpenShopInternal(bool fromMap)
    {
        mapMerchantActive = fromMap;
        IsShopOpen = true;
        rerollsThisVisit = 0;
        RevealShop();
        MerchantLook.RemoveLegacyMerchantLabel();

        if (diceManager?.ui != null) diceManager.ui.UpdateGoldUI(currentGold);
        if (GoldCounter.Instance != null) GoldCounter.Instance.SetInstant(currentGold);

        RefreshShop(false);
        PickSaleSlot();
        UpdateRerollUI();
        if (FigureEffectManager.Instance != null)
            FigureEffectManager.Instance.EvaluateShopEnteredTriggers(diceManager, this);

        MerchantLook.ApplyMerchantPresentation(fromMap);

        Debug.Log($"[Map Shop] merchant={(fromMap ? currentMerchant.ToString() : "tutorial")} shopUI={(shopUI != null ? shopUI.name : "null")} active={shopUI != null && shopUI.activeInHierarchy}");
    }

    void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnShopLocaleChanged;
    }

    void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnShopLocaleChanged;
    }

    void OnShopLocaleChanged(Locale _)
    {
        if (!IsShopOpen) return;
        MerchantLook.ApplyShopTitle(mapMerchantActive);
        UpdateRerollUI();
    }

    void RevealShop()
    {
        if (shopUI == null) return;
        Transform cursor = shopUI.transform;
        while (cursor != null)
        {
            if (!cursor.gameObject.activeSelf)
                cursor.gameObject.SetActive(true);
            if (cursor.GetComponent<Canvas>() != null) break;
            cursor = cursor.parent;
        }
        shopUI.transform.SetAsLastSibling();
    }

    // 지도 상인 모습(NPC 애니메이션·위치, 상점 제목, 판·카드 그림)은 MerchantShopPresenter가 맡습니다. 처음 쓸 때 만듭니다.
    MerchantShopPresenter merchantLook;
    MerchantShopPresenter MerchantLook => merchantLook ??= new MerchantShopPresenter(this);

    void BindShopStock()
    {
        stockTable = ShopStockTable.Parse(shopStockTable != null ? shopStockTable.text : null);
        if (stockTableLogged) return;
        stockTableLogged = true;
        if (stockTable == null || !stockTable.Loaded)
        {
            Debug.LogWarning("[Map Shop] Shop_Stock_Table.json을 읽지 못했습니다.");
            return;
        }

        Debug.Log($"[Map Shop] 미구현 품목 {stockTable.UnimplementedCount}개 제외");
        List<string> missing = stockTable.MissingNames(allItemsPool);
        for (int i = 0; i < missing.Count; i++)
            Debug.LogWarning($"[Map Shop] 재고 표 품목을 풀에서 찾지 못했습니다: {missing[i]}");
    }

    List<BaseItemDataSO> FilterMerchantStock(List<BaseItemDataSO> source)
    {
        listedPrices.Clear();
        var filtered = new List<BaseItemDataSO>();
        var seen = new HashSet<BaseItemDataSO>();
        if (stockTable == null || !stockTable.Loaded)
        {
            Debug.LogWarning("[Map Shop] 재고 표가 없어 지도 상인 진열을 비웁니다.");
            return filtered;
        }

        for (int i = 0; i < source.Count; i++)
        {
            BaseItemDataSO item = source[i];
            if (item == null || !seen.Add(item)) continue;
            ShopStockOffer offer = stockTable.Find(item);
            if (offer == null || !offer.SellsTo(currentMerchant)) continue;
            filtered.Add(item);
            listedPrices[item] = offer.Row.Price;
        }

        if (filtered.Count == 0)
            Debug.LogWarning($"[Map Shop] {currentMerchant} 판매 품목이 없습니다.");
        return filtered;
    }

    public void RefreshShop(bool isReroll)
    {
        // 데블 다이스 무료 진열품: 처음 열 때는 남은 무료 개수, 리롤 때는 아직 사지 않은 무료 칸 수만큼 다시 0원으로 만든다.
        int encounterFree = isReroll
            ? shopSlots.Count(s => s != null && s.isEncounterFree && !s.isPurchased)
            : (diceManager != null ? diceManager.nextShopFreeSlots : 0);

        // 중복 획득 방지용 리스트 구성
        List<BaseItemDataSO> validPool = new List<BaseItemDataSO>();
        foreach (var item in allItemsPool)
        {
            // 이미 가지고 있는 피규어면 상점 풀에서 제외
            if (item is FigureItemSO figure && InventoryManager.Instance.ownedFigures.Contains(figure))
            {
                continue;
            }
            validPool.Add(item);
        }

        if (mapMerchantActive)
            validPool = FilterMerchantStock(validPool);

        // 일반 상점을 위해 미리 모든 아이템을 섞어둡니다. (validPool 기준)
        List<BaseItemDataSO> shuffled = new List<BaseItemDataSO>(validPool);
        for (int i = 0; i < shuffled.Count; i++)
        {
            int rnd = Random.Range(i, shuffled.Count);
            (shuffled[i], shuffled[rnd]) = (shuffled[rnd], shuffled[i]);
        }

        int dataIndex = 0;

        int baseCount;
        if (mapMerchantActive && stockTable != null && stockTable.Loaded)
            baseCount = Mathf.Clamp(stockTable.SlotCount, 1, shopSlots.Length);
        else
        {
            baseCount = 6 + (diceManager.currentStage - 1) / 2;
            baseCount = Mathf.Clamp(baseCount, 2, shopSlots.Length);
        }

        // 밀렵꾼이 봉인한 칸(extraShopSlots 음수)은 끝에서부터 막는다. 최소 1칸은 열어 둔다.
        // 상인 상점에서는 카드를 어둡게 덮고 쇠사슬 X자 + 금색 자물쇠로 보여 준다.
        int seal = diceManager != null ? diceManager.extraShopSlots : 0;
        int unlockedCount = Mathf.Clamp(baseCount + seal, 1, shopSlots.Length);
        int sealedCount = Mathf.Max(0, baseCount - unlockedCount);
        MerchantShopSkin.Look sealLook = mapMerchantActive && merchantSkin != null ? merchantSkin.Find(currentMerchant) : null;

        // 주의: 이 for문 아래에 기존 for문이 또 남아있으면 안 됩니다!
        for (int i = 0; i < shopSlots.Length; i++)
        {
            // 일단 슬롯 자체는 무조건 켭니다 (자물쇠 UI를 보여줘야 하므로)
            shopSlots[i].gameObject.SetActive(true);

            // 아직 해금되지 않은 칸은 '자물쇠 모드'로 만듦
            if (i >= unlockedCount)
            {
                // 봉인된 칸(열린 칸 바로 뒤부터 봉인 수만큼)은 봉인 그림, 그 밖은 원래 자물쇠
                if (sealLook != null && i < unlockedCount + sealedCount)
                    shopSlots[i].SetSealedSlot(sealLook);
                else
                    shopSlots[i].SetLockedSlot();
                continue; // 잠갔으니 이번 칸은 여기서 끝내고 다음 칸으로 넘어감
            }

            // 리롤을 눌렀을 때, 이미 구매한 슬롯은 상품을 바꾸지 않고 건너뜁니다.
            if (isReroll && shopSlots[i].isPurchased) continue;

            // 해금된 슬롯에 정상적으로 아이템 배치
            if (dataIndex < shuffled.Count)
            {
                BaseItemDataSO item = shuffled[dataIndex];
                int listed = -1;
                if (mapMerchantActive && listedPrices.TryGetValue(item, out int tablePrice))
                    listed = Mathf.RoundToInt(tablePrice * BalanceConfig.Current.TierShopPrice(diceManager != null ? diceManager.CurrentBiomeTier : 0));
                shopSlots[i].SetupSlot(item, this, listed);
                dataIndex++;
            }
            else if (!isReroll || !shopSlots[i].isPurchased)
            {
                // 상점 풀의 아이템이 다 떨어졌을 때를 대비한 안전장치
                shopSlots[i].gameObject.SetActive(false);
            }
        }

        ForceBombDiceForTest();
        MakeEncounterFreeItems(encounterFree);
    }

    // 진열품 중 count개를 무작위로 0원 처리(데블 다이스 사기 주사위 B)
    void MakeEncounterFreeItems(int count)
    {
        if (count <= 0) return;
        var validSlots = shopSlots
            .Where(s => s != null && s.gameObject.activeSelf && !s.isLocked && !s.isPurchased && s.currentData != null && !s.isEncounterFree)
            .OrderBy(_ => Random.value)
            .Take(count);
        foreach (ShopSlot slot in validSlots) slot.ApplyEncounterFree();
    }

    // 테스트용(testAlwaysShowBombDice): 사지 않은 진열품 중에 폭탄 주사위가 없으면 마지막 진열 칸을 폭탄 주사위로 바꾼다.
    // 무작위를 쓰지 않아 다른 진열 순서는 그대로다. 가격은 재고표(로넌 50골드 × 바이옴 가격 배율), 재고표가 없으면 에셋 가격.
    void ForceBombDiceForTest()
    {
        if (!testAlwaysShowBombDice || shopSlots == null || allItemsPool == null) return;

        DiceItemSO bomb = null;
        foreach (var item in allItemsPool)
        {
            if (item is DiceItemSO dice && dice.specialEffect == SpecialDieEffect.Bomb) { bomb = dice; break; }
        }
        if (bomb == null) return;

        ShopSlot target = null;
        for (int i = 0; i < shopSlots.Length; i++)
        {
            ShopSlot slot = shopSlots[i];
            if (slot == null || !slot.gameObject.activeSelf || slot.isLocked || slot.isPurchased || slot.currentData == null) continue;
            if (slot.currentData == bomb) return; // 이미 진열돼 있음
            target = slot;
        }
        if (target == null) return;

        int listed = -1;
        if (mapMerchantActive && stockTable != null && stockTable.Loaded)
        {
            ShopStockOffer offer = stockTable.Find(bomb);
            if (offer != null)
                listed = Mathf.RoundToInt(offer.Row.Price * BalanceConfig.Current.TierShopPrice(diceManager != null ? diceManager.CurrentBiomeTier : 0));
        }
        target.SetupSlot(bomb, this, listed);
    }

    // 위성 선택창 열기 
    public void ShowSatelliteSelection(SatelliteType type)
    {
        if (satelliteSelectionPanel != null && diceManager != null)
        {
            satelliteSelectionPanel.OpenSelection(diceManager, type);
        }
    }

    public void RerollShop()
    {
        if ((ticketSelectionPanel != null && ticketSelectionPanel.activeSelf) || SatelliteSelectionPanel.IsPanelOpen)
        {
            return;
        }

        if (coatingSelectionPanel != null && coatingSelectionPanel.gameObject.activeSelf) return;
        if (diceDestructionPanel != null && diceDestructionPanel.gameObject.activeSelf) return;
        if (stampSelectionPanel != null && stampSelectionPanel.gameObject.activeSelf) return;

        //기본 rerollCost 대신 할인이 적용된 최종 비용 사용
        int finalCost = GetFinalRerollCost();
        if (currentGold >= finalCost)
        {
            currentGold -= finalCost;
            if (finalCost < CurrentRerollCost) FigureEffectManager.Instance?.NotifyPassiveApplied(FigureEffectType.DiscountShopReroll);
            rerollsThisVisit++;
            if (diceManager?.ui != null) diceManager.ui.UpdateGoldUI(currentGold);
            RefreshShop(true);
            ApplySale();
        }
        else
        {
            if (ToastPopupController.Instance != null)
                ToastPopupController.Instance.ShowToast(LocalizationManager.GetSys("SYS_GOLD_NOT_ENOUGH", "골드가 부족합니다."));
        }
        if (GoldCounter.Instance != null) GoldCounter.Instance.SetGold(currentGold);
        UpdateRerollUI();
    }

    public void CloseShopAndGoNext()
    {
        if ((ticketSelectionPanel != null && ticketSelectionPanel.activeSelf) || SatelliteSelectionPanel.IsPanelOpen)
        {
            return;
        }
        // 코팅 선택 중이거나 파괴 선택 중이면 다음 스테이지 넘어가기 불가
        if (coatingSelectionPanel != null && coatingSelectionPanel.gameObject.activeSelf) return;
        if (diceDestructionPanel != null && diceDestructionPanel.gameObject.activeSelf) return;
        if (stampSelectionPanel != null && stampSelectionPanel.gameObject.activeSelf) return;

        IsShopOpen = false;
        mapMerchantActive = false;
        if (shopUI != null) shopUI.SetActive(false);

        if (diceManager != null)
        {
            //무료 스위치 끄기
            diceManager.isNextShopFree = false;
            diceManager.nextShopFreeSlots = 0; // 데블 다이스: 이번 상점 한정 무료 진열품
            diceManager.OnShopClosedDuringMap();
        }
    }

    // 주사위 파괴 선택창 열기 (파괴 아이템을 구매했을 때 호출됨)
    public void ShowDiceDestructionSelection()
    {
        if (diceDestructionPanel != null && diceManager != null)
        {
            diceDestructionPanel.OpenSelection(diceManager);
        }
        else
        {
            Debug.LogWarning("DiceDestructionPanel 또는 DiceManager 연결이 누락되었습니다.");
        }
    }

    public bool PurchaseItem(BaseItemDataSO item, int actualPrice)
    {
        if ((ticketSelectionPanel != null && ticketSelectionPanel.activeSelf) || SatelliteSelectionPanel.IsPanelOpen)
        {
            return false;
        }

        // 코팅 선택 중이거나 파괴 선택 중이면 구매 불가
        if (coatingSelectionPanel != null && coatingSelectionPanel.gameObject.activeSelf) return false;
        if (diceDestructionPanel != null && diceDestructionPanel.gameObject.activeSelf) return false;
        if (stampSelectionPanel != null && stampSelectionPanel.gameObject.activeSelf) return false;

        if (currentGold >= actualPrice)
        {
            if (item is FigureItemSO || item is SnackItemSO)
            {
                if (InventoryManager.Instance.AddItem(item))
                {
                    currentGold -= actualPrice;
                    if (diceManager?.ui != null) diceManager.ui.UpdateGoldUI(currentGold);

                    // 피규어/간식 정상 구매 성공 시 부드럽게 돈 깎이는 연출 적용
                    if (GoldCounter.Instance != null) GoldCounter.Instance.SetGold(currentGold);
                    Sfx.Play(SfxId.Shop_Purchase);
                    // 구매 시 발동 피규어 (여우 지갑)
                    FigureEffectManager.Instance?.EvaluateItemPurchasedTriggers(diceManager, this);
                    OnItemPurchased?.Invoke();
                    return true;
                }
                else
                {
                    //인벤토리가 꽉 찼을 때도 토스트 팝업으로 피드백 제공
                    if (ToastPopupController.Instance != null)
                    {
                        ToastPopupController.Instance.ShowToast(LocalizationManager.GetSys("SYS_INVENTORY_FULL", "인벤토리가 가득 찼습니다."));
                    }
                    return false;
                }
            }
            else
            {
                item.ApplyItemEffect(diceManager);
                // 티켓을 상점에서 바로 사면 보유 티켓에도 기록 (도감 티켓 탭 숫자)
                if (item is TicketItemSO) InventoryManager.Instance?.AddItem(item);
                currentGold -= actualPrice;
                if (diceManager?.ui != null) diceManager.ui.UpdateGoldUI(currentGold);

                // 그 외 소모품/티켓류 정상 구매 성공 시 부드럽게 돈 깎이는 연출 적용
                if (GoldCounter.Instance != null) GoldCounter.Instance.SetGold(currentGold);
                Sfx.Play(SfxId.Shop_Purchase);
                // 구매 시 발동 피규어 (여우 지갑)
                FigureEffectManager.Instance?.EvaluateItemPurchasedTriggers(diceManager, this);
                OnItemPurchased?.Invoke();
                return true;
            }
        }
        // 아이템 구매 비용이 부족할 때 토스트 팝업 띄우기
        if (ToastPopupController.Instance != null)
        {
            ToastPopupController.Instance.ShowToast(LocalizationManager.GetSys("SYS_GOLD_NOT_ENOUGH", "골드가 부족합니다."));
        }
        return false;
    }

    public void ShowTooltip(string desc, RectTransform slotRect)
    {
        if (descText == null || tooltipPanel == null || slotRect == null) return;
        if (tooltipRect == null) tooltipRect = tooltipPanel.GetComponent<RectTransform>();
        if (tooltipRect == null) return;
        if (tooltipLayout == null) tooltipLayout = new ItemTooltipLayout(tooltipRect, descText);

        descText.text = desc ?? string.Empty;
        tooltipPanel.SetActive(true);

        // [추가] 상점 툴팁도 최상단으로 강제 고정
        Canvas canvas = tooltipPanel.GetComponent<Canvas>();
        if (canvas == null) canvas = tooltipPanel.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 101;

        tooltipRect.SetAsLastSibling();
        tooltipRect.pivot = new Vector2(0f, 0.5f);
        tooltipLayout.Fit();

        tooltipRect.position = slotRect.position;
        tooltipRect.localPosition += new Vector3(20f, -50f, 0f);
        tooltipLayout.ClampToCanvas();
    }
    // 티켓 선택창 열기 (티켓 아이템을 구매했을 때 호출됨)
    public void ShowTicketSelection()
    {
        if (allTicketsPool.Count < 3) return;
        RestoreTicketSlotLayout();

        if (ticketSelectionPanel != null)
        {
            ticketSelectionPanel.SetActive(true);
            Transform dim = ticketSelectionPanel.transform.Find("DimPanel");
            if (dim != null) dim.SetAsFirstSibling();
            ticketSelectionPanel.transform.SetAsLastSibling();
        }
        SetTicketCombatButtonsHidden(true);

        // 전체 티켓 풀을 셔플
        List<TicketItemSO> shuffledTickets = new List<TicketItemSO>(allTicketsPool);
        for (int i = 0; i < shuffledTickets.Count; i++)
        {
            int rnd = Random.Range(i, shuffledTickets.Count);
            var temp = shuffledTickets[i];
            shuffledTickets[i] = shuffledTickets[rnd];
            shuffledTickets[rnd] = temp;
        }

        // 섞인 리스트 중 앞의 3개를 슬롯에 배치
        for (int i = 0; i < ticketChoiceSlots.Length; i++)
        {
            ticketChoiceSlots[i].Setup(shuffledTickets[i], this);
        }
    }

    // 전리품 황금 티켓: 족보 8종 전체 중 하나를 골라 upgradeMultiplier 배로 올린다.
    // 기존 티켓 선택 창을 다시 쓰고, 모자란 칸은 첫 칸을 복제해 4×2로 늘어놓는다(닫으면 원래 3칸 배치로 되돌림).
    public void ShowTicketSelection(IList<TicketItemSO> candidates, float upgradeMultiplier)
    {
        if (candidates == null || candidates.Count == 0 || ticketChoiceSlots == null || ticketChoiceSlots.Length == 0) return;

        if (ticketSelectionPanel != null)
        {
            ticketSelectionPanel.SetActive(true);
            Transform dim = ticketSelectionPanel.transform.Find("DimPanel");
            if (dim != null) dim.SetAsFirstSibling();
            ticketSelectionPanel.transform.SetAsLastSibling();
        }
        SetTicketCombatButtonsHidden(true);

        CaptureTicketSlotLayout();
        TicketChoiceSlot template = ticketChoiceSlots[0];
        while (extraTicketSlots.Count + ticketChoiceSlots.Length < candidates.Count)
        {
            TicketChoiceSlot clone = Instantiate(template, template.transform.parent, false);
            clone.name = $"{template.name} (Choice {extraTicketSlots.Count})";
            extraTicketSlots.Add(clone);
        }

        var slots = new List<TicketChoiceSlot>(ticketChoiceSlots);
        slots.AddRange(extraTicketSlots);

        const int columns = 4;
        int rows = Mathf.CeilToInt(candidates.Count / (float)columns);
        Vector2 center = ticketSlotHomes.Count > 1 ? ticketSlotHomes[1].position : Vector2.zero;
        Vector3 baseScale = ticketSlotHomes.Count > 0 ? ticketSlotHomes[0].scale : Vector3.one;
        RectTransform templateRect = template.transform as RectTransform;
        float cardWidth = templateRect != null ? templateRect.rect.width * baseScale.x : 300f;
        float cardHeight = templateRect != null ? templateRect.rect.height * baseScale.y : 220f;
        const float shrink = 0.72f;
        float stepX = cardWidth * shrink + 24f;
        float stepY = cardHeight * shrink + 18f;

        for (int i = 0; i < slots.Count; i++)
        {
            bool used = i < candidates.Count;
            slots[i].gameObject.SetActive(used);
            if (!used) continue;

            int row = i / columns;
            int col = i % columns;
            int inRow = Mathf.Min(columns, candidates.Count - row * columns);
            var rect = slots[i].transform as RectTransform;
            if (rect != null)
            {
                rect.anchoredPosition = center + new Vector2((col - (inRow - 1) * 0.5f) * stepX, ((rows - 1) * 0.5f - row) * stepY);
                rect.localScale = baseScale * shrink;
            }
            slots[i].Setup(candidates[i], this, upgradeMultiplier);
        }
        ticketLayoutChanged = true;
    }

    // 3칸 기본 티켓 창의 원래 위치·크기
    struct TicketSlotHome { public Vector2 position; public Vector3 scale; }
    readonly List<TicketSlotHome> ticketSlotHomes = new List<TicketSlotHome>();
    readonly List<TicketChoiceSlot> extraTicketSlots = new List<TicketChoiceSlot>();
    bool ticketLayoutChanged;

    void CaptureTicketSlotLayout()
    {
        if (ticketSlotHomes.Count > 0 || ticketChoiceSlots == null) return;
        foreach (var slot in ticketChoiceSlots)
        {
            var rect = slot != null ? slot.transform as RectTransform : null;
            ticketSlotHomes.Add(new TicketSlotHome
            {
                position = rect != null ? rect.anchoredPosition : Vector2.zero,
                scale = rect != null ? rect.localScale : Vector3.one
            });
        }
    }

    void RestoreTicketSlotLayout()
    {
        if (!ticketLayoutChanged) return;
        ticketLayoutChanged = false;
        for (int i = 0; i < ticketChoiceSlots.Length && i < ticketSlotHomes.Count; i++)
        {
            var rect = ticketChoiceSlots[i] != null ? ticketChoiceSlots[i].transform as RectTransform : null;
            if (rect == null) continue;
            rect.anchoredPosition = ticketSlotHomes[i].position;
            rect.localScale = ticketSlotHomes[i].scale;
            ticketChoiceSlots[i].gameObject.SetActive(true);
        }
        foreach (var extra in extraTicketSlots)
            if (extra != null) extra.gameObject.SetActive(false);
    }

    public void CloseTicketSelection()
    {
        if (ticketSelectionPanel != null)
            ticketSelectionPanel.SetActive(false);
        RestoreTicketSlotLayout();
        SetTicketCombatButtonsHidden(false);
    }

    bool ticketHidRoll;
    bool ticketHidFinish;
    bool ticketRollWasActive;
    bool ticketFinishWasActive;

    void SetTicketCombatButtonsHidden(bool hidden)
    {
        if (diceManager == null || diceManager.ui == null) return;
        if (hidden)
        {
            if (!ticketHidRoll && diceManager.ui.rollButton != null)
            {
                ticketRollWasActive = diceManager.ui.rollButton.gameObject.activeSelf;
                diceManager.ui.rollButton.gameObject.SetActive(false);
                ticketHidRoll = true;
            }
            if (!ticketHidFinish && diceManager.ui.finishButton != null)
            {
                ticketFinishWasActive = diceManager.ui.finishButton.gameObject.activeSelf;
                diceManager.ui.finishButton.gameObject.SetActive(false);
                ticketHidFinish = true;
            }
            return;
        }
        if (ticketHidRoll && diceManager.ui.rollButton != null && ticketRollWasActive)
            diceManager.ui.rollButton.gameObject.SetActive(true);
        if (ticketHidFinish && diceManager.ui.finishButton != null && ticketFinishWasActive)
            diceManager.ui.finishButton.gameObject.SetActive(true);
        ticketHidRoll = false;
        ticketHidFinish = false;
    }

    // 스탬프 선택창 함수
    // 티켓·코팅·스탬프·위성 선택 창 중 하나라도 열려 있는지(전리품 효과 큐가 닫힐 때까지 기다릴 때 쓴다).
    public bool IsAnyChoicePanelOpen
    {
        get
        {
            if (ticketSelectionPanel != null && ticketSelectionPanel.activeSelf) return true;
            if (CoatingSelectionPanel.IsPanelOpen || StampSelectionPanel.IsPanelOpen || SatelliteSelectionPanel.IsPanelOpen) return true;
            if (coatingSelectionPanel != null && coatingSelectionPanel.panelRoot != null && coatingSelectionPanel.panelRoot.activeSelf) return true;
            if (stampSelectionPanel != null && stampSelectionPanel.panelRoot != null && stampSelectionPanel.panelRoot.activeSelf) return true;
            if (satelliteSelectionPanel != null && satelliteSelectionPanel.panelRoot != null && satelliteSelectionPanel.panelRoot.activeSelf) return true;
            return false;
        }
    }

    public void ShowStampSelection(StampType type, Sprite sealImage)
    {
        if (stampSelectionPanel != null && diceManager != null)
        {
            stampSelectionPanel.OpenSelection(diceManager, type, sealImage);
        }
        else
        {
            Debug.LogWarning("StampSelectionPanel 또는 DiceManager가 연결되지 않았습니다.");
        }
    }

    public void ShowCoatingSelection(DiceType type, float mult, Color color)
    {
        if (coatingSelectionPanel != null && diceManager != null)
        {
            coatingSelectionPanel.OpenSelection(diceManager, type, mult, color);
            Debug.Log("123123");
        }
        else
        {
            Debug.LogWarning("CoatingSelectionPanel 또는 DiceManager 연결이 누락되었습니다.");
        }
    }
    // 진열된 칸 중 하나를 골라 세일한다. 잠긴 칸·빈 칸은 고르지 않는다.
    void PickSaleSlot()
    {
        saleSlotIndex = -1;
        float sale = BalanceConfig.Current.shopSaleMultiplier;
        if (sale < 1f && shopSlots != null)
        {
            var candidates = new List<int>();
            for (int i = 0; i < shopSlots.Length; i++)
            {
                ShopSlot slot = shopSlots[i];
                if (slot != null && slot.gameObject.activeSelf && !slot.isLocked && slot.currentData != null && !slot.isPurchased)
                    candidates.Add(i);
            }
            if (candidates.Count > 0) saleSlotIndex = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }
        ApplySale();
    }

    void ApplySale()
    {
        if (shopSlots == null) return;
        float sale = BalanceConfig.Current.shopSaleMultiplier;
        for (int i = 0; i < shopSlots.Length; i++)
        {
            ShopSlot slot = shopSlots[i];
            if (slot == null || slot.isLocked) continue;
            slot.SetSale(i == saleSlotIndex ? sale : 1f);
        }
    }

    // 리롤(고양이 눈) 할인율을 적용한 최종 리롤 비용 계산
    public int GetFinalRerollCost()
    {
        int discount = FigureEffectManager.Instance != null ? FigureEffectManager.Instance.GetShopDiscountRate(FigureEffectType.DiscountShopReroll) : 0;
        int finalCost = Mathf.FloorToInt(CurrentRerollCost * (1f - discount / 100f));
        return Mathf.Max(0, finalCost);
    }

    public void UpdateRerollUI()
    {
        ApplyRerollButtonWord();
        EnsureRerollCostRow();
        int finalCost = GetFinalRerollCost();
        if (rerollCostLabel == null) return;

        rerollCostLabel.text = finalCost.ToString();
        Color color = Color.white;
        if (currentGold < finalCost)
            color = new Color(1f, 0.32f, 0.28f, 1f);
        else if (finalCost < CurrentRerollCost)
            color = new Color(0.4f, 0.92f, 0.38f, 1f);
        rerollCostLabel.color = color;
        if (rerollCostIcon != null)
        {
            if (rerollCostIcon.sprite == null) rerollCostIcon.sprite = FindCoinSprite();
            rerollCostIcon.color = color;
            rerollCostIcon.gameObject.SetActive(rerollCostIcon.sprite != null);
        }
        if (rerollCostLabel.transform.parent is RectTransform row)
            LayoutRebuilder.ForceRebuildLayoutImmediate(row);
    }

    void ApplyRerollButtonWord()
    {
        if (rerollCostText == null) return;
        LocalizeStringEvent localize = rerollCostText.GetComponent<LocalizeStringEvent>();
        if (localize != null) localize.enabled = false;
        rerollCostText.text = LocalizationManager.GetUi("UI_REROLL", "리롤");
    }

    void EnsureRerollCostRow()
    {
        if (rerollCostLabel != null && rerollCostIcon != null) return;
        if (shopRerollButton == null) return;

        RectTransform buttonRect = shopRerollButton.transform as RectTransform;
        if (buttonRect == null || buttonRect.parent == null) return;

        var rowObject = new GameObject("RerollCost_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        rowObject.layer = buttonRect.gameObject.layer;
        rowObject.transform.SetParent(buttonRect.parent, false);
        RectTransform row = rowObject.GetComponent<RectTransform>();
        row.anchorMin = buttonRect.anchorMin;
        row.anchorMax = buttonRect.anchorMax;
        row.pivot = new Vector2(0.5f, 1f);
        float height = buttonRect.sizeDelta.y * buttonRect.localScale.y;
        float bottom = buttonRect.anchoredPosition.y - buttonRect.pivot.y * height;
        row.anchoredPosition = new Vector2(buttonRect.anchoredPosition.x, bottom - 8f);
        row.localScale = Vector3.one;
        row.SetSiblingIndex(buttonRect.GetSiblingIndex() + 1);

        HorizontalLayoutGroup layout = rowObject.GetComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 6f;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.childScaleWidth = false;
        layout.childScaleHeight = false;

        ContentSizeFitter rowFitter = rowObject.GetComponent<ContentSizeFitter>();
        rowFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        rowFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        float fontSize = 28f;
        if (rerollCostText != null)
            fontSize = Mathf.Max(18f, rerollCostText.fontSize * buttonRect.localScale.y * 0.7f);

        var labelObject = new GameObject("Label", typeof(RectTransform));
        labelObject.layer = rowObject.layer;
        labelObject.transform.SetParent(row, false);
        rerollCostLabel = labelObject.AddComponent<TextMeshProUGUI>();
        if (rerollCostText != null) rerollCostLabel.font = rerollCostText.font;
        rerollCostLabel.fontSize = fontSize;
        rerollCostLabel.alignment = TextAlignmentOptions.MidlineLeft;
        rerollCostLabel.enableWordWrapping = false;
        rerollCostLabel.raycastTarget = false;
        ContentSizeFitter labelFitter = labelObject.AddComponent<ContentSizeFitter>();
        labelFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        labelFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var iconObject = new GameObject("CoinIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
        iconObject.layer = rowObject.layer;
        iconObject.transform.SetParent(row, false);
        rerollCostIcon = iconObject.GetComponent<Image>();
        rerollCostIcon.sprite = FindCoinSprite();
        rerollCostIcon.preserveAspect = true;
        rerollCostIcon.raycastTarget = false;
        float iconSize = fontSize;
        rerollCostIcon.rectTransform.sizeDelta = new Vector2(iconSize, iconSize);
        LayoutElement iconLayout = iconObject.GetComponent<LayoutElement>();
        iconLayout.preferredWidth = iconSize;
        iconLayout.preferredHeight = iconSize;
        iconLayout.minWidth = iconSize;
        iconLayout.minHeight = iconSize;
    }

    Sprite FindCoinSprite()
    {
        if (coinIconSprite != null) return coinIconSprite;
#if UNITY_EDITOR
        // 필드가 비어 있을 때만 에디터에서 직접 찾는다(빌드에서는 필드 연결이 필요).
        return UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Contents/06_UI/Sprites/Icon/Coin_Icon.png");
#else
        return null;
#endif
    }

    // 복고양이 효과: 진열된 아이템 중 하나를 무작위로 0원 처리
    public void MakeRandomItemFree()
    {
        var validSlots = shopSlots.Where(s => s.gameObject.activeSelf && !s.isLocked && !s.isPurchased && s.currentData != null).ToList();
        if (validSlots.Count > 0)
        {
            var randSlot = validSlots[Random.Range(0, validSlots.Count)];
            randSlot.ApplyLuckyCatFree();
        }
    }

    // 골드 획득 시 사용. 증가 효과 적용과 UI 갱신을 한 곳에서 처리
    // 반환값은 보너스까지 반영해 실제로 지급한 골드
    // deferUi가 true면 실제 골드(currentGold)만 바로 올리고 화면 숫자 갱신은 호출한 쪽(코인 날아가기 연출)이 맡는다.
    public int GrantGold(int baseAmount, bool deferUi = false)
    {
        if (baseAmount <= 0) return 0;

        float multiplier = FigureEffectManager.Instance != null
            ? FigureEffectManager.Instance.GetGoldGainMultiplier()
            : 1f;

        // 획득 건별로 소수점 아래는 버림
        int grantedAmount = Mathf.FloorToInt(baseAmount * multiplier);

        currentGold += grantedAmount;
        if (grantedAmount > baseAmount) FigureEffectManager.Instance?.NotifyPassiveApplied(FigureEffectType.IncreaseGoldGainPercent);

        if (!deferUi) SyncGoldDisplay();

        return grantedAmount;
    }

    // 화면의 골드 숫자를 현재 골드에 맞춘다(골드 카운터가 있으면 올라가는 연출 포함).
    public void SyncGoldDisplay()
    {
        diceManager?.ui?.UpdateGoldUI(currentGold);

        if (GoldCounter.Instance != null)
        {
            GoldCounter.Instance.SetGold(currentGold);
        }
    }

    public void HideTooltip() => tooltipPanel.SetActive(false);

    public static event UnityAction<int> OnChangeGoldAmount;

    // 상점 아이템 구매 성공. 해금 진행도 집계용(UnlockConditionManager).
    public static event UnityAction OnItemPurchased;

    /// <summary>
    /// 골드를 추가하거나 뺍니다.<br/>
    /// 이벤트를 발생시킵니다.
    /// </summary>
    /// <param name="amount">적용할 골드 양</param>
    public void AddGoldWithNotification(int amount)
    {
        currentGold += amount;
        OnChangeGoldAmount?.Invoke(amount);
    }

    /// <summary>
    /// 적용 이벤트를 발생시키지 않고 조용히 골드 양을 추가합니다.
    /// </summary>
    /// <param name="amount">적용할 골드 양</param>
    public void AddGold(int amount)
    {
        currentGold += amount;
    }
}
