using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 게임오버·게임 클리어가 같이 쓰는 결과 판(장면의 "Game Over Panel")의 모양을 코드로 바꾼다.
// 피규어 팝업(FigurePopupSkin)과 같은 계열: 따뜻한 갈색 판 + 얇은 나무 테두리, 위에 걸친 나무 명판(제목 한 줄),
// 클리어일 때만 명판 아래 축하 문구, 기사 그림(어두운 칸), 결과 2×2(스테이지·점수 / 피규어·골드), 메인으로 버튼.
// 장면 부품(Frame, Image, ArtWindow, StatPanel, TitlePlaque, Main From Clear)은 그대로 쓰고 그림과 위치만 바꾼다.
// GameOverPanelController가 붙이고 부른다. 장면 구성이 예상과 다르면 꺼져서 원래 모양 그대로 둔다.
[DisallowMultipleComponent]
public class EndingPanelSkin : MonoBehaviour
{
    // ===== 크기 (1920×1080 기준) =====
    const float Width = 660f;
    const float Side = 40f;            // 그림·결과 칸 좌우 여백
    const float PlaqueW = 500f, PlaqueH = 78f, PlaqueRise = 42f;
    const float ArtH = 330f;
    const float StatsH = 112f;
    const float ButtonW = 280f, ButtonH = 62f;
    const float BottomPad = 58f;
    const float TitleSize = 42f, CongratsSize = 32f, SubSize = 20f, LabelSize = 19f, ValueSize = 24f, ButtonSize = 27f;

    // ===== 색 =====
    static readonly Color TitleColor = new Color32(246, 204, 104, 255);
    static readonly Color Cream = new Color32(240, 222, 196, 255);
    static readonly Color Soft = new Color32(206, 186, 160, 255);
    static readonly Color Gold = new Color32(246, 204, 104, 255);
    static readonly Color LineColor = new Color32(58, 36, 20, 255);

    RectTransform frame, art, artWindow, statPanel, plaque, button, shadow, rivetL, rivetR;
    TextMeshProUGUI title, congrats, sub, buttonText;
    TextMeshProUGUI stageLabel, stageValue, scoreLabel, scoreValue, figureLabel, figureValue, goldLabel, goldValue;
    RectTransform vLine, hLine;
    TMP_FontAsset font;
    Image artImage;
    Sprite knightSprite;           // 장면에 있던 기사 그림(게임오버에서 그대로 쓴다)
    static Sprite victorySprite;   // 클리어 그림: 공허 배경 위에서 부서지는 악마 주사위(Resources/Ending_VictoryArt)
    static Material outlineMaterial;
    static TMP_FontAsset outlineFont;
    bool built;

    void Awake()
    {
        Build();
    }

    public void EnsureBuilt()
    {
        Build();
    }

    public bool Ready => built && enabled;

    // 결과 판을 띄울 때 부른다. 클리어면 축하 문구를 넘기고 victory=true(승리 그림), 게임오버면 null·false(기사 그림).
    public void Show(string titleText, string congratsText, string subText, bool victory)
    {
        Build();
        if (!Ready) return;
        if (victorySprite == null) victorySprite = Resources.Load<Sprite>("Ending_VictoryArt");
        artImage.sprite = victory && victorySprite != null ? victorySprite : knightSprite;
        artImage.preserveAspect = false;
        title.text = titleText ?? string.Empty;
        congrats.text = congratsText ?? string.Empty;
        sub.text = subText ?? string.Empty;
        congrats.gameObject.SetActive(!string.IsNullOrEmpty(congratsText));
        sub.gameObject.SetActive(!string.IsNullOrEmpty(subText));

        figureLabel.text = Ui("UI_RESULT_FIGURES", "보유 피규어");
        goldLabel.text = Ui("UI_RESULT_GOLD", "남은 골드");
        int figures = InventoryManager.Instance != null && InventoryManager.Instance.ownedFigures != null ? InventoryManager.Instance.ownedFigures.Count : 0;
        DiceManager dm = DiceManager.Instance;
        int gold = dm != null && dm.shopManager != null ? dm.shopManager.currentGold : 0;
        figureValue.text = figures.ToString();
        goldValue.text = gold.ToString("N0");
        Layout();
    }

    // ===== 뼈대 =====

    void Build()
    {
        if (built) return;
        var controller = GetComponent<GameOverPanelController>();
        frame = Find(transform, "Frame");
        art = frame != null ? Find(frame, "Image") : null;
        artWindow = frame != null ? Find(frame, "ArtWindow") : null;
        statPanel = frame != null ? Find(frame, "StatPanel") : null;
        plaque = frame != null ? Find(frame, "TitlePlaque") : null;
        button = frame != null ? Find(frame, "Main From Clear") : null;
        stageLabel = FindText(statPanel, "stageText");
        scoreLabel = FindText(statPanel, "scoreText");
        stageValue = controller != null && controller.stageNumberText != null ? controller.stageNumberText : FindText(statPanel, "stage");
        scoreValue = controller != null && controller.scoreText != null ? controller.scoreText : FindText(statPanel, "score");
        if (frame == null || art == null || artWindow == null || statPanel == null || plaque == null || button == null
            || stageLabel == null || scoreLabel == null || stageValue == null || scoreValue == null)
        {
            enabled = false;
            return;
        }
        font = stageLabel.font;
        artImage = art.GetComponent<Image>();
        if (artImage == null)
        {
            enabled = false;
            return;
        }
        knightSprite = artImage.sprite;

        // 판 뒤의 부드러운 그림자
        shadow = NewRect("FrameShadow", frame.parent);
        shadow.SetSiblingIndex(frame.GetSiblingIndex());
        shadow.anchorMin = shadow.anchorMax = frame.anchorMin;
        shadow.pivot = frame.pivot;
        Image sh = shadow.gameObject.AddComponent<Image>();
        sh.sprite = FigurePopupSkin.ShadowSprite();
        sh.type = Image.Type.Sliced;
        sh.color = new Color(0f, 0f, 0f, 0.6f);
        sh.raycastTarget = false;

        Restyle(frame, FigurePopupSkin.FrameSprite());
        Restyle(plaque, FigurePopupSkin.WoodButtonSprite());
        Restyle(statPanel, FigurePopupSkin.InsetSprite());
        Restyle(artWindow, FigurePopupSkin.InsetSprite());
        Restyle(button, FigurePopupSkin.WoodButtonSprite());
        artWindow.SetSiblingIndex(art.GetSiblingIndex()); // 어두운 칸을 그림 뒤로

        // 장식은 판 모양과 맞지 않아 숨긴다(지우지 않는다)
        Hide(frame, "CornerDeco_BL");
        Hide(frame, "CornerDeco_BR");
        Hide(frame, "DiceDeco");

        // 명판: 원래 글자(여러 줄 클리어 문구가 넘치던 것)는 숨기고 제목 한 줄을 새로 쓴다. 양 끝에 못.
        foreach (Transform child in plaque) child.gameObject.SetActive(false);
        title = NewText(plaque, "Title", TitleSize, TitleColor, TextAlignmentOptions.Center, true);
        Stretch(title.rectTransform, 40f, 4f);
        rivetL = Rivet(plaque, 22f);
        rivetR = Rivet(plaque, PlaqueW - 22f);

        congrats = NewText(frame, "Congrats", CongratsSize, Cream, TextAlignmentOptions.Center, true);
        sub = NewText(frame, "Sub", SubSize, Soft, TextAlignmentOptions.Center, false);
        sub.textWrappingMode = TextWrappingModes.Normal;

        // 결과 칸: 기존 두 줄(스테이지·점수)에 피규어·골드를 더해 2×2
        figureLabel = NewText(statPanel, "FigureLabel", LabelSize, Soft, TextAlignmentOptions.MidlineLeft, false);
        figureValue = NewText(statPanel, "FigureValue", ValueSize, Cream, TextAlignmentOptions.MidlineRight, false);
        goldLabel = NewText(statPanel, "GoldLabel", LabelSize, Soft, TextAlignmentOptions.MidlineLeft, false);
        goldValue = NewText(statPanel, "GoldValue", ValueSize, Cream, TextAlignmentOptions.MidlineRight, false);
        StyleStat(stageLabel, LabelSize, Soft, TextAlignmentOptions.MidlineLeft);
        StyleStat(scoreLabel, LabelSize, Soft, TextAlignmentOptions.MidlineLeft);
        StyleStat(stageValue, ValueSize, Cream, TextAlignmentOptions.MidlineRight);
        StyleStat(scoreValue, ValueSize, Gold, TextAlignmentOptions.MidlineRight);
        vLine = Line(statPanel);
        hLine = Line(statPanel);

        // 버튼: 나무 판 + 외곽선 글자, 누르면 밝기만 바뀐다
        Button b = button.GetComponent<Button>();
        if (b != null)
        {
            b.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.selectedColor = Color.white;
            b.colors = colors;
        }
        buttonText = button.GetComponentInChildren<TextMeshProUGUI>(true);
        if (buttonText != null)
        {
            buttonText.fontSize = ButtonSize;
            buttonText.color = Cream;
            buttonText.alignment = TextAlignmentOptions.Center;
            ApplyOutline(buttonText);
            Stretch(buttonText.rectTransform, 12f, 4f);
        }

        built = true;
    }

    // ===== 배치 =====

    void Layout()
    {
        float inner = Width - Side * 2f;
        Place(plaque, (Width - PlaqueW) * 0.5f, -PlaqueRise, PlaqueW, PlaqueH);
        PlaceCenter(rivetL, 22f, PlaqueH * 0.5f);
        PlaceCenter(rivetR, PlaqueW - 22f, PlaqueH * 0.5f);

        float y = PlaqueH - PlaqueRise + 20f; // 명판 바로 아래
        if (congrats.gameObject.activeSelf)
        {
            Place(congrats.rectTransform, Side, y, inner, 44f);
            y += 46f;
        }
        if (sub.gameObject.activeSelf)
        {
            float h = Mathf.Max(26f, sub.GetPreferredValues(sub.text, inner, 0f).y);
            Place(sub.rectTransform, Side, y, inner, h);
            y += h + 18f;
        }

        // 그림: 어두운 칸 위에 기사 그림
        Place(artWindow, Side - 4f, y - 4f, inner + 8f, ArtH + 8f);
        Place(art, Side, y, inner, ArtH);
        y += ArtH + 22f;

        // 결과 2×2
        Place(statPanel, Side, y, inner, StatsH);
        float half = inner * 0.5f, row = StatsH * 0.5f;
        Cell(stageLabel, stageValue, 0f, 0f, half, row);
        Cell(scoreLabel, scoreValue, half, 0f, half, row);
        Cell(figureLabel, figureValue, 0f, row, half, row);
        Cell(goldLabel, goldValue, half, row, half, row);
        Place(vLine, half - 1f, 14f, 2f, StatsH - 28f);
        Place(hLine, 16f, row - 1f, inner - 32f, 2f);
        y += StatsH + 28f;

        Place(button, (Width - ButtonW) * 0.5f, y, ButtonW, ButtonH);
        y += ButtonH + BottomPad;

        frame.sizeDelta = new Vector2(Width, y);
        shadow.sizeDelta = frame.sizeDelta + new Vector2(28f, 28f);
        shadow.anchoredPosition = frame.anchoredPosition + new Vector2(0f, -10f);
    }

    static void Cell(TextMeshProUGUI label, TextMeshProUGUI value, float x, float y, float w, float h)
    {
        Place(label.rectTransform, x + 22f, y, w - 44f, h);
        Place(value.rectTransform, x + 22f, y, w - 44f, h);
    }

    // ===== 부품 =====

    TextMeshProUGUI NewText(RectTransform parent, string name, float size, Color color, TextAlignmentOptions align, bool outline)
    {
        RectTransform rect = NewRect(name, parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        if (outline) ApplyOutline(label);
        return label;
    }

    static void StyleStat(TextMeshProUGUI label, float size, Color color, TextAlignmentOptions align)
    {
        label.fontSize = size;
        label.enableAutoSizing = false;
        label.color = color;
        label.alignment = align;
        label.textWrappingMode = TextWrappingModes.NoWrap;
    }

    // HUD 글자처럼 어두운 외곽선. TMP 외곽선은 글자 안쪽까지 먹어서 얇아지므로 그만큼 글자를 부풀린다(FaceDilate).
    // 글꼴마다 하나만 만들어 같이 쓴다(디버프 숫자용 머티리얼은 건드리지 않는다).
    static void ApplyOutline(TextMeshProUGUI label)
    {
        TMP_FontAsset f = label.font;
        if (f == null || f.material == null) return;
        if (outlineMaterial == null || outlineFont != f)
        {
            outlineMaterial = new Material(f.material) { name = "Ending Panel Outline" };
            outlineMaterial.EnableKeyword(ShaderUtilities.Keyword_Outline);
            outlineMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
            outlineMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.2f);
            outlineMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(18, 9, 4, 255));
            outlineFont = f;
        }
        label.fontSharedMaterial = outlineMaterial;
    }

    static RectTransform Line(RectTransform parent)
    {
        RectTransform rect = NewRect("Divider", parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = LineColor;
        image.raycastTarget = false;
        return rect;
    }

    static RectTransform Rivet(RectTransform parent, float x)
    {
        RectTransform rect = NewRect("Rivet", parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = FigurePopupSkin.RivetSprite();
        image.raycastTarget = false;
        rect.sizeDelta = new Vector2(12f, 12f);
        return rect;
    }

    static void Restyle(RectTransform rect, Sprite sprite)
    {
        Image image = rect.GetComponent<Image>();
        if (image == null) return;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
        image.color = Color.white;
    }

    static void Hide(Transform parent, string name)
    {
        RectTransform t = Find(parent, name);
        if (t != null) t.gameObject.SetActive(false);
    }

    static void Place(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
    }

    static void PlaceCenter(RectTransform rect, float x, float y)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, -y);
    }

    static void Stretch(RectTransform rect, float padX, float padY)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padX, padY);
        rect.offsetMax = new Vector2(-padX, -padY);
    }

    static TextMeshProUGUI FindText(RectTransform parent, string name)
    {
        RectTransform t = parent != null ? Find(parent, name) : null;
        return t != null ? t.GetComponent<TextMeshProUGUI>() : null;
    }

    static RectTransform Find(Transform parent, string name)
    {
        if (parent == null) return null;
        foreach (Transform child in parent)
        {
            if (child.name == name) return child as RectTransform;
            RectTransform deeper = Find(child, name);
            if (deeper != null) return deeper;
        }
        return null;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    static string Ui(string key, string fallback)
    {
        return LocalizationManager.TryGetLocalized(LocalizationManager.UiTable, key, out string value) ? value : fallback;
    }
}
