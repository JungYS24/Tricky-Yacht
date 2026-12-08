using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// 디버프 연출(DebuffFeedback의 일부): 스낵 '가니쉬'의 디버프 주사위 정화.
// 가니쉬 칸에서 초록 빛줄기가 나와 대상 디버프 주사위로 곡선을 그리며 날아가고(장난의 저주 안개와 같은 부품, 색만 초록),
// 닿기 직전 초록 실루엣이 주사위를 덮었다가, 닿는 순간 디버프 연기가 빠져나가며(가짜 주사위 소멸과 같은 연기) 새 주사위로 바뀐다.
// 가니쉬 칸 자체는 SnackUseController.BeginDisappear(기존 스낵 소멸 연출)로 같은 순간 사라진다.
// 실제로 바꾸는 일은 swap이 한다(닿는 순간 한 번, 연출이 끊겨도 반드시 한 번). 기본 속도 기준 약 0.85초, 화면을 눌러도 건너뛰지 않는다.
// 공용 부품(Layer, NewSequence, CreateSilhouette, InsertCurseWisp, Smoke, Sparks, DieLocal, UiToLocal, WorldToLocal)은 DebuffFeedback.cs·DevilCurse.cs에 있다.
public static partial class DebuffFeedback
{
    static readonly Color PurifyCore = new Color(0.62f, 1f, 0.55f);   // 빛줄기 핵: 밝은 허브 초록
    static readonly Color PurifyTrail = new Color(0.18f, 0.55f, 0.3f); // 빛줄기 꼬리: 짙은 초록
    static readonly Color PurifyCover = new Color(0.78f, 1f, 0.74f);  // 주사위를 덮는 실루엣

    // origin: 가니쉬 스낵 칸(없으면 화면 아래쪽에서 출발). delay: 여러 개를 정화할 때 차례로 띄우는 시간차.
    public static void PlayGarnishPurify(Transform origin, Dice die, float delay, Action swap)
    {
        bool swapped = false;
        void Swap()
        {
            if (swapped) return;
            swapped = true;
            swap?.Invoke();
        }

        SpriteRenderer dieBody = die != null ? die.GetComponent<SpriteRenderer>() : null;
        if (dieBody == null || Layer == null)
        {
            Swap();
            return;
        }

        var p = Profile;
        RectTransform stage = NewContainer("Garnish Purify", Layer);
        Sequence seq = NewSequence(stage.gameObject);

        const float travel = 0.45f;
        float launch = delay;
        float arrive = launch + travel;

        // 빛줄기: 스낵 칸에서 나와 위로 휘었다가 주사위에 스며든다.
        Vector2 from = UiToLocal(origin, new Vector2(0.5f, 0.12f));
        Vector2 to = DieLocal(die);
        Vector2 control = (from + to) * 0.5f + Vector2.up * 140f;
        InsertCurseWisp(seq, stage, from, control, to, launch, travel, PurifyCore, PurifyTrail);

        // 주사위: 초록 실루엣이 덮고 → 닿는 순간 디버프 연기가 빠져나가며 새 주사위로 바뀌고 → 실루엣이 걷힌다.
        Bounds b = dieBody.bounds;
        Vector2 min = WorldToLocal(b.min), max = WorldToLocal(b.max);
        Vector2 size = new Vector2(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y));
        Image cover = CreateSilhouette("Purify Cover", dieBody.sprite, size, stage, PurifyCover);
        cover.rectTransform.anchoredPosition = to;
        seq.Insert(arrive - 0.12f, cover.DOFade(0.95f, 0.12f));
        seq.InsertCallback(arrive, () =>
        {
            if (p != null) Smoke(to, p.vanishSmoke, 0f, 3, 52f); // 디버프가 빠져나가는 연기(가짜 주사위 소멸과 같은 색)
            Swap();
            if (cover != null && dieBody != null) cover.sprite = dieBody.sprite;
            Sparks(to, PurifyCore, 10, size.x * 0.9f);
            CameraShake.Instance?.ShakePixels(1f, 0.15f);
        });
        seq.Insert(arrive + 0.04f, cover.rectTransform.DOPunchScale(Vector3.one * 0.18f, 0.25f, 1, 0.5f));
        seq.Insert(arrive + 0.05f, cover.DOFade(0f, 0.3f));
        seq.InsertCallback(arrive + 0.4f, () => { });
        seq.OnKill(() =>
        {
            Swap(); // 연출이 끊겨도 주사위는 바꾼다
            if (stage != null) UnityEngine.Object.Destroy(stage.gameObject);
        });
    }

    // 정화 연출 전체 길이(입력 잠금 해제 시점 계산용, 실제 시간). count개를 PurifyStagger 간격으로 띄운다.
    // 시퀀스는 프로필의 연출 속도(DurationScale)로 늘어나므로 같은 배율을 곱한다.
    public const float PurifyStagger = 0.15f;
    public static float GarnishPurifyDuration(int count) => (Mathf.Max(0, count - 1) * PurifyStagger + 0.45f + 0.4f) * DurationScale;
}
