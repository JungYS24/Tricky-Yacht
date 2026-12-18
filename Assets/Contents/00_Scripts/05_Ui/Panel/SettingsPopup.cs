using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

// 설정 팝업(전투 화면의 SettingsPanel 모양). 전투·로비·캐릭터 선택이 같은 모양을 쓴다(로비·캐릭터 선택은 SettingsPopup 프리팹).
//  - 항상 다른 UI(조우 대화창, 보스 대사 입력 막, 연출 층 30000)보다 위에 그린다. 화면을 어둡게 하는 연출(CanvasGroup)도 받지 않는다.
//  - 크레딧 버튼: 예전 크레딧 팝업 대신 엔딩과 같은 크레딧을 화면 위로 올린다(EndingCreditsRoll.PlayForViewer).
//  - 언어 버튼: 장면의 언어 팝업을 이 팝업 위에 연다. 장면에 언어 팝업이 없으면 버튼을 숨긴다.
//  - 화면 버튼(전체 화면 ↔ 창 모드, 창 해상도): 크레딧 줄을 복제해 그 아래 줄에 런타임으로 만든다(씬·프리팹 수정 없음). 값은 DisplaySettings.
//  - standalone(로비·캐릭터 선택): 열기·닫기·쿠폰·메인 버튼을 이 컴포넌트가 처리한다.
//    전투 화면은 UIManager가 열기·닫기·쿠폰을, DiceManager가 메인으로 버튼을 맡으므로 standalone을 끈다.
[DisallowMultipleComponent]
public class SettingsPopup : MonoBehaviour
{
    public enum Context { Battle, Lobby, CharacterSelect }

    public const int SortingOrder = 31000;       // 연출 층(30000) 위, 엔딩 크레딧(32700) 아래
    public const int ButtonSortingOrder = 30900; // 설정 버튼(SettingsButtonOnTop)

    public Context context = Context.Battle;
    public bool standalone;

    [Header("버튼 (비우면 이름으로 찾는다)")]
    public Button resumeButton;
    public Button mainButton;
    public Button restartButton;
    public Button creditButton;
    public Button languageButton;
    public Button couponButton;
    public CouponPopup couponPopup;

    // 런타임에 만든 화면 버튼
    Button displayModeButton;
    Button resolutionButton;
    TMP_Text displayModeLabel;
    TMP_Text resolutionLabel;

    // D5: 등록된 일반 쿠폰이 없어(CouponService) 릴리스 빌드에서는 쿠폰 버튼을 숨긴다. 쿠폰을 쓰게 되면 true.
    // 개발자 키가 켜진 에디터·개발 빌드에서는 항상 보인다.
    public static readonly bool ShowCouponInRelease = false;

    LanguageSelectPanel languagePanel;
    bool wired;

    void Awake()
    {
        Wire();
    }

    void OnEnable()
    {
        Wire();
        RaiseAbove(gameObject, SortingOrder);
        if (languageButton != null) languageButton.gameObject.SetActive(FindLanguagePanel() != null);
        DisplaySettings.Changed += RefreshDisplayLabels;
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        RefreshDisplayLabels();
    }

    void Wire()
    {
        if (wired) return;
        wired = true;
        resumeButton = resumeButton != null ? resumeButton : FindButton("Resume");
        mainButton = mainButton != null ? mainButton : FindButton("Main");
        restartButton = restartButton != null ? restartButton : FindButton("Restart");
        creditButton = creditButton != null ? creditButton : FindButton("Credit");
        languageButton = languageButton != null ? languageButton : FindButton("Language");
        couponButton = couponButton != null ? couponButton : FindButton("Coupon");
        if (couponPopup == null) couponPopup = GetComponentInChildren<CouponPopup>(true);
#if !(ENABLE_DEV_KEY && (UNITY_EDITOR || DEVELOPMENT_BUILD))
        if (!ShowCouponInRelease && couponButton != null) couponButton.gameObject.SetActive(false);
#endif

        if (creditButton != null) creditButton.onClick.AddListener(EndingCreditsRoll.PlayForViewer);
        if (languageButton != null) languageButton.onClick.AddListener(OpenLanguage);
        BuildDisplayRow();

        if (!standalone) return;
        if (resumeButton != null) resumeButton.onClick.AddListener(Close);
        if (couponButton != null && couponPopup != null) couponButton.onClick.AddListener(couponPopup.Open);

        // 로비에서는 "메인으로"·"다시 시작"이 할 일이 없어 숨기고, 캐릭터 선택에서는 "메인으로"가 로비로 돌아간다.
        if (restartButton != null) restartButton.gameObject.SetActive(false);
        if (mainButton != null)
        {
            bool show = context == Context.CharacterSelect;
            mainButton.gameObject.SetActive(show);
            if (show) mainButton.onClick.AddListener(BackToLobby);
        }
        CollapseEmptyRow();
    }

    // "메인으로"·"다시 시작" 줄이 모두 숨겨지면 아래 줄(크레딧·언어·쿠폰)을 그 자리로 올리고 판을 그만큼 줄인다.
    void CollapseEmptyRow()
    {
        if (mainButton == null || creditButton == null) return;
        if (mainButton.gameObject.activeSelf || (restartButton != null && restartButton.gameObject.activeSelf)) return;
        var top = (RectTransform)mainButton.transform;
        var row = (RectTransform)creditButton.transform;
        float delta = top.anchoredPosition.y - row.anchoredPosition.y; // 위 줄과 아래 줄 사이(양수)
        if (delta <= 0f) return;
        foreach (Button b in new[] { creditButton, languageButton, couponButton, displayModeButton, resolutionButton })
            if (b != null) ((RectTransform)b.transform).anchoredPosition += new Vector2(0f, delta);
        // 버튼 묶음(GamePanel)과 판(SettingsDock)은 위쪽 기준이라 높이만 줄이면 아래가 올라온다.
        for (Transform t = row.parent; t != null && t != transform; t = t.parent)
        {
            var rect = (RectTransform)t;
            if (rect.anchorMin.y == rect.anchorMax.y && rect.pivot.y == 1f) rect.sizeDelta -= new Vector2(0f, delta);
        }
    }

    // ===== 열기·닫기 (standalone) =====

    public void Open()
    {
        if (EndingCreditsRoll.IsPlaying) return;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        UIManager.IsSettingsOpen = true; // 대사 글자 나오기 등을 멈춘다
    }

    public void Close()
    {
        if (couponPopup != null) couponPopup.Close();
        gameObject.SetActive(false);
        UIManager.IsSettingsOpen = false;
    }

    void BackToLobby()
    {
        Close();
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby");
    }

    void OnDisable()
    {
        DisplaySettings.Changed -= RefreshDisplayLabels;
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        if (standalone) UIManager.IsSettingsOpen = false;
    }

    // ===== 화면 (전체 화면 ↔ 창 모드, 창 해상도) =====

    // 크레딧 줄(크레딧·언어·쿠폰) 아래에 같은 간격으로 한 줄을 더 만들고, 판을 그만큼 늘린다.
    // 버튼 너비는 크레딧 줄 전체 너비를 둘로 나눈다(위의 메인·재시작 줄과 같은 모양).
    void BuildDisplayRow()
    {
        if (creditButton == null || displayModeButton != null) return;
        var credit = (RectTransform)creditButton.transform;

        float rowStep = 88f;
        if (mainButton != null)
        {
            float d = ((RectTransform)mainButton.transform).anchoredPosition.y - credit.anchoredPosition.y;
            if (d > 0f) rowStep = d;
        }

        float left = credit.anchoredPosition.x;
        float right = left + credit.sizeDelta.x;
        foreach (Button b in new[] { languageButton, couponButton })
        {
            if (b == null || b.transform.parent != credit.parent) continue;
            var r = (RectTransform)b.transform;
            right = Mathf.Max(right, r.anchoredPosition.x + r.sizeDelta.x);
        }
        const float gap = 16f;
        float width = (right - left - gap) * 0.5f;
        float y = credit.anchoredPosition.y - rowStep;

        displayModeButton = CloneRowButton(creditButton, "DisplayMode", new Vector2(left, y), width, out displayModeLabel);
        resolutionButton = CloneRowButton(creditButton, "Resolution", new Vector2(left + width + gap, y), width, out resolutionLabel);
        displayModeButton.onClick.AddListener(DisplaySettings.ToggleMode);
        resolutionButton.onClick.AddListener(DisplaySettings.CycleResolution);

        // 버튼 묶음(GamePanel)과 판(SettingsDock)은 위쪽 기준이라 높이만 늘리면 아래로 자란다(CollapseEmptyRow의 반대).
        for (Transform t = credit.parent; t != null && t != transform; t = t.parent)
        {
            var rect = (RectTransform)t;
            if (rect.anchorMin.y == rect.anchorMax.y && rect.pivot.y == 1f) rect.sizeDelta += new Vector2(0f, rowStep);
        }
    }

    static Button CloneRowButton(Button template, string name, Vector2 position, float width, out TMP_Text label)
    {
        GameObject go = Instantiate(template.gameObject, template.transform.parent);
        go.name = name;
        go.SetActive(true);

        // 복제된 번역 연결(크레딧 글자)은 끊고, 글자는 RefreshDisplayLabels에서 직접 넣는다.
        foreach (LocalizeStringEvent localizer in go.GetComponentsInChildren<LocalizeStringEvent>(true))
        {
            localizer.enabled = false;
            Destroy(localizer);
        }

        var rect = (RectTransform)go.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);

        Button button = go.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent(); // 크레딧 버튼에 걸린 장면 연결을 가져오지 않는다.
        label = go.GetComponentInChildren<TMP_Text>(true);
        return button;
    }

    void OnLocaleChanged(UnityEngine.Localization.Locale _) => RefreshDisplayLabels();

    void RefreshDisplayLabels()
    {
        if (displayModeButton == null) return;

        bool fullScreen = DisplaySettings.IsFullScreen;
        string mode = fullScreen
            ? LocalizationManager.GetUi("UI_SETTINGS_FULLSCREEN", "전체 화면")
            : LocalizationManager.GetUi("UI_SETTINGS_WINDOWED", "창 모드");
        if (displayModeLabel != null)
            displayModeLabel.text = LocalizationManager.GetUi("UI_SETTINGS_DISPLAYMODE", "화면: {0}", mode);

        // 해상도는 창 모드에서만 바꿀 수 있다.
        Vector2Int size = DisplaySettings.WindowSize;
        resolutionButton.interactable = !fullScreen;
        if (resolutionLabel != null)
        {
            resolutionLabel.text = LocalizationManager.GetUi("UI_SETTINGS_RESOLUTION", "해상도: {0}", $"{size.x}x{size.y}");
            resolutionLabel.alpha = fullScreen ? 0.5f : 1f;
        }
    }

    // ===== 언어 =====

    LanguageSelectPanel FindLanguagePanel()
    {
        if (languagePanel == null) languagePanel = FindFirstObjectByType<LanguageSelectPanel>(FindObjectsInactive.Include);
        return languagePanel;
    }

    void OpenLanguage()
    {
        LanguageSelectPanel panel = FindLanguagePanel();
        if (panel == null) return;
        // 전투 화면은 언어 버튼에 장면 연결(LanguageSelectPanel.Open)이 이미 있다. 두 번 열지 않는다.
        if (!panel.gameObject.activeSelf) panel.Open();
        RaiseAbove(panel.gameObject, SortingOrder + 10);
    }

    // ===== 도우미 =====

    // 자기 캔버스로 정렬 순서를 올리고, 부모 캔버스를 어둡게 하는 연출(CanvasGroup)을 받지 않게 한다.
    public static void RaiseAbove(GameObject target, int order)
    {
        if (target == null) return;
        Canvas canvas = target.GetComponent<Canvas>();
        if (canvas == null) canvas = target.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = order;
        if (target.GetComponent<GraphicRaycaster>() == null) target.AddComponent<GraphicRaycaster>();
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        if (group == null) group = target.AddComponent<CanvasGroup>();
        group.ignoreParentGroups = true;
    }

    Button FindButton(string childName)
    {
        foreach (Button button in GetComponentsInChildren<Button>(true))
            if (button.name == childName && button.GetComponentInParent<CouponPopup>(true) == null) return button;
        return null;
    }
}
