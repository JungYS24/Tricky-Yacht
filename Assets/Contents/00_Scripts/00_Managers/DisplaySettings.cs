using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 화면 모드(전체 화면 창 ↔ 창 모드)와 창 해상도. 설정값이라 PlayerPrefs에 저장한다(진행 데이터 아님).
///  - 시작 시 저장값을 적용한다(저장값이 없으면 PlayerSettings 기본값 그대로).
///  - Alt+Enter 등으로 모드가 바뀌면 저장값도 따라 바꾼다.
/// 에디터 Game 뷰에서는 적용하지 않는다(값 저장·UI 동작만).
/// </summary>
public static class DisplaySettings
{
    public const string ModeKey = "Opt_FullScreenMode";
    public const string WidthKey = "Opt_ResW";
    public const string HeightKey = "Opt_ResH";

    static readonly Vector2Int[] Candidates =
    {
        new Vector2Int(1280, 720),
        new Vector2Int(1600, 900),
        new Vector2Int(1920, 1080),
        new Vector2Int(2560, 1440),
    };

    /// <summary>모드나 해상도가 바뀌면 부른다(설정 팝업 글자 갱신용).</summary>
    public static event Action Changed;

    static FullScreenMode s_lastMode;

    public static bool IsFullScreen => CurrentMode != FullScreenMode.Windowed;

    // 저장값 우선(SetResolution은 다음 프레임에 반영되므로 Screen 값은 한 프레임 늦다). 저장값이 없으면 지금 화면 모드.
    static FullScreenMode CurrentMode
    {
        get
        {
            if (PlayerPrefs.HasKey(ModeKey)) return (FullScreenMode)PlayerPrefs.GetInt(ModeKey);
#if UNITY_EDITOR
            return FullScreenMode.FullScreenWindow;
#else
            return Screen.fullScreenMode;
#endif
        }
    }

    /// <summary>창 모드에서 쓰는 해상도(저장값, 없으면 지금 창 크기).</summary>
    public static Vector2Int WindowSize
    {
        get
        {
            int w = PlayerPrefs.GetInt(WidthKey, 0);
            int h = PlayerPrefs.GetInt(HeightKey, 0);
            if (w > 0 && h > 0) return new Vector2Int(w, h);
            List<Vector2Int> options = GetResolutionOptions();
            Vector2Int fallback = options[options.Count - 1];
#if UNITY_EDITOR
            return fallback;
#else
            return IsFullScreen ? fallback : new Vector2Int(Screen.width, Screen.height);
#endif
        }
    }

    /// <summary>모니터보다 작은 후보만. 하나도 없으면 가장 작은 후보 하나.</summary>
    public static List<Vector2Int> GetResolutionOptions()
    {
        int mw = Display.main != null && Display.main.systemWidth > 0 ? Display.main.systemWidth : Screen.currentResolution.width;
        int mh = Display.main != null && Display.main.systemHeight > 0 ? Display.main.systemHeight : Screen.currentResolution.height;

        var list = new List<Vector2Int>();
        foreach (Vector2Int c in Candidates)
            if (c.x < mw && c.y < mh) list.Add(c);
        if (list.Count == 0) list.Add(Candidates[0]);
        return list;
    }

    public static void ToggleMode()
    {
        FullScreenMode next = IsFullScreen ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
        PlayerPrefs.SetInt(ModeKey, (int)next);
        PlayerPrefs.Save();
        Apply();
    }

    /// <summary>창 모드에서 다음 해상도로. 전체 화면이면 아무것도 안 한다.</summary>
    public static void CycleResolution()
    {
        if (IsFullScreen) return;
        List<Vector2Int> options = GetResolutionOptions();
        Vector2Int cur = WindowSize;
        int index = options.FindIndex(o => o == cur);
        Vector2Int next = options[(index + 1) % options.Count]; // 목록에 없으면(-1) 첫 항목
        PlayerPrefs.SetInt(WidthKey, next.x);
        PlayerPrefs.SetInt(HeightKey, next.y);
        PlayerPrefs.Save();
        Apply();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        Changed = null;
        if (PlayerPrefs.HasKey(ModeKey)) Apply();

        var go = new GameObject("[DisplaySettings]");
        go.hideFlags = HideFlags.HideInHierarchy;
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<Watcher>();
    }

    static void Apply()
    {
#if !UNITY_EDITOR
        if (PlayerPrefs.GetInt(ModeKey, (int)FullScreenMode.FullScreenWindow) == (int)FullScreenMode.Windowed)
        {
            Vector2Int size = WindowSize;
            Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
        }
        else
        {
            Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }
#endif
        Changed?.Invoke();
    }

    // Alt+Enter처럼 Unity가 직접 모드를 바꾼 경우를 저장값에 반영한다.
    sealed class Watcher : MonoBehaviour
    {
        void Start() => s_lastMode = Screen.fullScreenMode;

        void Update()
        {
#if !UNITY_EDITOR
            FullScreenMode mode = Screen.fullScreenMode;
            if (mode == s_lastMode) return;
            s_lastMode = mode;

            bool windowed = mode == FullScreenMode.Windowed;
            int saved = PlayerPrefs.GetInt(ModeKey, (int)FullScreenMode.FullScreenWindow);
            if (windowed != (saved == (int)FullScreenMode.Windowed))
            {
                PlayerPrefs.SetInt(ModeKey, (int)(windowed ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow));
                PlayerPrefs.Save();
            }
            Changed?.Invoke();
#endif
        }
    }
}
