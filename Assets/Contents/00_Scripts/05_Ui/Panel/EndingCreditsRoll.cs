using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 최종 보스를 쓰러뜨린 뒤의 영화식 엔딩 크레딧. DiceManager.PlayFinalVictoryRoutine이 만든다.
//   검은 화면으로 덮기(FadeToBlack) → 아래에서 위로 크레딧이 올라감(PlayRoll) → 마지막 "Thank you for playing!"에서 2.5초 멈춤
//   → 결과 판 위의 검은 화면을 걷어 냄(FadeFromBlack) → Close.
// 화면 전체를 덮는 캔버스를 코드로 만들고(가장 위 층), 만든 순간부터 뒤쪽 UI 입력을 막는다.
// 스페이스를 누르고 있으면 4배 빠르게, 마우스 클릭·ESC·오른쪽 아래 "건너뛰기"로 마지막 화면까지 바로 간다(마지막 화면에서 한 번 더 누르면 끝).
// 게임 시간이 멈춰도(timeScale 0) 실제 시간으로 움직인다. 내용은 CreditsData(Resources/CreditsData.asset)에서 읽는다.
[DisallowMultipleComponent]
public class EndingCreditsRoll : MonoBehaviour
{
    // ===== 크기 (1920×1080 기준) =====
    const int SortingOrder = 32700;          // 디버프 연출 층(30000)·주사위 설명(29000)보다 위
    const float EdgeFade = 120f;             // 위·아래 검정→투명 그라데이션 높이
    const float ArtWidth = 420f;
    const float TitleSize = 72f, StudioSize = 30f, SectionSize = 30f, NameSize = 26f, NoteSize = 20f, ThankYouSize = 48f;
    const float LineSpacing = 1.25f;
    const float SectionGap = 120f;
    const float TextWidth = 1400f;
    const float SkipSize = 22f;

    // ===== 속도 =====
    const float BaseSpeed = 60f, MinSpeed = 45f, MaxSpeed = 90f; // px/초
    const float MinDuration = 60f, MaxDuration = 90f;            // 전체 길이(초)
    const float FastMultiplier = 4f;
    const float SkipAppearDelay = 2f;
    const float FinalHold = 2.5f;

    // ===== 색 =====
    static readonly Color Gold = new Color32(246, 204, 104, 255);   // #F6CC68
    static readonly Color NameColor = new Color32(240, 222, 196, 255); // #F0DEC4
    static readonly Color NoteColor = new Color32(206, 186, 160, 255); // #CEBAA0

    public static bool IsPlaying { get; private set; }

    RectTransform root, content;
    CanvasGroup group;
    Image black;
    TextMeshProUGUI skipText;
    TMP_FontAsset font;
    float startY, endY, speed;
    bool skipRequested;

    // ===== 만들기 =====

    public static EndingCreditsRoll Create()
    {
        var go = new GameObject("Ending Credits Roll", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var roll = go.AddComponent<EndingCreditsRoll>();
        roll.Build();
        IsPlaying = true;
        return roll;
    }

    void Build()
    {
        root = (RectTransform)transform;
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = true;
        font = TMP_Settings.defaultFontAsset;

        // 검은 바탕: 알파 0이어도 뒤쪽 클릭을 막는다(HUD·주사위·킵 칸).
        black = NewImage("Black", root, null, new Color(0f, 0f, 0f, 0f));
        Stretch(black.rectTransform);
        black.raycastTarget = true;

        content = NewRect("Content", root);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
        content.pivot = new Vector2(0.5f, 1f);
        content.gameObject.SetActive(false);

        // 위·아래 가장자리: 글자가 서서히 나타나고 사라지게 한다.
        Image top = NewImage("Top Fade", root, GradientSprite(opaqueTop: true), Color.black);
        top.rectTransform.anchorMin = new Vector2(0f, 1f);
        top.rectTransform.anchorMax = new Vector2(1f, 1f);
        top.rectTransform.pivot = new Vector2(0.5f, 1f);
        top.rectTransform.sizeDelta = new Vector2(0f, EdgeFade);
        top.rectTransform.anchoredPosition = Vector2.zero;
        Image bottom = NewImage("Bottom Fade", root, GradientSprite(opaqueTop: false), Color.black);
        bottom.rectTransform.anchorMin = new Vector2(0f, 0f);
        bottom.rectTransform.anchorMax = new Vector2(1f, 0f);
        bottom.rectTransform.pivot = new Vector2(0.5f, 0f);
        bottom.rectTransform.sizeDelta = new Vector2(0f, EdgeFade);
        bottom.rectTransform.anchoredPosition = Vector2.zero;
        top.gameObject.SetActive(false);
        bottom.gameObject.SetActive(false);
        topFade = top;
        bottomFade = bottom;

        // 오른쪽 아래 "건너뛰기"(처음 2초 뒤에 나타난다)
        skipText = NewText("Skip", root, SkipSize, NoteColor, TextAlignmentOptions.BottomRight);
        RectTransform skipRect = skipText.rectTransform;
        skipRect.anchorMin = skipRect.anchorMax = skipRect.pivot = new Vector2(1f, 0f);
        skipRect.anchoredPosition = new Vector2(-40f, 32f);
        skipRect.sizeDelta = new Vector2(240f, 40f);
        skipText.text = LocalizationManager.GetUi("UI_CREDITS_SKIP", "건너뛰기");
        skipText.raycastTarget = true;
        var skipButton = skipText.gameObject.AddComponent<Button>();
        skipButton.transition = Selectable.Transition.None;
        skipButton.onClick.AddListener(RequestSkip);
        skipText.gameObject.SetActive(false);
    }

    Image topFade, bottomFade;

    void OnDestroy()
    {
        IsPlaying = false;
    }

    public void Close()
    {
        IsPlaying = false;
        Destroy(gameObject);
    }

    public void RequestSkip() => skipRequested = true;

    // ===== 검은 화면 =====

    public IEnumerator FadeToBlack(float seconds)
    {
        yield return Animate(seconds, t => black.color = new Color(0f, 0f, 0f, t));
        black.color = Color.black;
    }

    // 결과 판 위의 검은 화면(크레딧 포함)을 걷어 낸다.
    public IEnumerator FadeFromBlack(float seconds)
    {
        skipText.gameObject.SetActive(false);
        yield return Animate(seconds, t => group.alpha = 1f - t);
        group.alpha = 0f;
        group.blocksRaycasts = false;
    }

    public IEnumerator Wait(float seconds)
    {
        while (seconds > 0f) { seconds -= Time.unscaledDeltaTime; yield return null; }
    }

    static IEnumerator Animate(float seconds, System.Action<float> apply)
    {
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            apply(Mathf.Clamp01(t / Mathf.Max(0.0001f, seconds)));
            yield return null;
        }
        apply(1f);
    }

    // ===== 크레딧 =====

    public IEnumerator PlayRoll(CreditsData data)
    {
        BuildContent(data);
        float elapsed = 0f;
        float y = startY;
        skipRequested = false;
        while (y < endY)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            if (elapsed >= SkipAppearDelay && !skipText.gameObject.activeSelf) skipText.gameObject.SetActive(true);
            if (EscapePressed() || (elapsed >= ClickGuard && ClickPressed())) skipRequested = true;
            if (skipRequested) { y = endY; break; }
            y = Mathf.Min(endY, y + speed * (FastHeld() ? FastMultiplier : 1f) * dt);
            content.anchoredPosition = new Vector2(0f, y);
            yield return null;
        }
        content.anchoredPosition = new Vector2(0f, endY);
        skipText.gameObject.SetActive(false);

        // 마지막 문구에서 멈춘다. 클릭·ESC로 바로 넘길 수 있다(넘긴 그 클릭은 한 프레임 쉬고 받는다).
        yield return null;
        float hold = FinalHold;
        while (hold > 0f)
        {
            if (ClickPressed() || EscapePressed()) break;
            hold -= Time.unscaledDeltaTime;
            yield return null;
        }
    }

    // 설정창 "크레딧" 버튼: 지금 화면 위에 같은 크레딧을 올리고, 끝나면 원래 화면(설정창)으로 돌아온다.
    public static void PlayForViewer()
    {
        if (IsPlaying) return;
        EndingCreditsRoll roll = Create();
        roll.StartCoroutine(roll.ViewerRoutine());
    }

    IEnumerator ViewerRoutine()
    {
        yield return FadeToBlack(ViewerFade);
        yield return PlayRoll(CreditsData.Load());
        yield return FadeFromBlack(ViewerFade);
        Close();
    }

    const float ViewerFade = 0.4f;
    const float ClickGuard = 0.3f; // 크레딧을 연 클릭이 바로 건너뛰기로 읽히지 않게

    // 스페이스를 누르고 있으면 빠르게 올라간다.
    static bool FastHeld()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.spaceKey.isPressed;
    }

    // 마우스 클릭하면 마지막 화면으로 넘어간다.
    static bool ClickPressed()
    {
        Mouse mouse = Mouse.current;
        return mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
    }

    static bool EscapePressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
    }

    // 내용을 위에서 아래로 쌓고, 시작 위치(내용 맨 위가 화면 아래 끝)와 끝 위치(마지막 문구가 화면 가운데)를 정한다.
    internal void BuildContent(CreditsData data)
    {
        foreach (Transform child in content) Destroy(child.gameObject);
        content.gameObject.SetActive(true);
        topFade.gameObject.SetActive(true);
        bottomFade.gameObject.SetActive(true);
        topFade.transform.SetAsLastSibling();
        bottomFade.transform.SetAsLastSibling();
        skipText.transform.SetAsLastSibling();

        bool korean = CreditsData.IsKorean;
        float offset = 0f;

        Sprite art = Resources.Load<Sprite>("Ending_VictoryArt");
        if (art != null)
        {
            Image image = NewImage("Victory Art", content, art, Color.white);
            image.preserveAspect = true;
            float h = ArtWidth * art.rect.height / Mathf.Max(1f, art.rect.width);
            PlaceTop(image.rectTransform, offset, ArtWidth, h);
            offset += h + 48f;
        }

        offset = AddLine(data != null ? data.gameTitle : "TRICKY YACHT", TitleSize, Gold, offset);
        offset = AddLine(data != null ? data.studio : "Studio 10&6", StudioSize, NameColor, offset);

        if (data != null)
        {
            foreach (CreditsData.Section section in data.sections)
            {
                if (section == null) continue;
                offset += SectionGap;
                offset = AddLine(section.Title, SectionSize, Gold, offset);
                offset += 8f;
                foreach (CreditsData.Entry entry in section.entries)
                {
                    if (entry == null) continue;
                    offset = AddLine(entry.DisplayName(korean), NameSize, NameColor, offset);
                    string note = entry.Note;
                    if (!string.IsNullOrEmpty(note)) offset = AddLine(note, NoteSize, NoteColor, offset);
                    if (!string.IsNullOrEmpty(entry.license)) offset = AddLine(entry.license, NoteSize, NoteColor, offset);
                    offset += 6f;
                }
            }

            if (data.footerLines.Count > 0) offset += SectionGap;
            for (int i = 0; i < data.footerLines.Count; i++)
                offset = AddLine(data.footerLines[i], i == 0 ? NameSize : NoteSize, i == 0 ? NameColor : NoteColor, offset);
        }

        // 마지막 문구: 화면 한가운데에서 멈춘다(앞 내용이 화면 위로 다 빠져나간 뒤).
        float canvasHeight = Mathf.Max(1f, root.rect.height);
        offset += canvasHeight * 0.5f + SectionGap;
        string thanks = data != null ? data.ThankYou : "Thank you for playing!";
        TextMeshProUGUI last = NewText("Thank You", content, ThankYouSize, Gold, TextAlignmentOptions.Center);
        last.text = thanks;
        float lastHeight = ThankYouSize * LineSpacing;
        PlaceTop(last.rectTransform, offset, TextWidth, lastHeight);
        float lastCenter = offset + lastHeight * 0.5f;

        content.sizeDelta = new Vector2(TextWidth, offset + lastHeight);
        startY = -canvasHeight * 0.5f;       // 내용 맨 위가 화면 아래 끝
        endY = lastCenter;                    // 마지막 문구 가운데가 화면 가운데(0)
        float distance = Mathf.Max(1f, endY - startY);
        float duration = Mathf.Clamp(distance / BaseSpeed, MinDuration, MaxDuration);
        speed = Mathf.Clamp(distance / duration, MinSpeed, MaxSpeed);
        content.anchoredPosition = new Vector2(0f, startY);
    }

    // 캡처·확인용: 0(시작)~1(끝) 사이 위치로 옮긴다.
    internal void SetProgress(float t)
    {
        content.anchoredPosition = new Vector2(0f, Mathf.Lerp(startY, endY, t));
    }

    internal float Speed => speed;
    internal float Distance => endY - startY;

    float AddLine(string text, float size, Color color, float offset)
    {
        TextMeshProUGUI label = NewText("Line", content, size, color, TextAlignmentOptions.Top);
        label.text = text ?? string.Empty;
        label.textWrappingMode = TextWrappingModes.Normal;
        float lineHeight = size * LineSpacing;
        float height = Mathf.Max(lineHeight, Mathf.Ceil(label.GetPreferredValues(label.text, TextWidth, 0f).y));
        PlaceTop(label.rectTransform, offset, TextWidth, height);
        return offset + height;
    }

    // ===== 도우미 =====

    static void PlaceTop(RectTransform rect, float offset, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -offset);
        rect.sizeDelta = new Vector2(width, height);
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        Image image = NewRect(name, parent).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    TextMeshProUGUI NewText(string name, Transform parent, float size, Color color, TextAlignmentOptions alignment)
    {
        var text = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.enableAutoSizing = false;
        text.lineSpacing = 0f;
        return text;
    }

    static Sprite topGradient, bottomGradient;

    // 세로 그라데이션: opaqueTop이면 위가 불투명(1)·아래가 투명(0), 아니면 반대
    static Sprite GradientSprite(bool opaqueTop)
    {
        Sprite cached = opaqueTop ? topGradient : bottomGradient;
        if (cached != null) return cached;
        const int h = 64;
        var tex = new Texture2D(1, h, TextureFormat.RGBA32, false)
        {
            name = "Ending Credits Edge",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        for (int y = 0; y < h; y++)
        {
            float k = (y + 0.5f) / h;
            float a = Mathf.SmoothStep(0f, 1f, opaqueTop ? k : 1f - k);
            tex.SetPixel(0, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f), 100f);
        if (opaqueTop) topGradient = sprite; else bottomGradient = sprite;
        return sprite;
    }
}
