using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

// 바이옴 선택 루트 카드. 마우스를 올리면 전리품 카드(LootChoiceSlot)처럼 노란 테두리를 켜고 카드를 8px 띄운다.
// 클릭 판정 칸(슬롯 자신)은 움직이지 않고, 카드 그림·테두리·이름 글자만 띄운다.
public class BiomeChoiceSlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Image backgroundImage;
    public TextMeshProUGUI biomeNameText;
    public Button selectButton;
    [Tooltip("호버 때 켜는 노란 테두리(카드 그림 위, 이름 글자 아래)")]
    public GameObject highlight;

    const float HoverLift = 8f;
    const float HoverDuration = 0.1f;

    private BiomeType targetBiomeType;
    private DiceManager diceManager;

    readonly List<RectTransform> liftTargets = new List<RectTransform>();
    readonly List<float> restY = new List<float>();
    bool liftCaptured;

    public void Setup(BiomeDataSO data, DiceManager manager)
    {
        targetBiomeType = data.biomeType;
        diceManager = manager;
        SetHover(false, true); // 카드를 다시 채울 때 이전 테두리가 남지 않게

        if (backgroundImage != null) backgroundImage.sprite = data.choiceBackgroundImaage;
        if (biomeNameText != null)
            biomeNameText.text = LocalizationManager.GetBiomeDisplayName(data.biomeType);

        selectButton.onClick.RemoveAllListeners();
        selectButton.onClick.AddListener(OnSelected);
    }

    private void OnSelected()
    {
        diceManager.ApplySelectedBiome(targetBiomeType);
    }

    void OnDisable() => SetHover(false, true);

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selectButton != null && !selectButton.interactable) return;
        SetHover(true, false);
    }

    public void OnPointerExit(PointerEventData eventData) => SetHover(false, false);

    void SetHover(bool on, bool instant)
    {
        if (highlight != null && highlight.activeSelf != on) highlight.SetActive(on);

        CaptureLiftTargets();
        for (int i = 0; i < liftTargets.Count; i++)
        {
            RectTransform rect = liftTargets[i];
            rect.DOKill();
            float y = on ? restY[i] + HoverLift : restY[i];
            if (instant)
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);
            else
                rect.DOAnchorPosY(y, HoverDuration).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
        }
    }

    // 띄울 대상(카드 그림·테두리·이름)과 원래 높이를 처음 한 번만 기억한다.
    void CaptureLiftTargets()
    {
        if (liftCaptured) return;
        liftCaptured = true;
        AddLiftTarget(backgroundImage != null ? backgroundImage.rectTransform : null);
        AddLiftTarget(highlight != null ? highlight.transform as RectTransform : null);
        AddLiftTarget(biomeNameText != null ? biomeNameText.rectTransform : null);
    }

    void AddLiftTarget(RectTransform rect)
    {
        // 슬롯 자신(클릭 칸)은 움직이지 않는다.
        if (rect == null || rect == transform || liftTargets.Contains(rect)) return;
        liftTargets.Add(rect);
        restY.Add(rect.anchoredPosition.y);
    }
}
