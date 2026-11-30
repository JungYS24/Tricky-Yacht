using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// 맵에 놓이는 노드 버튼입니다. 아트가 없으면 색 원으로 대체합니다.
// 상태는 아이콘 한 장 + 오버레이로 그린다.
//  - 기본: 그대로 / 선택 가능: 크림 점선 고리(알파 펄스) / 현재: 금색 이중 고리 + 캐릭터 말
//  - 지나옴: 아이콘 색 ×0.55 / 도달 불가: 아이콘 알파 0.38
public class MapNodeView : MonoBehaviour
{
    public Button button;
    public Image icon;
    public Image ring; // 예전 노란 고리. 이제 쓰지 않고 꺼 둔다(씬 템플릿 호환용).
    int nodeId;
    DiceManager owner;
    bool clickBound; // 칸 버튼은 지도 한 장 동안 다시 쓰므로 클릭 연결은 한 번만 한다

    public const float NodeSize = 64f;
    public const float RingScale = 1.75f;     // 고리 크기 = 노드 크기 × 1.75 (64 → 112)
    const float TokenSize = 48f;
    const float TokenGap = 48f;               // 말 중심 = 노드 중심 + (노드 크기/2 + 48) → 64 노드에서 +80
    static readonly Color VisitedColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    const float UnreachableAlpha = 0.38f;
    const float NextRingMinAlpha = 0.55f;
    const float NextRingPulse = 0.8f;

    Image nextRing;
    Image currentRing;
    Image token;

    // 고리 스프라이트(MapIconSet). Bind 전에 넣는다.
    public void SetOverlaySprites(Sprite nextRingSprite, Sprite currentRingSprite)
    {
        EnsureOverlays();
        nextRing.sprite = nextRingSprite;
        currentRing.sprite = currentRingSprite;
    }

    public void Bind(DiceManager diceManager, int id, Sprite sprite, Color color, bool selectable, bool current, bool visited, bool unreachable, float size = NodeSize)
    {
        owner = diceManager;
        nodeId = id;
        if (button == null) button = GetComponent<Button>();
        if (icon == null) icon = GetComponent<Image>();
        EnsureOverlays();
        if (button != null)
        {
            button.interactable = selectable;
            // 상태 색은 아이콘에 직접 입히므로 버튼의 비활성 색조(회색·반투명)는 끈다.
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white;
            button.colors = colors;
            // 눌렀을 때 쓰는 칸 번호와 DiceManager는 위에서 매번 갱신한다.
            if (!clickBound)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(OnClick);
                clickBound = true;
            }
        }
        if (icon != null)
        {
            icon.DOKill();
            icon.type = Image.Type.Simple;
            icon.sprite = sprite;
            icon.preserveAspect = sprite != null;
            Color shown = sprite != null ? Color.white : color;
            if (!selectable && !current)
            {
                if (visited) shown = new Color(shown.r * VisitedColor.r, shown.g * VisitedColor.g, shown.b * VisitedColor.b, shown.a);
                else if (unreachable) shown.a *= UnreachableAlpha;
            }
            icon.color = shown;
        }
        if (ring != null) ring.enabled = false;

        RectTransform rect = transform as RectTransform;
        if (rect != null) rect.sizeDelta = new Vector2(size, size);
        transform.localScale = Vector3.one;

        float ringSize = size * RingScale;
        PlaceOverlay(nextRing, ringSize, 0f);
        PlaceOverlay(currentRing, ringSize, 0f);
        PlaceOverlay(token, TokenSize, size * 0.5f + TokenGap);

        nextRing.DOKill();
        nextRing.enabled = selectable && nextRing.sprite != null;
        nextRing.color = Color.white;
        if (nextRing.enabled)
        {
            nextRing.DOFade(NextRingMinAlpha, NextRingPulse)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine)
                .SetUpdate(true)
                .SetLink(nextRing.gameObject);
        }
        currentRing.enabled = current && currentRing.sprite != null;
        token.enabled = false; // 현재 칸이면 SetCurrentMarker가 켠다
    }

    // 현재 칸 위에 캐릭터 말을 띄운다(노드 위 +80px, 48×48).
    public void SetCurrentMarker(Sprite marker)
    {
        EnsureOverlays();
        token.sprite = marker;
        token.enabled = marker != null;
        token.transform.SetAsLastSibling();
    }

    void EnsureOverlays()
    {
        if (nextRing == null) nextRing = CreateOverlay("NextRing");
        if (currentRing == null) currentRing = CreateOverlay("CurrentRing");
        if (token == null) token = CreateOverlay("Token");
    }

    Image CreateOverlay(string name)
    {
        Transform found = transform.Find(name);
        GameObject go = found != null ? found.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image));
        if (found == null) go.transform.SetParent(transform, false);
        Image image = go.GetComponent<Image>();
        if (image == null) image = go.AddComponent<Image>();
        image.raycastTarget = false;
        image.preserveAspect = true;
        image.type = Image.Type.Simple;
        image.enabled = false;
        return image;
    }

    static void PlaceOverlay(Image image, float size, float offsetY)
    {
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = new Vector2(0f, offsetY);
        rect.localScale = Vector3.one;
    }

    void OnClick()
    {
        owner?.EnterMapNode(nodeId);
    }

}
