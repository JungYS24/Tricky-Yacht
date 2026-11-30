using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 인벤토리 스낵 칸에 마우스를 올리면 뜨는 작은 설명 팝업. 피규어 팝업(FigurePopupSkin)과 같은 판·칸 그림을 쓴다.
// 버튼·페이지가 없고 클릭을 막지 않는다(CanvasGroup.blocksRaycasts = false).
//   [아이콘] 이름                스낵
//   ┌ 설명(숫자는 주황색) ┐
//   └ 피규어 효과 ×2      ┘   ← 스낵 배율 피규어가 있을 때만
//          좌클릭 먹기
// InventoryManager.ShowItemTooltip / HideTooltip 에서 부른다.
[DisallowMultipleComponent]
public class SnackTooltipPopup : MonoBehaviour
{
    // ===== 크기 (1920×1080 기준) =====
    const float Width = 380f;
    const float Pad = 18f;
    const float HeaderH = 64f;
    const float Gap = 10f;
    const float DescMin = 56f;
    const float DescPadX = 14f, DescPadY = 10f;
    const float IconBox = 64f, IconSize = 48f;
    const float TagW = 64f, TagH = 22f;
    const float NameSize = 26f, TagSize = 16f, DescSize = 20f, MultSize = 18f, HintSize = 16f;
    const float SlotGap = 12f;       // 슬롯 왼쪽으로 띄우는 거리
    const float ShowDelay = 0.1f;    // 마우스를 올리고 이만큼 뒤에 보인다
    const float FadeTime = 0.08f;
    const float Rise = 4f;           // 나타날 때 아래에서 올라오는 거리
    const int SortingOrder = 101;    // 기존 인벤토리 설명창과 같은 층

    // ===== 색 =====
    static readonly Color NameColor = new Color32(240, 222, 196, 255); // #F0DEC4
    static readonly Color DescColor = new Color32(214, 194, 166, 255); // #D6C2A6
    static readonly Color AccentColor = new Color32(238, 152, 72, 255); // #EE9848
    static readonly Color HintColor = new Color32(160, 140, 118, 255); // #A08C76

    static SnackTooltipPopup instance;

    RectTransform root, shadow, body, iconBox, icon, descBox;
    Canvas canvas;
    CanvasGroup group;
    Image iconImage;
    TextMeshProUGUI nameText, tagText, descText, multText, hintText;

    InventorySlot slot;
    RectTransform slotRect;
    SnackItemSO shownSnack;
    string shownState;
    Vector2 basePosition;
    float shownAt;
    bool layoutDirty;

    // ===== 바깥에서 부르는 곳 =====

    public static void Show(SnackItemSO snack, RectTransform slotRect, TMP_FontAsset font)
    {
        if (snack == null || slotRect == null) return;
        if (IsBlocked()) { Hide(); return; }

        Canvas slotCanvas = slotRect.GetComponentInParent<Canvas>();
        if (slotCanvas == null) return;
        Transform parent = slotCanvas.rootCanvas.transform;

        if (instance == null || instance.transform.parent != parent)
        {
            if (instance != null) Destroy(instance.gameObject);
            instance = Create(parent, font);
        }
        instance.Open(snack, slotRect);
    }

    public static void Hide()
    {
        if (instance == null) return;
        instance.slot = null;
        instance.slotRect = null;
        instance.shownSnack = null;
        instance.gameObject.SetActive(false);
    }

    static bool IsBlocked()
    {
        return FigureDetailPanel.IsPanelOpen || DiceInfoTooltip.IsShowing;
    }

    // ===== 뼈대 =====

    static SnackTooltipPopup Create(Transform parent, TMP_FontAsset font)
    {
        var go = new GameObject("Snack Tooltip Popup", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        var popup = go.AddComponent<SnackTooltipPopup>();
        popup.Build(font);
        go.SetActive(false);
        return popup;
    }

    void Build(TMP_FontAsset font)
    {
        root = (RectTransform)transform;
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(1f, 0.5f); // 슬롯 왼쪽에 붙인다
        root.sizeDelta = new Vector2(Width, 200f);

        canvas = gameObject.AddComponent<Canvas>();
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;

        // 판 뒤의 부드러운 그림자 (판보다 28 크게, 아래로 10)
        shadow = NewRect("Shadow", root);
        Stretch(shadow, new Vector2(-14f, -14f - 10f), new Vector2(14f, 14f - 10f));
        Image sh = shadow.gameObject.AddComponent<Image>();
        sh.sprite = FigurePopupSkin.ShadowSprite();
        sh.type = Image.Type.Sliced;
        sh.color = new Color(0f, 0f, 0f, 0.6f);
        sh.raycastTarget = false;

        body = NewRect("Body", root);
        Stretch(body, Vector2.zero, Vector2.zero);
        SlicedImage(body, FigurePopupSkin.FrameSprite());

        // 머리줄: 아이콘 칸 + 이름 + "스낵"
        iconBox = NewRect("IconBox", body);
        SlicedImage(iconBox, FigurePopupSkin.InsetSprite());
        icon = NewRect("Icon", iconBox);
        icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0.5f, 0.5f);
        icon.sizeDelta = new Vector2(IconSize, IconSize);
        iconImage = icon.gameObject.AddComponent<Image>();
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;

        nameText = NewText("Name", body, font, NameSize, NameColor, TextAlignmentOptions.MidlineLeft);
        nameText.textWrappingMode = TextWrappingModes.NoWrap;
        nameText.overflowMode = TextOverflowModes.Ellipsis;

        tagText = NewText("Tag", body, font, TagSize, AccentColor, TextAlignmentOptions.TopRight);
        tagText.textWrappingMode = TextWrappingModes.NoWrap;

        // 설명 칸
        descBox = NewRect("DescBox", body);
        SlicedImage(descBox, FigurePopupSkin.InsetSprite());
        descText = NewText("Desc", descBox, font, DescSize, DescColor, TextAlignmentOptions.TopLeft);
        descText.textWrappingMode = TextWrappingModes.Normal;
        descText.richText = true;
        multText = NewText("FigureMultiplier", descBox, font, MultSize, AccentColor, TextAlignmentOptions.TopLeft);
        multText.textWrappingMode = TextWrappingModes.NoWrap;

        hintText = NewText("Hint", body, font, HintSize, HintColor, TextAlignmentOptions.Center);
        hintText.textWrappingMode = TextWrappingModes.NoWrap;
    }

    // ===== 열기 =====

    void Open(SnackItemSO snack, RectTransform target)
    {
        bool sameTarget = gameObject.activeSelf && slotRect == target && shownSnack == snack;
        slotRect = target;
        slot = target.GetComponent<InventorySlot>();
        shownSnack = snack;
        Fill();

        if (!sameTarget)
        {
            shownAt = Time.unscaledTime;
            group.alpha = 0f;
        }
        gameObject.SetActive(true);
        // 꺼진 채 붙인 Canvas는 켠 뒤에 정렬을 다시 줘야 다른 UI 위로 올라온다
        canvas.overrideSorting = true;
        canvas.sortingOrder = SortingOrder;
        root.SetAsLastSibling();
        layoutDirty = true;
    }

    void Fill()
    {
        iconImage.sprite = shownSnack.icon;
        iconImage.enabled = shownSnack.icon != null;
        nameText.text = LocalizationManager.GetItemDisplayName(shownSnack);
        tagText.text = LocalizationManager.GetUi("UI_BONUS_SNACK", "스낵");

        string desc = LocalizationManager.GetItemDescription(shownSnack) ?? string.Empty;
        if (desc.IndexOf("<color", System.StringComparison.Ordinal) < 0)
            desc = FigurePopupSkin.NumberPattern.Replace(desc, "<color=" + FigurePopupSkin.NumberHex + ">$1</color>");
        descText.text = desc;

        float multiplier = SnackMultiplier(shownSnack);
        bool showMult = multiplier > 1f;
        multText.gameObject.SetActive(showMult);
        if (showMult)
            multText.text = LocalizationManager.GetUi("UI_SNACK_TIP_FIGURE_MULT", "피규어 효과 ×{0}",
                multiplier.ToString("0.##", CultureInfo.InvariantCulture));

        string hint = HintText();
        hintText.text = hint;
        hintText.gameObject.SetActive(!string.IsNullOrEmpty(hint));
        shownState = StateKey();
    }

    // 페퍼민트·포춘쿠키는 스낵 배율을 받지 않는다(SnackItemSO.ApplyItemEffect와 같은 규칙)
    static float SnackMultiplier(SnackItemSO snack)
    {
        if (snack.snackType == SnackType.Peppermint || snack.snackType == SnackType.FortuneCookie) return 1f;
        return FigureEffectManager.Instance != null ? FigureEffectManager.Instance.GetSnackEffectMultiplier() : 1f;
    }

    // 실제 클릭 동작과 맞춘다: 먹기 예약 중이면 좌클릭 취소, 상점이 열려 있으면 먹을 수 없으니 힌트 없음.
    string HintText()
    {
        if (slot != null && slot.PendingSnack != null)
            return LocalizationManager.GetUi("UI_SNACK_TIP_HINT_CANCEL", "좌클릭 취소");
        if (ShopManager.IsShopOpen) return string.Empty;
        return LocalizationManager.GetUi("UI_SNACK_TIP_HINT_EAT", "좌클릭 먹기");
    }

    string StateKey()
    {
        bool pending = slot != null && slot.PendingSnack != null;
        float multiplier = shownSnack != null ? SnackMultiplier(shownSnack) : 1f;
        return (pending ? "P" : "-") + (ShopManager.IsShopOpen ? "S" : "-") + multiplier.ToString(CultureInfo.InvariantCulture);
    }

    // ===== 매 프레임 =====

    void LateUpdate()
    {
        // 칸이 비었거나 다른 아이템으로 바뀌었거나, 피규어 팝업·주사위 설명이 뜨면 바로 내린다
        if (slotRect == null || !slotRect.gameObject.activeInHierarchy || IsBlocked()
            || (slot != null && (slot.isEmpty || slot.currentItem != shownSnack)))
        {
            Hide();
            return;
        }

        if (StateKey() != shownState)
        {
            Fill();
            layoutDirty = true;
        }
        if (layoutDirty) Layout();

        // 0.1초 기다렸다가 0.08초 동안 나타나며 4px 올라온다
        float t = Mathf.Clamp01((Time.unscaledTime - shownAt - ShowDelay) / FadeTime);
        group.alpha = t;
        root.anchoredPosition = basePosition + new Vector2(0f, -Rise * (1f - t));
    }

    void Layout()
    {
        layoutDirty = false;
        float inner = Width - Pad * 2f;
        float y = Pad;

        // 머리줄
        Place(iconBox, Pad, y, IconBox, IconBox);
        float nameX = Pad + IconBox + 12f;
        Place(tagText.rectTransform, Width - Pad - TagW, y + 2f, TagW, TagH);
        Place(nameText.rectTransform, nameX, y, Width - Pad - nameX - TagW - 4f, HeaderH);
        y += HeaderH + Gap;

        // 설명 칸: 글이 길면 칸이 늘어난다
        float textW = inner - DescPadX * 2f;
        float descH = Mathf.Ceil(descText.GetPreferredValues(descText.text, textW, 0f).y);
        float multH = 0f;
        if (multText.gameObject.activeSelf)
            multH = Mathf.Ceil(multText.GetPreferredValues(multText.text, textW, 0f).y) + 4f;
        float boxH = Mathf.Max(DescMin, descH + multH + DescPadY * 2f);
        Place(descBox, Pad, y, inner, boxH);
        float textTop = (boxH - descH - multH) * 0.5f; // 짧은 설명은 칸 가운데
        Place(descText.rectTransform, DescPadX, textTop, textW, descH);
        if (multH > 0f) Place(multText.rectTransform, DescPadX, textTop + descH + 4f, textW, multH - 4f);
        y += boxH;

        // 힌트
        if (hintText.gameObject.activeSelf)
        {
            float hintH = Mathf.Ceil(hintText.GetPreferredValues(hintText.text).y);
            y += 8f;
            Place(hintText.rectTransform, Pad, y, inner, hintH);
            y += hintH;
        }
        y += Pad;

        root.sizeDelta = new Vector2(Width, y);
        PlaceNextToSlot();
    }

    // 기존 설명창과 같이 슬롯 왼쪽 12px, 세로 가운데. 화면 밖이면 안으로 밀어 넣는다.
    void PlaceNextToSlot()
    {
        root.position = slotRect.TransformPoint(new Vector3(slotRect.rect.xMin, slotRect.rect.center.y, 0f));
        root.anchoredPosition += new Vector2(-SlotGap, 0f);
        ItemTooltipLayout.ClampToCanvas(root);
        basePosition = root.anchoredPosition;
    }

    // ===== 도우미 =====

    static void Place(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
    }

    static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    static void SlicedImage(RectTransform rect, Sprite sprite)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
        image.raycastTarget = false;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions alignment)
    {
        RectTransform rect = NewRect(name, parent);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.enableAutoSizing = false;
        return text;
    }
}
