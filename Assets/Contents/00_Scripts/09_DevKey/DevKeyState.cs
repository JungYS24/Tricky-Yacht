using UnityEngine;

// 개발자 키(madhatter) 보스전 입장 모드가 켜져 있는지. 켜져 있는 동안은
//  - 캐릭터·피규어(도감)를 모두 해금된 것처럼 보이게 한다(런타임 오버라이드, 프로필 세이브에는 쓰지 않음).
//  - 해금 조건·도감 발견 기록을 쓰지 않는다(개발자 런은 기록에서 제외).
// ENABLE_DEV_KEY가 없거나 정식(릴리스) 빌드면 IsActive가 항상 false라 아무 일도 하지 않는다(에디터·개발 빌드에서만 동작).
public static class DevKeyState
{
#if ENABLE_DEV_KEY && (UNITY_EDITOR || DEVELOPMENT_BUILD)
    // 모드 플래그. 프로필(해금·도감) 키와 별개이고, 해제하면 지운다.
    const string ActiveKey = "TrickYacht_DevKey_Active";

    static bool? cached;

    public static bool IsActive
    {
        get
        {
            if (cached == null) cached = PlayerPrefs.GetInt(ActiveKey, 0) == 1;
            return cached.Value;
        }
    }

    public static void Activate()
    {
        cached = true;
        PlayerPrefs.SetInt(ActiveKey, 1);
        PlayerPrefs.Save();
        GameLog.Log("[DevKey] 보스전 입장 모드 적용");
    }

    public static void Deactivate()
    {
        cached = false;
        PlayerPrefs.DeleteKey(ActiveKey);
        PlayerPrefs.Save();
        GameLog.Log("[DevKey] 보스전 입장 모드 해제");
    }
#else
    public static bool IsActive => false;
#endif
}
