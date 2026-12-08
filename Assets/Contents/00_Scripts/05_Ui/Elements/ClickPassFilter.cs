using System;
using UnityEngine;

// 클릭을 막는 판(어둠·투명 막)에 붙여, Passes가 true인 자리의 클릭만 막 아래로 지나가게 한다.
// 튜토리얼 클릭 막기(지금 할 행동 자리), 덱 패널 어둠(덱 버튼 자리)에서 쓴다.
public class ClickPassFilter : MonoBehaviour, ICanvasRaycastFilter
{
    public Func<Vector2, bool> Passes;

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) =>
        Passes == null || !Passes(screenPoint);
}
