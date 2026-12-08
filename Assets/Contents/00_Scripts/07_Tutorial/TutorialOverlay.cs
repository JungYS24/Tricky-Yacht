using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 튜토리얼 모드에서만 MainScene_Map에 런타임으로 생성하는 안내 오버레이(임시·최소 구현).
// 말풍선과 강조 테두리로 안내한다. 행동 단계는 해당 행동이 일어나면 넘어가고,
// 순서를 틀려도 막히지 않도록 뒤 단계의 행동이 먼저 일어나면 그 단계로 건너뛴다.
// 행동 단계(여정 굴리기·전투 칸 이동·굴리기·킵·끝내기·전리품)는 다음을 누르면 말풍선이 내려가고,
// 눌러야 할 곳의 강조 테두리가 또렷하게 깜빡인다. 행동을 하면(결과가 끝난 뒤) 다음 말풍선이 다시 올라온다.
// 말풍선이 떠 있는 동안에는 화면을 어둡게 하고(강조 대상 자리만 밝게 남기는 스포트라이트), 다음·건너뛰기와
// 그 단계에서 할 행동 자리(굴리기·전투 칸·주사위·끝내기·보상 카드 등)만 누를 수 있다. 다음을 누르지 않고 바로 행동해도 된다.
// 처음 들어오면 5초 동안 아무것도 누를 수 없고(키보드 포함) 지도만 보이다가, 데블 다이스가 서서히 나타난 뒤 대사가 시작된다.
// 대사는 조우자 대화처럼 한 글자씩 나오며 데블 다이스 목소리를 낸다(글자가 나오는 중에 다음을 누르면 그 줄을 한 번에 보여 준다).
// 첫 인사(Intro)와 마지막 인사(Outro)에서는 화면 가운데에 데블 다이스가 IDLE 애니메이션으로 서서히 나타났다가 서서히 사라진다.
public class TutorialOverlay : MonoBehaviour
{
    // Peppermint·Capture: 첫 공격 뒤 몬스터가 살아 있으면 한 번만, 페퍼민트를 눌러 보게 하고 박제·피규어를 알려 준다.
    enum Step { Intro, MapRoll, MapResult, GoToBattle, Roll, Keep, Reroll, Score, Finish, Peppermint, Capture, Loot, Outro }

    public RectTransform root;
    public RectTransform bubble;
    public TextMeshProUGUI bubbleText;
    public Image highlight;
    public Button nextButton;
    public TextMeshProUGUI nextLabel;
    public Button skipButton;
    public TextMeshProUGUI skipLabel;
    [Tooltip("첫 인사·마지막 인사 때 가운데에 띄울 데블 다이스 애니메이터(AC_DevilDice_P1, IDLE)")]
    public RuntimeAnimatorController devilAnimator;

    const float BubbleMargin = 40f;
    const float HighlightPad = 12f;
    const float TurnEndCheckDelay = 0.6f;

    // 말풍선을 보스 등장 대사창 모양으로 바꿀 때 쓰는 값(대사창 그림 1088×248 기준).
    const string SpeakerNameKey = "CNT_MON_DEVILDICE_NAME";
    const string SpeakerNameFallback = "데블 다이스";
    const float PanelTextLeft = 60f, PanelTextTop = 88f, PanelTextBottom = 40f; // 판 안쪽(위는 이름표 아래)
    const float PanelNextRight = 72f, PanelNextBottom = 40f;                     // 다음 버튼: 오른쪽 아래 모서리 장식 안쪽
    const float PanelNextGap = 16f;                                              // 글자와 다음 버튼 사이

    // 말풍선 숨기기·강조 깜빡임
    const float RollSettleMin = 0.3f;     // 굴리기를 누르고 이만큼 지나야 주사위가 멈췄는지 본다
    const float RollSettleMax = 3f;       // 멈춤 신호가 안 와도 이 시간이 지나면 킵 안내를 띄운다
    const float BoxFadeTime = 0.2f;       // 말풍선이 나타나고 사라지는 시간(보스 대사창과 같다)
    const float BoxSlide = 24f;           // 사라질 때 화면 가장자리 쪽으로 밀려나는 거리
    const float CalmBlinkSpeed = 3f;      // 말풍선이 떠 있을 때: 예전과 같은 은은한 깜빡임
    const float StrongBlinkSpeed = 6.5f;  // 말풍선을 내렸을 때: 약 1초에 한 번
    const float StrongAlphaMin = 0.15f;   // 말풍선을 내렸을 때: 거의 사라졌다가 다시 나타난다
    const float StrongScale = 0.06f;      // 말풍선을 내렸을 때: 테두리가 1.0~1.06배로 커졌다 작아진다
    const float DimAlpha = 0.5f;          // 말풍선이 떠 있을 때 화면을 어둡게 하는 정도(검정 50%)

    // 대사 한 글자씩 나오기·목소리(조우자 대화와 같은 빠르기·같은 데블 다이스 목소리)
    const float DialogueCharsPerSecond = 34f;
    const string VoiceProfileName = "Voice_DevilDice";

    // 가운데 데블 다이스(조우자 창과 같은 비율의 그림 칸, 말풍선 위쪽에 서도록 살짝 올림)
    static readonly Vector2 DevilSize = new Vector2(616f, 448f);
    const float DevilOffsetY = 90f;
    const float DevilFadeTime = 0.6f;     // 서서히 나타나고 사라지는 시간
    const float DevilRise = 30f;          // 나타날 때 아래에서 떠오르는 거리
    const float DevilScaleFrom = 0.94f;   // 나타날 때 이 크기에서 1배로 커진다

    // 오프닝: 들어오고 이만큼 입력을 막고 기다린 뒤 데블 다이스가 나타나고, 그다음 말풍선이 올라온다
    const float OpeningDelay = 5f;
    const float OpeningBubbleDelay = 0.6f;  // 데블 다이스가 나타나기 시작하고 말풍선이 올라올 때까지

    DiceManager dm;
    Step step;
    JourneyRollResult lastJourney;
    RectTransform target;
    bool waitingTurnEnd;
    float finishClickedAt;
    bool bound;

    bool boxHidden;            // 행동 단계에서 다음을 눌러 말풍선을 내린 상태
    bool waitingRollSettle;    // 굴리기를 눌렀고 주사위가 멈추기를 기다리는 중
    Step settleStep;           // 주사위가 멈추면 띄울 단계
    bool peppermintTaught;     // 페퍼민트 안내는 한 판에 한 번만
    float rollClickedAt;
    float boxShown;            // 말풍선이 보이는 정도(0 = 숨음, 1 = 보임). 오프닝 동안 숨어 있다가 올라온다
    bool boxAtTop;
    CanvasGroup bubbleGroup;
    readonly List<RectTransform> targets = new List<RectTransform>();
    readonly List<Rect> targetAreas = new List<Rect>();
    readonly List<Image> frames = new List<Image>(); // 강조 테두리들. 0번은 프리팹의 highlight, 대상이 여럿이면 복제해 쓴다
    readonly List<RectTransform> passTargets = new List<RectTransform>(); // 말풍선이 떠 있어도 바로 누를 수 있는 자리

    bool opening;              // 처음 들어와 데블 다이스·대사가 시작되기 전(입력을 막는다)
    float openingAt;
    EventSystem lockedEvents;  // 오프닝 동안 키보드 이동·확인을 꺼 둔 이벤트 시스템
    bool lockedNavigation;
    CanvasGroup skipGroup;
    float skipShown;

    // 어둠은 위·아래·왼쪽·오른쪽 네 장으로 깔아 강조 대상 자리만 구멍(스포트라이트)으로 남긴다.
    readonly Image[] dimPieces = new Image[4];

    Coroutine typingRoutine;
    NpcVoiceProfile voiceProfile;
    bool closing;              // 마지막 인사 뒤 말풍선과 데블 다이스가 사라지는 중

    RectTransform devilRect;
    CanvasGroup devilGroup;
    Image devilImage;
    SpriteRenderer devilMirror; // 애니메이션이 바꾸는 그림을 받아 Image에 옮겨 그린다(조우자 창과 같은 방식)
    float devilShown;           // 0 = 숨음, 1 = 보임
    Image clickBlocker;   // 말풍선이 떠 있는 동안 다음·건너뛰기 말고는 못 누르게 막는 투명한 막(구멍 자리도 막는다)
    bool hasHole;
    Rect hole;

    public static void Spawn(DiceManager diceManager)
    {
        var prefab = Resources.Load<TutorialOverlay>("Tutorial/TutorialOverlay");
        if (prefab == null)
        {
            Debug.LogWarning("[Tutorial] Resources/Tutorial/TutorialOverlay 프리팹을 찾지 못했습니다.");
            return;
        }
        Instantiate(prefab).Bind(diceManager);
        // 첫 판 안내는 중간에 나가도 다시 뜨지 않게 띄우는 순간 본 것으로 기록한다.
        TutorialMode.MarkSeen();
    }

    void Bind(DiceManager diceManager)
    {
        dm = diceManager;
        nextButton.onClick.AddListener(OnNext);
        skipButton.onClick.AddListener(EndTutorial);
        nextLabel.text = Ui("UI_TUTORIAL_NEXT", "다음");
        skipLabel.text = Ui("UI_TUTORIAL_SKIP", "건너뛰기");
        DressBubble();
        bubbleGroup = bubble.GetComponent<CanvasGroup>();
        if (bubbleGroup == null) bubbleGroup = bubble.gameObject.AddComponent<CanvasGroup>();
        frames.Add(highlight);
        CreateDim();
        CreateDevil();
        skipGroup = skipButton.GetComponent<CanvasGroup>();
        if (skipGroup == null) skipGroup = skipButton.gameObject.AddComponent<CanvasGroup>();
        BeginOpening();
        voiceProfile = DialogueVoicePlayer.Load(VoiceProfileName);
        if (dm.ui != null)
        {
            if (dm.ui.rollButton != null) dm.ui.rollButton.onClick.AddListener(OnRollClicked);
            if (dm.ui.finishButton != null) dm.ui.finishButton.onClick.AddListener(OnFinishClicked);
        }
        MapPanel.JourneyRolled += OnJourneyRolled;
        DiceManager.MapCombatStarted += OnCombatStarted;
        LootSelectionPanel.LootChosen += OnLootChosen;
        Dice.OnDiceStateChanged += OnDiceChanged;
        bound = true;
        Show(Step.Intro);
    }

    // 말풍선을 보스 등장 대사창과 같은 모양(나무 테두리·검자주 판·데블 다이스 이름표)으로 바꾼다.
    // 화면 어둡게 하기·입력 막기·한 글자씩 나오기는 넣지 않는다. 대사창 그림이 없으면 원래 말풍선을 그대로 쓴다.
    void DressBubble()
    {
        if (!LocalizationManager.TryGetLocalized(LocalizationManager.MonsterTable, SpeakerNameKey, out string speaker))
            speaker = SpeakerNameFallback;
        if (!DebuffFeedback.DressAsBossDialogue(bubble, bubbleText, speaker)) return;

        var next = (RectTransform)nextButton.transform;
        next.anchoredPosition = new Vector2(-PanelNextRight, PanelNextBottom);

        // 다음 버튼 바탕: 어두운 팝업 홈 그림 대신 덱·도감 버튼과 같은 나무 버튼(대사창 나무 테두리와 어울리고 더 밝다)
        Image nextImage = nextButton.targetGraphic as Image;
        Sprite wood = DebuffFeedback.WoodButtonFrame();
        if (nextImage != null && wood != null)
        {
            nextImage.sprite = wood;
            nextImage.type = Image.Type.Sliced;
            nextImage.fillCenter = true;
            nextImage.pixelsPerUnitMultiplier = 1f;
        }

        // 글자는 판 안쪽에 두고, 오른쪽은 다음 버튼 자리를 비운다(다음 버튼이 없는 단계도 같은 자리)
        RectTransform text = bubbleText.rectTransform;
        text.anchorMin = Vector2.zero;
        text.anchorMax = Vector2.one;
        text.offsetMin = new Vector2(PanelTextLeft, PanelTextBottom);
        text.offsetMax = new Vector2(-(PanelNextRight + next.rect.width + PanelNextGap), -PanelTextTop);
    }

    void OnDestroy()
    {
        StopTyping();
        UnlockKeyboard();
        if (!bound) return;
        MapPanel.JourneyRolled -= OnJourneyRolled;
        DiceManager.MapCombatStarted -= OnCombatStarted;
        LootSelectionPanel.LootChosen -= OnLootChosen;
        Dice.OnDiceStateChanged -= OnDiceChanged;
        if (dm != null && dm.ui != null)
        {
            if (dm.ui.rollButton != null) dm.ui.rollButton.onClick.RemoveListener(OnRollClicked);
            if (dm.ui.finishButton != null) dm.ui.finishButton.onClick.RemoveListener(OnFinishClicked);
        }
    }

    void Update()
    {
        if (dm == null) return;

        // 전리품 창이 뜨면(승리) 어느 단계에서든 전리품 안내로 넘어간다.
        if (step < Step.Loot && LootSelectionPanel.IsPanelOpen)
        {
            Show(Step.Loot);
            return;
        }

        // 끝내기 후 몬스터가 살아남아 다음 턴이 오면 굴리기부터 다시 안내한다.
        // 플레이어가 쓰러졌으면(첫 판 안내 중 패배) 게임오버 화면을 어둠으로 막지 않게 띄우지 않는다.
        if (waitingTurnEnd && Time.unscaledTime - finishClickedAt > TurnEndCheckDelay
            && !dm.isCalculating && !dm.isStageClearing && dm.enemy != null && !dm.enemy.IsDead
            && dm.currentPlayerHP > 0)
        {
            // 첫 공격을 버텼으면 굴리기 전에 페퍼민트부터 안내한다(박제할 수 있는 몬스터일 때만)
            Show(TryStartPeppermint() ? Step.Peppermint : Step.Roll);
            return;
        }

        // 페퍼민트를 눌렀으면(사용 예약) 박제·피규어 설명으로 넘어간다
        if (step == Step.Peppermint && PeppermintUsed())
        {
            Show(Step.Capture);
            return;
        }

        // 굴리기 뒤 주사위가 다 멈추면 킵 안내를 띄운다(신호가 안 와도 RollSettleMax가 지나면 띄운다).
        if (waitingRollSettle)
        {
            float waited = Time.unscaledTime - rollClickedAt;
            bool settled = !dm.IsDiceInputLocked && dm.IsSaveStateStable;
            if (waited > RollSettleMax || (waited > RollSettleMin && settled))
            {
                if (settleStep == step)
                {
                    // 같은 단계에서 다시 굴렸으면 대사는 그대로 두고 말풍선만 다시 올린다
                    waitingRollSettle = false;
                    boxHidden = false;
                }
                else Show(settleStep);
            }
        }
    }

    void LateUpdate()
    {
        UpdateOpening();
        UpdateDevil();
        bool visible = BoxVisible;
        FadeBubble(visible);
        CollectTargets();
        CollectPassTargets(visible);
        PlaceHighlight();
        PlaceBubble(visible);
        PlaceDim(visible);
    }

    // 오프닝: 들어오면 말풍선·어둠·건너뛰기를 숨기고 클릭과 키보드를 모두 막은 채 OpeningDelay를 기다린다.
    // 그 뒤 데블 다이스가 서서히 나타나고(어둠도 같이 깔림), OpeningBubbleDelay 뒤 말풍선이 올라오며 대사가 시작된다.
    void BeginOpening()
    {
        opening = true;
        openingAt = Time.unscaledTime;
        lockedEvents = EventSystem.current;
        if (lockedEvents != null)
        {
            lockedNavigation = lockedEvents.sendNavigationEvents;
            lockedEvents.sendNavigationEvents = false;
        }
    }

    bool OpeningWait => opening && Time.unscaledTime - openingAt < OpeningDelay;

    void UpdateOpening()
    {
        if (opening && Time.unscaledTime - openingAt >= OpeningDelay + OpeningBubbleDelay)
        {
            opening = false;
            UnlockKeyboard();
        }
        skipShown = Mathf.MoveTowards(skipShown, OpeningWait ? 0f : 1f, Time.unscaledDeltaTime / DevilFadeTime);
        if (skipGroup != null)
        {
            skipGroup.alpha = skipShown;
            skipGroup.interactable = !opening;
            skipGroup.blocksRaycasts = !opening;
        }
    }

    void UnlockKeyboard()
    {
        if (lockedEvents == null) return;
        lockedEvents.sendNavigationEvents = lockedNavigation;
        lockedEvents = null;
    }

    // 어둠 네 장과 클릭 막기를 오버레이 맨 뒤에 만든다(강조 테두리·말풍선·건너뛰기 버튼은 그 위에 남아 보이고 눌린다).
    // 오버레이 캔버스는 게임 화면들보다 위에 그려지므로 이 막이 지도·전투·전리품 화면의 클릭을 모두 막는다.
    void CreateDim()
    {
        clickBlocker = CreateOverlayImage("Tutorial Click Blocker", Color.clear);
        clickBlocker.gameObject.AddComponent<TutorialClickFilter>().Passes = PassesClick;
        RectTransform blockerRect = clickBlocker.rectTransform;
        blockerRect.anchorMin = Vector2.zero;
        blockerRect.anchorMax = Vector2.one;
        blockerRect.offsetMin = Vector2.zero;
        blockerRect.offsetMax = Vector2.zero;
        for (int i = 0; i < dimPieces.Length; i++)
            dimPieces[i] = CreateOverlayImage("Tutorial Dim " + i, new Color(0f, 0f, 0f, 0f));
    }

    Image CreateOverlayImage(string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(root, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.SetAsFirstSibling();
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    // 가운데 데블 다이스: 어둠 바로 위(강조 테두리·말풍선 아래)에 둔다. IDLE 애니메이션은 보이지 않는 SpriteRenderer가 받는다.
    void CreateDevil()
    {
        if (devilAnimator == null) return;
        var go = new GameObject("Tutorial Devil Dice", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Animator));
        devilRect = (RectTransform)go.transform;
        devilRect.SetParent(root, false);
        devilRect.anchorMin = devilRect.anchorMax = devilRect.pivot = new Vector2(0.5f, 0.5f);
        devilRect.sizeDelta = DevilSize;
        devilRect.SetSiblingIndex(dimPieces.Length + 1); // 클릭 막기·어둠 네 장 바로 뒤

        devilGroup = go.GetComponent<CanvasGroup>();
        devilGroup.alpha = 0f;
        devilGroup.interactable = false;
        devilGroup.blocksRaycasts = false;

        devilImage = go.GetComponent<Image>();
        devilImage.preserveAspect = true;
        devilImage.raycastTarget = false;
        devilImage.enabled = false; // 첫 그림을 받기 전에는 하얀 칸이 보이지 않게 끈다

        devilMirror = go.AddComponent<SpriteRenderer>();
        devilMirror.enabled = false; // 그림만 받고 직접 그리지는 않는다

        Animator animator = go.GetComponent<Animator>();
        animator.runtimeAnimatorController = devilAnimator;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        go.SetActive(false);
    }

    // 첫 인사·마지막 인사 단계에서만 서서히 나타나고(아래에서 떠오르며 살짝 커짐), 다른 단계로 넘어가거나 끝낼 때 서서히 사라진다.
    void UpdateDevil()
    {
        if (devilRect == null) return;
        bool show = !closing && !OpeningWait && (step == Step.Intro || step == Step.Outro);
        devilShown = Mathf.MoveTowards(devilShown, show ? 1f : 0f, Time.unscaledDeltaTime / DevilFadeTime);
        bool active = devilShown > 0f || show;
        if (devilRect.gameObject.activeSelf != active) devilRect.gameObject.SetActive(active);
        if (!active) return;

        float eased = Mathf.SmoothStep(0f, 1f, devilShown);
        devilGroup.alpha = eased;
        devilRect.anchoredPosition = new Vector2(0f, DevilOffsetY - (1f - eased) * DevilRise);
        float scale = Mathf.Lerp(DevilScaleFrom, 1f, eased);
        devilRect.localScale = new Vector3(scale, scale, 1f);

        Sprite sprite = devilMirror != null ? devilMirror.sprite : null;
        if (sprite != null && devilImage.sprite != sprite) devilImage.sprite = sprite;
        bool hasSprite = devilImage.sprite != null;
        if (devilImage.enabled != hasSprite) devilImage.enabled = hasSprite;
    }

    // 말풍선이 떠 있는 동안 화면을 어둡게 하고, 강조 대상 자리만 구멍을 남겨 밝게 둔다(스포트라이트).
    // 어둠은 말풍선과 같이 서서히 깔리고 걷힌다. 구멍 자리는 말풍선이 보일 때만 다시 정한다(사라지는 도중에 바뀌지 않게).
    void PlaceDim(bool visible)
    {
        if (clickBlocker == null) return;
        clickBlocker.raycastTarget = visible || opening;
        if (visible)
        {
            hasHole = !boxHidden && targetAreas.Count > 0;
            if (hasHole)
            {
                Rect area = targetAreas[0];
                hole = new Rect(area.xMin - HighlightPad, area.yMin - HighlightPad, area.width + HighlightPad * 2f, area.height + HighlightPad * 2f);
            }
        }

        Rect screen = root.rect;
        float alpha = DimAlpha * Mathf.Max(boxShown, devilShown); // 데블 다이스가 먼저 나타날 때도 어둠이 같이 깔린다
        if (!hasHole)
        {
            SetDimPiece(0, screen, screen, alpha);
            for (int i = 1; i < dimPieces.Length; i++) SetDimPiece(i, Rect.zero, screen, 0f);
            return;
        }

        // 구멍을 화면 안으로 자른 뒤, 그 둘레를 네 장으로 덮는다
        float xMin = Mathf.Clamp(hole.xMin, screen.xMin, screen.xMax);
        float xMax = Mathf.Clamp(hole.xMax, screen.xMin, screen.xMax);
        float yMin = Mathf.Clamp(hole.yMin, screen.yMin, screen.yMax);
        float yMax = Mathf.Clamp(hole.yMax, screen.yMin, screen.yMax);
        SetDimPiece(0, Rect.MinMaxRect(screen.xMin, screen.yMin, screen.xMax, yMin), screen, alpha); // 아래
        SetDimPiece(1, Rect.MinMaxRect(screen.xMin, yMax, screen.xMax, screen.yMax), screen, alpha); // 위
        SetDimPiece(2, Rect.MinMaxRect(screen.xMin, yMin, xMin, yMax), screen, alpha);               // 왼쪽
        SetDimPiece(3, Rect.MinMaxRect(xMax, yMin, screen.xMax, yMax), screen, alpha);               // 오른쪽
    }

    void SetDimPiece(int index, Rect area, Rect screen, float alpha)
    {
        Image piece = dimPieces[index];
        if (piece == null) return;
        bool on = alpha > 0.001f && area.width > 0.5f && area.height > 0.5f;
        if (piece.enabled != on) piece.enabled = on;
        if (!on) return;
        RectTransform rect = piece.rectTransform;
        rect.anchoredPosition = area.center - screen.center; // 가운데 기준 자리(오버레이 루트 가운데에서 떨어진 거리)
        rect.sizeDelta = area.size;
        piece.color = new Color(0f, 0f, 0f, alpha);
    }

    // 말풍선은 행동 단계에서 다음을 눌러 내렸을 때와, 행동을 하고 결과를 기다리는 동안 숨는다.
    bool BoxVisible => !closing && !opening && !boxHidden && !waitingRollSettle && !waitingTurnEnd;

    static bool IsActionStep(Step s) =>
        s == Step.MapRoll || s == Step.GoToBattle || s == Step.Roll || s == Step.Keep || s == Step.Finish || s == Step.Peppermint || s == Step.Loot;

    void FadeBubble(bool visible)
    {
        boxShown = Mathf.MoveTowards(boxShown, visible ? 1f : 0f, Time.unscaledDeltaTime / BoxFadeTime);
        if (bubbleGroup == null) return;
        bubbleGroup.alpha = boxShown;
        bubbleGroup.interactable = visible;
        bubbleGroup.blocksRaycasts = visible;
    }

    // 이번 프레임에 깜빡일 곳. 말풍선이 떠 있으면 예전처럼 단계의 대상 하나,
    // 말풍선을 내렸으면 실제로 눌러야 할 곳(전투 칸들·아래 주사위들·보상 카드들)을 모두 모은다. 결과를 기다리는 동안은 없다.
    void CollectTargets()
    {
        targets.Clear();
        if (dm == null || waitingRollSettle || waitingTurnEnd) return;
        if (!boxHidden)
        {
            if (target != null) targets.Add(target);
            return;
        }

        switch (step)
        {
            case Step.GoToBattle:
                AddBattleNodes(targets);
                break;
            case Step.Keep:
                AddUnkeptDice(targets);
                break;
            case Step.Loot:
                AddLootCards(targets);
                break;
            default:
                if (target != null) targets.Add(target);
                break;
        }
    }

    void AddBattleNodes(List<RectTransform> into)
    {
        if (dm.mapPanel == null) return;
        int before = into.Count;
        dm.mapPanel.CollectSelectableNodeRects(into, true);
        if (into.Count == before) dm.mapPanel.CollectSelectableNodeRects(into, false); // 갈 수 있는 전투 칸이 없으면 고를 수 있는 칸 전부
    }

    void AddUnkeptDice(List<RectTransform> into) => AddDice(into, false);

    // keptToo면 킵한 주사위도 더한다(다시 눌러 내릴 수 있게). 더할 주사위가 없으면 주사위 칸 전체를 더한다.
    void AddDice(List<RectTransform> into, bool keptToo)
    {
        int before = into.Count;
        var dice = dm.activeDiceList;
        if (dice != null)
        {
            foreach (Dice die in dice)
            {
                if (die != null && (keptToo || !die.isKept) && die.transform is RectTransform rect) into.Add(rect);
            }
        }
        if (into.Count == before && dm.rollSlotParent is RectTransform tray) into.Add(tray);
    }

    static void AddButton(List<RectTransform> into, Component button)
    {
        if (button != null && button.transform is RectTransform rect) into.Add(rect);
    }

    // 말풍선이 떠 있어도 다음을 누르지 않고 바로 할 수 있는 행동 자리. 이 자리의 클릭만 막 아래로 지나간다(PassesClick).
    // 설명 단계도 이어서 할 행동(한 번 더 굴리기·다시 굴리기·끝내기 등)을 바로 할 수 있다. 오프닝·마지막 인사·닫는 중에는 없다.
    void CollectPassTargets(bool visible)
    {
        passTargets.Clear();
        if (!visible || dm == null) return;
        Button journeyRoll = dm.mapPanel != null ? dm.mapPanel.journeyRollButton : null;
        Button roll = dm.ui != null ? dm.ui.rollButton : null;
        Button finish = dm.ui != null ? dm.ui.finishButton : null;
        switch (step)
        {
            case Step.Intro:
            case Step.MapRoll:
                AddButton(passTargets, journeyRoll);
                break;
            case Step.MapResult:
                if (lastJourney.outcome == JourneyOutcome.Move) AddBattleNodes(passTargets);
                else AddButton(passTargets, journeyRoll); // 해골·하트·코인 면: 한 번 더 굴린다
                break;
            case Step.GoToBattle:
                AddBattleNodes(passTargets);
                break;
            case Step.Roll:
                AddButton(passTargets, roll);
                break;
            case Step.Keep:
                AddUnkeptDice(passTargets);
                break;
            case Step.Reroll:
            case Step.Score:
            case Step.Finish:
                AddButton(passTargets, roll);
                AddButton(passTargets, finish);
                AddDice(passTargets, true);
                break;
            case Step.Peppermint:
                if (target != null) passTargets.Add(target);
                break;
            case Step.Capture:
                AddButton(passTargets, roll);
                break;
            case Step.Loot:
                AddLootCards(passTargets);
                break;
        }
    }

    // 첫 공격 뒤 페퍼민트 안내를 띄울지 정한다. 박제할 피규어가 없는 몬스터이거나 이미 페퍼민트를 썼으면 건너뛴다.
    // 손에 페퍼민트가 없으면(로비 튜토리얼은 시작 간식이 없다) 한 개를 준다.
    bool TryStartPeppermint()
    {
        if (peppermintTaught) return false;
        peppermintTaught = true;
        if (InventoryManager.Instance == null || !CaptureResolver.CanCapture(dm.enemy) || PeppermintUsed()) return false;
        if (FindPeppermintSlot() == null) dm.GrantStartingSnack(SnackType.Peppermint, 1);
        return FindPeppermintSlot() != null;
    }

    bool PeppermintUsed() =>
        dm.isPeppermintActive || (InventoryManager.Instance != null && InventoryManager.Instance.SnackUses.HasPendingPeppermint);

    static InventorySlot FindPeppermintSlot()
    {
        InventoryManager inventory = InventoryManager.Instance;
        if (inventory == null || inventory.snackSlots == null) return null;
        int count = Mathf.Min(inventory.SnackCapacity, inventory.snackSlots.Length);
        for (int i = 0; i < count; i++)
        {
            InventorySlot slot = inventory.snackSlots[i];
            if (slot != null && !slot.isEmpty && slot.PendingSnack == null
                && slot.currentItem is SnackItemSO snack && snack.snackType == SnackType.Peppermint)
                return slot;
        }
        return null;
    }

    bool PassesClick(Vector2 screenPoint)
    {
        for (int i = 0; i < passTargets.Count; i++)
        {
            RectTransform t = passTargets[i];
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            Canvas canvas = t.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
            if (RectTransformUtility.RectangleContainsScreenPoint(t, screenPoint, camera)) return true;
        }
        return false;
    }

    void AddLootCards(List<RectTransform> into)
    {
        LootSelectionPanel panel = dm.lootSelectionPanel;
        if (panel == null || panel.choiceSlots == null) return;
        foreach (LootChoiceSlot slot in panel.choiceSlots)
        {
            if (slot == null || !slot.gameObject.activeInHierarchy) continue;
            RectTransform card = slot.cardBody != null ? slot.cardBody : slot.transform as RectTransform;
            if (card != null) into.Add(card);
        }
    }

    void Show(Step next)
    {
        step = next;
        waitingTurnEnd = false;
        waitingRollSettle = false;
        boxHidden = false;
        bool hasNext = false;
        target = null;
        string text;

        switch (next)
        {
            case Step.Intro:
                text = Ui("UI_TUTORIAL_STEP_01", "트리키 요트에 온 걸 환영합니다. 기본 조작만 빠르게 알려 드릴게요.");
                hasNext = true;
                break;
            case Step.MapRoll:
                text = Ui("UI_TUTORIAL_STEP_02", "지도에서는 여정 주사위를 굴려 앞으로 나아갑니다. 굴리기 버튼을 눌러 보세요.");
                target = dm.mapPanel != null && dm.mapPanel.journeyRollButton != null ? (RectTransform)dm.mapPanel.journeyRollButton.transform : null;
                break;
            case Step.MapResult:
                text = JourneyResultText(lastJourney);
                target = dm.mapPanel != null && dm.mapPanel.journeyResultImage != null ? dm.mapPanel.journeyResultImage.rectTransform : null;
                hasNext = true;
                break;
            case Step.GoToBattle:
                text = Ui("UI_TUTORIAL_STEP_03", "지도 이동은 자동이 아니에요. 빛나는 노드 중 전투 노드를 눌러 이동하면 전투가 시작됩니다.");
                break;
            case Step.Roll:
                text = Ui("UI_TUTORIAL_STEP_04", "굴리기를 눌러 주사위 5개를 굴리세요.");
                target = dm.ui != null && dm.ui.rollButton != null ? (RectTransform)dm.ui.rollButton.transform : null;
                break;
            case Step.Keep:
                text = Ui("UI_TUTORIAL_STEP_05", "남기고 싶은 주사위를 클릭해 위 칸에 올리세요.");
                target = dm.keepSlotParent as RectTransform;
                break;
            case Step.Reroll:
                text = Ui("UI_TUTORIAL_STEP_06", "킵하지 않은 주사위만 다시 굴립니다. 횟수는 제한이 있어요.");
                target = dm.ui != null && dm.ui.roundPlaysText != null ? dm.ui.roundPlaysText.rectTransform : null;
                hasNext = true;
                break;
            case Step.Score:
                text = Ui("UI_TUTORIAL_STEP_07", "족보로 칩과 배수가 정해지고, 칩 × 배수가 피해량이 됩니다.");
                target = dm.ui != null && dm.ui.chipsSumText != null ? dm.ui.chipsSumText.transform.parent as RectTransform : null;
                hasNext = true;
                break;
            case Step.Finish:
                text = Ui("UI_TUTORIAL_STEP_08", "끝내기를 누르면 킵한 주사위로 공격합니다.");
                target = dm.ui != null && dm.ui.finishButton != null ? (RectTransform)dm.ui.finishButton.transform : null;
                break;
            case Step.Peppermint:
                text = Ui("UI_TUTORIAL_STEP_08_PEPPERMINT", "제법 버티네? 그럼 재밌는 걸 하나 알려 주지. 아래 간식 칸의 '페퍼민트'를 눌러 봐.");
                InventorySlot slot = FindPeppermintSlot();
                target = slot != null ? slot.transform as RectTransform : null;
                break;
            case Step.Capture:
                text = Ui("UI_TUTORIAL_STEP_08_CAPTURE", "좋아. 페퍼민트를 먹은 채로 이번 판에 몬스터를 쓰러뜨리면, 녀석을 박제해서 '피규어'로 가질 수 있어. 피규어는 너를 계속 도와줄 거야. 자, 마저 굴려서 끝장내.");
                // 포획 확률 칸(Drop_Rate_Panel): 페퍼민트를 누르면 0% → 100%로 바뀐다
                target = dm.ui != null && dm.ui.dropRateText != null ? dm.ui.dropRateText.rectTransform : null;
                hasNext = true;
                break;
            case Step.Loot:
                text = Ui("UI_TUTORIAL_STEP_09", "승리! 보상 하나를 고르세요.");
                break;
            default:
                text = Ui("UI_TUTORIAL_STEP_10", "기본 조작은 여기까지입니다. 이제 실전에서 만나요!");
                hasNext = true;
                break;
        }

        StartTyping(text);
        // 행동 단계의 다음 버튼은 말풍선을 내린다(OnNext)
        nextButton.gameObject.SetActive(hasNext || IsActionStep(next));
    }

    string JourneyResultText(JourneyRollResult result)
    {
        switch (result.outcome)
        {
            case JourneyOutcome.Damage:
                return Ui("UI_TUTORIAL_STEP_02_DAMAGE", "해골 면: 체력이 줄어들고, 한 번 더 굴려야 합니다.");
            case JourneyOutcome.Heal:
                return Ui("UI_TUTORIAL_STEP_02_HEAL", "하트 면: 체력을 회복하고, 한 번 더 굴려야 합니다.");
            case JourneyOutcome.Gold:
                return Ui("UI_TUTORIAL_STEP_02_GOLD", "코인 면: 골드를 얻고, 한 번 더 굴려야 합니다.");
            default:
                return LocalizationManager.GetUi("UI_TUTORIAL_STEP_02_MOVE", "{0}칸까지 이동할 수 있어요. 빛나는 노드를 눌러 이동합니다.", result.amount);
        }
    }

    // 조우자 대화처럼 한 글자씩 보여 주며 글자가 늘 때마다 데블 다이스 목소리를 낸다.
    void StartTyping(string line)
    {
        StopTyping();
        bubbleText.text = line;
        bubbleText.maxVisibleCharacters = 0;
        bubbleText.ForceMeshUpdate();
        DialogueVoicePlayer.Shared.Begin(voiceProfile);
        typingRoutine = StartCoroutine(TypeRoutine());
    }

    IEnumerator TypeRoutine()
    {
        int total = bubbleText.textInfo.characterCount;
        float typing = 0f;
        int shown = 0;
        while (shown < total)
        {
            // 설정창이 열려 있거나 말풍선이 내려가 있으면 글자 나오기를 멈춘다
            if (UIManager.IsSettingsOpen || !BoxVisible) { yield return null; continue; }
            typing += Time.unscaledDeltaTime;
            int next = Mathf.Min(total, Mathf.FloorToInt(typing * DialogueCharsPerSecond) + 1);
            if (next > shown)
            {
                bubbleText.maxVisibleCharacters = next;
                DialogueVoicePlayer.Shared.OnTextRevealed(bubbleText, shown, next);
                shown = next;
            }
            yield return null;
        }
        typingRoutine = null;
        DialogueVoicePlayer.StopShared();
    }

    void FinishTyping()
    {
        StopTyping();
        if (bubbleText != null) bubbleText.maxVisibleCharacters = 99999; // TMP 기본값(제한 없음)
    }

    void StopTyping()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }
        DialogueVoicePlayer.StopShared();
    }

    // 마지막 인사: 말풍선·어둠과 데블 다이스가 서서히 사라진 뒤 튜토리얼을 닫는다.
    IEnumerator CloseRoutine()
    {
        closing = true;
        StopTyping();
        yield return new WaitForSecondsRealtime(Mathf.Max(BoxFadeTime, devilRect != null ? DevilFadeTime : 0f));
        EndTutorial();
    }

    void OnNext()
    {
        if (closing) return;
        // 글자가 나오는 중이면 이 줄을 한 번에 다 보여 준다
        if (typingRoutine != null)
        {
            FinishTyping();
            return;
        }

        switch (step)
        {
            case Step.Intro: Show(Step.MapRoll); break;
            case Step.MapResult: Show(lastJourney.outcome == JourneyOutcome.Move ? Step.GoToBattle : Step.MapRoll); break;
            case Step.Reroll: Show(Step.Score); break;
            case Step.Score: Show(Step.Finish); break;
            case Step.Capture: Show(Step.Roll); break;
            case Step.Outro: StartCoroutine(CloseRoutine()); break;
            // 행동 단계: 말풍선만 내리고, 행동을 기다린다(눌러야 할 곳은 또렷하게 깜빡인다)
            case Step.MapRoll:
            case Step.GoToBattle:
            case Step.Roll:
            case Step.Keep:
            case Step.Finish:
            case Step.Peppermint:
            case Step.Loot:
                boxHidden = true;
                break;
        }
    }

    void OnJourneyRolled(JourneyRollResult result)
    {
        if (step >= Step.Roll) return;
        lastJourney = result;
        Show(Step.MapResult);
    }

    void OnCombatStarted()
    {
        if (step < Step.Roll) Show(Step.Roll);
    }

    // 굴리기를 누르면 말풍선을 내리고, 주사위가 다 멈추면 다음 안내를 띄운다(Update).
    // 처음 굴리기는 킵 안내로, 다시 굴리기 설명 중에 굴리면 족보 설명으로, 족보·끝내기 설명 중이면 그 설명을 다시 올린다.
    void OnRollClicked()
    {
        if (waitingRollSettle) return;
        switch (step)
        {
            case Step.Roll:
            case Step.Peppermint: // 페퍼민트를 건너뛰고 굴려도 안내는 이어진다
            case Step.Capture:
                settleStep = Step.Keep; break;
            case Step.Reroll: settleStep = Step.Score; break;
            case Step.Score:
            case Step.Finish: settleStep = step; break;
            default: return;
        }
        waitingRollSettle = true;
        rollClickedAt = Time.unscaledTime;
    }

    void OnDiceChanged()
    {
        if (step == Step.Keep && KeptCount() >= 1) Show(Step.Reroll);
    }

    void OnFinishClicked()
    {
        if (step < Step.Roll || step > Step.Capture) return;
        Show(Step.Finish);
        waitingTurnEnd = true;
        finishClickedAt = Time.unscaledTime;
    }

    void OnLootChosen()
    {
        if (step == Step.Loot) Show(Step.Outro);
    }

    int KeptCount()
    {
        int count = 0;
        var dice = dm.activeDiceList;
        if (dice == null) return 0;
        foreach (Dice die in dice)
        {
            if (die != null && die.isKept) count++;
        }
        return count;
    }

    void EndTutorial()
    {
        // 첫 판 안내는 안내만 닫고 판을 그대로 이어 간다. 로비 튜토리얼만 로비로 돌아간다.
        if (TutorialMode.Guided)
        {
            TutorialMode.End();
            Destroy(gameObject);
            return;
        }
        TutorialMode.End();
        SceneManager.LoadScene("Lobby");
    }

    // 강조 테두리를 대상마다 하나씩 크기에 맞춰 덮고 깜빡인다.
    // 말풍선이 떠 있으면 예전처럼 은은하게, 내렸으면 거의 사라졌다 나타날 만큼 또렷하게 + 살짝 커졌다 작아진다.
    void PlaceHighlight()
    {
        targetAreas.Clear();
        float alpha, scale;
        if (boxHidden)
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * StrongBlinkSpeed);
            alpha = Mathf.Lerp(StrongAlphaMin, 1f, wave);
            scale = 1f + StrongScale * wave;
        }
        else
        {
            alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * CalmBlinkSpeed);
            scale = 1f;
        }

        int used = 0;
        for (int i = 0; i < targets.Count; i++)
        {
            RectTransform t = targets[i];
            if (t == null || !t.gameObject.activeInHierarchy || !TryLocalRect(t, out Rect area)) continue;
            Image frame = FrameAt(used++);
            if (!frame.gameObject.activeSelf) frame.gameObject.SetActive(true);
            RectTransform rect = frame.rectTransform;
            rect.anchoredPosition = area.center;
            rect.sizeDelta = area.size + Vector2.one * HighlightPad * 2f;
            rect.localScale = new Vector3(scale, scale, 1f);
            Color color = frame.color;
            color.a = alpha;
            frame.color = color;
            targetAreas.Add(area);
        }
        for (int i = used; i < frames.Count; i++)
        {
            if (frames[i] != null && frames[i].gameObject.activeSelf) frames[i].gameObject.SetActive(false);
        }
    }

    // i번째 강조 테두리. 모자라면 프리팹의 highlight를 복제해 바로 뒤에 둔다.
    Image FrameAt(int i)
    {
        while (frames.Count <= i)
        {
            Image copy = Instantiate(highlight, highlight.transform.parent);
            copy.name = highlight.name + " " + frames.Count;
            copy.transform.SetSiblingIndex(frames[frames.Count - 1].transform.GetSiblingIndex() + 1);
            frames.Add(copy);
        }
        return frames[i];
    }

    // 말풍선은 화면 아래 가운데. 강조 대상과 겹치면 위로 옮긴다.
    // 위·아래 자리는 말풍선이 보일 때만 다시 정하고(사라지는 도중에 자리가 튀지 않게), 사라질 때는 가까운 화면 가장자리 쪽으로 밀려난다.
    void PlaceBubble(bool visible)
    {
        Rect screen = root.rect;
        Vector2 size = bubble.rect.size;
        var bottom = new Rect(-size.x * 0.5f, screen.yMin + BubbleMargin, size.x, size.y);
        if (visible)
        {
            bool overlaps = false;
            for (int i = 0; i < targetAreas.Count && !overlaps; i++) overlaps = targetAreas[i].Overlaps(bottom);
            boxAtTop = overlaps;
        }
        float y = boxAtTop ? screen.yMax - BubbleMargin - size.y * 0.5f : bottom.center.y;
        float slide = (1f - boxShown) * BoxSlide;
        bubble.anchoredPosition = new Vector2(0f, boxAtTop ? y + slide : y - slide);
    }

    // 다른 캔버스의 RectTransform을 이 오버레이 루트 기준 사각형으로 바꾼다.
    bool TryLocalRect(RectTransform other, out Rect rect)
    {
        rect = default;
        if (other == null) return false;
        Canvas canvas = other.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        var corners = new Vector3[4];
        other.GetWorldCorners(corners);
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(camera, corners[i]);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPoint, null, out Vector2 local)) return false;
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }
        rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return true;
    }

    static string Ui(string key, string fallback) => LocalizationManager.GetUi(key, fallback);
}
