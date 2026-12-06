using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 게임 중 피규어 팝업(위쪽 피규어 줄에서 여는 것)의 모양만 바꾼다. 도감 패널은 건드리지 않는다.
// 장면에 있는 부품(PopupBody, Stage, NamePlate, DescBox, 화살표, 닫기 버튼)을 그대로 쓰고,
// 판·칸·버튼 그림을 코드로 만든 둥근 판으로 바꾼 뒤 위치만 다시 잡는다(버튼 동작은 그대로).
//   따뜻한 갈색 판 + 얇은 나무 테두리(밝은 안쪽 선), 이름은 왼쪽 위, 닫기는 오른쪽 위,
//   그림 칸·설명 칸은 어두운 칸, 아래에 ◀ 3 / 31 ▶.
// FigureDetailPanel.Awake가 팝업 인스턴스(그림 무대가 있는 쪽)에만 붙인다.
[DisallowMultipleComponent]
public class FigurePopupSkin : MonoBehaviour
{
    public const float IconBox = 200f; // 64px 그림은 3배, 100px 그림은 2배

    // ===== 크기 (1920×1080 기준) =====
    const float Width = 544f;
    const float Pad = 25f;
    const float HeaderH = 46f;
    const float StageH = 253f;
    const float DescMin = 84f;       // 두 줄 설명까지는 판 높이가 변하지 않게
    const float FooterH = 38f;
    const float ArrowW = 44f;
    const float CloseSize = 42f;
    const float NameSize = 32f, DescSize = 22f, PageSize = 20f;

    // ===== 색 =====
    static readonly Color32 Outline = new Color32(30, 16, 8, 255);
    static readonly Color32 Wood = new Color32(138, 78, 38, 255);
    static readonly Color32 WoodLight = new Color32(182, 114, 60, 255);
    static readonly Color32 Fill = new Color32(44, 27, 17, 252);
    static readonly Color32 InsetFill = new Color32(31, 19, 11, 255);
    static readonly Color32 CloseFill = new Color32(110, 44, 32, 255);
    static readonly Color32 CloseLight = new Color32(160, 80, 60, 255);
    static readonly Color32 Ink = new Color32(240, 222, 196, 255);
    static readonly Color NameColor = new Color32(240, 222, 196, 255);
    static readonly Color DescColor = new Color32(214, 194, 166, 255);
    static readonly Color PageColor = new Color32(160, 140, 118, 255);
    internal const string NumberHex = "#EE9848";
    internal static readonly Regex NumberPattern = new Regex(@"(?<![A-Za-z0-9_.#])([+\-−×x]?\d+(?:\.\d+)?(?:%|배)?)");

    static Sprite frameSprite, insetSprite, woodButtonSprite, closeButtonSprite, shadowSprite, crossSprite, arrowSprite, rivetSprite;
    static Sprite glowSprite, softShadowSprite;

    FigureDetailPanel panel;
    RectTransform body, stage, glow, stageShadow, namePlate, descBox, dropShadow;
    RectTransform left, right, close;
    TextMeshProUGUI nameText, descText, pageText;
    int index, count;
    bool built, dirty;

    void Awake()
    {
        Build();
    }

    // 패널이 꺼진 채로 처음 열릴 때도 그림 크기를 재기 전에 모양을 먼저 입히도록 FigureDetailPanel이 부른다.
    public void EnsureBuilt()
    {
        Build();
    }

    void OnEnable()
    {
        dirty = true;
    }

    // FigureDetailPanel.UpdateUI 끝에서 부른다. 글자 높이는 켜진 상태에서 재야 해서 배치는 LateUpdate에서 한다.
    public void Refresh(int currentIndex, int total)
    {
        index = currentIndex;
        count = total;
        dirty = true;
    }

    void LateUpdate()
    {
        if (dirty && built) Layout();
    }

    // ===== 뼈대 =====

    void Build()
    {
        if (built) return;
        panel = GetComponent<FigureDetailPanel>();
        if (panel == null) { enabled = false; return; }
        Transform root = panel.panelRoot != null ? panel.panelRoot.transform : transform;
        body = Find(root, "PopupBody");
        stage = panel.figureStage;
        stageShadow = panel.figureStageShadow;
        glow = stage != null ? Find(stage, "StageGlow") : null;
        namePlate = body != null ? Find(body, "NamePlate") : null;
        descBox = body != null ? Find(body, "DescBox") : null;
        nameText = panel.nameText;
        descText = panel.descText;
        if (body == null || stage == null || namePlate == null || descBox == null || nameText == null || descText == null)
        {
            enabled = false; // 장면 구성이 예상과 다르면 원래 모양 그대로 둔다
            return;
        }

        // 판 뒤의 부드러운 그림자
        dropShadow = NewRect("PopupShadow", body.parent);
        dropShadow.SetSiblingIndex(body.GetSiblingIndex());
        dropShadow.anchorMin = dropShadow.anchorMax = body.anchorMin;
        dropShadow.pivot = body.pivot;
        Image sh = dropShadow.gameObject.AddComponent<Image>();
        sh.sprite = ShadowSprite();
        sh.type = Image.Type.Sliced;
        sh.color = new Color(0f, 0f, 0f, 0.6f);
        sh.raycastTarget = false;

        Restyle(body, FrameSprite());
        Restyle(stage, InsetSprite());
        Restyle(descBox, InsetSprite());
        Image plate = namePlate.GetComponent<Image>();
        if (plate != null) plate.enabled = false; // 이름은 판 위에 바로 쓴다

        // 장면의 빛(픽셀 동심원)·그림자(막대) 그림 대신 은은한 빛과 부드러운 타원 그림자를 쓴다.
        if (glow != null)
        {
            glow.anchorMin = glow.anchorMax = new Vector2(0.5f, 0.5f);
            glow.sizeDelta = new Vector2(304f, 266f);
            glow.anchoredPosition = new Vector2(0f, 4f);
            SetSoft(glow, GlowSprite());
        }
        if (stageShadow != null)
        {
            stageShadow.anchorMin = stageShadow.anchorMax = new Vector2(0.5f, 0.5f);
            stageShadow.sizeDelta = new Vector2(132f, 24f);
            stageShadow.anchoredPosition = new Vector2(0f, -104f); // 그림 발 위치(FitPopupStage가 여기에 맞춘다)
            SetSoft(stageShadow, SoftShadowSprite());
        }

        // 이름: 왼쪽 위, 한 줄
        RectTransform nameRect = nameText.rectTransform;
        nameRect.anchorMin = Vector2.zero;
        nameRect.anchorMax = Vector2.one;
        nameRect.offsetMin = Vector2.zero;
        nameRect.offsetMax = Vector2.zero;
        // 이름 칸 글꼴이 설명보다 얇아서 설명과 같은 굵은 글꼴로 맞춘다
        if (descText.font != null) nameText.font = descText.font;
        nameText.fontSize = NameSize;
        nameText.alignment = TextAlignmentOptions.MidlineLeft;
        nameText.textWrappingMode = TextWrappingModes.NoWrap;
        nameText.overflowMode = TextOverflowModes.Ellipsis;

        // 설명: 가운데 정렬, 길면 줄바꿈
        RectTransform descRect = descText.rectTransform;
        descRect.anchorMin = Vector2.zero;
        descRect.anchorMax = Vector2.one;
        descRect.offsetMin = new Vector2(16f, 10f);
        descRect.offsetMax = new Vector2(-16f, -10f);
        descText.fontSize = DescSize;
        descText.alignment = TextAlignmentOptions.Center;
        descText.textWrappingMode = TextWrappingModes.Normal;
        descText.richText = true;

        // 버튼: 판 안으로 옮기고 나무 버튼 그림 + 화살표/X
        left = StyleButton(panel.leftButton, false, -1);
        right = StyleButton(panel.rightButton, false, 1);
        close = StyleButton(panel.closeButton, true, 0);

        // 페이지 표시
        RectTransform pageRect = NewRect("PageText", body);
        pageText = pageRect.gameObject.AddComponent<TextMeshProUGUI>();
        pageText.font = descText.font != null ? descText.font : nameText.font;
        pageText.fontSize = PageSize;
        pageText.color = PageColor;
        pageText.alignment = TextAlignmentOptions.Center;
        pageText.textWrappingMode = TextWrappingModes.NoWrap;
        pageText.raycastTarget = false;

        built = true;
        dirty = true;
    }

    RectTransform StyleButton(Button button, bool isClose, int direction)
    {
        if (button == null) return null;
        RectTransform rect = (RectTransform)button.transform;
        rect.SetParent(body, false);
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;

        Image image = button.targetGraphic as Image ?? button.GetComponent<Image>();
        if (image != null)
        {
            image.sprite = isClose ? CloseButtonSprite() : WoodButtonSprite();
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            image.color = Color.white;
        }

        // 장면의 그림 교체(SpriteSwap) 대신 밝기만 바꾼다. 그대로 두면 누를 때 예전 그림으로 돌아간다.
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.55f);
        button.colors = colors;

        RectTransform icon = NewRect("Icon", rect);
        icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
        icon.pivot = new Vector2(0.5f, 0.5f);
        icon.anchoredPosition = Vector2.zero;
        icon.sizeDelta = isClose ? new Vector2(22f, 22f) : new Vector2(22f, 22f);
        icon.localScale = new Vector3(direction < 0 ? -1f : 1f, 1f, 1f);
        Image iconImage = icon.gameObject.AddComponent<Image>();
        iconImage.sprite = isClose ? CrossSprite() : ArrowSprite();
        iconImage.raycastTarget = false;
        return rect;
    }

    // ===== 배치 =====

    void Layout()
    {
        dirty = false;
        float inner = Width - Pad * 2f;
        float y = Pad;

        // 머리줄: 이름 + 닫기
        Place(namePlate, Pad, y, inner - CloseSize - 10f, HeaderH);
        if (close != null) Place(close, Width - Pad - CloseSize, y + (HeaderH - CloseSize) * 0.5f, CloseSize, CloseSize);
        if (nameText.color == Color.white) nameText.color = NameColor;
        y += HeaderH + 12f;

        // 그림 칸
        Place(stage, Pad, y, inner, StageH);
        y += StageH + 14f;

        // 설명 칸: 글이 길면 칸이 늘어난다(숫자는 주황색)
        if (descText.color == Color.white) descText.color = DescColor;
        string text = descText.text ?? string.Empty;
        if (text.IndexOf("<color", System.StringComparison.Ordinal) < 0)
            descText.text = text = NumberPattern.Replace(text, "<color=" + NumberHex + ">$1</color>");
        float textHeight = descText.GetPreferredValues(text, inner - 32f, 0f).y;
        float descHeight = Mathf.Max(DescMin, textHeight + 24f);
        Place(descBox, Pad, y, inner, descHeight);
        y += descHeight + 16f;

        // 아랫단: ◀ 3 / 31 ▶
        if (left != null) Place(left, Pad, y, ArrowW, FooterH);
        if (right != null) Place(right, Width - Pad - ArrowW, y, ArrowW, FooterH);
        pageText.text = count > 0 ? (index + 1) + " / " + count : string.Empty;
        Place(pageText.rectTransform, Pad + ArrowW, y, inner - ArrowW * 2f, FooterH);
        y += FooterH + Pad - 4f;

        body.sizeDelta = new Vector2(Width, y);
        dropShadow.sizeDelta = body.sizeDelta + new Vector2(28f, 28f);
        dropShadow.anchoredPosition = body.anchoredPosition + new Vector2(0f, -10f);
    }

    static void Place(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
    }

    static void SetSoft(RectTransform rect, Sprite sprite)
    {
        Image image = rect.GetComponent<Image>();
        if (image == null) return;
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
        image.color = Color.white;
        image.raycastTarget = false;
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

    // ===== 그림 (실행 중에 만든다) =====

    // 안쪽으로 잰 가장자리까지 거리(둥근 모서리 반지름 r). 밖이면 음수.
    static float EdgeDistance(float x, float y, float w, float h, float r)
    {
        bool corner = (x < r || x > w - r) && (y < r || y > h - r);
        if (corner)
        {
            float cx = Mathf.Clamp(x, r, w - r), cy = Mathf.Clamp(y, r, h - r);
            return r - Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
        }
        return Mathf.Min(Mathf.Min(x, w - x), Mathf.Min(y, h - y));
    }

    delegate Color32 Layer(float d);

    // 4×4로 나눠 찍어 평균 낸다(층 경계와 바깥 가장자리가 매끈해진다).
    static Sprite RoundedSprite(string name, int size, float radius, int border, Layer layer)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f;
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                    {
                        float d = EdgeDistance(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f, size, size, radius);
                        if (d < 0f) continue;
                        Color32 c = layer(d);
                        float ca = c.a / 255f;
                        r += c.r * ca; g += c.g * ca; b += c.b * ca; a += ca;
                    }
                if (a <= 0f) { px[y * size + x] = new Color32(0, 0, 0, 0); continue; }
                px[y * size + x] = new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)Mathf.RoundToInt(a / 16f * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

    // 판: 어두운 외곽선 → 나무 띠(밝은 안쪽 선) → 어두운 선 → 갈색 판 (결과 판 EndingPanelSkin도 같이 쓴다)
    internal static Sprite FrameSprite()
    {
        if (frameSprite == null)
            frameSprite = RoundedSprite("Figure Popup Frame", 64, 18f, 24, d =>
            {
                if (d < 3f) return Outline;
                if (d < 9f) return d >= 4.2f && d < 6f ? WoodLight : Wood;
                if (d < 10.5f) return Outline;
                return Fill;
            });
        return frameSprite;
    }

    internal static Sprite InsetSprite()
    {
        if (insetSprite == null)
            insetSprite = RoundedSprite("Figure Popup Inset", 32, 11f, 12, d => InsetFill);
        return insetSprite;
    }

    internal static Sprite WoodButtonSprite()
    {
        if (woodButtonSprite == null)
            woodButtonSprite = RoundedSprite("Figure Popup Button", 32, 7f, 10, d => d < 2f ? Outline : (d >= 2.6f && d < 3.8f ? WoodLight : Wood));
        return woodButtonSprite;
    }

    static Sprite CloseButtonSprite()
    {
        if (closeButtonSprite == null)
            closeButtonSprite = RoundedSprite("Figure Popup Close", 32, 7f, 10, d => d < 2f ? Outline : (d >= 2.6f && d < 3.8f ? CloseLight : CloseFill));
        return closeButtonSprite;
    }

    // 그림 뒤 은은한 빛: 가운데 따뜻한 주황(투명도 0.27)에서 가장자리로 사라진다
    static Sprite GlowSprite()
    {
        if (glowSprite == null)
            glowSprite = RadialSprite("Figure Popup Glow", 128, new Color32(255, 176, 96, 255), 0.27f);
        return glowSprite;
    }

    // 그림 발밑의 부드러운 타원 그림자
    static Sprite SoftShadowSprite()
    {
        if (softShadowSprite == null)
            softShadowSprite = RadialSprite("Figure Popup Ground Shadow", 64, new Color32(0, 0, 0, 255), 0.6f);
        return softShadowSprite;
    }

    // 가운데 alpha에서 가장자리 0으로 줄어드는 원(이미지 크기로 타원이 된다)
    static Sprite RadialSprite(string name, int size, Color32 color, float alpha)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        float c = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) / c);
                float a = alpha * (1f - r) * (1f - r * 0.35f);
                px[y * size + x] = new Color32(color.r, color.g, color.b, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    // 명판 양 끝의 못: 어두운 테두리 + 밝은 머리
    internal static Sprite RivetSprite()
    {
        if (rivetSprite == null)
            rivetSprite = RoundedSprite("Figure Popup Rivet", 12, 6f, 0, d => d < 2f ? Outline : WoodLight);
        return rivetSprite;
    }

    // 판 그림자: 가장자리에서 안쪽으로 서서히 진해진다
    internal static Sprite ShadowSprite()
    {
        if (shadowSprite == null)
            shadowSprite = RoundedSprite("Figure Popup Shadow", 64, 24f, 28, d =>
                new Color32(0, 0, 0, (byte)Mathf.RoundToInt(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 18f)) * 255f)));
        return shadowSprite;
    }

    internal static Sprite CrossSprite()
    {
        if (crossSprite == null)
            crossSprite = ShapeSprite("Figure Popup Cross", 24, (x, y) =>
                Mathf.Min(SegmentDistance(x, y, 6f, 6f, 18f, 18f), SegmentDistance(x, y, 6f, 18f, 18f, 6f)) - 1.7f);
        return crossSprite;
    }

    // 오른쪽을 가리키는 삼각형(왼쪽 버튼은 좌우를 뒤집어 쓴다)
    static Sprite ArrowSprite()
    {
        if (arrowSprite == null)
            arrowSprite = ShapeSprite("Figure Popup Arrow", 20, (x, y) =>
            {
                float d1 = SegmentSide(x, y, 5f, 3f, 16f, 10f);
                float d2 = SegmentSide(x, y, 16f, 10f, 5f, 17f);
                float d3 = SegmentSide(x, y, 5f, 17f, 5f, 3f);
                return Mathf.Max(d1, Mathf.Max(d2, d3));
            });
        return arrowSprite;
    }

    delegate float Shape(float x, float y);

    // shape가 음수인 곳을 칠한다(가장자리 0.5px 부드럽게)
    static Sprite ShapeSprite(string name, int size, Shape shape)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = Mathf.Clamp01(0.5f - shape(x + 0.5f, y + 0.5f));
                px[y * size + x] = new Color32(Ink.r, Ink.g, Ink.b, (byte)Mathf.RoundToInt(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
    {
        Vector2 p = new Vector2(px, py), a = new Vector2(ax, ay), b = new Vector2(bx, by);
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    // 선분 a→b의 왼쪽이 안쪽(음수). 꼭짓점을 반시계 방향으로 주면 삼각형 안쪽이 음수가 되고,
    // 세 변 중 가장 큰 값으로 판정한다.
    static float SegmentSide(float px, float py, float ax, float ay, float bx, float by)
    {
        Vector2 ab = new Vector2(bx - ax, by - ay);
        Vector2 n = new Vector2(-ab.y, ab.x).normalized; // 왼쪽 법선
        return -Vector2.Dot(new Vector2(px - ax, py - ay), n);
    }
}
