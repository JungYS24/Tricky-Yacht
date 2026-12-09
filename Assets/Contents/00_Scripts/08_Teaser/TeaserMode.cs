using UnityEngine;

// 홍보 티저 녹화 씬(TeaserScene) 전용 플래그.
// 켜져 있는 동안에는 게임 흐름(DiceManager.Start)을 타지 않고, 세이브·도감·해금·튜토리얼 기록을 저장하거나 지우지 않는다.
// TeaserDirector 가 Awake 에서 켜고 OnDestroy 에서 끈다. 다른 씬에서는 항상 꺼져 있다.
public static class TeaserMode
{
    public static bool Active { get; private set; }

    // 티저 동안 강제로 쓸 언어(ko/en/ja/zh-Hans). 저장된 언어 설정은 바꾸지 않는다.
    public static string LocaleOverride { get; set; }

    public static void Begin() => Active = true;
    public static void End()
    {
        Active = false;
        LocaleOverride = null;
    }

    // 도메인 리로드를 끈 에디터에서 Play 를 멈췄다 다시 켜도 값이 남지 않게 한다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        Active = false;
        LocaleOverride = null;
    }
}
