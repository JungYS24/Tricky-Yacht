#if ENABLE_DEV_KEY && (UNITY_EDITOR || DEVELOPMENT_BUILD)
using System.Text.RegularExpressions;
using UnityEngine;

// 개발자 키 쿠폰 처리. 일반 쿠폰 처리 전에 CouponService.TryRedeem에서 부른다.
//  "madhatter"     : 기존 이어하기 세이브 백업 → 모드 적용 → 보스 직전 개발자 런 세이브 생성
//  "madhatter off" : 모드 해제 → 개발자 런 세이브 삭제 → 백업 복원
// 런이 끝나면(승리·패배로 세이브가 지워질 때) GameSaveManager.DeleteSave가 EndRun을 불러 같은 해제를 한다.
// 안내 문구는 토스트(ToastPopupController)와 쿠폰 창 메시지에 함께 띄운다.
public static class DevKeyService
{
    const string Code = "madhatter";
    const string OffCode = "madhatter off";
    const string SaveKey = "TrickYacht_Save";
    const string BackupKey = "TrickYacht_Save_DevBackup";

    // 개발자 키 문자열이면 처리하고 true. 아니면 false(기존 쿠폰 흐름 그대로).
    public static bool TryHandle(string rawCode, out string message)
    {
        message = null;
        string code = Normalize(rawCode);
        if (code == Code)
        {
            Apply();
            message = LocalizationManager.GetSys("SYS_DEVKEY_APPLIED", "보스전 입장 모드가 적용되었습니다");
            ToastPopupController.Instance?.ShowToast(message);
            return true;
        }
        if (code == OffCode)
        {
            bool wasActive = DevKeyState.IsActive;
            EndRun();
            message = wasActive
                ? LocalizationManager.GetSys("SYS_DEVKEY_RELEASED", "보스전 입장 모드가 해제되었습니다")
                : LocalizationManager.GetSys("SYS_DEVKEY_NOT_ACTIVE", "보스전 입장 모드가 켜져 있지 않습니다");
            ToastPopupController.Instance?.ShowToast(message);
            return true;
        }
        return false;
    }

    // 앞뒤 공백 제거, 대소문자 무시, 가운데 공백은 하나로.
    static string Normalize(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        return Regex.Replace(raw.Trim(), @"\s+", " ").ToLowerInvariant();
    }

    public static void Apply()
    {
        DevBossPreset preset = Resources.Load<DevBossPreset>(DevBossPreset.ResourcePath);
        if (preset == null)
        {
            Debug.LogError("[DevKey] Resources/DevBossPreset 에셋이 없습니다.");
            return;
        }

        // 이미 켜져 있으면 백업은 처음 것을 유지하고 런만 다시 만든다(두 번 적용해도 같은 결과).
        if (!DevKeyState.IsActive) BackupContinueSave();

        DevKeyState.Activate();
        string json = JsonUtility.ToJson(DevRunBuilder.Build(preset));
        PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.Save();
        RefreshLobby();
    }

    // 모드 해제 + 개발자 런 세이브 삭제 + 백업 복원. 켜져 있지 않아도 남은 백업이 있으면 복원한다.
    public static void EndRun()
    {
        DevKeyState.Deactivate();
        if (IsDevRunSave(PlayerPrefs.GetString(SaveKey, string.Empty)) || PlayerPrefs.HasKey(BackupKey))
            PlayerPrefs.DeleteKey(SaveKey);
        if (PlayerPrefs.HasKey(BackupKey))
        {
            PlayerPrefs.SetString(SaveKey, PlayerPrefs.GetString(BackupKey));
            PlayerPrefs.DeleteKey(BackupKey);
            Debug.Log("[DevKey] 기존 이어하기 세이브를 복원했습니다.");
        }
        PlayerPrefs.Save();
        RefreshLobby();
    }

    static void BackupContinueSave()
    {
        PlayerPrefs.DeleteKey(BackupKey);
        string current = PlayerPrefs.GetString(SaveKey, string.Empty);
        // 개발자 런 세이브는 백업하지 않는다(정상 세이브만 지킨다).
        if (!string.IsNullOrEmpty(current) && !IsDevRunSave(current))
        {
            PlayerPrefs.SetString(BackupKey, current);
            Debug.Log("[DevKey] 기존 이어하기 세이브를 백업했습니다.");
        }
    }

    static bool IsDevRunSave(string json)
    {
        if (string.IsNullOrEmpty(json)) return false;
        try { return JsonUtility.FromJson<SaveData>(json)?.isDevRun == true; }
        catch { return false; }
    }

    static void RefreshLobby()
    {
        LobbyManager lobby = Object.FindFirstObjectByType<LobbyManager>();
        if (lobby != null) lobby.RefreshContinueButton();
    }
}
#endif
