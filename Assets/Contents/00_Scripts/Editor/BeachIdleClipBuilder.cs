using UnityEditor;

// 해변 몬스터의 256 IDLE 시트(4열×2행 = 8프레임)로 IDLE 클립 키프레임을 다시 채운다.
// 클립 파일·GUID·바인딩은 그대로 두고 m_Sprite 키프레임만 바꾼다(실제 작업은 NpcIdleClipBuilder.Rebuild).
// 프레임 간격을 바꾸려면 아래 상수나 Targets 의 간격을 고친 뒤 메뉴(Tools/Sprites/해변 몬스터 IDLE 클립 다시 만들기)를 실행한다.
public static class BeachIdleClipBuilder
{
    public const float DefaultFrameInterval = 0.15f; // 모래성 소라게
    public const float SlowFrameInterval = 0.2f;     // 진주 조개

    const string Dir = "Assets/Contents/02_Sprites/01_Characters/10_Beach/";

    public static readonly NpcIdleClipBuilder.Target[] Targets =
    {
        new NpcIdleClipBuilder.Target(Dir + "Sandcastle_Crab/Sandcastle_Crab.png", Dir + "Sandcastle_Crab/Sandcastle_Crab.anim", DefaultFrameInterval), // 모래성 소라게
        new NpcIdleClipBuilder.Target(Dir + "Pearl_Mimic/Pearl_Mimic.png", Dir + "Pearl_Mimic/Pearl_Mimic.anim", SlowFrameInterval),                   // 진주 조개
    };

    [MenuItem("Tools/Sprites/해변 몬스터 IDLE 클립 다시 만들기")]
    public static void RebuildAll()
    {
        foreach (NpcIdleClipBuilder.Target t in Targets) NpcIdleClipBuilder.Rebuild(t);
        AssetDatabase.SaveAssets();
    }
}
