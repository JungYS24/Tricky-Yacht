using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 악마 주사위 대사창(등장 대사·각성 대사가 같이 쓴다).
// 대사창 그림 한 장(Resources/BossDialog_Panel: 나무 테두리 + 검자주 판 + 붉은 모서리 + 악마 눈 문양 이름표)이 있으면 그것을 쓴다
// (CreateBossDialoguePanel). 아래는 그 그림이 없을 때 쓰는 예비 모양이다:
// 덱·도감 버튼 테두리(calc_btn_frame, 없으면 같은 색으로 만든 그림)로 화면 아래를 가로로 덮고 같은 재질의 이름표를 단다.
// 줄이 다 나오면 오른쪽 아래 ▼가 깜빡인다(BossDialogNextMark).
public static partial class DebuffFeedback
{
    const float BossDialogSide = 24f;      // 화면 좌우 여백
    const float BossDialogBottom = 24f;
    const float BossDialogHeight = 196f;
    const float BossDialogTextSize = 34f;
    const float BossDialogNameSize = 28f;
    const float BossDialogRise = 24f;      // 나타날 때 아래에서 올라오는 거리
    const float BossDialogFadeIn = 0.2f;
    const float BossDialogMarkPixel = 4f;  // ▼ 픽셀 하나 = 4px(나무 테두리 그림과 같은 블록 크기)
    const string BossDialogFrameName = "calc_btn_frame";

    // 나무 테두리 색(calc_btn_frame에서 그대로 땄다)
    static readonly Color32 BdOutline = new Color32(28, 14, 8, 255);
    static readonly Color32 BdRimTop = new Color32(184, 110, 66, 255);
    static readonly Color32 BdRimSide = new Color32(158, 90, 52, 255);
    static readonly Color32 BdRimBottom = new Color32(122, 66, 38, 255);
    static readonly Color32 BdInner = new Color32(62, 30, 18, 255);
    static readonly Color32 BdInnerTop = new Color32(106, 56, 36, 255);
    static readonly Color32 BdFill = new Color32(93, 48, 31, 255);
    static readonly Color32 BdInk = new Color32(236, 190, 110, 255);      // ▼ 금색(판 안쪽 금줄과 같은 색)
    static readonly Color32 BdInkTop = new Color32(250, 214, 150, 255);
    static readonly Color BdTextColor = new Color32(246, 234, 214, 255);
    static readonly Color BdNameColor = new Color32(255, 214, 120, 255);

    static Sprite bossDialogFrame, bossDialogTab, bossDialogNext;
    static Material bossDialogOutline;
    static TMP_FontAsset bossDialogOutlineFont;

    // 대사창을 만들고 글자를 돌려준다. 글자의 부모(대사창 뿌리)를 끄면 판·이름표·▼가 함께 꺼진다.
    // 이름은 지금 보스의 이름(번역)이다.
    static TextMeshProUGUI CreateBossDialogue(RectTransform parent)
    {
        DiceManager dm = DiceManager.Instance;
        EncounterEventPanel panel = dm != null ? dm.encounterEventPanel : null;
        TextMeshProUGUI reference = panel != null ? panel.dialogueText : null;
        TMP_FontAsset font = reference != null ? reference.font : NumberFont();

        // 대사창 그림(이름표·악마 눈 문양이 붙은 한 장)이 있으면 그것을 쓴다
        Sprite art = BossDialogPanelArt();
        if (art != null) return CreateBossDialoguePanel(parent, art, font, dm);

        Sprite frame = BossDialogFrame();

        // 뿌리: 화면 아래를 가로로 덮는다. 그림자 → 판 → 이름표 → 글자 → ▼ 순서로 그린다.
        var rootGo = new GameObject("Boss Dialogue", typeof(RectTransform), typeof(CanvasGroup));
        var root = (RectTransform)rootGo.transform;
        root.SetParent(parent, false);
        root.anchorMin = new Vector2(0f, 0f);
        root.anchorMax = new Vector2(1f, 0f);
        root.pivot = new Vector2(0.5f, 0f);
        root.sizeDelta = new Vector2(-BossDialogSide * 2f, BossDialogHeight);
        root.anchoredPosition = new Vector2(0f, BossDialogBottom - BossDialogRise);
        var group = rootGo.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        Image shadow = CreateImage("Shadow", null, Vector2.zero, root);
        shadow.color = new Color(0f, 0f, 0f, 0.45f);
        Stretch(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(0f, -8f);
        shadow.rectTransform.offsetMax = new Vector2(0f, -8f);

        // 판의 무늬(호두나무 결)가 늘어나지 않게 가운데·가장자리를 타일로 깐다
        Image box = CreateImage("Frame", frame, Vector2.zero, root);
        box.type = Image.Type.Tiled;
        box.fillCenter = true;
        box.preserveAspect = false;
        box.pixelsPerUnitMultiplier = 1f;
        Stretch(box.rectTransform);

        // 이름표: 같은 재질의 작은 판, 판 왼쪽 위에 걸친다
        string speaker = SpeakerName(dm);
        if (!string.IsNullOrEmpty(speaker))
        {
            Image tab = CreateImage("Name Tab", BossDialogTab(), Vector2.zero, root);
            tab.type = Image.Type.Tiled;
            tab.fillCenter = true;
            tab.preserveAspect = false;
            tab.pixelsPerUnitMultiplier = 1f;
            var nameGo = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
            var nameRect = (RectTransform)nameGo.transform;
            nameRect.SetParent(tab.rectTransform, false);
            Stretch(nameRect);
            var name = nameGo.GetComponent<TextMeshProUGUI>();
            if (font != null) name.font = font;
            name.fontSize = BossDialogNameSize;
            name.color = BdNameColor;
            name.alignment = TextAlignmentOptions.Center;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.raycastTarget = false;
            name.text = speaker;
            Material outline = BossDialogOutline(name.font);
            if (outline != null) name.fontSharedMaterial = outline;
            float nameWidth = name.GetPreferredValues(speaker).x;
            RectTransform tr = tab.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0f, 1f);
            tr.pivot = new Vector2(0f, 0f);
            tr.sizeDelta = new Vector2(Mathf.Ceil((nameWidth + 72f) / 4f) * 4f, 64f); // 4px 블록에 맞춘다
            tr.anchoredPosition = new Vector2(56f, -30f); // 판 위로 34px 걸친다
        }

        // 대사 글자
        var go = new GameObject("Boss Line", typeof(RectTransform), typeof(TextMeshProUGUI));
        var textRect = (RectTransform)go.transform;
        textRect.SetParent(root, false);
        Stretch(textRect);
        var label = go.GetComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.color = BdTextColor;
        label.fontSize = BossDialogTextSize;
        label.margin = new Vector4(64f, 52f, 96f, 40f);
        label.alignment = TextAlignmentOptions.TopLeft;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = false;

        // ▼ 넘김 표시(줄이 다 나오면 깜빡인다)
        Image mark = CreateImage("Next Mark", BossDialogNext(), new Vector2(7f * BossDialogMarkPixel, 5f * BossDialogMarkPixel), root);
        RectTransform mr = mark.rectTransform;
        mr.anchorMin = mr.anchorMax = new Vector2(1f, 0f);
        mr.pivot = new Vector2(1f, 0f);
        mr.anchoredPosition = new Vector2(-56f, 50f);
        mark.gameObject.AddComponent<BossDialogNextMark>().Bind(label);

        // 아래에서 살짝 올라오며 나타난다
        DOTween.Sequence().SetUpdate(true).SetLink(rootGo)
            .Append(group.DOFade(1f, BossDialogFadeIn))
            .Join(root.DOAnchorPosY(BossDialogBottom, BossDialogFadeIn).SetEase(Ease.OutQuad));
        return label;
    }

    // ---------- 대사창 그림 한 장(Resources/BossDialog_Panel) ----------
    // 그림 1088×248: 위 38px까지는 이름표·문양만 튀어나온 부분이고 그 아래가 대사창 본체다.
    // 9-slice 경계(왼쪽 290 = 문양·이름표까지, 위 90, 오른쪽 60, 아래 52)라 가로로만 늘어나고 장식은 그대로 남는다.
    // 판 안쪽은 원본보다 조금 밝은 검자주에 4px 픽셀 질감(밝고 어두운 블록 + 옅은 가로 결)을 넣었다.
    const string BossDialogPanelArtName = "BossDialog_Panel";
    const float PanelHeight = 248f;
    const float PanelBoxTop = 38f;                              // 그림 위에서 본체 윗선까지
    static readonly Rect PanelNameArea = new Rect(146f, 13f, 118f, 44f); // 이름표 안쪽(그림 왼쪽 위 기준 x, y, 폭, 높이)
    const float PanelNameMax = 26f, PanelNameMin = 16f;
    const float PanelTextMin = 26f;
    static Sprite bossDialogPanelArt;
    static bool bossDialogPanelChecked;

    static Sprite BossDialogPanelArt()
    {
        if (!bossDialogPanelChecked)
        {
            bossDialogPanelArt = Resources.Load<Sprite>(BossDialogPanelArtName);
            bossDialogPanelChecked = true;
        }
        return bossDialogPanelArt;
    }

    static TextMeshProUGUI CreateBossDialoguePanel(RectTransform parent, Sprite art, TMP_FontAsset font, DiceManager dm)
    {
        // 뿌리: 화면 아래를 가로로 덮는다. 그림자 → 판 → 이름 → 글자 → ▼ 순서로 그린다.
        var rootGo = new GameObject("Boss Dialogue", typeof(RectTransform), typeof(CanvasGroup));
        var root = (RectTransform)rootGo.transform;
        root.SetParent(parent, false);
        root.anchorMin = new Vector2(0f, 0f);
        root.anchorMax = new Vector2(1f, 0f);
        root.pivot = new Vector2(0.5f, 0f);
        root.sizeDelta = new Vector2(-BossDialogSide * 2f, PanelHeight);
        root.anchoredPosition = new Vector2(0f, BossDialogBottom - BossDialogRise);
        var group = rootGo.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        // 본체 아래 그림자(튀어나온 이름표 부분은 빼고)
        Image shadow = CreateImage("Shadow", null, Vector2.zero, root);
        shadow.color = new Color(0f, 0f, 0f, 0.45f);
        Stretch(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(6f, -8f);
        shadow.rectTransform.offsetMax = new Vector2(-2f, -PanelBoxTop - 8f);

        // 판의 픽셀 질감이 가로로 늘어나지 않게 가운데·가장자리를 반복해서 깐다(장식이 있는 모서리 구간은 그대로)
        Image box = CreateImage("Frame", art, Vector2.zero, root);
        box.type = Image.Type.Tiled;
        box.fillCenter = true;
        box.preserveAspect = false;
        box.pixelsPerUnitMultiplier = 1f;
        Stretch(box.rectTransform);

        // 이름: 그림의 이름표 안에 맞춘다(길면 글자가 작아진다)
        string speaker = SpeakerName(dm);
        if (!string.IsNullOrEmpty(speaker))
        {
            var nameGo = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
            var nameRect = (RectTransform)nameGo.transform;
            nameRect.SetParent(root, false);
            nameRect.anchorMin = nameRect.anchorMax = new Vector2(0f, 1f);
            nameRect.pivot = new Vector2(0f, 1f);
            nameRect.anchoredPosition = new Vector2(PanelNameArea.x, -PanelNameArea.y);
            nameRect.sizeDelta = new Vector2(PanelNameArea.width, PanelNameArea.height);
            var name = nameGo.GetComponent<TextMeshProUGUI>();
            if (font != null) name.font = font;
            name.enableAutoSizing = true;
            name.fontSizeMax = PanelNameMax;
            name.fontSizeMin = PanelNameMin;
            name.fontSize = PanelNameMax;
            name.color = BdNameColor;
            name.alignment = TextAlignmentOptions.Center;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.raycastTarget = false;
            name.text = speaker;
            Material outline = BossDialogOutline(name.font);
            if (outline != null) name.fontSharedMaterial = outline;
        }

        // 대사 글자: 본체 안쪽(위 장식 아래부터). 세 줄이 넘으면 조금 작아진다.
        var go = new GameObject("Boss Line", typeof(RectTransform), typeof(TextMeshProUGUI));
        var textRect = (RectTransform)go.transform;
        textRect.SetParent(root, false);
        Stretch(textRect);
        var label = go.GetComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.color = BdTextColor;
        label.enableAutoSizing = true;
        label.fontSizeMax = BossDialogTextSize;
        label.fontSizeMin = PanelTextMin;
        label.fontSize = BossDialogTextSize;
        label.margin = new Vector4(60f, PanelBoxTop + 50f, 84f, 40f);
        label.alignment = TextAlignmentOptions.TopLeft;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = false;

        // ▼ 넘김 표시(줄이 다 나오면 깜빡인다)
        Image mark = CreateImage("Next Mark", BossDialogNext(), new Vector2(7f * BossDialogMarkPixel, 5f * BossDialogMarkPixel), root);
        RectTransform mr = mark.rectTransform;
        mr.anchorMin = mr.anchorMax = new Vector2(1f, 0f);
        mr.pivot = new Vector2(1f, 0f);
        mr.anchoredPosition = new Vector2(-72f, 44f);
        mark.gameObject.AddComponent<BossDialogNextMark>().Bind(label);

        DOTween.Sequence().SetUpdate(true).SetLink(rootGo)
            .Append(group.DOFade(1f, BossDialogFadeIn))
            .Join(root.DOAnchorPosY(BossDialogBottom, BossDialogFadeIn).SetEase(Ease.OutQuad));
        return label;
    }

    // ---------- 이미 있는 창을 이 대사창 모양으로 꾸미기(튜토리얼 말풍선) ----------
    // 창(box)의 맨 뒤에 같은 대사창 그림·그림자를 깔고, 이름표에 speaker를 넣고, 글자색을 맞춘다.
    // 보스 연출과 달리 화면을 어둡게 하거나 입력을 막지 않고, ▼와 한 글자씩 나오기도 없다.
    // 창은 그림 원래 크기(1088×248)가 되고, 맨 위 PanelBoxTop(38px)은 이름표만 튀어나온 투명한 부분이다.
    // 글자·버튼 자리는 부르는 쪽이 정한다. 그림이 없으면 아무것도 바꾸지 않고 false를 돌려준다(원래 창 그대로).
    public static bool DressAsBossDialogue(RectTransform box, TextMeshProUGUI line, string speaker)
    {
        Sprite art = BossDialogPanelArt();
        if (box == null || art == null) return false;

        box.sizeDelta = new Vector2(art.rect.width, PanelHeight);
        Image own = box.GetComponent<Image>();
        if (own != null) own.enabled = false;

        // 본체 아래 그림자(튀어나온 이름표 부분은 빼고)
        Image shadow = CreateImage("Shadow", null, Vector2.zero, box);
        shadow.color = new Color(0f, 0f, 0f, 0.45f);
        Stretch(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(6f, -8f);
        shadow.rectTransform.offsetMax = new Vector2(-2f, -PanelBoxTop - 8f);

        Image frame = CreateImage("Frame", art, Vector2.zero, box);
        frame.type = Image.Type.Tiled;
        frame.fillCenter = true;
        frame.preserveAspect = false;
        frame.pixelsPerUnitMultiplier = 1f;
        Stretch(frame.rectTransform);

        // 그림자 → 판 순서로 맨 뒤에 둔다(창에 원래 있던 글자·버튼은 그 위에 그대로 남는다)
        frame.rectTransform.SetAsFirstSibling();
        shadow.rectTransform.SetAsFirstSibling();

        // 이름: 그림의 이름표 안에 맞춘다(길면 글자가 작아진다)
        TMP_FontAsset font = line != null ? line.font : NumberFont();
        if (!string.IsNullOrEmpty(speaker))
        {
            var nameGo = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
            var nameRect = (RectTransform)nameGo.transform;
            nameRect.SetParent(box, false);
            nameRect.anchorMin = nameRect.anchorMax = new Vector2(0f, 1f);
            nameRect.pivot = new Vector2(0f, 1f);
            nameRect.anchoredPosition = new Vector2(PanelNameArea.x, -PanelNameArea.y);
            nameRect.sizeDelta = new Vector2(PanelNameArea.width, PanelNameArea.height);
            var name = nameGo.GetComponent<TextMeshProUGUI>();
            if (font != null) name.font = font;
            name.enableAutoSizing = true;
            name.fontSizeMax = PanelNameMax;
            name.fontSizeMin = PanelNameMin;
            name.fontSize = PanelNameMax;
            name.color = BdNameColor;
            name.alignment = TextAlignmentOptions.Center;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.raycastTarget = false;
            name.text = speaker;
            Material outline = BossDialogOutline(name.font);
            if (outline != null) name.fontSharedMaterial = outline;
        }

        if (line != null) line.color = BdTextColor;
        return true;
    }

    static string SpeakerName(DiceManager dm)
    {
        Enemy boss = dm != null ? dm.enemy : null;
        MonsterDataSO data = boss != null ? boss.CurrentMonsterData : null;
        return data != null ? LocalizationManager.GetMonsterDisplayName(data) : string.Empty;
    }

    // 글자 외곽선: TMP 외곽선이 글자 안쪽을 먹어 얇아지지 않게 그만큼 부풀린다. 글꼴마다 하나.
    static Material BossDialogOutline(TMP_FontAsset font)
    {
        if (font == null || font.material == null) return null;
        if (bossDialogOutline != null && bossDialogOutlineFont == font) return bossDialogOutline;
        bossDialogOutline = new Material(font.material) { name = "Boss Dialogue Outline" };
        bossDialogOutline.EnableKeyword(ShaderUtilities.Keyword_Outline);
        bossDialogOutline.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.16f);
        bossDialogOutline.SetFloat(ShaderUtilities.ID_FaceDilate, 0.16f);
        bossDialogOutline.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(28, 14, 8, 255));
        bossDialogOutlineFont = font;
        return bossDialogOutline;
    }

    // ---------- 그림 ----------

    // 예비 모양의 판: 덱·도감 버튼의 나무 테두리(이미 화면에 쓰이고 있어 메모리에 있다)
    static Sprite BossDialogFrame()
    {
        if (bossDialogFrame != null) return bossDialogFrame;
        foreach (Sprite sprite in Resources.FindObjectsOfTypeAll<Sprite>())
            if (sprite != null && sprite.name == BossDialogFrameName) { bossDialogFrame = sprite; return sprite; }
        bossDialogFrame = WoodFrameFallback();
        return bossDialogFrame;
    }

    // 덱·도감 버튼과 같은 나무 버튼 테두리(튜토리얼 대사창의 다음 버튼 바탕). 못 찾으면 같은 색으로 만든 그림.
    public static Sprite WoodButtonFrame() => BossDialogFrame();

    static Sprite BossDialogTab()
    {
        if (bossDialogTab == null) bossDialogTab = BossDialogFrame();
        return bossDialogTab;
    }

    // 찾지 못했을 때: 같은 색·같은 4px 블록(외곽선 4 · 테두리 4 · 어두운 선 4 · 안쪽 윗줄 4)으로 만든 48×48, 9-slice 20
    static Sprite WoodFrameFallback()
    {
        const int n = 48;
        var px = new Color32[n * n];
        for (int row = 0; row < n; row++)
            for (int x = 0; x < n; x++)
            {
                int y = n - 1 - row; // 그림 기준 y(아래로 증가)
                int ex = Mathf.Min(x, n - 1 - x), ey = Mathf.Min(y, n - 1 - y);
                int ring = Mathf.Min(ex, ey) / 4;
                bool top = ey <= ex && y < n / 2, bottom = ey <= ex && y >= n / 2;
                Color32 c;
                if (ex < 4 && ey < 4) c = new Color32(0, 0, 0, 0);   // 모서리 한 블록을 깎는다
                else if (ring == 0) c = BdOutline;
                else if (ring == 1) c = top ? BdRimTop : bottom ? BdRimBottom : BdRimSide;
                else if (ring == 2) c = BdInner;
                else if (ring == 3 && top) c = BdInnerTop;
                else c = BdFill;
                px[row * n + x] = c;
            }
        return MakePixelSprite("Boss Dialogue Frame", n, n, px, 20);
    }

    // ▼: 크림색 삼각형 + 어두운 외곽선, 7×5(픽셀 하나 = 4px)
    static Sprite BossDialogNext()
    {
        if (bossDialogNext != null) return bossDialogNext;
        const int w = 7, h = 5;
        var ink = new bool[w, h];
        var px = new Color32[w * h];
        int[,] rows = { { 1, 5 }, { 2, 4 }, { 3, 3 } }; // y = 1..3 (위에서 아래)
        for (int r = 0; r < 3; r++)
            for (int x = rows[r, 0]; x <= rows[r, 1]; x++)
            {
                int y = r + 1;
                ink[x, y] = true;
                px[(h - 1 - y) * w + x] = r == 0 ? BdInkTop : BdInk;
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (ink[x, y]) continue;
                bool near = false;
                for (int dy = -1; dy <= 1 && !near; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < w && ny < h && ink[nx, ny]) { near = true; break; }
                    }
                if (near) px[(h - 1 - y) * w + x] = BdOutline;
            }
        bossDialogNext = MakePixelSprite("Boss Dialogue Next", w, h, px, 0);
        return bossDialogNext;
    }

    static Sprite MakePixelSprite(string name, int w, int h, Color32[] px, int border)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }
}
