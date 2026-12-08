using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 마우스를 올리면 노란 테두리(highlight)를 켠다. 전리품 카드와 같은 테두리를 조우 선택지에서 쓴다.
public class UiHoverHighlight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public GameObject highlight;
    [Tooltip("비어 있으면 자기 Button 을 쓴다. interactable 이 꺼져 있으면 테두리를 켜지 않는다.")]
    public Button button;

    void Awake()
    {
        if (button == null) button = GetComponent<Button>();
        Set(false);
    }

    void OnDisable() => Set(false);

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button != null && !button.interactable) return;
        Set(true);
    }

    public void OnPointerExit(PointerEventData eventData) => Set(false);

    public void Set(bool on)
    {
        if (highlight != null && highlight.activeSelf != on) highlight.SetActive(on);
    }
}
