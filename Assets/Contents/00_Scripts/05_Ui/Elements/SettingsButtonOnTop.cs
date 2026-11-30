using UnityEngine;

// 설정(톱니) 버튼을 조우 대화창·보스 대사 입력 막 같은 화면 전체 UI보다 위에 두어, 대사를 넘기는 중에도 누를 수 있게 한다.
// 화면을 어둡게 하는 연출(부모 CanvasGroup)도 받지 않는다. 엔딩 크레딧이 올라가는 동안에는 크레딧 판이 위에서 가린다.
[DisallowMultipleComponent]
public class SettingsButtonOnTop : MonoBehaviour
{
    void OnEnable()
    {
        SettingsPopup.RaiseAbove(gameObject, SettingsPopup.ButtonSortingOrder);
    }
}
