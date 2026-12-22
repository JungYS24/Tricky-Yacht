using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 테이블 위 주사위에 마우스를 올리면 뜨는 설명창. 그 주사위에 실제로 붙은 것만 보여 준다.
//   제목 줄(이름 · 기본/특수/디버프 · 눈) → 종류 효과 한 줄(특수·디버프 주사위만) → 악마 저주 → 코팅 → 도장 → 위성
// 장면에 미리 두지 않고 처음 쓸 때 전용 캔버스를 만든다. 입력은 받지 않는다(클릭은 주사위로 그대로 간다).
// 위치: 기본은 주사위 위. 위가 모자라면 아래로 내린다. 가로는 왼쪽 정보 패널과 화면 오른쪽 끝 사이로 밀어 넣는다.
// 마우스 감지는 주사위에 붙는 DiceTooltipHover가 한다.
public class DiceInfoTooltip : MonoBehaviour
{
    // ===== 크기 (1920×1080 기준) =====
    const float Width = 500f;
    const float Pad = 14f;
    const float RowInset = 8f;           // 줄 배경이 판 가장자리에서 들어간 거리
    const float RowGap = 6f;
    const float RowMinHeight = 36f;
    const float ChipHeight = 24f;
    const float GapToDie = 12f;          // 주사위와 설명창 사이(꼬리 포함)
    const float PointerWidth = 22f, PointerHeight = 11f;
    const float LeftPanelEdge = 470f;    // 왼쪽 정보 패널의 오른쪽 끝(화면 왼쪽에서 잰 거리)
    const float ScreenMargin = 10f;

    const float TitleSize = 23f, SubSize = 15f, BodySize = 17f, ChipSize = 14f;

    // ===== 색 =====
    static readonly Color PanelColor = new Color32(44, 27, 17, 245);
    static readonly Color PanelEdge = new Color32(96, 66, 44, 255);
    static readonly Color RowColor = new Color32(33, 20, 12, 255);
    static readonly Color TitleColor = new Color32(240, 222, 196, 255);
    static readonly Color BodyColor = new Color32(206, 186, 160, 255);
    static readonly Color SubColor = new Color32(160, 140, 118, 255);
    static readonly Color HarmfulColor = new Color32(236, 128, 116, 255); // 디버프 주사위 효과 줄
    static readonly Color FightOnlyColor = new Color32(156, 214, 140, 255); // 가니쉬가 준 이번 전투 한정 주사위 줄
    const string NameHex = "#F0DEC4";
    const string NumberHex = "#EE9848";
    static readonly Color CurseChip = new Color32(150, 36, 58, 255);
    static readonly Color CoatingChip = new Color32(142, 108, 204, 255);
    static readonly Color StampChip = new Color32(196, 76, 56, 255);
    static readonly Color SatelliteChip = new Color32(60, 112, 196, 255);

    // 설명 문장 속 숫자(+15, ×1.2, 10%, 1.2배 …)만 주황색으로 칠한다.
    // 앞 글자가 영문·숫자일 때만 건너뛴다(한글 바로 뒤의 '눈금×5'는 칠한다).
    static readonly Regex NumberPattern = new Regex(@"(?<![A-Za-z0-9_.])([+\-−×x]?\d+(?:\.\d+)?(?:%|배)?)");

    static DiceInfoTooltip instance;
    static Sprite roundSprite, pointerSprite;

    RectTransform canvasRect, panel, content, pointer;
    static TMP_FontAsset font; // 설명창과 덱 주사위 설명 팝업(DeckDiceInfoPopup)이 같이 쓴다
    Dice shownDie;
    DiceData1 shownData;
    float panelHeight;

    // ===== 바깥에서 부르는 곳 =====

    // 마우스가 올라와 있는 동안 매 프레임 부른다. 처음이면 내용을 만들고, 그다음부터는 주사위를 따라 위치만 맞춘다.
    public static void Show(Dice die)
    {
        if (die == null || die.myData == null) return;
        DiceInfoTooltip tip = Instance;
        // 같은 주사위라도 새 판에서 다른 주사위 데이터를 받으면 다시 만든다.
        if (tip.shownDie != die || tip.shownData != die.myData)
        {
            tip.shownDie = die;
            tip.shownData = die.myData;
            // 켜 둔 뒤에 만든다. 꺼진 판 안에서는 글자 높이가 0으로 재져서 줄이 겹친다.
            tip.panel.gameObject.SetActive(true);
            tip.Fill(die.myData);
        }
        tip.Place(die);
    }

    // 주사위 설명이 떠 있는지(스낵 설명 팝업이 겹쳐 뜨지 않게 확인한다).
    public static bool IsShowing => instance != null && instance.shownDie != null;

    // 지금 그 주사위의 설명이 떠 있을 때만 내린다(다른 주사위로 넘어간 뒤 늦게 온 나감 신호는 무시).
    public static void Hide(Dice die)
    {
        if (instance == null || instance.shownDie == null) return;
        if (die != null && instance.shownDie != die) return;
        instance.shownDie = null;
        instance.shownData = null;
        instance.panel.gameObject.SetActive(false);
    }

    static DiceInfoTooltip Instance
    {
        get
        {
            if (instance != null) return instance;
            var go = new GameObject("Dice Info Tooltip", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 29000; // HUD보다 위, 디버프 연출 층(30000)보다 아래
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            instance = go.AddComponent<DiceInfoTooltip>();
            instance.Build();
            Canvas.ForceUpdateCanvases(); // 첫 프레임부터 캔버스 크기(1920×1080 기준)로 위치를 계산하게 한다
            return instance;
        }
    }

    // 덱 주사위 설명 팝업처럼 다른 화면에 같은 설명 카드를 놓을 때 쓴다. 꼬리 없는 판을 parent 가운데에 만든다.
    // parent가 켜져 있어야 글자 높이가 제대로 재진다.
    public static RectTransform BuildCard(Transform parent, DiceData1 data)
    {
        font = FindFont();
        RectTransform card = NewRect("Dice Info Card", parent);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        Image cardImage = AddImage(card, RoundSprite(), PanelColor, 1f);
        var edge = cardImage.gameObject.AddComponent<Outline>();
        edge.effectColor = PanelEdge;
        edge.effectDistance = new Vector2(1.5f, -1.5f);

        RectTransform cardContent = NewRect("Content", card);
        cardContent.anchorMin = new Vector2(0f, 1f);
        cardContent.anchorMax = new Vector2(1f, 1f);
        cardContent.sizeDelta = Vector2.zero;
        cardContent.anchoredPosition = Vector2.zero;

        card.sizeDelta = new Vector2(Width, FillContent(cardContent, data));
        return card;
    }

    // ===== 뼈대 =====

    void Build()
    {
        canvasRect = (RectTransform)transform;
        font = FindFont();

        panel = NewRect("Panel", canvasRect);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0f, 1f);
        Image panelImage = AddImage(panel, RoundSprite(), PanelColor, 1f);
        var edge = panelImage.gameObject.AddComponent<Outline>();
        edge.effectColor = PanelEdge;
        edge.effectDistance = new Vector2(1.5f, -1.5f);

        pointer = NewRect("Pointer", panel);
        pointer.pivot = new Vector2(0.5f, 0.5f);
        pointer.sizeDelta = new Vector2(PointerWidth, PointerHeight);
        AddImage(pointer, PointerSprite(), PanelColor, 1f).type = Image.Type.Simple;

        content = NewRect("Content", panel);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.sizeDelta = Vector2.zero;

        panel.gameObject.SetActive(false);
    }

    internal static TMP_FontAsset FindFont()
    {
        // 상점·인벤토리 설명과 같은 글꼴. 없으면 HUD 숫자 글꼴, 그것도 없으면 TMP 기본 글꼴.
        if (InventoryManager.Instance != null && InventoryManager.Instance.descText != null)
            return InventoryManager.Instance.descText.font;
        TMP_FontAsset hud = DebuffFeedback.NumberFont();
        return hud != null ? hud : TMP_Settings.defaultFontAsset;
    }

    // ===== 내용 =====

    void Fill(DiceData1 data)
    {
        panelHeight = FillContent(content, data);
        panel.sizeDelta = new Vector2(Width, panelHeight);
    }

    // content 아래에 설명 줄을 만들고 판 높이를 돌려준다.
    static float FillContent(RectTransform content, DiceData1 data)
    {
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            GameObject old = content.GetChild(i).gameObject;
            old.SetActive(false);
            Destroy(old);
        }

        float inner = Width - Pad * 2f;
        float y = Pad - 2f;

        // 제목 줄: 이름(왼쪽) + 기본/특수/디버프 · 눈(오른쪽 작은 글씨)
        string sub = Category(data);
        string faces = Faces(data);
        if (!string.IsNullOrEmpty(faces)) sub += " · " + faces;
        TextMeshProUGUI subLabel = NewText(content, sub, SubSize, SubColor, 0f, 0f, 400f, TextAlignmentOptions.TopRight, false);
        float subWidth = subLabel.GetPreferredValues(sub).x;
        TextMeshProUGUI title = NewText(content, DiceChoiceWindow.DiceName(data), TitleSize, TitleColor, Pad, y, Mathf.Max(160f, inner - subWidth - 10f), TextAlignmentOptions.TopLeft, true);
        title.fontStyle = FontStyles.Bold;
        float titleHeight = Height(title);
        subLabel.rectTransform.sizeDelta = new Vector2(subWidth + 2f, Height(subLabel));
        subLabel.rectTransform.anchoredPosition = new Vector2(Width - Pad - subWidth - 2f, -(y + Mathf.Max(0f, (TitleSize - SubSize) * 0.6f)));
        y += titleHeight + 4f;

        // 종류 효과 한 줄(특수·디버프·여정 주사위만)
        string effect = EffectText(data);
        if (!string.IsNullOrEmpty(effect))
        {
            TextMeshProUGUI line = NewText(content, Highlight(effect), BodySize, data.IsDebuff ? HarmfulColor : BodyColor, Pad, y, inner, TextAlignmentOptions.TopLeft, true);
            y += Height(line) + 8f;
        }
        else
        {
            y += 4f;
        }

        // 가니쉬가 준 이번 전투 한정 주사위
        if (data.isFightOnlyGift)
        {
            TextMeshProUGUI line = NewText(content, Ui("UI_DICE_TIP_FIGHT_ONLY", "이번 전투 한정 주사위"), BodySize, FightOnlyColor, Pad, y, inner, TextAlignmentOptions.TopLeft, true);
            y += Height(line) + 8f;
        }

        bool anyRow = false;

        // 악마주사위가 이번 전투 동안 건 저주
        if (data.devilCursed)
        {
            y = AddRow(content, y, Ui("UI_DICE_TIP_CHIP_CURSE", "저주"), CurseChip,
                Entry(Ui("UI_DICE_TIP_DEVIL_CURSE", "악마의 저주"), Ui("UI_DICE_TIP_DEVIL_CURSE_DESC", "킵한 채 결산하면 최종 배수에 (1 - 눈 x 0.05)를 곱합니다.")));
            anyRow = true;
        }

        // 코팅(바닐라 포함)
        if (data.isCoated)
        {
            string token = data.type == DiceType.Normal ? "Vanilla" : data.type.ToString();
            y = AddRow(content, y, Ui("UI_DICE_TIP_CHIP_COATING", "코팅"), CoatingChip,
                Entry(Loc(LocalizationManager.ItemTable, "CNT_" + token + "_NAME", token), Loc(LocalizationManager.ItemTable, "CNT_" + token + "_DESC", "")));
            anyRow = true;
        }

        // 도장(주사위당 하나)
        if (data.stampType != StampType.None)
        {
            string token = "CNT_Stamp_" + data.stampType;
            y = AddRow(content, y, Ui("UI_DICE_TIP_CHIP_STAMP", "도장"), StampChip,
                Entry(Loc(LocalizationManager.ItemTable, token + "_NAME", data.stampType.ToString()), Loc(LocalizationManager.ItemTable, token + "_DESC", "")));
            anyRow = true;
        }

        // 위성: 붙은 것만, 한 줄에 하나씩
        if (data.activeSatellites != null && data.activeSatellites.Count > 0)
        {
            var lines = new System.Text.StringBuilder();
            foreach (SatelliteType sat in data.activeSatellites)
            {
                string key = "SAT_" + sat.ToString().ToUpperInvariant();
                if (lines.Length > 0) lines.Append('\n');
                lines.Append(Entry(Loc(LocalizationManager.SatelliteTable, key + "_NAME", sat.ToString()), Loc(LocalizationManager.SatelliteTable, key + "_DESC", "")));
            }
            y = AddRow(content, y, Ui("UI_DICE_TIP_CHIP_SATELLITE", "위성"), SatelliteChip, lines.ToString());
            anyRow = true;
        }

        return anyRow ? y - RowGap + RowInset : y + Pad - 8f;
    }

    // 칩 + 본문 한 줄(길면 줄바꿈). 다음 줄을 놓을 y를 돌려준다.
    static float AddRow(RectTransform content, float y, string chip, Color chipColor, string body)
    {
        float rowWidth = Width - RowInset * 2f;
        RectTransform row = NewRect("Row", content);
        AddImage(row, RoundSprite(), RowColor, 1.25f);

        RectTransform chipRect = NewRect("Chip", row);
        AddImage(chipRect, RoundSprite(), chipColor, 1.6f);
        TextMeshProUGUI chipLabel = NewText(chipRect, chip, ChipSize, Color.white, 0f, 0f, 200f, TextAlignmentOptions.Center, false);
        chipLabel.fontStyle = FontStyles.Bold;
        float chipWidth = chipLabel.GetPreferredValues(chip).x + 16f;
        chipRect.sizeDelta = new Vector2(chipWidth, ChipHeight);
        chipLabel.rectTransform.sizeDelta = new Vector2(chipWidth, ChipHeight);

        float textX = 8f + chipWidth + 10f;
        TextMeshProUGUI text = NewText(row, body, BodySize, BodyColor, textX, 0f, rowWidth - textX - 10f, TextAlignmentOptions.TopLeft, true);
        float textHeight = Height(text);
        float rowHeight = Mathf.Max(RowMinHeight, textHeight + 12f);
        bool singleLine = textHeight + 12f <= RowMinHeight;

        float textY = singleLine ? (rowHeight - textHeight) * 0.5f : 6f;
        text.rectTransform.anchoredPosition = new Vector2(textX, -textY);
        float firstLine = Mathf.Min(textHeight, BodySize * 1.3f);
        chipRect.anchoredPosition = new Vector2(8f, -(textY + (firstLine - ChipHeight) * 0.5f));

        row.anchoredPosition = new Vector2(RowInset, -y);
        row.sizeDelta = new Vector2(rowWidth, rowHeight);
        return y + rowHeight + RowGap;
    }

    // ===== 위치 =====

    void Place(Dice die)
    {
        SpriteRenderer sr = die.GetComponent<SpriteRenderer>();
        Camera cam = Camera.main;
        if (sr == null || cam == null)
        {
            Hide(die);
            return;
        }

        Bounds b = sr.bounds;
        Vector2 top = ToCanvas(cam.WorldToScreenPoint(new Vector3(b.center.x, b.max.y, b.center.z)));
        Vector2 bottom = ToCanvas(cam.WorldToScreenPoint(new Vector3(b.center.x, b.min.y, b.center.z)));
        Rect area = canvasRect.rect;

        float left = area.xMin + LeftPanelEdge;
        float right = area.xMax - ScreenMargin;
        float x = Mathf.Clamp(top.x - Width * 0.5f, left, Mathf.Max(left, right - Width));

        bool above = top.y + GapToDie + panelHeight <= area.yMax - ScreenMargin;
        float yTop = above ? top.y + GapToDie + panelHeight : bottom.y - GapToDie;
        if (!above && yTop - panelHeight < area.yMin + ScreenMargin)
            yTop = area.yMin + ScreenMargin + panelHeight; // 위아래 모두 모자라면 화면 안에 붙여 둔다
        panel.anchoredPosition = new Vector2(x, yTop);

        // 꼬리: 판이 밀려나도 주사위를 가리킨다
        float px = Mathf.Clamp(top.x - x, 18f, Width - 18f);
        pointer.anchorMin = pointer.anchorMax = new Vector2(0f, 1f);
        pointer.anchoredPosition = above
            ? new Vector2(px, -panelHeight - PointerHeight * 0.5f + 1f)
            : new Vector2(px, PointerHeight * 0.5f - 1f);
        pointer.localScale = new Vector3(1f, above ? 1f : -1f, 1f);
    }

    Vector2 ToCanvas(Vector3 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local);
        return local;
    }

    // ===== 문구 =====

    static string Category(DiceData1 d)
    {
        if (d.IsDebuff) return Ui("UI_DICE_TIP_DEBUFF", "디버프");
        if (d.isJourneyDice) return Ui("UI_DICE_TIP_JOURNEY", "여정");
        if (IsSpecial(d)) return Ui("UI_DICE_TIP_SPECIAL", "특수");
        return Ui("UI_DICE_TIP_BASIC", "기본");
    }

    static bool IsSpecial(DiceData1 d)
    {
        if (d.specialEffect != SpecialDieEffect.None) return true;
        return d.faceEffects != null && d.faceEffects.Any(e => e != SpecialDieEffect.None);
    }

    // 눈 1~6 / 눈 1·3·5 / 눈 6
    static string Faces(DiceData1 d)
    {
        if (d.faceValues == null || d.faceValues.Length == 0) return string.Empty;
        int[] v = d.faceValues.Distinct().OrderBy(n => n).ToArray();
        string list;
        if (v.Length == 1) list = v[0].ToString();
        else if (v.Length >= 3 && v[v.Length - 1] - v[0] == v.Length - 1) list = v[0] + "~" + v[v.Length - 1];
        else list = string.Join("·", v);
        string format = Ui("UI_DICE_TIP_FACES", "눈 {0}");
        try { return string.Format(format, list); }
        catch (System.FormatException) { return "눈 " + list; }
    }

    // 특수·디버프·여정 주사위의 효과 설명. 기본 주사위는 없음.
    static string EffectText(DiceData1 d)
    {
        if (!d.IsDebuff && !d.isJourneyDice && !IsSpecial(d)) return null;
        BaseItemDataSO item = GameSaveManager.Instance != null ? GameSaveManager.Instance.FindItemByName(d.diceName) : null;
        string desc = item != null ? LocalizationManager.GetItemDescription(item) : null;
        if (string.IsNullOrEmpty(desc) && d.IsDebuff)
        {
            // 에셋 없이 만든 디버프 주사위(장난의 저주 등)
            if (d.debuffType == DebuffDiceType.Curse) desc = Ui("UI_DICE_TIP_CURSE_DESC", "킵한 채 결산하면 최종 배수에 (1 - 눈 x 0.05)를 곱합니다.");
            else if (d.debuffType == DebuffDiceType.Spine) desc = Ui("UI_DICE_TIP_SPINE_DESC", "킵한 채 결산하면 눈 x 2만큼 체력 감소.");
        }
        return Clean(desc);
    }

    static string Entry(string name, string desc)
    {
        string clean = Clean(desc);
        string head = "<color=" + NameHex + "><b>" + Clean(name) + "</b></color>";
        return string.IsNullOrEmpty(clean) ? head : head + "  " + Highlight(clean);
    }

    static string Highlight(string text)
    {
        return string.IsNullOrEmpty(text) ? text : NumberPattern.Replace(text, "<color=" + NumberHex + ">$1</color>");
    }

    static string Clean(string text)
    {
        return string.IsNullOrEmpty(text) ? text : text.Replace("\r\n", " ").Replace('\n', ' ').Trim();
    }

    // 번역표에 키가 없으면 한국어 기본값을 쓴다(GetUi는 없는 키에 "No translation found…"를 돌려준다).
    static string Ui(string key, string fallback) => Loc(LocalizationManager.UiTable, key, fallback);

    static string Loc(string table, string key, string fallback)
    {
        return LocalizationManager.TryGetLocalized(table, key, out string value) ? value : fallback;
    }

    // ===== UI 부품 =====

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        return rect;
    }

    static Image AddImage(RectTransform rect, Sprite sprite, Color color, float cornerScale)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = cornerScale; // 클수록 모서리가 작아진다
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static TextMeshProUGUI NewText(RectTransform parent, string text, float size, Color color, float x, float y, float width, TextAlignmentOptions align, bool wrap)
    {
        RectTransform rect = NewRect("Text", parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.richText = true;
        label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        label.text = text;
        float height = label.GetPreferredValues(text, width, 0f).y;
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, -y);
        return label;
    }

    static float Height(TextMeshProUGUI label) => label.rectTransform.sizeDelta.y;

    // 둥근 사각형(9-slice). 판·줄·칩이 같이 쓴다.
    internal static Sprite RoundSprite()
    {
        if (roundSprite != null) return roundSprite;
        const int size = 40;
        const float radius = 10f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Dice Tooltip Round",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                var c = new Vector2(Mathf.Clamp(p.x, radius, size - radius), Mathf.Clamp(p.y, radius, size - radius));
                float a = Mathf.Clamp01(radius - Vector2.Distance(p, c) + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        roundSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(12f, 12f, 12f, 12f));
        return roundSprite;
    }

    // 아래를 가리키는 꼬리 삼각형. 아래로 띄울 때는 위아래를 뒤집어 쓴다.
    static Sprite PointerSprite()
    {
        if (pointerSprite != null) return pointerSprite;
        const int w = 32, h = 16;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "Dice Tooltip Pointer",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float half = (y + 0.5f) / h * (w * 0.5f); // 아래(y=0)가 꼭짓점
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(half - Mathf.Abs(x + 0.5f - w * 0.5f) + 0.5f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        pointerSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return pointerSprite;
    }
}
