using UnityEngine;
#if STEAM_BUILD && !DISABLESTEAMWORKS
using Steamworks;
#endif

/// <summary>
/// Steam API 초기화·콜백·종료를 맡는다. 씬 수정 없이 첫 씬 로드 전에 DontDestroyOnLoad 오브젝트로 생성된다.
/// STEAM_BUILD 정의 기호가 없으면 아무것도 하지 않는다(에디터·STOVE 빌드 호환).
/// Init 실패 시 LogError만 남기고 Steam 없이 게임을 계속한다.
/// </summary>
public sealed class SteamBootstrap : MonoBehaviour
{
    /// <summary>Steam App ID. 바꿀 곳은 여기 한 곳(프로젝트 루트 steam_appid.txt도 같은 값).</summary>
    public const uint AppId = 5522460;

    /// <summary>SteamAPI.Init()에 성공했으면 true.</summary>
    public static bool Initialized { get; private set; }

#if STEAM_BUILD && !DISABLESTEAMWORKS
    static SteamBootstrap s_instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        if (s_instance != null) return;

        var go = new GameObject("[SteamBootstrap]");
        DontDestroyOnLoad(go);
        s_instance = go.AddComponent<SteamBootstrap>();
    }

    void Awake()
    {
        if (!Packsize.Test())
            Debug.LogError("[Steam] Packsize 검사 실패: 플랫폼에 맞지 않는 Steamworks.NET 빌드입니다.");
        if (!DllCheck.Test())
            Debug.LogError("[Steam] DllCheck 실패: steam_api64.dll 버전이 맞지 않을 수 있습니다.");

#if !UNITY_EDITOR
        try
        {
            // Steam 밖에서 exe를 직접 실행하면 Steam을 통해 다시 띄우고 이 프로세스는 종료한다.
            if (SteamAPI.RestartAppIfNecessary(new AppId_t(AppId)))
            {
                Application.Quit();
                return;
            }
        }
        catch (System.DllNotFoundException e)
        {
            Debug.LogError("[Steam] steam_api64.dll을 찾지 못했습니다. Steam 없이 계속합니다.\n" + e);
            return;
        }
#endif

        try
        {
            Initialized = SteamAPI.Init();
        }
        catch (System.DllNotFoundException e)
        {
            Initialized = false;
            Debug.LogError("[Steam] steam_api64.dll을 찾지 못했습니다. Steam 없이 계속합니다.\n" + e);
            return;
        }

        if (!Initialized)
            Debug.LogError("[Steam] SteamAPI.Init() 실패. Steam 클라이언트가 실행 중인지 확인하세요. Steam 없이 계속합니다.");
    }

    void Update()
    {
        if (Initialized)
            SteamAPI.RunCallbacks();
    }

    void OnApplicationQuit()
    {
        if (!Initialized) return;
        SteamAPI.Shutdown();
        Initialized = false;
    }
#endif
}
