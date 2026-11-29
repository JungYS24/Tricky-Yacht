using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UiHoverIdleJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] float hoverScale = 1.1f;
    [SerializeField] float hoverDuration = 0.12f;
    [SerializeField] float shakeAmount = 0.7f;
    [SerializeField] float worldShakeAmount = 0.015f;

    RectTransform rect;
    Vector3 baseScale;
    Vector2 idleAnchoredPos;
    Vector3 idleLocalPos;
    Tween hoverTween;
    Tween shakeTween;
    float noiseSeedX;
    float noiseSeedY;
    float noiseSpeed;
    bool cached;

    // 흔들림 폭(월드 단위). UI 캔버스처럼 단위 크기가 다른 곳에서 게임 주사위와 같은 화면 폭으로 맞출 때 쓴다.
    public float WorldShakeAmount
    {
        get => worldShakeAmount;
        set => worldShakeAmount = value;
    }

    // 켜면 꺼질 때 흔들기 전 위치로 되돌린다. 다시 켜질 때 흔들린 위치를 기준으로 삼아 조금씩 밀리는 것을 막는다.
    public bool RestoreOnDisable { get; set; }

    void Awake()
    {
        rect = GetComponent<RectTransform>();
        CacheRestPose();

        var graphic = GetComponent<Graphic>();
        if (graphic != null)
            graphic.raycastTarget = true;
    }

    void OnEnable()
    {
        if (cached)
            CacheRestPose();
        PlayIdleShake();
    }

    void OnDisable()
    {
        KillTweens();
        transform.localScale = baseScale;
        if (RestoreOnDisable && cached)
        {
            if (rect != null)
                rect.anchoredPosition = idleAnchoredPos;
            else
                transform.localPosition = idleLocalPos;
        }
    }

    void CacheRestPose()
    {
        baseScale = transform.localScale;
        if (rect != null)
            idleAnchoredPos = rect.anchoredPosition;
        else
            idleLocalPos = transform.localPosition;
        cached = true;
    }

    void PlayIdleShake()
    {
        shakeTween?.Kill();
        if (worldShakeAmount == 0f) return;

        noiseSeedX = Random.Range(0f, 64f);
        noiseSeedY = Random.Range(0f, 64f);
        noiseSpeed = Random.Range(0.22f, 0.4f);

        shakeTween = DOVirtual.Float(0f, 1f, 8f, _ => ApplyIdleOffset())
            .SetEase(Ease.Linear)
            .SetLoops(-1)
            .SetLink(gameObject);
    }

    void ApplyIdleOffset()
    {
        float t = Time.unscaledTime * noiseSpeed;
        float x = (Mathf.PerlinNoise(noiseSeedX + t, noiseSeedY) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(noiseSeedX, noiseSeedY + t * 1.17f) - 0.5f) * 2f;
        x += (Mathf.PerlinNoise(noiseSeedX + t * 1.83f, noiseSeedY + 17f) - 0.5f) * 0.45f;
        y += (Mathf.PerlinNoise(noiseSeedX + 23f, noiseSeedY + t * 1.61f) - 0.5f) * 0.45f;

        Vector3 worldDelta = new Vector3(x, y, 0f) * worldShakeAmount;
        Vector3 parentDelta = transform.parent != null
            ? transform.parent.InverseTransformVector(worldDelta)
            : worldDelta;

        if (rect != null)
        {
            rect.anchoredPosition = idleAnchoredPos + (Vector2)parentDelta;
            return;
        }

        transform.localPosition = idleLocalPos + parentDelta;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hoverTween?.Kill();
        hoverTween = transform
            .DOScale(baseScale * hoverScale, hoverDuration)
            .SetEase(Ease.OutQuad)
            .SetLink(gameObject);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hoverTween?.Kill();
        hoverTween = transform
            .DOScale(baseScale, hoverDuration)
            .SetEase(Ease.OutQuad)
            .SetLink(gameObject);
    }

    void KillTweens()
    {
        hoverTween?.Kill();
        shakeTween?.Kill();
        hoverTween = null;
        shakeTween = null;
    }
}
