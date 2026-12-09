using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 티저 전환 효과. 화면 맨 위 오버레이 캔버스의 전체 화면 Image + DOTween 으로 만든다(셰이더 없음).
// 모든 트윈은 SetUpdate(true)(실제 시간)라 슬로모션 중에도 박자에 맞춰 움직인다.
public class TeaserTransitions : MonoBehaviour
{
    [Header("재료 (빌더가 채움)")]
    public Sprite shockwaveSprite;  // 07_VFX/.../shockwave_ring.png
    public Sprite vortexSheet;      // 07_VFX/.../dark_vortex_8f_384x192.png (4×2 칸)
    public Sprite glowSprite;       // 07_VFX/.../glow_soft.png
    public Sprite titleLogo;        // 06_UI/Sprites/Lobby/Title.png
    public Sprite titleLogoGlow;    // 06_UI/Sprites/Lobby/Title_Glow.png
    [Tooltip("로고 크기(1920×1080 기준 픽셀)")]
    public Vector2 titleLogoSize = new Vector2(1148f, 748f);
    public int vortexColumns = 4, vortexRows = 2;

    [Header("세기")]
    [Range(0f, 1f)] public float flashAlpha = 0.85f;
    public float flashSeconds = 0.07f;
    [Tooltip("줌 펀치 때 카메라 orthographicSize 를 몇 % 줄일지")]
    [Range(0f, 0.3f)] public float zoomPunchAmount = 0.07f;
    public float wipeSeconds = 0.28f;

    Canvas canvas;
    RectTransform root;
    Image flash, black, wipe, ring, vortex, white;
    TextMeshProUGUI caption, debugLabel;
    Image silhouetteBg, silhouetteBody, silhouetteEye;
    Image logo, logoGlow;
    RectTransform figureWall;
    Image figureWallBg;
    readonly System.Collections.Generic.List<Image> figureCells = new System.Collections.Generic.List<Image>();
    [Header("피규어 벽")]
    public int figureWallColumns = 16;
    public int figureWallRows = 9;
    [Range(0.5f, 1f)] public float figureIconFill = 0.86f;
    [Tooltip("1보다 작을수록 처음엔 천천히, 끝으로 갈수록 빨리 채운다")]
    [Range(0.2f, 1f)] public float figureWallEase = 0.42f;
    Sequence logoSequence;
    Sprite[] vortexFrames;
    Camera cam;
    float baseOrtho;
    Tween zoomTween, vortexTween;

    public RectTransform Root => root;
    public bool DebugVisible { get => debugLabel != null && debugLabel.gameObject.activeSelf; set { if (debugLabel != null) debugLabel.gameObject.SetActive(value); } }

    public void Build(Camera camera, TMP_FontAsset font)
    {
        cam = camera;
        if (cam != null) baseOrtho = cam.orthographicSize;

        var go = new GameObject("TeaserOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)go.transform;

        silhouetteBg = MakeImage("SilhouetteBg", Color.black, null);
        silhouetteBody = MakeImage("SilhouetteBody", Color.black, null);
        silhouetteBody.preserveAspect = true;
        Center(silhouetteBody.rectTransform, new Vector2(900, 650));
        silhouetteEye = MakeImage("SilhouetteEye", new Color(1f, 0.08f, 0.05f, 1f), glowSprite);
        Center(silhouetteEye.rectTransform, new Vector2(90, 90));
        SetSilhouette(false);

        black = MakeImage("Black", new Color(0, 0, 0, 0), null);
        white = MakeImage("White", new Color(1, 1, 1, 0), null);
        vortex = MakeImage("Vortex", new Color(1, 1, 1, 0), null);
        vortex.preserveAspect = true;
        Center(vortex.rectTransform, new Vector2(1400, 1400));
        ring = MakeImage("Shockwave", new Color(1, 1, 1, 0), shockwaveSprite);
        ring.preserveAspect = true;
        Center(ring.rectTransform, new Vector2(600, 600));
        wipe = MakeImage("Wipe", Color.black, null);
        Center(wipe.rectTransform, new Vector2(1400, 3200));
        wipe.rectTransform.localRotation = Quaternion.Euler(0, 0, -18f);
        wipe.gameObject.SetActive(false);
        BuildFigureWall();
        logoGlow = MakeImage("TitleLogoGlow", new Color(1, 1, 1, 0), titleLogoGlow);
        logoGlow.preserveAspect = true;
        Center(logoGlow.rectTransform, titleLogoSize * (767f / 574f));
        logo = MakeImage("TitleLogo", new Color(1, 1, 1, 0), titleLogo);
        logo.preserveAspect = true;
        Center(logo.rectTransform, titleLogoSize);
        HideLogo();
        flash = MakeImage("Flash", new Color(1, 1, 1, 0), null);

        caption = MakeText("Caption", font, 96, TextAlignmentOptions.Center);
        caption.gameObject.SetActive(false);

        debugLabel = MakeText("DebugLabel", font, 26, TextAlignmentOptions.TopLeft);
        var d = debugLabel.rectTransform;
        d.anchorMin = new Vector2(0, 1); d.anchorMax = new Vector2(0, 1); d.pivot = new Vector2(0, 1);
        d.anchoredPosition = new Vector2(16, -12); d.sizeDelta = new Vector2(900, 200);
        debugLabel.color = new Color(1f, 1f, 0.4f, 0.9f);

        vortexFrames = SliceSheet(vortexSheet, vortexColumns, vortexRows);
    }

    public void SetDebug(string text) { if (debugLabel != null) debugLabel.text = text; }

    // 컷 시작 시 전환. cutSeconds 는 컷 길이(효과가 컷보다 길어지지 않게).
    // allowZoom 이 false 면(컷이 자체 슬로 줌을 쓰는 경우) 줌 펀치는 빼고 플래시만 낸다.
    public void Play(TeaserTransition t, float cutSeconds, bool allowZoom = true)
    {
        switch (t)
        {
            case TeaserTransition.Flash: Flash(flashAlpha); break;
            case TeaserTransition.ZoomPunch: if (allowZoom) ZoomPunch(); break;
            case TeaserTransition.FlashZoom: Flash(flashAlpha * 0.8f); if (allowZoom) ZoomPunch(); break;
            case TeaserTransition.Wipe: Wipe(Mathf.Min(wipeSeconds, cutSeconds * 0.6f)); break;
            case TeaserTransition.Shockwave: Flash(flashAlpha * 0.6f); Shockwave(Mathf.Min(0.45f, cutSeconds)); break;
            case TeaserTransition.Vortex: Vortex(Mathf.Min(0.6f, cutSeconds)); break;
            case TeaserTransition.BlackFrame: BlackFrame(); break;
        }
    }

    public void Flash(float alpha, float seconds = -1f)
    {
        if (flash == null) return;
        if (seconds < 0f) seconds = flashSeconds;
        flash.DOKill();
        flash.color = new Color(1, 1, 1, alpha);
        flash.DOFade(0f, seconds * 2f).SetDelay(seconds * 0.5f).SetUpdate(true);
    }

    public void ZoomPunch()
    {
        if (cam == null || !cam.orthographic) return;
        zoomTween?.Kill();
        float target = cam.orthographicSize;
        cam.orthographicSize = target * (1f - zoomPunchAmount);
        zoomTween = cam.DOOrthoSize(target, 0.18f).SetEase(Ease.OutCubic).SetUpdate(true);
    }

    // 컷 동안 천천히 줌인(1 = 그대로). 컷이 바뀌면 ResetZoom 으로 되돌린다.
    public void SlowZoom(float factor, float seconds)
    {
        if (cam == null || !cam.orthographic || Mathf.Approximately(factor, 1f)) return;
        zoomTween?.Kill();
        cam.orthographicSize = baseOrtho;
        zoomTween = cam.DOOrthoSize(baseOrtho * factor, seconds).SetEase(Ease.OutSine).SetUpdate(true);
    }

    public void ResetZoom()
    {
        zoomTween?.Kill();
        if (cam != null && cam.orthographic) cam.orthographicSize = baseOrtho;
    }

    public void Wipe(float seconds)
    {
        if (wipe == null) return;
        var rt = wipe.rectTransform;
        rt.DOKill();
        wipe.gameObject.SetActive(true);
        rt.anchoredPosition = new Vector2(-2000, 0);
        rt.DOAnchorPosX(2000, seconds).SetEase(Ease.InOutQuad).SetUpdate(true)
          .OnComplete(() => wipe.gameObject.SetActive(false));
    }

    public void Shockwave(float seconds)
    {
        if (ring == null || ring.sprite == null) return;
        var rt = ring.rectTransform;
        rt.DOKill(); ring.DOKill();
        rt.localScale = Vector3.one * 0.2f;
        ring.color = Color.white;
        rt.DOScale(4.5f, seconds).SetEase(Ease.OutCubic).SetUpdate(true);
        ring.DOFade(0f, seconds).SetEase(Ease.InQuad).SetUpdate(true);
    }

    public void Vortex(float seconds)
    {
        if (vortex == null || vortexFrames == null || vortexFrames.Length == 0) return;
        vortexTween?.Kill();
        vortex.DOKill(); vortex.rectTransform.DOKill();
        vortex.color = new Color(1, 1, 1, 0.95f);
        vortex.rectTransform.localScale = Vector3.one * 0.4f;
        vortex.rectTransform.localRotation = Quaternion.identity;
        int frame = 0;
        vortexTween = DOTween.To(() => frame, f => { frame = f; vortex.sprite = vortexFrames[Mathf.Clamp(f, 0, vortexFrames.Length - 1)]; },
                                 vortexFrames.Length - 1, seconds).SetUpdate(true);
        vortex.rectTransform.DOScale(2.2f, seconds).SetEase(Ease.InCubic).SetUpdate(true);
        vortex.rectTransform.DORotate(new Vector3(0, 0, -240f), seconds, RotateMode.FastBeyond360).SetUpdate(true);
        vortex.DOFade(0f, seconds * 0.4f).SetDelay(seconds * 0.6f).SetUpdate(true);
    }

    public void BlackFrame()
    {
        if (black == null) return;
        black.DOKill();
        black.color = Color.black;
        black.DOFade(0f, 0.01f).SetDelay(1f / 30f).SetUpdate(true);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.25f, 0.15f);
    }

    // 검은 화면을 덮거나 걷는다(Black 컷).
    public void SetBlack(bool on, float fadeSeconds = 0f)
    {
        if (black == null) return;
        black.DOKill();
        if (fadeSeconds <= 0f) black.color = new Color(0, 0, 0, on ? 1f : 0f);
        else black.DOFade(on ? 1f : 0f, fadeSeconds).SetUpdate(true);
    }

    public void SetWhite(bool on, float fadeSeconds = 0f)
    {
        if (white == null) return;
        white.DOKill();
        if (fadeSeconds <= 0f) white.color = new Color(1, 1, 1, on ? 1f : 0f);
        else white.DOFade(on ? 1f : 0f, fadeSeconds).SetUpdate(true);
    }

    public void ShowCaption(string text)
    {
        if (caption == null) return;
        caption.text = text;
        caption.gameObject.SetActive(!string.IsNullOrEmpty(text));
        caption.rectTransform.DOKill();
        caption.rectTransform.localScale = Vector3.one * 1.25f;
        caption.rectTransform.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
    }

    public void HideCaption() { if (caption != null) caption.gameObject.SetActive(false); }

    public bool HasLogo => titleLogo != null;

    void BuildFigureWall()
    {
        var go = new GameObject("FigureWall", typeof(RectTransform));
        go.transform.SetParent(root, false);
        figureWall = (RectTransform)go.transform;
        figureWall.anchorMin = Vector2.zero; figureWall.anchorMax = Vector2.one;
        figureWall.offsetMin = Vector2.zero; figureWall.offsetMax = Vector2.zero;
        figureWallBg = MakeImage("FigureWallBg", new Color(0.05f, 0.04f, 0.08f, 0f), null);
        figureWallBg.transform.SetParent(figureWall, false);
        go.SetActive(false);
    }

    // 피규어 아이콘이 무작위 칸에 하나둘 나타나다가 점점 빨라져 화면을 가득 채운다.
    // onPop(순번, 전체) 는 아이콘이 나타날 때마다 불린다(효과음용).
    public void PlayFigureWall(System.Collections.Generic.IList<Sprite> icons, System.Random rng, float fillSeconds, float holdSeconds,
                               System.Action<int, int> onPop, System.Action onFull = null)
    {
        if (figureWall == null || icons == null || icons.Count == 0) return;
        HideFigureWall();
        figureWall.gameObject.SetActive(true);
        figureWall.localScale = Vector3.one;
        figureWallBg.color = new Color(0.05f, 0.04f, 0.08f, 0f);
        figureWallBg.DOFade(0.92f, Mathf.Min(0.3f, fillSeconds * 0.15f)).SetUpdate(true);

        int cols = Mathf.Max(1, figureWallColumns), rows = Mathf.Max(1, figureWallRows);
        int n = cols * rows;
        Vector2 area = root.rect.size;
        if (area.x <= 0f || area.y <= 0f) area = new Vector2(1920f, 1080f);
        Vector2 cell = new Vector2(area.x / cols, area.y / rows);
        float iconSize = Mathf.Min(cell.x, cell.y) * figureIconFill;

        // 피규어를 섞어 칸 수만큼 채운다(모자라면 다시 섞어 이어 붙임). 칸이 열리는 순서도 무작위.
        var sprites = new System.Collections.Generic.List<Sprite>();
        while (sprites.Count < n)
        {
            var batch = new System.Collections.Generic.List<Sprite>(icons);
            for (int i = batch.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (batch[i], batch[k]) = (batch[k], batch[i]); }
            sprites.AddRange(batch);
        }
        var order = new int[n];
        for (int i = 0; i < n; i++) order[i] = i;
        for (int i = n - 1; i > 0; i--) { int k = rng.Next(i + 1); (order[i], order[k]) = (order[k], order[i]); }

        while (figureCells.Count < n)
        {
            var img = MakeImage("FigureCell", Color.white, null);
            img.transform.SetParent(figureWall, false);
            img.preserveAspect = true;
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            figureCells.Add(img);
        }

        for (int step = 0; step < n; step++)
        {
            int c = order[step];
            var img = figureCells[c];
            var r = img.rectTransform;
            int x = c % cols, y = c / cols;
            r.sizeDelta = Vector2.one * iconSize;
            r.anchoredPosition = new Vector2((x + 0.5f) * cell.x, -(y + 0.5f) * cell.y);
            r.localRotation = Quaternion.Euler(0, 0, (float)(rng.NextDouble() * 16.0 - 8.0));
            r.localScale = Vector3.zero;
            img.sprite = sprites[step];
            img.color = Color.white;
            img.gameObject.SetActive(true);

            float delay = fillSeconds * Mathf.Pow(step / (float)n, figureWallEase);
            int index = step;
            r.DOScale(1f, 0.2f).SetEase(Ease.OutBack).SetDelay(delay).SetUpdate(true)
             .OnStart(() => onPop?.Invoke(index, n));
        }
        for (int i = n; i < figureCells.Count; i++) figureCells[i].gameObject.SetActive(false);

        // 다 채워지는 순간 한 번 쿵
        DOVirtual.DelayedCall(fillSeconds + 0.2f, () =>
        {
            if (figureWall == null || !figureWall.gameObject.activeSelf) return;
            figureWall.DOPunchScale(Vector3.one * 0.05f, 0.3f, 6, 0.5f).SetUpdate(true);
            Flash(0.6f);
            onFull?.Invoke();
            CameraShake.Instance?.Shake(0.25f, 0.2f);
        }, true).SetTarget(figureWall);
    }

    public void HideFigureWall()
    {
        if (figureWall == null) return;
        DOTween.Kill(figureWall);
        figureWall.DOKill();
        figureWallBg.DOKill();
        foreach (var img in figureCells)
        {
            if (img == null) continue;
            img.rectTransform.DOKill();
            img.gameObject.SetActive(false);
        }
        figureWall.gameObject.SetActive(false);
    }

    // 엔딩: 화면이 서서히 어두워짐 → 로고가 서서히 나타남 → 잠시 머묾 → 서서히 사라짐(검은 화면으로 끝).
    // onBlack 은 화면이 완전히 검어졌을 때 한 번 불린다(뒤에 남은 실루엣 등을 치울 때).
    public void PlayLogo(float toBlack, float fadeIn, float hold, float fadeOut, System.Action onBlack = null)
    {
        if (logo == null || logo.sprite == null) return;
        logoSequence?.Kill();
        black.DOKill();
        logo.DOKill(); logoGlow.DOKill(); logo.rectTransform.DOKill();
        logo.gameObject.SetActive(true);
        logoGlow.gameObject.SetActive(logoGlow.sprite != null);
        logo.color = new Color(1, 1, 1, 0);
        logoGlow.color = new Color(1, 1, 1, 0);
        logo.rectTransform.localScale = Vector3.one * 0.94f;

        logoSequence = DOTween.Sequence().SetUpdate(true);
        logoSequence.Append(black.DOFade(1f, Mathf.Max(0.01f, toBlack)).SetEase(Ease.InQuad));
        logoSequence.AppendCallback(() => onBlack?.Invoke());
        logoSequence.Append(logo.DOFade(1f, fadeIn).SetEase(Ease.OutQuad));
        logoSequence.Join(logoGlow.DOFade(0.85f, fadeIn).SetEase(Ease.OutQuad));
        logoSequence.Join(logo.rectTransform.DOScale(1f, fadeIn + hold).SetEase(Ease.OutSine));
        logoSequence.AppendInterval(hold);
        logoSequence.Append(logo.DOFade(0f, fadeOut).SetEase(Ease.InQuad));
        logoSequence.Join(logoGlow.DOFade(0f, fadeOut).SetEase(Ease.InQuad));
    }

    public void HideLogo()
    {
        logoSequence?.Kill();
        if (logo != null) { logo.DOKill(); logo.color = new Color(1, 1, 1, 0); logo.gameObject.SetActive(false); }
        if (logoGlow != null) { logoGlow.DOKill(); logoGlow.color = new Color(1, 1, 1, 0); logoGlow.gameObject.SetActive(false); }
    }

    // 보스 실루엣: 배경(아주 어둡게) + 검은 몸 + 붉은 눈 한 점. eyeOffset 은 몸 크기 기준 비율(-0.5~0.5).
    public void ShowSilhouette(Sprite background, float backgroundBrightness, Sprite body, Vector2 eyeOffset, float eyeSize)
    {
        if (silhouetteBg == null) return;
        silhouetteBg.sprite = background;
        silhouetteBg.color = background != null ? new Color(backgroundBrightness, backgroundBrightness, backgroundBrightness, 1f) : Color.black;
        silhouetteBody.sprite = body;
        silhouetteBody.color = Color.black;
        silhouetteBody.enabled = body != null;
        var size = silhouetteBody.rectTransform.sizeDelta;
        silhouetteEye.rectTransform.anchoredPosition = new Vector2(eyeOffset.x * size.x, eyeOffset.y * size.y);
        silhouetteEye.rectTransform.sizeDelta = Vector2.one * eyeSize;
        silhouetteEye.enabled = glowSprite != null;
        silhouetteEye.DOKill();
        silhouetteEye.color = new Color(1f, 0.08f, 0.05f, 0f);
        silhouetteEye.DOFade(1f, 0.12f).SetUpdate(true);
        silhouetteBody.rectTransform.DOKill();
        silhouetteBody.rectTransform.localScale = Vector3.one * 0.96f;
        silhouetteBody.rectTransform.DOScale(1.02f, 0.6f).SetUpdate(true);
        SetSilhouette(true);
    }

    public void SetSilhouette(bool on)
    {
        if (silhouetteBg == null) return;
        silhouetteBg.gameObject.SetActive(on);
        silhouetteBody.gameObject.SetActive(on);
        silhouetteEye.gameObject.SetActive(on);
    }

    // 컷이 바뀔 때 남아 있으면 안 되는 덮개를 모두 걷는다.
    public void ClearPersistent()
    {
        SetBlack(false);
        SetWhite(false);
        SetSilhouette(false);
        HideCaption();
        HideFigureWall();
    }

    public void ResetAll()
    {
        ClearPersistent();
        HideLogo();
        ResetZoom();
        if (flash != null) { flash.DOKill(); flash.color = new Color(1, 1, 1, 0); }
        if (ring != null) { ring.DOKill(); ring.color = new Color(1, 1, 1, 0); }
        if (vortex != null) { vortexTween?.Kill(); vortex.DOKill(); vortex.color = new Color(1, 1, 1, 0); }
        if (wipe != null) { wipe.rectTransform.DOKill(); wipe.gameObject.SetActive(false); }
    }

    Image MakeImage(string name, Color color, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(root, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    TextMeshProUGUI MakeText(string name, TMP_FontAsset font, float size, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(root, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.raycastTarget = false;
        t.color = Color.white;
        return t;
    }

    static void Center(RectTransform rt, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;
    }

    static Sprite[] SliceSheet(Sprite sheet, int cols, int rows)
    {
        if (sheet == null || cols <= 0 || rows <= 0) return null;
        Texture2D tex = sheet.texture;
        Rect r = sheet.rect;
        float w = r.width / cols, h = r.height / rows;
        var frames = new Sprite[cols * rows];
        int i = 0;
        for (int y = rows - 1; y >= 0; y--)          // 위 줄부터
            for (int x = 0; x < cols; x++)
                frames[i++] = Sprite.Create(tex, new Rect(r.x + x * w, r.y + y * h, w, h), new Vector2(0.5f, 0.5f), sheet.pixelsPerUnit);
        return frames;
    }
}
