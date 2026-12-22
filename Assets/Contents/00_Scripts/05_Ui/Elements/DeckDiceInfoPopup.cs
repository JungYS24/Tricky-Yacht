using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 덱 화면에서 주사위 칸을 누르면 뜨는 설명 팝업.
//   화면 전체를 어둡게 덮고, 가운데에 그 주사위 그림 → 설명 카드(DiceInfoTooltip과 같은 내용) → 취소 버튼을 세로로 놓는다.
// 장면에 미리 두지 않고 처음 쓸 때 전용 캔버스를 만든다(씬 수정 없음).
// 닫기: 취소 버튼, 어두운 바깥 클릭, Esc. 덱 화면이 닫히면 같이 닫힌다(DeckUI).
public class DeckDiceInfoPopup : MonoBehaviour
{
    // ===== 크기 (1920×1080 기준) =====
    const float IconSize = 176f;
    const float IconGap = 20f;         // 주사위 그림과 카드 사이
    const float ButtonGap = 24f;       // 카드와 취소 버튼 사이
    const float ButtonWidth = 200f, ButtonHeight = 56f;
    const float ButtonTextSize = 24f;
    const float FadeTime = 0.12f;

    // ===== 색 =====
    static readonly Color DimColor = new Color32(5, 11, 13, 200);
    static readonly Color ButtonColor = new Color32(100, 63, 42, 255);
    static readonly Color ButtonHover = new Color32(149, 98, 63, 255);
    static readonly Color ButtonPressed = new Color32(60, 41, 32, 255);
    static readonly Color ButtonText = new Color32(241, 224, 197, 255);

    static DeckDiceInfoPopup instance;

    RectTransform canvasRect, body, iconRect, buttonRect, card;
    CanvasGroup group;
    Image icon;
    Image source;      // 덱 칸의 주사위 그림. 눈금 애니메이션·프리즘 색을 그대로 따라 그린다.
    TextMeshProUGUI cancelLabel;
    float fade;

    // ===== 바깥에서 부르는 곳 =====

    public static bool IsOpen => instance != null && instance.body != null && instance.body.gameObject.activeSelf;

    public static void Show(DiceData1 data, Image sourceIcon)
    {
        if (data == null) return;
        DeckDiceInfoPopup popup = Instance;
        popup.Open(data, sourceIcon);
    }

    public static void Close()
    {
        if (instance == null || instance.body == null || instance.dim == null) return; // 장면을 내리는 중이면 이미 지워졌을 수 있다
        instance.source = null;
        if (instance.card != null)
        {
            instance.card.gameObject.SetActive(false);
            Destroy(instance.card.gameObject);
            instance.card = null;
        }
        instance.body.gameObject.SetActive(false);
        instance.dim.gameObject.SetActive(false);
    }

    static DeckDiceInfoPopup Instance
    {
        get
        {
            if (instance != null) return instance;
            var go = new GameObject("Deck Dice Info Popup", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 29500; // 덱 화면·주사위 설명창(29000)보다 위, 디버프 연출 층(30000)보다 아래
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            instance = go.AddComponent<DeckDiceInfoPopup>();
            instance.Build();
            Canvas.ForceUpdateCanvases();
            return instance;
        }
    }

    // ===== 뼈대 =====

    Image dim;

    void Build()
    {
        canvasRect = (RectTransform)transform;
        group = gameObject.AddComponent<CanvasGroup>();

        // 어두운 바깥: 뒤의 덱 화면 입력을 막고, 누르면 닫는다.
        RectTransform dimRect = NewRect("Dim", canvasRect);
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.sizeDelta = Vector2.zero;
        dim = dimRect.gameObject.AddComponent<Image>();
        dim.color = DimColor;
        dim.raycastTarget = true;
        var dimButton = dimRect.gameObject.AddComponent<Button>();
        dimButton.transition = Selectable.Transition.None;
        dimButton.navigation = new Navigation { mode = Navigation.Mode.None };
        dimButton.onClick.AddListener(Close);

        body = NewRect("Body", canvasRect);
        body.sizeDelta = Vector2.zero;

        // 주사위 그림
        iconRect = NewRect("Dice", body);
        iconRect.sizeDelta = new Vector2(IconSize, IconSize);
        icon = iconRect.gameObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        // 취소 버튼
        buttonRect = NewRect("Cancel", body);
        buttonRect.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
        var buttonImage = buttonRect.gameObject.AddComponent<Image>();
        buttonImage.sprite = DiceInfoTooltip.RoundSprite();
        buttonImage.type = Image.Type.Sliced;
        buttonImage.pixelsPerUnitMultiplier = 1f;
        buttonImage.color = Color.white;
        var edge = buttonRect.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color32(21, 16, 14, 255);
        edge.effectDistance = new Vector2(1.5f, -1.5f);
        var button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = ButtonHover;
        colors.selectedColor = ButtonColor;
        colors.pressedColor = ButtonPressed;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.onClick.AddListener(Close);

        RectTransform labelRect = NewRect("Label", buttonRect);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.sizeDelta = Vector2.zero;
        cancelLabel = labelRect.gameObject.AddComponent<TextMeshProUGUI>();
        cancelLabel.fontSize = ButtonTextSize;
        cancelLabel.fontStyle = FontStyles.Bold;
        cancelLabel.color = ButtonText;
        cancelLabel.alignment = TextAlignmentOptions.Center;
        cancelLabel.textWrappingMode = TextWrappingModes.NoWrap;
        cancelLabel.raycastTarget = false;

        dim.gameObject.SetActive(false);
        body.gameObject.SetActive(false);
    }

    void Open(DiceData1 data, Image sourceIcon)
    {
        source = sourceIcon;
        dim.gameObject.SetActive(true);
        body.gameObject.SetActive(true); // 켜 둔 뒤에 카드를 만든다. 꺼진 상태에서는 글자 높이가 0으로 재진다.

        if (card != null)
        {
            card.gameObject.SetActive(false);
            Destroy(card.gameObject);
        }
        card = DiceInfoTooltip.BuildCard(body, data);

        TMP_FontAsset font = DiceInfoTooltip.FindFont();
        if (font != null) cancelLabel.font = font;
        cancelLabel.text = LocalizationManager.TryGetLocalized(LocalizationManager.UiTable, "UI_DICE_INFO_CANCEL", out string label) ? label : "취소";

        // 위에서부터 그림 → 카드 → 버튼. 묶음 전체가 화면 가운데에 오게 놓는다.
        float cardHeight = card.sizeDelta.y;
        float total = IconSize + IconGap + cardHeight + ButtonGap + ButtonHeight;
        float top = total * 0.5f;
        iconRect.anchoredPosition = new Vector2(0f, top - IconSize * 0.5f);
        card.anchoredPosition = new Vector2(0f, top - IconSize - IconGap - cardHeight * 0.5f);
        buttonRect.anchoredPosition = new Vector2(0f, top - IconSize - IconGap - cardHeight - ButtonGap - ButtonHeight * 0.5f);

        CopyIcon();
        fade = 0f;
        group.alpha = 0f;
        iconRect.localScale = Vector3.one * 0.85f;
        EventSystem.current?.SetSelectedGameObject(null);
    }

    // ===== 매 프레임 =====

    void Update()
    {
        if (!IsOpen) return;

        if (fade < 1f)
        {
            fade = Mathf.Min(1f, fade + Time.unscaledDeltaTime / FadeTime);
            group.alpha = fade;
            float pop = 1f - (1f - fade) * (1f - fade);
            iconRect.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, pop);
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            Close();
    }

    // 덱 칸 그림이 같은 프레임에 바뀐 뒤(눈금 애니메이션·도장 새김)에 따라 그린다.
    void LateUpdate()
    {
        if (IsOpen) CopyIcon();
    }

    void CopyIcon()
    {
        if (source == null)
        {
            icon.enabled = icon.sprite != null;
            return;
        }
        icon.sprite = source.sprite;
        Color c = source.color;
        c.a = 1f; // 이번 판에 쓴 주사위도 팝업에서는 선명하게 보여 준다
        icon.color = c;
        icon.enabled = icon.sprite != null;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        return rect;
    }
}
