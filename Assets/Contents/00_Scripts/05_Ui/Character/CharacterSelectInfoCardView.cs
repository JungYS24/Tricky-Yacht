using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 상세 화면의 고유 주사위 카드 / 시작 피규어 카드 한 장. 아이콘이 없으면 "?" 점선 칸을 보여 준다.
public class CharacterSelectInfoCardView : MonoBehaviour
{
    [SerializeField] private Image accentBar;
    [SerializeField] private TextMeshProUGUI letterText;
    [SerializeField] private Image icon;
    [SerializeField] private GameObject unknownIcon;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private GameObject provisionalTag;
    [SerializeField] private TextMeshProUGUI provisionalText;
    [SerializeField] private TextMeshProUGUI descriptionText;

    private Image cardBackground;
    private Color unselectedColor;
    private Color selectionAccent;
    private Outline selectionOutline;

    // isDice: 고유 주사위 카드면 아이콘에 게임 주사위와 같은 떨림을 준다(피규어 카드는 그대로).
    public void Bind(CharacterSelectInfoCard card, Color accent, string letter, bool isDice = false)
    {
        Sprite sprite = card != null ? card.ResolveIcon() : null;
        selectionAccent = accent;

        if (accentBar != null) accentBar.color = accent;
        if (letterText != null)
        {
            letterText.gameObject.SetActive(!string.IsNullOrEmpty(letter));
            letterText.text = letter;
            letterText.color = accent;
        }

        if (isDice)
            CharacterSelectUi.SetDiceIcon(icon, sprite);
        else if (icon != null)
        {
            icon.sprite = sprite;
            icon.enabled = sprite != null;
        }
        if (unknownIcon != null) unknownIcon.SetActive(sprite == null);

        if (nameText != null) nameText.text = card != null ? card.name.Get() : string.Empty;
        if (descriptionText != null) descriptionText.text = card != null ? card.description.Get() : string.Empty;

        bool provisional = card != null && card.provisional;
        if (provisionalTag != null) provisionalTag.SetActive(provisional);
        if (provisionalText != null) provisionalText.text = CharacterSelectLabels.Provisional.Get();
        if (selectionOutline != null && selectionOutline.enabled) SetSelected(true);
    }

    // Bind 다음에 매번 부른다(같은 카드를 캐릭터마다 다시 쓰므로 해제도 여기서 한다).
    // hidden: 정체 숨김 → 이름·설명 ????, 아이콘 실루엣(잠금보다 우선).
    // locked: 잠긴 피규어 B → 아이콘에 잠금 머티리얼, 설명 아래에 해금 조건·진행도.
    // concealIcon: 숨김일 때 실루엣 대신 아이콘을 끄고 "?" 칸을 보여 준다(비공개 캐릭터). 다음 Bind가 아이콘을 다시 켠다.
    public void ApplyMask(bool hidden, bool locked, string lockNote, CharacterSelectCatalog catalog, bool concealIcon = false)
    {
        Image target = CharacterSelectUi.VisibleDiceImage(icon);

        if (hidden)
        {
            if (nameText != null) nameText.text = CharacterSelectCatalog.HiddenText;
            if (descriptionText != null) descriptionText.text = CharacterSelectCatalog.HiddenText;
            if (provisionalTag != null) provisionalTag.SetActive(false);
            CharacterSelectUi.SetSilhouette(target, true, catalog);
            if (concealIcon)
            {
                if (target != null) target.enabled = false;
                if (unknownIcon != null) unknownIcon.SetActive(true);
            }
            return;
        }

        bool useMaterial = locked && catalog != null && catalog.lockedMaterial != null;
        Color tint = useMaterial || catalog == null ? Color.white : catalog.lockedTint;
        CharacterSelectUi.SetImageOverride(target, locked, useMaterial ? catalog.lockedMaterial : null, tint);

        if (locked && descriptionText != null && !string.IsNullOrEmpty(lockNote))
            descriptionText.text = $"{descriptionText.text}\n<color=#9A9088>{lockNote}</color>";
    }

    public void SetSelected(bool selected)
    {
        if (selectionOutline == null)
        {
            if (!selected || !TryGetComponent(out cardBackground)) return;

            unselectedColor = cardBackground.color;
            selectionOutline = gameObject.AddComponent<Outline>();
            selectionOutline.effectDistance = new Vector2(2f, -2f);
        }

        Color highlight = Color.Lerp(selectionAccent, Color.white, 0.25f);
        cardBackground.color = selected ? Color.Lerp(unselectedColor, highlight, 0.22f) : unselectedColor;
        selectionOutline.effectColor = highlight;
        selectionOutline.enabled = selected;
    }
}
