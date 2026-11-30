using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 보스 대사창의 ▼ 넘김 표시. 대사 글자가 다 나오면 보이고, 천천히 깜빡이며 살짝 아래로 까딱인다.
// 글자가 나오는 중에는 숨는다. 대사 진행(타이핑·넘기기)은 대사 코드가 하고, 여기서는 글자 상태만 읽는다.
public class BossDialogNextMark : MonoBehaviour
{
    const float Speed = 3.2f;   // 깜빡임 빠르기
    const float Bob = 4f;       // 까딱이는 거리(px)

    TextMeshProUGUI line;
    Image image;
    RectTransform rect;
    Vector2 basePosition;

    public void Bind(TextMeshProUGUI label)
    {
        line = label;
        image = GetComponent<Image>();
        rect = (RectTransform)transform;
        basePosition = rect.anchoredPosition;
        if (image != null) image.enabled = false;
    }

    void Update()
    {
        if (line == null || image == null) return;
        int total = line.textInfo != null ? line.textInfo.characterCount : 0;
        bool done = total > 0 && line.maxVisibleCharacters >= total;
        image.enabled = done;
        if (!done) return;
        float wave = Mathf.Abs(Mathf.Sin(Time.unscaledTime * Speed));
        image.color = new Color(1f, 1f, 1f, 0.55f + 0.45f * wave);
        rect.anchoredPosition = basePosition + new Vector2(0f, -Bob * wave);
    }
}
