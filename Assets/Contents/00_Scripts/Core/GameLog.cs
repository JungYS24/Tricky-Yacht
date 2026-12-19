using System.Diagnostics;
using UnityEngine;

/// <summary>
/// 일반 로그. 에디터·개발 빌드에서만 남고, 릴리스 빌드에서는 호출 자체(인자 계산 포함)가 컴파일에서 빠진다.
/// 경고·에러는 Player.log 버그 리포트용으로 Debug.LogWarning / Debug.LogError를 그대로 쓴다.
/// </summary>
public static class GameLog
{
    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    public static void Log(object message, Object context = null)
    {
        if (context != null) UnityEngine.Debug.Log(message, context);
        else UnityEngine.Debug.Log(message);
    }
}
