using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System.Linq;

public class ShopSlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Image itemIcon;
    public TextMeshProUGUI priceText;
    public Button buyButton;

    public const float ItemIconSize = 192f;
    float iconSize = ItemIconSize; // 상인 상점은 카드 그림에 맞춰 바꾼다 (SetIconSize)
    static readonly Color PriceColor = Color.white;
    static readonly Color FreePriceColor = Color.yellow;
    static readonly Color SalePriceColor = new Color(0.45f, 1f, 0.45f, 1f);

    // [자물쇠 아이콘
    [Header("잠금 UI")]
    public GameObject lockUI;
    public bool isLocked = false;

    public BaseItemDataSO currentData;
    int listedPrice = -1;
    private ShopManager manager;

    public bool isPurchased = false;
    public bool isLuckyCatFree = false; //복고양이 발동 여부
    public bool isEncounterFree = false; // 데블 다이스 사기 주사위 B 무료 진열품

    [Header("상점 가격 배율")]
    [SerializeField] private float shopPriceMultiplier = 1f;

    // 상점 방문마다 한 칸에만 붙는 세일 배율. 시너지 할인(shopPriceMultiplier)과 따로 곱한다.
    float saleMultiplier = 1f;
    public bool IsOnSale => saleMultiplier < 1f;

    public void SetSale(float multiplier)
    {
        saleMultiplier = float.IsNaN(multiplier) || multiplier <= 0f ? 1f : Mathf.Min(1f, multiplier);
        RefreshPriceDisplay();
    }

    public float priceMultiplier
    {
        get => shopPriceMultiplier;
        set => SetPriceMultiplier(value);
    }

    public void SetPriceMultiplier(float multiplier)
    {
        shopPriceMultiplier = float.IsNaN(multiplier) || float.IsInfinity(multiplier) ? 1f : Mathf.Max(0f, multiplier);
        RefreshPriceDisplay();
    }

    public void RefreshPriceDisplay()
    {
        if (priceText == null || currentData == null || isLocked || isPurchased) return;
        int price = GetFinalPrice();
        bool free = price <= 0;
        if (!free && IsOnSale)
        {
            // 세일 칸: 할인된 가격만 초록색으로 보여 준다.
            SetPriceVisual(price.ToString(), false, SalePriceColor);
            return;
        }
        SetPriceVisual(free ? "0" : price.ToString(), free);
    }

    void SetPriceVisual(string text, bool free, Color? color = null)
    {
        if (priceText == null) return;
        priceText.text = text;
        priceText.color = color ?? (free ? FreePriceColor : PriceColor);
        LayoutPriceRow();
    }

    // 상인 상점: 가격 숫자와 코인을 한 묶음으로 가운데 맞춘다 (gap은 월드 단위)
    RectTransform priceCoin;
    float priceCoinGap;
    Vector3 priceRowCenter;

    public void SetPriceRow(RectTransform coin, float gap)
    {
        priceCoin = coin;
        priceCoinGap = gap;
        if (priceText != null) priceRowCenter = priceText.rectTransform.position;
        LayoutPriceRow();
    }

    public void ClearPriceRow()
    {
        priceCoin = null;
    }

    void LayoutPriceRow()
    {
        if (priceCoin == null || priceText == null) return;
        priceText.ForceMeshUpdate();
        float textWidth = priceText.textBounds.size.x * priceText.rectTransform.lossyScale.x;
        if (float.IsNaN(textWidth) || float.IsInfinity(textWidth) || textWidth < 0f) textWidth = 0f;
        float coinWidth = priceCoin.rect.width * priceCoin.lossyScale.x;
        RectTransform textRect = priceText.rectTransform;
        textRect.position = new Vector3(priceRowCenter.x - (priceCoinGap + coinWidth) * 0.5f, priceRowCenter.y, textRect.position.z);
        priceCoin.position = new Vector3(priceRowCenter.x + (textWidth + priceCoinGap) * 0.5f, priceRowCenter.y, priceCoin.position.z);
    }

    // --- 애니메이션 제어용 변수 (코루틴 대체) ---
    private bool isAnimating = false;
    private int[] animFaces;
    private Sprite[] animSprites;
    private int currentAnimIndex;
    private float animTimer;
    private float animInterval = 0.7f;
    private bool animUseFaceIndex = false;

    void Awake()
    {
        FitItemIcon();
    }

    public void SetIconSize(float size)
    {
        iconSize = size > 0f ? size : ItemIconSize;
        FitItemIcon();
    }

    void FitItemIcon()
    {
        if (itemIcon == null) return;
        itemIcon.preserveAspect = true;
        RectTransform rect = itemIcon.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(iconSize, iconSize);
        rect.localScale = Vector3.one;
    }

    public void SetupSlot(BaseItemDataSO data, ShopManager shopMgr, int listedPrice = -1)
    {
        currentData = data;
        this.listedPrice = listedPrice;
        manager = shopMgr;
        isPurchased = false;
        isAnimating = false; // 새로운 아이템이 들어올 때 애니메이션 초기화
        animUseFaceIndex = false;

        //정상적으로 아이템이 들어올 때는 자물쇠를 끄고 잠금 해제
        isLocked = false;
        if (lockUI != null) lockUI.SetActive(false);
        ClearSeal();


        // 아이콘 색상 초기화
        if (itemIcon != null) itemIcon.color = Color.white;

        // 주사위 아이템(DiceItemSO) 처리
        if (data is DiceItemSO diceData)
        {
            int[] uniqueFaces = diceData.customFaces.Distinct().ToArray();
            bool shouldAnimate = uniqueFaces.Length > 1 && uniqueFaces.Length < 6;
            Sprite[] faceSprites = diceData.customFaceSprites;
            bool completePerFace = DiceData1.HasCompleteFaceSprites(faceSprites);
            bool hasFaceSprites = faceSprites != null && faceSprites.Length > 0;
            bool isOddEven = SpecialDiceSprites.IsOddEven(diceData);

            if ((completePerFace && (shouldAnimate || diceData.isJourneyDice)) ||
                (shouldAnimate && hasFaceSprites) ||
                (shouldAnimate && isOddEven))
            {
                isAnimating = true;
                animSprites = isOddEven ? null : faceSprites;
                currentAnimIndex = 0;
                animTimer = 0f;
                if (completePerFace && !isOddEven)
                {
                    // 여정처럼 6칸이 모두 있으면 면 번호로 순환
                    animUseFaceIndex = true;
                    animFaces = new int[] { 0, 1, 2, 3, 4, 5 };
                }
                else
                {
                    // 하이/로우/짝/홀은 실제 눈 값만 순환 (빈 칸 제외)
                    animUseFaceIndex = false;
                    animFaces = uniqueFaces;
                }
                ApplyAnimSprite();
            }
            else
            {
                // 일반 주사위이거나 고정 눈금 주사위인 경우
                if (itemIcon != null) itemIcon.sprite = data.icon;
            }
        }
        else
        {
            // 주사위가 아닌 일반 아이템 (피규어, 스낵, 코팅 등)
            if (itemIcon != null) itemIcon.sprite = data.icon;
        }

        FitItemIcon();

        //가격 및 버튼 설정
        isLuckyCatFree = false; // 슬롯 세팅 시 무료 스위치 초기화
        isEncounterFree = false;
        RefreshPriceDisplay();

        buyButton.interactable = true;
        buyButton.onClick.RemoveAllListeners();
        buyButton.onClick.AddListener(TryPurchase);
    }

    private void Update()
    {
        //상점 슬롯이 켜져있고, 애니메이션 대상이며, '구매 전'일 때만 작동!
        if (isAnimating && !isPurchased && itemIcon != null && (animSprites != null || currentData is DiceItemSO oddEven && SpecialDiceSprites.IsOddEven(oddEven)))
        {
            animTimer += Time.deltaTime;
            if (animTimer >= animInterval)
            {
                animTimer = 0f;
                currentAnimIndex = (currentAnimIndex + 1) % animFaces.Length;
                ApplyAnimSprite();
                FitItemIcon();
            }
        }
    }

    // null 스프라이트면 이번 프레임을 건너뛰고 이전 아이콘을 유지한다.
    void ApplyAnimSprite()
    {
        if (itemIcon == null || animFaces == null || animFaces.Length == 0) return;
        int spriteIndex = animUseFaceIndex
            ? animFaces[currentAnimIndex]
            : animFaces[currentAnimIndex] - 1;
        if (currentData is DiceItemSO diceData &&
            SpecialDiceSprites.TryGetSpecialFaceSprite(diceData, spriteIndex, out Sprite special) &&
            special != null)
        {
            itemIcon.sprite = special;
            return;
        }
        if (animSprites == null || spriteIndex < 0 || spriteIndex >= animSprites.Length) return;
        Sprite next = animSprites[spriteIndex];
        if (next == null) return;
        itemIcon.sprite = next;
    }

    // 버튼 클릭 시 작동하는 구매 로직
    private void TryPurchase()
    {
        if (isPurchased || isLocked || currentData == null || manager == null || manager.diceManager == null) return;

        //할인된 최종 가격을 계산해서 ShopManager에게 결제를 요청
        int actualPrice = GetFinalPrice();
        bool usedDiscount = !manager.diceManager.isNextShopFree && !isLuckyCatFree && !isEncounterFree && actualPrice < Mathf.FloorToInt(ListedUnitPrice() * shopPriceMultiplier * saleMultiplier);
        if (manager.PurchaseItem(currentData, actualPrice))
        {
            if (usedDiscount && currentData is CoatingItemSO) FigureEffectManager.Instance?.NotifyPassiveApplied(FigureEffectType.DiscountCoating);
            if (usedDiscount && currentData is SatelliteItemSO) FigureEffectManager.Instance?.NotifyPassiveApplied(FigureEffectType.DiscountSatellite);
            if (currentData is TicketItemSO boughtTicket && itemIcon != null) TicketFlyFeedback.Play(boughtTicket, itemIcon.rectTransform);
            // 사운드 구매 성공 소리 재생 (코인 지불하는 소리 등)
            isPurchased = true;
            isAnimating = false; //아이템을 구매하면 즉시 애니메이션 연산을 정지    

            if (itemIcon != null) itemIcon.color = new Color(0.3f, 0.3f, 0.3f, 1f);
            FitItemIcon();

            buyButton.interactable = false;
            SetPriceVisual(LocalizationManager.GetUi("UI_SOLD_OUT", "Sold Out"), false);

            manager.HideTooltip();
        }
    }

    //슬롯을 자물쇠 모드로 만드는 전용 함수
    public void SetLockedSlot()
    {
        ClearSeal();
        isLocked = true;
        isPurchased = false;
        isAnimating = false;
        listedPrice = -1;
        saleMultiplier = 1f;

        if (lockUI != null) lockUI.SetActive(true); // 자물쇠 아이콘 켜기
        if (itemIcon != null) itemIcon.color = Color.clear; // 아이템 아이콘 투명하게 숨김
        FitItemIcon();
        SetPriceVisual(LocalizationManager.GetUi("UI_UNKNOWN", "???"), false);

        buyButton.interactable = false; // 버튼 클릭 방지
        buyButton.onClick.RemoveAllListeners();
    }

    // 밀렵꾼이 봉인한 칸: 카드를 어둡게 덮고 쇠사슬 X자와 금색 자물쇠를 얹는다(상인 카드 크기에 맞춘 한 장짜리 그림).
    // 가격·코인·원래 자물쇠는 숨기고, 잠긴 칸처럼 살 수 없고 마우스에도 반응하지 않는다.
    public void SetSealedSlot(MerchantShopSkin.Look look)
    {
        SetLockedSlot();
        Image card = FindChildImage(ref cardImage, "item_parchment");
        if (look == null || look.sealOverlay == null || card == null) return; // 그림이 없으면 원래 자물쇠 칸으로 둔다

        if (lockUI != null) lockUI.SetActive(false);
        if (priceText != null) priceText.text = string.Empty;
        Image coin = FindChildImage(ref coinImage, "Coin");
        if (coin != null && coin.enabled)
        {
            coin.enabled = false;
            sealHidCoin = true;
        }

        if (sealOverlay == null)
        {
            var go = new GameObject("SealOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = card.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(card.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            sealOverlay = go.GetComponent<Image>();
            sealOverlay.raycastTarget = false;
        }
        sealOverlay.sprite = look.sealOverlay;
        sealOverlay.gameObject.SetActive(true);
        sealOverlay.transform.SetAsLastSibling();
    }

    // 봉인 그림을 걷고 숨겼던 코인을 되돌린다(상품이 들어오거나 일반 자물쇠 칸이 될 때).
    void ClearSeal()
    {
        if (sealHidCoin && coinImage != null) coinImage.enabled = true;
        sealHidCoin = false;
        if (sealOverlay != null) sealOverlay.gameObject.SetActive(false);
    }

    Image cardImage, coinImage, sealOverlay;
    bool sealHidCoin;

    Image FindChildImage(ref Image cached, string childName)
    {
        if (cached != null) return cached;
        foreach (Image image in GetComponentsInChildren<Image>(true))
            if (image.gameObject.name == childName) return cached = image;
        return null;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (isLocked) return; // 잠겨있는 슬롯은 툴팁 안 띄움
        if (currentData != null && !isPurchased && manager != null)
        {
            manager.ShowTooltip(LocalizationManager.GetItemDescription(currentData), GetComponent<RectTransform>());
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (manager != null)
        {
            manager.HideTooltip();
        }
    }

    // 최종 가격을 계산하는 전용 함수 (할인 및 무료화 적용)
    public int GetFinalPrice()
    {
        // 이벤트 무료화(선장) 또는 복고양이 무료화 당첨 시 무조건 0원
        if (currentData == null) return 0;
        if ((manager != null && manager.diceManager != null && manager.diceManager.isNextShopFree) || isLuckyCatFree || isEncounterFree) return 0;

        // 원본 SO 가격은 유지, 배율 적용 후 소수점 버림, 이어서 기존 피규어 할인을 적용
        int price = Mathf.Max(0, Mathf.FloorToInt(ListedUnitPrice() * shopPriceMultiplier * saleMultiplier));
        // 코팅 및 위성 20% 할인 적용 (클래스 타입으로 안전하게 구분)
        if (currentData is CoatingItemSO)
        {   
            // InventoryManager를 FigureEffectManager로 변경!
            int discount = FigureEffectManager.Instance != null ? FigureEffectManager.Instance.GetShopDiscountRate(FigureEffectType.DiscountCoating) : 0;
            price = Mathf.FloorToInt(price * (1f - discount / 100f));
        }
        // 위성 아이템 전용 SO 스크립트
        else if (currentData is SatelliteItemSO)
        {
            // 여기도 FigureEffectManager로 변경!
            int discount = FigureEffectManager.Instance != null ? FigureEffectManager.Instance.GetShopDiscountRate(FigureEffectType.DiscountSatellite) : 0;
            price = Mathf.FloorToInt(price * (1f - discount / 100f));
        }

        return Mathf.Max(0, price);
    }

    int ListedUnitPrice()
    {
        if (listedPrice >= 0) return listedPrice;
        return currentData != null ? currentData.price : 0;
    }

    // 데블 다이스 사기 주사위 B: 이 진열품을 0원으로
    public void ApplyEncounterFree()
    {
        isEncounterFree = true;
        RefreshPriceDisplay();
    }

    // 복고양이 당첨 시 호출되는 함수
    public void ApplyLuckyCatFree()
    {
        isLuckyCatFree = true;
        RefreshPriceDisplay();
        GameLog.Log($"[복고양이] {currentData.itemName} 무료 적용!");
    }
}
