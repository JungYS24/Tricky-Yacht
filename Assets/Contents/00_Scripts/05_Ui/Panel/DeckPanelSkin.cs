using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class DeckPanelSkin
{
    private const int Columns = 6;
    private const float PanelWidth = 620f;
    private const float Cell = 80f;
    private const float Gap = 12f;
    private const float SlotPitch = Cell + Gap;
    private const float GridWidth = Columns * Cell + (Columns - 1) * Gap;
    private const float GridTop = 90f;
    private const float GridInset = 14f;
    private const float SideInset = 22f;
    private const float BottomInset = 22f;

    private static readonly Color32 Ink = new Color32(241, 224, 197, 255);
    private static readonly Color32 SecondaryInk = new Color32(178, 186, 173, 255);
    private static readonly Color32 Body = new Color32(20, 37, 40, 255);
    private static readonly Color32 Recess = new Color32(12, 26, 29, 255);
    private static readonly Color32 InlaidEdge = new Color32(56, 69, 67, 255);
    private static readonly Color32 OuterEdge = new Color32(21, 16, 14, 255);
    private static readonly Color32 Wood = new Color32(100, 63, 42, 255);
    private static readonly Color32 WoodLight = new Color32(149, 98, 63, 255);
    private static readonly Color32 WoodShade = new Color32(60, 41, 32, 255);

    private static Sprite frameSprite;
    private static Sprite insetSprite;
    private static Sprite wellSprite;

    private readonly RectTransform frame;
    private readonly RectTransform well;
    private readonly RectTransform viewport;
    private readonly RectTransform grid;
    private readonly ScrollRect scroll;
    private readonly Scrollbar scrollbar;
    private readonly TMP_Text countText;
    private int previousCount = -1;

    public static DeckPanelSkin Build(GameObject root, Transform slotParent, Button closeButton, Button sortButton)
    {
        if (root == null || slotParent is not RectTransform grid ||
            root.transform is not RectTransform canvasRegion)
            return null;

        Image frameImage = root.transform.Find("DeckPanel_Inner")?.GetComponent<Image>();
        Image dim = root.transform.Find("DimPanel")?.GetComponent<Image>();
        TMP_Text title = root.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
        GridLayoutGroup layout = grid.GetComponent<GridLayoutGroup>();
        if (frameImage == null || dim == null || title == null || layout == null)
            return null;

        Stretch(canvasRegion);
        Stretch(dim.rectTransform);
        dim.color = new Color32(5, 11, 13, 158);
        dim.transform.SetAsFirstSibling();
        Transform oldBlocker = root.transform.Find("RaycastBlocker");
        if (oldBlocker != null)
            oldBlocker.gameObject.SetActive(false);

        return new DeckPanelSkin(frameImage, grid, layout, title, closeButton, sortButton);
    }

    private DeckPanelSkin(Image frameImage, RectTransform grid, GridLayoutGroup layout, TMP_Text title,
        Button closeButton, Button sortButton)
    {
        this.frame = frameImage.rectTransform;
        this.grid = grid;
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
        frame.anchoredPosition = new Vector2(112f, -6f);
        frame.sizeDelta = new Vector2(PanelWidth, frame.sizeDelta.y);
        SetSlice(frameImage, FrameSprite());
        float panelWidth = frame.sizeDelta.x;

        title.transform.SetParent(frame, false);
        Place(title.rectTransform, 29f, 18f, panelWidth - 345f, 52f);
        StyleText(title, 32f, Ink, TextAlignmentOptions.MidlineLeft);

        countText = NewRect("DeckCount", frame).gameObject.AddComponent<TextMeshProUGUI>();
        countText.font = title.font;
        Place(countText.rectTransform, panelWidth - 304f, 20f, 104f, 48f);
        StyleText(countText, 21f, SecondaryInk, TextAlignmentOptions.MidlineRight);

        Image rule = NewRect("HeaderRule", frame).gameObject.AddComponent<Image>();
        rule.color = InlaidEdge;
        rule.raycastTarget = false;
        Place(rule.rectTransform, 25f, 74f, panelWidth - 50f, 2f);

        StyleButton(sortButton, panelWidth - 184f, 21f, 102f, false);
        StyleButton(closeButton, panelWidth - 69f, 21f, 42f, true);

        Image wellImage = NewRect("DiceWell", frame).gameObject.AddComponent<Image>();
        SetSlice(wellImage, WellSprite());
        well = wellImage.rectTransform;
        viewport = NewRect("Viewport", well);
        viewport.gameObject.AddComponent<RectMask2D>();

        grid.SetParent(viewport, false);
        grid.localScale = Vector3.one;
        Image gridImage = grid.GetComponent<Image>();
        if (gridImage != null)
            gridImage.raycastTarget = false;
        layout.padding = new RectOffset();
        layout.cellSize = new Vector2(Cell, Cell);
        layout.spacing = new Vector2(Gap, Gap);
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = Columns;

        scrollbar = BuildScrollbar(well);
        scroll = well.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = grid;
        scroll.horizontal = false;
        scroll.inertia = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = Cell * 0.65f;
        scroll.verticalScrollbar = scrollbar;
    }

    public void Layout(int count)
    {
        if (previousCount == count)
            return;

        previousCount = count;
        float wellWidth = frame.sizeDelta.x - SideInset * 2f;
        float wellHeight = frame.sizeDelta.y - GridTop - BottomInset;
        float viewportHeight = wellHeight - GridInset * 2f;
        int rows = Mathf.Max(1, Mathf.CeilToInt(count / (float)Columns));
        float fullHeight = rows * SlotPitch - Gap;
        bool needsScroll = fullHeight > viewportHeight;
        Place(well, SideInset, GridTop, wellWidth, wellHeight);
        Place(viewport, (wellWidth - GridWidth) * 0.5f, GridInset, GridWidth, viewportHeight);
        Place(grid, 0f, 0f, GridWidth, fullHeight);
        Place((RectTransform)scrollbar.transform, wellWidth - 12f, GridInset, 5f, viewportHeight);
        scrollbar.gameObject.SetActive(needsScroll);
        scroll.vertical = needsScroll;
        countText.text = count.ToString();
        LayoutRebuilder.ForceRebuildLayoutImmediate(grid);
        ScrollToStart();
    }

    public void ScrollToStart()
    {
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1f;
    }

    private void StyleButton(Button button, float x, float y, float width, bool close)
    {
        if (button == null)
            return;

        var rect = (RectTransform)button.transform;
        rect.SetParent(frame, false);
        rect.localScale = Vector3.one;
        Place(rect, x, y, width, 42f);
        if (button.targetGraphic is Image image)
        {
            SetSlice(image, close ? InsetSprite() : FigurePopupSkin.WoodButtonSprite());
            button.transition = Selectable.Transition.ColorTint;
        }

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (close)
        {
            if (label != null)
                label.gameObject.SetActive(false);

            Image icon = NewRect("CloseIcon", rect).gameObject.AddComponent<Image>();
            RectTransform iconRect = icon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(26f, 26f);
            icon.sprite = FigurePopupSkin.CrossSprite();
            icon.raycastTarget = false;
            return;
        }

        if (label == null)
            return;

        Stretch(label.rectTransform);
        StyleText(label, 22f, Ink, TextAlignmentOptions.Center);
    }

    private static Scrollbar BuildScrollbar(RectTransform parent)
    {
        RectTransform rail = NewRect("DeckScrollBar", parent);
        Image track = rail.gameObject.AddComponent<Image>();
        track.color = InlaidEdge;
        RectTransform slide = NewRect("SlidingArea", rail);
        Stretch(slide);
        RectTransform handle = NewRect("Handle", slide);
        Stretch(handle);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = WoodLight;

        Scrollbar bar = rail.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle;
        bar.targetGraphic = handleImage;
        return bar;
    }

    private static void StyleText(TMP_Text text, float size, Color color, TextAlignmentOptions alignment)
    {
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.margin = Vector4.zero;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
    }

    private static RectTransform NewRect(string name, RectTransform parent)
    {
        var child = new GameObject(name, typeof(RectTransform));
        child.layer = parent.gameObject.layer;
        var rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void SetSlice(Image image, Sprite sprite)
    {
        image.enabled = true;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
        image.preserveAspect = false;
        image.color = Color.white;
    }

    private static Sprite FrameSprite()
    {
        if (frameSprite != null)
            return frameSprite;

        frameSprite = DrawPixelSprite("Deck Frame", (horizontal, vertical, lightSide) =>
        {
            int edge = Mathf.Min(horizontal, vertical);
            if (horizontal + vertical < 4) return new Color32(0, 0, 0, 0);
            if (edge == 0 || horizontal + vertical == 4) return OuterEdge;
            if (edge == 1) return lightSide ? WoodLight : WoodShade;
            if (edge <= 4) return lightSide ? Wood : WoodShade;
            if (edge == 5) return OuterEdge;
            if (edge == 6) return InlaidEdge;
            return Body;
        });
        return frameSprite;
    }

    private static Sprite InsetSprite()
    {
        if (insetSprite != null)
            return insetSprite;

        insetSprite = DrawPixelSprite("Deck Inset", (horizontal, vertical, lightSide) =>
        {
            int edge = Mathf.Min(horizontal, vertical);
            if (horizontal + vertical < 2) return new Color32(0, 0, 0, 0);
            if (edge == 0) return OuterEdge;
            if (edge == 1 && lightSide) return InlaidEdge;
            return Recess;
        });
        return insetSprite;
    }

    private static Sprite WellSprite()
    {
        if (wellSprite != null)
            return wellSprite;

        wellSprite = DrawPixelSprite("Deck Well", (horizontal, vertical, lightSide) =>
        {
            int corner = horizontal + vertical;
            int edge = Mathf.Min(horizontal, vertical);
            if (corner < 4) return new Color32(0, 0, 0, 0);
            if (edge == 0 || corner == 4) return new Color32(8, 15, 17, 255);
            if (edge == 1) return lightSide ? InlaidEdge : new Color32(21, 32, 34, 255);
            if (edge <= 3) return new Color32(27, 41, 43, 255);
            if (edge <= 5) return lightSide ? new Color32(8, 19, 21, 255) : new Color32(34, 53, 53, 255);
            if (edge == 6) return lightSide ? new Color32(10, 23, 25, 255) : new Color32(19, 35, 37, 255);
            return Recess;
        });
        return wellSprite;
    }

    private static Sprite DrawPixelSprite(string name, System.Func<int, int, bool, Color32> chooseColor)
    {
        const int size = 24;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int horizontal = Mathf.Min(x, size - 1 - x);
                int vertical = Mathf.Min(y, size - 1 - y);
                bool lightSide = horizontal <= vertical ? x < size / 2 : y >= size / 2;
                pixels[y * size + x] = chooseColor(horizontal, vertical, lightSide);
            }
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 50f,
            0, SpriteMeshType.FullRect, new Vector4(8f, 8f, 8f, 8f));
    }
}
