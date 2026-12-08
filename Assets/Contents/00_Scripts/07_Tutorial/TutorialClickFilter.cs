using System;
using UnityEngine;

// 튜토리얼 클릭 막기 막에 붙여, 지금 눌러도 되는 자리(Passes가 true인 점)만 클릭이 막 아래로 지나가게 한다.
public class TutorialClickFilter : MonoBehaviour, ICanvasRaycastFilter
{
    public Func<Vector2, bool> Passes;

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) =>
        Passes == null || !Passes(screenPoint);
}
