using UnityEngine;

public class SaveDataManager : MonoBehaviour
{
    public void ResetAllSaveData()
    {
        // 진행 데이터(파일)와 설정값(PlayerPrefs)을 모두 지운다.
        SaveStore.DeleteAll();
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();

        GameLog.Log("모든 세이브 데이터(상점 피규어 박제, 설정 등)가 초기화되었습니다.");
    }
}