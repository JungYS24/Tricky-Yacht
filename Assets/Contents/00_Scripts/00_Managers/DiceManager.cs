using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.SceneManagement;
using DG.Tweening;
using UnityEngine.Events;

public class DiceManager : MonoBehaviour
{
    [Header("덱 시스템 ")]
    [Header("프리팹 및 슬롯 설정")]
    public GameObject dicePrefab;
    public Transform keepSlotParent;
    public Transform rollSlotParent;

    [Header("몬스터 소환 설정")]
    public Enemy enemyPrefab;        // 프로젝트 창에 있는 몬스터 프리팹
    public Transform enemySpawnPoint;// 몬스터가 소환될 위치 지정용 빈 오브젝트

    [Header("참조 설정")]
    public UIManager ui;
    public ShopManager shopManager;
    [HideInInspector] public Enemy enemy;
    public HandVFXManager handVFXManager;

    [Header("게임 데이터")]
    public int maxRerolls = 2;
    public int currentRerolls;
    [HideInInspector] public string currentHandName = ""; // 전투 결산 시 화면에 보이는 족보 이름
    [HideInInspector] public HandRank currentHandRank = HandRank.HighCard;
    [HideInInspector] public int flameDamageThisTurn = 0; // 이번 턴 화상 데미지

    [Header("페퍼민트 포획 연출")]
    public PeppermintCaptureEffect peppermintCaptureEffect;
    public Transform peppermintCaptureCenter;
    public GameObject peppermintVisualPrefab;

    // 전리품 선택 패널 연결
    [Header("전리품 시스템")]
    public LootSelectionPanel lootSelectionPanel;

    [Header("맵(생물군계) 설정")]
    public SpriteRenderer biomeBackgroundImage; // Canvas에 있는 Biome_Image 연결
    public List<BiomeDataSO> biomeList;                // 만들어둔 Biome 데이터들 (숲, 화산 등)

    [Header("테스트")]
    [Tooltip("켜면 런의 첫 전투에 최종보스 악마주사위(비차원 보스)가 나온다. 보스전 테스트용")]
    public bool testDevilBossFirstBattle = false;
    [Tooltip("0보다 크면 악마주사위 1페이즈 최대 체력을 이 값으로 고정한다(바이옴 성장 무시). 2페이즈 체력은 BalanceConfig 배율을 따른다. 0이면 끔")]
    public int testDevilBossHp = 0;
    [Tooltip("켜면 악마주사위가 처음부터 2페이즈(타락한 악마주사위)로 나온다. 각성 컷신 없이 바로 타락한 모습·2페이즈 체력·붉은 배경. 2페이즈 연출 테스트용")]
    public bool testDevilBossPhase2 = false;
    [Tooltip("켜면 새 런을 숲 대신 공허(비차원) 바이옴에서 시작한다(배경·BGM·지도 모두 공허). 악마주사위를 잡으면 게임 클리어 화면까지 이어진다. 보스전 테스트용. 이어하기는 저장된 바이옴 그대로")]
    public bool testStartInVoid = false;

    // 맵의 보스방(악마주사위)에서 들어온 전투면 MapFlowController가 켠다. 다음 StartNewStage가 등장 대사를 보여 준 뒤 첫 턴을 시작하고 끈다.
    [HideInInspector] public bool pendingBossIntro;

    [Header("엔딩 UI 설정")]
    public GameObject gameClearPanel;
    public Button mainFromClearButton;
    public TMPro.TextMeshProUGUI gameClearText;

    public BiomeSelectionPanel biomeSelectionPanel;
    internal readonly BiomeNavigator biomeNavigator = new BiomeNavigator();

    [Header("사운드 설정")]
    public AudioSource sfxSource;
    public AudioEvent playerHurtAudioEvent;

    [Header("게임 오버 UI 설정")]
    public GameOverPanelController gameOverPanel;

    [Header("보스전 가짜 주사위")]
    public Sprite fakeDiceShell; // 가짜 주사위 외곽선 이미지 (인스펙터에서 할당)
    public Sprite fakeDiceFace;  // 가짜 주사위 눈금 이미지 (X 표시 등)

    [Header("조우자 이벤트 시스템")]
    public EncounterEventPanel encounterEventPanel;

    [Header("지도 시스템")]
    public TextAsset mapTableAsset;
    public MapPanel mapPanel;
    public RestPanel restPanel;
    public MapIconSet mapIconSet;

    // 다음 전투에 강제할 몬스터. Enemy.Initialize가 쓰면 비웁니다.
    [System.NonSerialized] public MonsterDataSO pendingForcedMonster;
    // TODO: 엘리트 몬스터 풀
    [System.NonSerialized] public bool isEliteBattle;
    [System.NonSerialized] public bool mapBossBattle;

    // 지도 진행과 지도 화면 HUD 배치는 따로 맡깁니다(아래 "지도" 연결 참고). 처음 쓸 때 만듭니다.
    MapFlowController mapFlow;
    TravelHudLayout hud;
    internal MapFlowController MapFlow => mapFlow ??= new MapFlowController(this);
    internal TravelHudLayout Hud => hud ??= new TravelHudLayout();

    [Header("조우자 특수 효과 상태 (임시 저장용)")]
    [HideInInspector] public bool isNextEnemyHPBoosted = false; // 눈먼 점술가 패널티
    [HideInInspector] public bool isNextCombatHPTiedToOne = false; // 숙원의 방랑자 패널티
    [HideInInspector] public int wandererRestoreHP = 0; // 숙원의 방랑자: 체력 1로 싸우는 전투에서 이기면 되돌릴 체력. 0이면 없음
    [HideInInspector] public int extraShopSlots = 0; // 상점 칸 증감. 밀렵꾼 봉인이면 음수
    [HideInInspector] public int rewardLegendaryPity = 0; // 전리품 레전드 천장: 보스 화면을 뺀, 레전드가 안 나온 연속 화면 수
    [HideInInspector] public int perfumerWeaknessTurns = 0; // 조향사 시련 턴 수
    [HideInInspector] public bool isNextShopFree = false; //녹슨 닻의 선장 무료 상점
    [HideInInspector] public int permanentRerollDelta = 0; // 전투 최대 리롤 영구 증감(심연의 딜러 B +1, 데블 다이스 사기 주사위 A -1)
    [HideInInspector] public int nextCombatRerollPenalty = 0; // 데블 다이스 야바위 B: 다음 전투 한 번만 최대 리롤 감소
    [HideInInspector] public int nextShopFreeSlots = 0; // 데블 다이스 사기 주사위 B: 다음 상점 진열품 몇 개를 0원으로(상점을 닫으면 끔)
    // 바이옴 안 조우자 중복 방지 기록(세이브됨)
    [System.NonSerialized] public EncounterHistory encounterHistory = new EncounterHistory();


    [HideInInspector] public bool isStageClearing = false; // 중복 클리어 방지용 스위치

    //컨텍스트 객체 생성 및 프로퍼티 위임
    public StageContext stageContext = new StageContext();
    public TurnContext turnContext = new TurnContext();

    //스테이지 및 바이옴 진행 전담 객체
    public StageManager stageProgression = new StageManager();
    // 플레이어 상태 전담 객체 
    public PlayerStatus playerStatus = new PlayerStatus();

    // 덱 전담 객체
    public DeckManager deckManager = new DeckManager();

    //stage 전담 객체
    [HideInInspector] public int currentStage { get => stageProgression.currentStage; set => stageProgression.currentStage = value; }
    [HideInInspector] public BiomeDataSO currentBiome { get => stageProgression.currentBiome; set => stageProgression.currentBiome = value; }
    // 튜토리얼 매니저와 세이브 데이터의 에러를 막기 위한 위임 프로퍼티!
    public List<DiceData1> masterDeck { get => deckManager.masterDeck; set => deckManager.masterDeck = value; }
    public List<DiceData1> drawPile { get => deckManager.drawPile; set => deckManager.drawPile = value; }
    public List<DiceData1> discardPile { get => deckManager.discardPile; set => deckManager.discardPile = value; }

    // 외부 스크립트 연결 유지를 위한 프로퍼티 위임 (에러 완벽 방어)
    [HideInInspector] public int playerMaxHP { get => playerStatus.maxHP; set => playerStatus.maxHP = value; }
    [HideInInspector] public int currentPlayerHP { get => playerStatus.currentHP; set => playerStatus.currentHP = value; }
    [HideInInspector] public int currentShield { get => playerStatus.currentShield; set => playerStatus.currentShield = value; }
    [HideInInspector] public float stageBonusMult { get => stageContext.stageBonusMult; set => stageContext.stageBonusMult = value; }
    [HideInInspector] public int stageBonusChips { get => stageContext.stageBonusChips; set => stageContext.stageBonusChips = value; }
    [HideInInspector] public float combatWinGoldMultiplier { get => stageContext.combatWinGoldMultiplier; set => stageContext.combatWinGoldMultiplier = value; }
    [HideInInspector] public int extraAttackCount { get => stageContext.extraAttackCount; set => stageContext.extraAttackCount = value; }
    [HideInInspector] public bool isEnemySkillNullified { get => stageContext.isEnemySkillNullified; set => stageContext.isEnemySkillNullified = value; }
    [HideInInspector] public bool isNextEnemyAttackFixedToOne { get => stageContext.isNextEnemyAttackFixedToOne; set => stageContext.isNextEnemyAttackFixedToOne = value; }
    [HideInInspector] public int figureBonusFlameDamage { get => stageContext.figureBonusFlameDamage; set => stageContext.figureBonusFlameDamage = value; }
    [HideInInspector] public int accumulatedFlameDamage { get => stageContext.accumulatedFlameDamage; set => stageContext.accumulatedFlameDamage = value; }
    [HideInInspector] public bool isPeppermintActive { get => stageContext.isPeppermintActive; set => stageContext.isPeppermintActive = value; }
    [HideInInspector] public float snackBonusFigureDropRate { get => stageContext.snackBonusFigureDropRate; set => stageContext.snackBonusFigureDropRate = value; }

    [HideInInspector] public float snackBonusMult { get => turnContext.snackBonusMult; set => turnContext.snackBonusMult = value; }
    [HideInInspector] public int snackBonusChips { get => turnContext.snackBonusChips; set => turnContext.snackBonusChips = value; }
    [HideInInspector] public int snackBonusRerolls { get => turnContext.snackBonusRerolls; set => turnContext.snackBonusRerolls = value; }
    [HideInInspector] public int figureBonusRerolls { get => turnContext.figureBonusRerolls; set => turnContext.figureBonusRerolls = value; }

    // --- 스낵 시스템용 변수 ---
    private int defaultMaxRerolls;

    // 기존 씬의 activeDiceList 데이터를 보존하며 같은 목록을 보드 담당에 전달합니다.
    [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("activeDiceList")]
    private List<Dice> serializedActiveDice = new List<Dice>();
    public List<Dice> activeDiceList => board != null ? board.ActiveDice : serializedActiveDice;
    private DiceBoardController board;
    private readonly TurnResolutionPresenter resolutionPresenter = new TurnResolutionPresenter();

    [Header("정산 연출 시간")]
    public TurnResolutionTiming resolutionTiming = new TurnResolutionTiming();

    private bool pendingPeppermintSuccess = false;
    private bool enemyDeathHandled = false;
    private bool isRolling = false; // 주사위 굴러가는중 
    private bool isStartingCombat;
    public bool IsDiceInputLocked => isStartingCombat || isRolling || isCalculating || currentPlayerHP <= 0 || enemy == null || enemy.IsDead || isStageClearing;
    public bool HasRollingDice => board != null && board.HasRollingDice;
    public bool CanReplaceUnkeptDiceFromDeck => board != null && board.CanReplaceUnkeptFromDeck;
    public bool HasDebuffDiceInHand => board != null && board.HasDebuffDice; // 가니쉬 사용 가능 판정
    // 사용 중인 즉시 스낵의 칸(가니쉬 정화 빛줄기 출발점). SnackUseController가 Commit 동안만 채운다.
    [NonSerialized] public Transform pendingSnackOrigin;
    private bool isRestoringSave;
    private bool isResolvingTurn;
    public bool IsSaveStateStable => !isStartingCombat && !isRolling && !isRestoringSave && !isResolvingTurn && (!isCalculating || isStageClearing) && (board == null || !board.HasRollingDice);
    public bool isCalculating = false;  //끝내기 버튼                                
    public Dictionary<string, int> figureKillCounts = new Dictionary<string, int>();// 피규어 획득 후 처치 기록. 스테이지가 바뀌어도 유지
    public float permanentFigureMultiplier = 0f;
    public int permanentFigureChips = 0; // 현재 회차 동안 유지되는 피규어 칩수 (여우 지갑 등)

    //족보별 배수
    [Header("족보 배수 설정")]
    public float multHighCard = 1.0f;
    public float multOnePair = 1.2f;
    public float multTwoPair = 1.4f;
    public float multTriple = 1.5f;
    public float multFullHouse = 1.7f;
    public float multFourOfAKind = 1.8f;
    public float multStraight = 2.0f;
    public float multYacht = 2.5f;
    private float[] defaultHandMultipliers; // Awake에서 위 값을 기억해 두고 ResetHandMultipliers에서 되돌림
    static readonly HandType[] AllHandTypes = (HandType[])Enum.GetValues(typeof(HandType));
    float unknownHandMult; // 없는 족보 값이 들어왔을 때 쓰는 임시 칸(항상 1배, 실제 배수는 안 바뀜)


    private readonly List<Dice> keptDice = new List<Dice>(5);
    private readonly List<int> keptValues = new List<int>(5);
    private readonly List<DiceScoreBonus> diceScoreBonuses = new List<DiceScoreBonus>(20);


    // 전역 접근을 위한 싱글톤 인스턴스 선언 (클래스 상단 변수 선언부에 위치)
    public static DiceManager Instance { get; private set; }

    public static event System.Action OnDeckUpdateNeeded;//덱 주사위 실시간 변경 변수
    public static event System.Action MapCombatStarted; // 지도 노드에서 전투가 시작된 직후(튜토리얼 안내용)


    void Awake()
    {
        // --- [싱글톤 가드 및 인스턴스 할당] ---
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Debug.LogWarning($"[DiceManager] 중복된 매니저가 감지되어 파괴합니다. 오브젝트: {gameObject.name}");
            Destroy(gameObject);
            return;
        }
        if (ui == null) ui = FindFirstObjectByType<UIManager>();

        if (enemyPrefab != null && enemySpawnPoint != null)
        {
            enemy = Instantiate(enemyPrefab, enemySpawnPoint.position, Quaternion.identity);
        }

        board = new DiceBoardController(dicePrefab, keepSlotParent, rollSlotParent, serializedActiveDice, deckManager, Debuffs.ApplyDrawDebuff);
        DebuffTrackerHud.Create(this); // 덱의 디버프 주사위를 왼쪽 위에 종류별로 보여 주는 표시

        // 주사위 상태 변경 이벤트 구독 연동
        Dice.OnDiceStateChanged += HandleDiceChanged;

        maxRerolls = BalanceConfig.Current.maxRerolls;
        defaultMaxRerolls = maxRerolls;
        defaultHandMultipliers = new float[AllHandTypes.Length];
        for (int i = 0; i < AllHandTypes.Length; i++) defaultHandMultipliers[i] = HandMult(AllHandTypes[i]);

        if (mainFromClearButton != null)
            mainFromClearButton.onClick.AddListener(OnGameClearMainButtonClick);

        // UI 버튼 리스너 동적 할당 세팅
        if (ui != null)
        {
            ui.goShopButton?.onClick.AddListener(GoToShop);
            ui.nextStageButton?.onClick.AddListener(SkipShopAndNextStage);
        }
    }

    private bool saveStateReady;
    public bool CanSaveProgress => saveStateReady && !isRestoringSave;

    void Start()
    {
        // 티저 녹화 씬: 게임 흐름(새 런·이어하기)을 타지 않고 TeaserDirector 가 화면을 직접 꾸민다.
        if (TeaserMode.Active) return;
        // 세이브 파일이 있고, 로비에서 이어하기(1)를 눌렀다면 세이브를 불러옴
        if (PlayerPrefs.GetInt("LoadGame", 0) == 1 && PlayerPrefs.HasKey("TrickYacht_Save") && GameSaveManager.Instance != null)
        {
            LoadSavedGame();
        }
        else
        {
            playerStatus.ResetStatus(StartingMaxHP);
            if (shopManager != null) shopManager.currentGold = BalanceConfig.Current.startGold;
            ui?.UpdateGoldUI(shopManager != null ? shopManager.currentGold : 0);
            if (GoldCounter.Instance != null && shopManager != null) GoldCounter.Instance.SetInstant(shopManager.currentGold);
            deckManager.InitializeMasterDeck(JourneyDice.FindSource(), StartingCharacterDie, CharacterStatus.Selected?.StartingDeckSlots);

            // 첫 시작은 무조건 숲(Forest)으로 고정. 테스트(testStartInVoid)면 공허(비차원)에서 시작한다(튜토리얼 제외).
            BiomeType startBiome = testStartInVoid && !TutorialMode.Active ? BiomeType.Void : BiomeType.Forest;
            currentBiome = biomeList.Find(b => b.biomeType == startBiome);
            if (currentBiome == null) currentBiome = biomeList.Find(b => b.biomeType == BiomeType.Forest);
            GrantStartingFigure();
            GrantStartingSnacks();
            saveStateReady = true;
            MapFlow.BeginNewMapRun();
        }

        // 디버프 표시가 화면에 자리 잡도록 한 번 배치합니다.
        if (DebuffTrackerHud.Instance != null) DebuffTrackerHud.Instance.Place(MapFlow.TravelScreen);

        //튜토리얼 종료 후 메인 게임 진입 시, 현재 설정된 1스테이지(숲) 바이옴의 브금을 강제로 재생!
        if (BGMManager.Instance != null && currentBiome != null)
        {
            BGMManager.Instance.ChangeBGM(currentBiome.biomeBGM);
        }

        if (TutorialMode.ShowsOverlay) TutorialOverlay.Spawn(this);
    }

    void OnDestroy()
    {
        Dice.OnDiceStateChanged -= HandleDiceChanged;
        DebuffFeedback.EndIntro();
    }

    void LoadSavedGame()
    {
        saveStateReady = false;
        SaveData data = GameSaveManager.Instance.LoadSaveData();
        if (data == null) return;
        bool hasSavedTurnState = data.debuffSaveVersion >= 1 || data.boardSaveVersion == 1;

        isRestoringSave = true;
        try
        {
            bool resumeCombat = data.mapSaveVersion >= 1 && !string.IsNullOrEmpty(data.savedMonsterName);
            bool idleMap = !resumeCombat;
            GameStateRestorer.Restore(this, data, defaultMaxRerolls, ref pendingPeppermintSuccess, idleMap);
            MapFlow.RestoreMapProgress(data);

            if (idleMap)
            {
                isCalculating = false;
                MapFlow.ShowMapScreen();
                if (data.mapSaveVersion >= 1 && !stageProgression.currentNodeCleared && stageProgression.currentNodeId >= 0)
                    MapFlow.OpenCurrentNode(stageProgression.FindNode(stageProgression.currentNodeId));
                FigureEffectManager.Instance?.EvaluateLowHPTriggers(this, shopManager);
                saveStateReady = true;
                return;
            }

            MapFlow.ShowCombatScreen();

            if (board.TryRestoreState(data))
            {
                // 새 라운드를 시작하지 않으므로 셔플/리롤/라운드 시작 효과를 재실행하지 않습니다.
                isCalculating = false;
                currentRerolls = data.savedCurrentRerolls;
                maxRerolls = data.savedMaxRerolls;
                ui?.HideResult();
                HandleDiceChanged();
            }
            else
            {
                // 보드 기록이 없는 구버전 저장은 기존 방식으로 호환합니다.
                StartNewRound(isFromLoad: true, returnPreviousDiceToDiscard: false);
                if (hasSavedTurnState)
                {
                    currentRerolls = Mathf.Max(0, data.savedCurrentRerolls);
                    maxRerolls = Mathf.Max(0, data.savedMaxRerolls);
                }
                HandleDiceChanged();
            }
            // 사용 기록은 유지한 채, 아직 미사용인 낮은 체력 효과만 검사
            FigureEffectManager.Instance?.EvaluateLowHPTriggers(this, shopManager);
            saveStateReady = true;
        }
        finally { isRestoringSave = false; }
    }

    internal bool CanRestoreBoard(SaveData data) => board.CanRestoreState(data);

    internal void CaptureBoardForSave(SaveData data)
    {
        if (enemy == null || enemy.IsDead || isStageClearing) return;
        data.savedCurrentRerolls = currentRerolls;
        data.savedMaxRerolls = maxRerolls;
        board.CaptureForSave(data);
    }

    // ===== 전투 디버프 주사위 =====
    // 넣기·빼기·외형·뽑을 때 발동은 CombatDebuffController가 맡습니다. 처음 쓸 때 만듭니다.
    // 아래는 바깥 스크립트(세이브, 복원, 피규어, 디버프 표시)가 예전 이름 그대로 쓰는 연결입니다.
    CombatDebuffController debuffs;
    internal CombatDebuffController Debuffs => debuffs ??= new CombatDebuffController(this);
    internal DiceBoardController Board => board;
    internal List<DiceData1> currentCombatDebuffs => Debuffs.currentCombatDebuffs;
    internal DiceItemSO FindDebuffSource(DebuffDiceType type) => Debuffs.FindDebuffSource(type);
    internal void ApplyDebuffAppearance(DiceData1 die) => Debuffs.ApplyDebuffAppearance(die);
    public void RemoveCombatDebuffs(bool temporaryOnly = false, bool currentEnemyOnly = false) => Debuffs.RemoveCombatDebuffs(temporaryOnly, currentEnemyOnly);

    public void StartNewStage()
    {
        if (isStartingCombat) return;
        board.ClearBoard();
        Debuffs.DiscardDrawTriggers();
        InventoryManager.Instance?.SnackUses.ResetForStage();
        isStageClearing = false;
        enemyDeathHandled = false;
        //스테이지 생명주기 데이터 일괄 안전 초기화
        stageContext.ResetForNewStage();
        turnContext.figureBonusRerolls = 0;

        playerStatus.currentShield = 0; // 매 스테이지 시작 시 보호막만 초기화!

        ui?.UpdateShieldUI(playerStatus.currentShield);
        ui?.UpdateFlameStackUI(stageContext.accumulatedFlameDamage);

        RemoveCombatDebuffs(temporaryOnly: true);
        Debuffs.RemoveFightOnlyDebuffs();
        Debuffs.RemoveFightOnlyGifts();
        currentCombatDebuffs.Clear();
        DevilDiceBoss.ClearCurses(deckManager.masterDeck);

        //(숙원의 방랑자 패널티 적용)
        if (isNextCombatHPTiedToOne)
        {
            wandererRestoreHP = currentPlayerHP; // 이 전투에서 이기면 되돌릴 체력
            currentPlayerHP = 1; // 플레이어 체력을 1로 고정
            isNextCombatHPTiedToOne = false; // 적용했으니 스위치를 다시 끔
        }

        currentRerolls = 0;
        // 조우자 효과: 영구 리롤 증감 + 다음 전투 한 번만 리롤 감소(적용 후 끔)
        maxRerolls = Mathf.Max(0, defaultMaxRerolls + permanentRerollDelta - nextCombatRerollPenalty);
        nextCombatRerollPenalty = 0;
        isPeppermintActive = false;
        pendingPeppermintSuccess = false;
        snackBonusFigureDropRate = 0f;

        //화염 데미지 스택 초기화
        accumulatedFlameDamage = 0;
        ui?.UpdateFlameStackUI(0); //새 스테이지 돌입 시 스택 UI 숨김

        // StageManager가 배경과 브금을 알아서 세팅함
        stageProgression.ApplyBiomeEnvironment(biomeBackgroundImage);

        // 몬스터 소환 시 현재 스테이지와 바이옴 정보를 넘겨줌
        if (currentBiome != null) enemy.Initialize(currentStage, currentBiome);
        else enemy.Initialize(currentStage, null);

        Debuffs.AddNodeDebuffs();

        // 몬스터 생성 완료 직후 로직
        if (FigureEffectManager.Instance != null)
        {
            FigureEffectManager.Instance.EvaluateCombatStartTriggers(this, shopManager);
        }

        // 보스방(악마주사위) 등장: 전투 화면에 보스가 선 뒤 대사창으로 등장 대사를 보여 주고, 대사가 끝나면 첫 턴을 시작한다.
        bool bossIntro = pendingBossIntro && currentPlayerHP > 0 && !enemy.IsDead;
        pendingBossIntro = false;
        if (bossIntro)
        {
            List<DiceData1> incoming = currentCombatDebuffs.Count > 0 ? new List<DiceData1>(currentCombatDebuffs) : null;
            if (incoming != null) foreach (var die in incoming) deckManager.masterDeck.Remove(die);
            isStartingCombat = true;
            HandleDiceChanged();
            StartCoroutine(PlayBossIntro(incoming));
            return;
        }

        // 소지 중인 영구 디버프가 아니라, 이번 전투에서 실제로 추가하는 주사위만 연출한다.
        // 전투 시작 피규어가 무효화/제거한 주사위는 이 목록에서 이미 빠져 있다.
        if (currentCombatDebuffs.Count > 0 && currentPlayerHP > 0 && !enemy.IsDead)
        {
            var incoming = new List<DiceData1>(currentCombatDebuffs);
            foreach (var die in incoming) deckManager.masterDeck.Remove(die);
            isStartingCombat = true;
            HandleDiceChanged();
            StartCoroutine(PlayCombatIntro(incoming));
        }
        else
        {
            deckManager.PrepareDeckForNewStage();
            StartNewRound(returnPreviousDiceToDiscard: false);
            FigureEffectManager.Instance?.EvaluateLowHPTriggers(this, shopManager);
        }
    }

    // 보스방 등장 대사 → (이번 전투 디버프 주사위가 있으면 그 등장 연출) → 첫 턴. 대사 동안 판은 비어 있다.
    private IEnumerator PlayBossIntro(List<DiceData1> incoming)
    {
        bool handedOff = false;
        // 대사 동안 보스는 멈추지 않고 기본(idle) 애니메이션을 계속한다. 화면은 대사 코드가 어둡게 한다.
        try
        {
            yield return DebuffFeedback.PlayBossIntroDialogue(DevilDiceBoss.IntroKeyPrefix, DevilDiceBoss.IntroFallback);
            handedOff = true;
        }
        finally
        {
            // 대사 도중 끊겨도 넣을 주사위를 잃지 않고 전투 시작 잠금을 푼다.
            if (!handedOff)
            {
                if (incoming != null) deckManager.masterDeck.AddRange(incoming);
                isStartingCombat = false;
                HandleDiceChanged();
            }
        }

        if (incoming != null && incoming.Count > 0 && currentPlayerHP > 0 && enemy != null && !enemy.IsDead)
        {
            yield return PlayCombatIntro(incoming); // 끝나면 첫 턴을 시작하고 잠금을 푼다
            yield break;
        }
        if (incoming != null) deckManager.masterDeck.AddRange(incoming);
        isStartingCombat = false;
        HandleDiceChanged();
        deckManager.PrepareDeckForNewStage();
        StartNewRound(returnPreviousDiceToDiscard: false);
        FigureEffectManager.Instance?.EvaluateLowHPTriggers(this, shopManager);
    }

    private IEnumerator PlayCombatIntro(List<DiceData1> incoming)
    {
        GameObject deckButton = Hud.Find("Deck_BTN");
        Transform target = deckButton != null ? deckButton.transform : null;
        bool committed = false;
        try
        {
            yield return DebuffFeedback.PlayArrival(enemy, incoming, target, rollSlotParent, NormalDiceFace());
            deckManager.masterDeck.AddRange(incoming);
            committed = true;
            deckManager.PrepareDeckForNewStage();
            StartNewRound(returnPreviousDiceToDiscard: false);
            yield return DebuffFeedback.PlayFirstDraw(activeDiceList, target);
            FigureEffectManager.Instance?.EvaluateLowHPTriggers(this, shopManager);
        }
        finally
        {
            // 연출 도중 중단돼도 지급 예정 주사위를 잃지 않는다.
            if (!committed) deckManager.masterDeck.AddRange(incoming);
            DebuffFeedback.EndIntro();
            isStartingCombat = false;
            HandleDiceChanged();
        }
        // 첫 손패가 제자리에 놓인 뒤 뽑을 때 발동한 디버프를 보여 준다.
        Debuffs.FlushDrawTriggers();
    }

    // 보스 등장 연출에서 가짜 주사위로 바뀌기 전에 보여 줄 일반 주사위 눈(6).
    Sprite NormalDiceFace()
    {
        Dice template = dicePrefab != null ? dicePrefab.GetComponent<Dice>() : null;
        if (template == null || template.diceFaceSprites == null || template.diceFaceSprites.Length == 0) return null;
        return template.diceFaceSprites[template.diceFaceSprites.Length - 1];
    }

    // 판 밖 연출(조우 제물 등)에서 덱 주사위를 판 위 모습 그대로 그릴 그림과 색. 디버프 주사위는 전용 그림을 쓴다.
    public Sprite DeckDiePreview(DiceData1 die, out Color tint)
    {
        tint = Color.white;
        if (die == null) return null;
        if (die.IsDebuff) return DebuffFeedback.DieSprite(die);
        Dice template = dicePrefab != null ? dicePrefab.GetComponent<Dice>() : null;
        return template != null ? template.PreviewFace(die, out tint) : null;
    }

    void StartNewRound(bool isFromLoad = false, bool returnPreviousDiceToDiscard = true)
    {
        isCalculating = false;

        ui?.HideResult();
        currentRerolls = 0;

        if (!isFromLoad)
        {
            turnContext.ResetForNewTurn(); // 로드해서 들어올 때는 증발하지 않도록 스킵
        }

        board.SpawnDice(returnPreviousDiceToDiscard, currentStage, applyDrawEffects: !isFromLoad);
        // 악마주사위 1페이즈 장난의 저주: 매 턴 보드의 주사위 1개에 저주를 건다. 지난 턴의 저주는 풀린다.
        // 타락한 뒤(2페이즈)에는 새 저주를 걸지 않는다.
        if (!isFromLoad && DevilDiceBoss.IsActive(enemy))
        {
            DevilDiceBoss.ClearCurses(deckManager.masterDeck);
            if (DevilDiceBoss.Phase(enemy) < 2) StartDevilCurse();
        }
        HandleDiceChanged();
        // 전투 시작 연출 중이면 첫 드로우 연출이 끝난 뒤 PlayCombatIntro가 보여 준다.
        if (!isStartingCombat) StartCoroutine(FlushDrawTriggersAfter(0.15f));

        //주사위 세팅이 끝나고 새로운 라운드(턴)가 본격적으로 시작되는 시점
        // 이어하기는 새 라운드 발동 효과를 다시 지급하지 않음
        if (!isFromLoad && FigureEffectManager.Instance != null)
        {
            FigureEffectManager.Instance.EvaluateRoundStartTriggers(this, shopManager);
        }
    }

    // 장난의 저주: 대상 주사위를 고른 뒤 연출(보스 오라 → 보라 안개 → 주사위 변신)을 보여 주고, 안개가 닿는 순간 실제로 바꾼다.
    // 연출 동안에는 굴리기·킵을 막는다(isCalculating). StartNewRound의 HandleDiceChanged보다 먼저 막아 버튼이 켜지지 않게 한다.
    void StartDevilCurse()
    {
        Dice target = DevilDiceBoss.PickCurseTarget(board.ActiveDice, out DebuffDiceType type);
        if (target == null) return;
        isCalculating = true;
        StartCoroutine(PlayDevilCurse(target, type));
    }

    IEnumerator PlayDevilCurse(Dice target, DebuffDiceType type)
    {
        DevilDiceBoss.PlayCurseCast(enemy);
        yield return DebuffFeedback.PlayDevilCurse(enemy, target, () => DevilDiceBoss.ApplyCurse(target, type, Debuffs.CreateLooseDebuff));
        isCalculating = false;
        HandleDiceChanged();
    }

    public int RemainingRerolls => Mathf.Max(0, maxRerolls + snackBonusRerolls + figureBonusRerolls - turnContext.debuffRerollPenalty - currentRerolls);

    private IEnumerator FlushDrawTriggersAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        Debuffs.FlushDrawTriggers();
    }

    public void ForceUpdateUI() => HandleDiceChanged();

    public bool TryReplaceUnkeptDiceFromDeck()
    {
        if (board == null || IsDiceInputLocked) return false;
        if (ShopManager.IsShopOpen || FigureDetailPanel.IsPanelOpen || DebuffDetailPanel.IsPanelOpen || LootSelectionPanel.IsPanelOpen) return false;
        if (!board.ReplaceUnkeptDiceFromDeck()) return false;

        isRolling = true;
        ui?.SetRollButtonInteractable(false);
        ui?.SetFinishButtonInteractable(false);
        if (CameraShake.Instance != null) CameraShake.Instance.Shake(0.1f, 0.1f);
        StartCoroutine(HandleDiceChangedDelayed());
        StartCoroutine(FlushDrawTriggersAfter(0.5f)); // 새로 뽑힌 주사위가 다 굴러간 뒤
        return true;
    }

    // [가니쉬] 손(보드)의 디버프 주사위를 최대 count개 정화한다. 디버프는 덱에서 영구히 빼고, 그 자리는 이번 전투 한정 일반 주사위로 바꾼다.
    // 장난의 저주로 그 턴만 바뀐 주사위는 원래 주사위로 되돌린다. 덱 정리는 즉시, 보드 주사위 교체는 연출이 닿는 순간(swap) 한다.
    // 연출 동안 굴리기·끝내기를 막는다(포춘쿠키 TryReplaceUnkeptDiceFromDeck와 같은 흐름).
    public bool TryPurifyDebuffDice(int count, Transform origin)
    {
        if (board == null || count <= 0 || IsDiceInputLocked) return false;
        List<Dice> targets = board.PickDebuffDice(count);
        if (targets.Count == 0) return false;

        isRolling = true;
        ui?.SetRollButtonInteractable(false);
        ui?.SetFinishButtonInteractable(false);

        for (int i = 0; i < targets.Count; i++)
        {
            Dice die = targets[i];
            DiceData1 debuff = die.myData;
            bool devilSwap = DevilDiceBoss.IsSwapped(debuff);
            DiceData1 replacement;
            if (devilSwap) replacement = DevilDiceBoss.OriginalOf(debuff);
            else
            {
                Debuffs.ForgetDebuff(debuff);
                replacement = CreateGarnishGiftDice();
                deckManager.masterDeck.Add(replacement);
            }

            DebuffFeedback.PlayGarnishPurify(origin, die, i * DebuffFeedback.PurifyStagger, () =>
            {
                if (board != null && board.PurifyDebuffDice(die, debuff, replacement) && devilSwap) DevilDiceBoss.ForgetSwap(debuff);
                DebuffTrackerHud.Instance?.Refresh();
            });
        }

        StartCoroutine(FinishGarnishPurify(DebuffFeedback.GarnishPurifyDuration(targets.Count)));
        return true;
    }

    private IEnumerator FinishGarnishPurify(float duration)
    {
        yield return new WaitForSecondsRealtime(duration);
        yield return HandleDiceChangedDelayed(); // 새 주사위 굴림 연출이 끝난 뒤 입력을 푼다
    }

    // 가니쉬가 줄 이번 전투 한정 주사위: 보상과 같은 일반 주사위 풀(디버프·여정 주사위 제외)에서 무작위 1개.
    private DiceData1 CreateGarnishGiftDice()
    {
        var pool = new List<DiceItemSO>();
        void Add(DiceItemSO item)
        {
            if (item != null && item.debuffType == DebuffDiceType.None && !item.isJourneyDice && !pool.Contains(item)) pool.Add(item);
        }
        RewardAssetCatalog catalog = lootSelectionPanel != null ? lootSelectionPanel.rewardCatalog : null;
        if (catalog != null)
            foreach (var entry in catalog.dice) if (entry != null) Add(entry.dice);
        if (pool.Count == 0 && lootSelectionPanel != null && lootSelectionPanel.dicePool != null)
            foreach (var item in lootSelectionPanel.dicePool) Add(item);

        DiceData1 gift = pool.Count > 0 ? pool[UnityEngine.Random.Range(0, pool.Count)].CreateDiceData() : new DiceData1();
        gift.isFightOnlyGift = true;
        return gift;
    }

    public void OnRollButtonClick()
    {
        // 결산 중(isCalculating)일 때 리롤 진입 완벽 차단 방어막 추가
        if (IsDiceInputLocked || RemainingRerolls <= 0 || ShopManager.IsShopOpen || FigureDetailPanel.IsPanelOpen || DebuffDetailPanel.IsPanelOpen || LootSelectionPanel.IsPanelOpen) return;

        GameSaveManager.Instance?.SaveGame(this, InventoryManager.Instance, shopManager); // 강제 종료 시에도 굴리기 전 정상 상태 유지
        isRolling = true; // 굴림 상태 켜기
        ui?.SetRollButtonInteractable(false);   //즉시 버튼 비활성화
        ui?.SetFinishButtonInteractable(false); //주사위가 굴러가는 동안 끝내기 버튼도 막기

        //리롤 버튼 클릭 및 주사위 굴러가는 소리

        CameraShake.Instance.Shake(0.1f, 0.1f);

        board.RollUnkept();

        // 클로버 스탬프: 이번에 굴러간(킵 안 된) 클로버 주사위마다 30%씩 따로 굴려, 하나라도 맞으면 리롤 횟수 유지(최대 1회)
        bool keepRerollCharge = false;
        foreach (var d in board.ActiveDice)
        {
            if (d == null || d.isKept || d.myData == null || d.myData.stampType != StampType.Clover) continue;
            if (UnityEngine.Random.Range(0, 100) < TurnCalculator.CloverKeepChancePercent) keepRerollCharge = true;
        }
        if (!keepRerollCharge)
            currentRerolls++;

        //리롤 시 발동(OnDiceReroll)하는 6번 카테고리 피규어 발동
        if (FigureEffectManager.Instance != null)
        {
            FigureEffectManager.Instance.EvaluateRerollTriggers(this, shopManager);
        }

        StartCoroutine(HandleDiceChangedDelayed());
    }

    public void OnFinishButtonClick()
    {
        if (IsDiceInputLocked || ShopManager.IsShopOpen || FigureDetailPanel.IsPanelOpen || DebuffDetailPanel.IsPanelOpen || LootSelectionPanel.IsPanelOpen) return;

        // 버튼 상태와 별개로 직접 호출도 5개 킵 조건을 검증합니다.
        board.SyncKeepSlots(out int keptCount, out _);
        if (keptCount != 5) return;

        GameSaveManager.Instance?.SaveGame(this, InventoryManager.Instance, shopManager); // 정산 도중 종료하면 직전 정상 상태로 복원

        figureBonusRerolls = 0;

        isCalculating = true; //결산 연출 시작
        ui?.SetRollButtonInteractable(false);   //즉시 버튼 비활성화
        ui?.SetFinishButtonInteractable(false); //즉시 버튼 비활성화

        //끝내기 버튼을 누르는 순간 화면 전체를 묵직하게 흔듭니다.
        CameraShake.Instance.Shake(0.3f, 0.2f);

        // 끝내기 버튼 자체도 크게 튕기게 만들어 누르는 손맛을 줍니다.
        if (ui != null && ui.finishButton != null)
        {
            ui.finishButton.transform.DOKill(true);
            ui.finishButton.transform.DOPunchScale(new Vector3(0.2f, 0.2f, 0f), 0.3f, 5, 0.5f);
        }

        // 실제 연산 로직은 코루틴으로 넘겨서 실행합니다.
        StartCoroutine(FinishTurnRoutine());
    }


    IEnumerator FinishTurnRoutine()
    {
        isResolvingTurn = true;
        try { yield return CombatFlowController.ResolveTurn(this); }
        finally { isResolvingTurn = false; }
    }

    // 턴 결산(CombatFlowController.ResolveTurn)이 쓰는 값. 목록은 매 턴 새로 만들지 않고 다시 쓴다.
    internal List<Dice> KeptDice => keptDice;
    internal List<int> KeptValues => keptValues;
    internal List<DiceScoreBonus> DiceScoreBonuses => diceScoreBonuses;
    internal TurnResolutionPresenter ResolutionPresenter => resolutionPresenter;


    //티켓 아이템 먹었을 때 호출할 함수
    public void UpgradeHand(HandType handType, float amount)
    {
        HandMult(handType) *= amount;
    }

    // 티켓으로 올린 족보 배수를 인스펙터 기본값으로 되돌린다 (재시작, 심연의 딜러)
    public void ResetHandMultipliers()
    {
        if (defaultHandMultipliers == null) return;
        for (int i = 0; i < AllHandTypes.Length; i++)
            HandMult(AllHandTypes[i]) = defaultHandMultipliers[i];
    }

    // 티켓 도감에 보여줄 현재 배수
    public float GetHandMultiplier(HandType handType) => HandMult(handType);

    // 족보 종류별 배수 칸. 티켓 강화·도감·되돌리기가 모두 이 한 곳을 거친다.
    // 없는 족보 값이면 임시 칸(1배)을 돌려줘서 실제 배수는 바뀌지 않는다.
    ref float HandMult(HandType handType)
    {
        switch (handType)
        {
            case HandType.HighCard: return ref multHighCard;
            case HandType.OnePair: return ref multOnePair;
            case HandType.TwoPair: return ref multTwoPair;
            case HandType.Triple: return ref multTriple;
            case HandType.FullHouse: return ref multFullHouse;
            case HandType.FourOfAKind: return ref multFourOfAKind;
            case HandType.Straight: return ref multStraight;
            case HandType.Yacht: return ref multYacht;
            default:
                unknownHandMult = 1.0f;
                return ref unknownHandMult;
        }
    }

    public void OnEnemyKilled()
    {
        if (enemy == null || !enemy.IsDead || isStageClearing || enemyDeathHandled)
            return;
        enemyDeathHandled = true;

        // 최종보스 1페이즈: 쓰러뜨려도 보상·클리어 대신 각성(2페이즈)으로 넘어간다.
        if (DevilDiceBoss.ShouldAwaken(enemy))
        {
            isCalculating = true; // 각성이 끝나고 새 턴이 시작될 때까지 입력을 막는다
            StartCoroutine(AwakenDevilRoutine(enemy));
            return;
        }

        // 포획 보상으로 새 피규어를 얻기 전에 기존 보유 피규어의 처치 수 기록
        FigureEffectManager.Instance?.RecordEnemyKill(this);

        // 포획 성공 여부를 실제로 계산해서 저장
        pendingPeppermintSuccess = CaptureResolver.CheckCaptureSuccess(
            enemy,
            snackBonusFigureDropRate,
            isPeppermintActive
        );

        bool showCapture = pendingPeppermintSuccess &&
            peppermintCaptureEffect != null &&
            peppermintCaptureCenter != null &&
            peppermintVisualPrefab != null;
        StartCoroutine(PlayEnemyDeathThenClear(enemy, showCapture));
    }

    private IEnumerator PlayEnemyDeathThenClear(Enemy defeatedEnemy, bool showCapture)
    {
        // 사망 판정·포획 확률은 OnEnemyKilled에서 한 번만 처리합니다.
        // 연출 시작 전에 피격/색상/Animator를 정리하여 흡수 도중 사라지는 충돌을 막습니다.
        if (defeatedEnemy == null) yield break;
        // 사망은 이미 확정했지만 마지막 타격의 섬광/화염/다크가 끝날 때까지 유지합니다.
        yield return defeatedEnemy.WaitForHitPresentation();
        if (defeatedEnemy == null || enemy != defeatedEnemy || !defeatedEnemy.BeginDeathPresentation()) yield break;

        // 공허 바이옴 보스(최종 보스) 처치: 보상 창·클리어 효과음 없이 처치 연출에서 바로 엔딩으로 이어진다.
        bool finalVictory = IsFinalVictory;
        if (finalVictory)
        {
            isStageClearing = true; // 연출 동안 다른 클리어 처리·입력을 막는다
            // 처치 시트의 조각이 흩어지기 시작할 때부터 음악을 줄인다(포획 연출이면 포획이 끝난 뒤 줄인다).
            if (!showCapture) StartCoroutine(FadeBgmForFinalVictory(defeatedEnemy));
        }

        if (showCapture)
        {
            yield return peppermintCaptureEffect.PlayCapture(
                defeatedEnemy.transform,
                peppermintCaptureCenter.position,
                peppermintVisualPrefab);
            if (defeatedEnemy != null) defeatedEnemy.gameObject.SetActive(false);
        }
        else
        {
            // 포획 연출 참조가 누락되어도 일반 사망 후 정상적으로 보상을 지급합니다.
            yield return defeatedEnemy.PlayNormalDeathPresentation();
        }

        if (finalVictory)
        {
            if (showCapture) BGMManager.Instance?.FadeOut(FinalBgmFadeOut);
            yield return PlayFinalVictoryRoutine();
            yield break;
        }

        ProcessStageClear(false);
    }

    // ===== 최종 보스 처치 → 엔딩 크레딧 → 결과 판 =====

    const float FinalBgmFadeOut = 1.5f;
    const float FinalFadeToBlack = 1.2f;
    const float FinalBlackHold = 0.6f;
    const float FinalEndingBgmFadeIn = 2f;
    const float FinalFadeFromBlack = 0.8f;

    // 공허 바이옴에서 몬스터를 쓰러뜨리면 게임 클리어다(ProcessStageClear의 공허 분기와 같은 조건).
    bool IsFinalVictory => currentBiome != null && currentBiome.biomeType == BiomeType.Void;

    // 타락한 악마주사위 처치 시트가 있으면 조각이 흩어지기 시작하는 시각에, 없으면 바로 음악을 줄인다.
    private IEnumerator FadeBgmForFinalVictory(Enemy boss)
    {
        bool sheet = boss != null && boss.CurrentBossAbility == BossAbilityType.DevilDice && boss.DevilAwakened && DebuffFeedback.HasDevilDeathFrames(boss);
        if (sheet)
        {
            float wait = DebuffFeedback.DevilDeathScatterStart;
            while (wait > 0f) { wait -= Time.unscaledDeltaTime; yield return null; }
        }
        BGMManager.Instance?.FadeOut(FinalBgmFadeOut);
    }

    // 처치 연출이 끝나는 순간 끊지 않고 화면을 검게 덮은 뒤 엔딩 크레딧을 올리고, 마지막에 결과 판(GAME CLEAR)을 보여 준다.
    // 해금·세이브 삭제는 화면이 검게 덮인 직후에 해서, 크레딧 도중 게임을 꺼도 클리어가 기록된다.
    private IEnumerator PlayFinalVictoryRoutine()
    {
        isStageClearing = true;
        EndingCreditsRoll roll = EndingCreditsRoll.Create(); // 만들자마자 입력을 막는다
        yield return roll.FadeToBlack(FinalFadeToBlack);

        // 검은 화면 아래에서 전투 정리(ProcessStageClear의 공허 분기 전 처리와 같다. 사라지는 연출·효과음만 뺀다)
        ClearCombatAftermath(showVanish: false);
        UnlockConditionManager.Unlock(UnlockFlag.BeatVoidBiom);
        GameSaveManager.Instance?.DeleteSave();

        yield return roll.Wait(FinalBlackHold);
        CreditsData data = CreditsData.Load();
        if (data != null && data.endingBgm != null) BGMManager.Instance?.PlayWithFadeIn(data.endingBgm, FinalEndingBgmFadeIn);

        yield return roll.PlayRoll(data);

        // 결과 판을 검은 화면 아래에 띄운 뒤 걷어 낸다(결과 판 코드는 그대로).
        ShowGameClear();
        yield return roll.FadeFromBlack(FinalFadeFromBlack);
        roll.Close();
    }

    // 악마주사위 각성: 이번 턴 결산(폭탄 연쇄 등)과 굴림이 모두 끝난 뒤 타락한 모습으로 되살아나 2페이즈 체력을 채우고,
    // 악마의 눈을 굴리고 타락의 낙인을 넣은 다음 새 턴을 시작한다.
    // 각성 컷신(DebuffFeedback.PlayDevilAwaken, 약 10초): 눈 감으며 쓰러짐 → 보라 오라와 떠오름 → 눈 뜸·대사 → 각성 애니메이션 → 흰 플래시 아래에서 AwakenDevil → PHASE 2 제목.
    private IEnumerator AwakenDevilRoutine(Enemy boss)
    {
        while (isResolvingTurn || isRolling) yield return null;
        yield return boss.WaitForHitPresentation();
        if (boss == null || enemy != boss || currentPlayerHP <= 0) yield break;

        int phase2Hp = Enemy.DevilPhase2Hp(boss.MaxHP); // 1페이즈 체력 × 배수(개발자 키 모드면 프리셋 값)
        // 변신음(Devil_Energy_Rise)은 컷신이 껍질이 터질 때 낸다.
        // 체력 바는 각성 순간 비워 둔 채로 두고, 컷신이 보스가 자리 잡은 뒤 천천히 채운다(DebuffFeedback.PlayDevilAwaken).
        yield return DebuffFeedback.PlayDevilAwaken(boss, () => boss.AwakenDevil(phase2Hp, playFx: false, refillBar: false));
        if (boss == null || enemy != boss) yield break;
        enemyDeathHandled = false;
        ToastPopupController.Instance?.ShowToast(LocalizationManager.GetSys("SYS_DEVIL_PHASE2", "악마주사위: 이제 원페어·투페어는 피해를 주지 못합니다!"));
        yield return new WaitForSeconds(1.4f);

        // 악마의 눈: 2페이즈 첫 공격의 턴 수와 공격력을 정한다.
        DevilDiceBoss.RollPattern(boss);
        yield return new WaitForSeconds(0.8f);

        yield return PlayDevilBrand();
        GameSaveManager.Instance?.SaveGame(this, InventoryManager.Instance, shopManager);
        StartNewRound();
    }

    // 타락한 악마주사위(2페이즈) 타락의 낙인: 다음 턴을 시작하기 전에 가시·저주 디버프 주사위를 덱에 넣는다(이번 전투 한정).
    // 보스가 입을 벌려 검붉은 연기를 뱉고, 연기가 테이블 가운데로 내려가 그 속에서 디버프 주사위가 나타난 뒤 덱으로 들어간다(DebuffFeedback.PlayDevilSpit).
    // 넣은 주사위는 뽑을 더미에도 섞어 바로 나올 수 있게 한다.
    internal IEnumerator PlayDevilBrand()
    {
        if (!DevilDiceBoss.IsActive(enemy) || DevilDiceBoss.Phase(enemy) < 2 || currentPlayerHP <= 0) yield break;
        int count = BalanceConfig.Current.devilBrandCount;
        if (count <= 0) yield break;

        List<DiceData1> incoming = Debuffs.AddDevilBrandDebuffs(count);
        foreach (var die in incoming) deckManager.masterDeck.Remove(die);
        GameObject deckButton = Hud.Find("Deck_BTN");
        Transform target = deckButton != null ? deckButton.transform : null;
        bool committed = false;
        try
        {
            yield return DebuffFeedback.PlayDevilSpit(enemy, incoming, target, rollSlotParent);
            CommitBrand(incoming);
            committed = true;
        }
        finally
        {
            // 연출 도중 중단돼도 넣을 주사위를 잃지 않는다.
            if (!committed) CommitBrand(incoming);
        }
    }

    void CommitBrand(List<DiceData1> incoming)
    {
        foreach (var die in incoming)
        {
            deckManager.masterDeck.Add(die);
            deckManager.drawPile.Insert(UnityEngine.Random.Range(0, deckManager.drawPile.Count + 1), die);
        }
        DebuffTrackerHud.Instance?.Refresh();
        HandleDiceChanged();
    }

    // --- 스테이지 클리어 공통 시스템 ---

    public void ProcessStageClear(bool fromPeppermint)
    {
        if (isStageClearing) return; //이미 클리어 처리 중이면 중복 실행 방지
        isStageClearing = true;
        StartCoroutine(PlayStageClearSfxDelayed());
        ClearCombatAftermath(showVanish: true);

        // 공허 바이옴에서 보스를 잡았다면 최종 게임 클리어 처리
        // (처치 연출에서 넘어오는 경우는 PlayFinalVictoryRoutine이 엔딩 크레딧과 함께 처리한다)
        if (currentBiome != null && currentBiome.biomeType == BiomeType.Void)
        {
            UnlockConditionManager.Unlock(UnlockFlag.BeatVoidBiom);
            ShowGameClear();
            return;
        }

        // 보스 전용 BGM을 틀었던 전투면 런이 이어지므로 바이옴 BGM으로 되돌린다.
        if (enemy != null && enemy.CurrentMonsterData != null && enemy.CurrentMonsterData.bossBGM != null
            && currentBiome != null && currentBiome.biomeBGM != null)
            BGMManager.Instance?.ChangeBGM(currentBiome.biomeBGM);

        // 처치 골드, 보스 처치 회복, 클리어 피규어 효과, 피규어 획득은 StageClearRewards가 이 순서대로 준다.
        StageClearRewards.Give(this, pendingPeppermintSuccess);

        Invoke(nameof(ShowClownEvent), 1.0f);
    }

    // 전투에서 이긴 뒤 공통 정리: 붉은 배경, 이번 전투 한정 디버프, 숙원의 방랑자 체력.
    // showVanish가 false면(엔딩으로 넘어갈 때) 디버프가 사라지는 연출만 생략한다.
    private void ClearCombatAftermath(bool showVanish)
    {
        // 타락한 악마주사위(2페이즈)의 붉은 배경을 걷는다(테스트로 첫 전투에서 잡고 지도로 돌아가는 경우 포함).
        DebuffFeedback.SetDevilBackground(false);

        // 이번 전투 한정 디버프(도둑·족쇄)와 가니쉬가 준 이번 전투 한정 주사위를 제거하고, 왼쪽 위 디버프 표시에서 연기처럼 사라지는 모습을 보여 준다.
        var vanishing = new List<DiceData1>();
        foreach (var die in deckManager.masterDeck)
            if (die != null && (die.IsTemporaryDebuff || Debuffs.IsFightOnly(die) || die.isFightOnlyGift)) vanishing.Add(die);
        RemoveCombatDebuffs(temporaryOnly: true);
        Debuffs.RemoveFightOnlyDebuffs();
        Debuffs.RemoveFightOnlyGifts();
        currentCombatDebuffs.Clear();
        DevilDiceBoss.ClearCurses(deckManager.masterDeck);
        if (showVanish && vanishing.Count > 0)
        {
            GameObject deckButton = Hud.Find("Deck_BTN");
            DebuffFeedback.PlayTemporaryVanish(deckButton != null ? deckButton.transform : null, vanishing);
        }
        DebuffTrackerHud.Instance?.Refresh();

        // 숙원의 방랑자: 체력 1로 버틴 전투에서 이겼으므로 전투 전 체력으로 되돌린다.
        if (wandererRestoreHP > 0)
        {
            currentPlayerHP = Mathf.Min(wandererRestoreHP, playerMaxHP);
            wandererRestoreHP = 0;
            UpdateMainUI("");
        }
    }

    // 몇 번째 바이옴인지(0부터).
    public int CurrentBiomeTier => stageProgression.biomeIndex;

    // 이 바이옴에서 이미 치른 전투 수(지금 전투 제외). 지나친 노드는 싸우지 않았으므로 방문 기록만 센다.
    public int CombatsClearedInBiome
    {
        get
        {
            int count = 0;
            List<int> visited = stageProgression.visitedNodeIds;
            if (visited == null) return 0;
            for (int i = 0; i < visited.Count; i++)
            {
                int id = visited[i];
                if (id == stageProgression.currentNodeId) continue;
                MapNode node = stageProgression.FindNode(id);
                // 전투 칸(일반·엘리트·차원문)에 보스까지 센다. MapTableData.IsCombatNode는 보스를 빼므로 따로 더한다.
                if (node != null && (MapTableData.IsCombatNode(node.type) || node.type == MapNodeType.Boss)) count++;
            }
            return count;
        }
    }

    // 캐릭터 선택에서 고른 시작 체력. 고르지 않고 들어왔으면 기본 최대 체력.
    // 캐릭터 선택에서 고른 캐릭터의 전용 주사위. 없으면(폰 바르한·튜토리얼 등) 기본 주사위로 시작한다.
    public static DiceItemSO StartingCharacterDie => CharacterStatus.Selected != null ? CharacterStatus.Selected.Dice : null;

    public static int StartingMaxHP => CharacterStatus.Selected != null && CharacterStatus.Selected.HP > 0
        ? CharacterStatus.Selected.HP
        : BalanceConfig.Current.playerMaxHP;

    private void GrantStartingFigure()
    {
        FigureItemSO figure = CharacterStatus.Selected?.Figure;
        if (figure != null) InventoryManager.Instance?.AddItem(figure);
    }

    // 새 판 시작 간식: 페퍼민트·스테이크(BalanceConfig.startPeppermint·startSteak). 같은 간식은 한 칸에 겹친다.
    // 튜토리얼 모드는 정해진 흐름을 바꾸지 않도록 주지 않는다.
    private void GrantStartingSnacks()
    {
        if (TutorialMode.Active || InventoryManager.Instance == null) return;
        BalanceConfig cfg = BalanceConfig.Current;
        GrantStartingSnack(SnackType.Peppermint, cfg.startPeppermint);
        GrantStartingSnack(SnackType.Steak, cfg.startSteak);
    }

    // 튜토리얼(TutorialOverlay)이 페퍼민트 안내 때 한 개를 줄 때도 쓴다.
    public void GrantStartingSnack(SnackType type, int count)
    {
        if (count <= 0) return;
        SnackItemSO snack = null;
        if (shopManager != null && shopManager.allItemsPool != null)
        {
            foreach (BaseItemDataSO item in shopManager.allItemsPool)
            {
                if (item is SnackItemSO s && s.snackType == type) { snack = s; break; }
            }
        }
        if (snack == null)
        {
            Debug.LogWarning($"[StartSnack] 상점 아이템 목록에 {type} 간식이 없어 시작 간식을 주지 못했습니다.");
            return;
        }
        for (int i = 0; i < count; i++) InventoryManager.Instance.AddItem(snack);
    }

    // 몬스터 처치 1초 뒤 ProcessStageClear가 Invoke로 부른다(이름으로 불리므로 이름을 바꾸지 않는다).
    // 조우자는 지도의 조우 칸에서만 나오므로 여기서는 전리품 선택만 띄운다.
    public void ShowClownEvent()
    {
        ShowLootSelection();
    }

    internal void ShowGameClear(bool demo = false)
    {
        string message = demo
            ? LocalizationManager.GetUi(
                "UI_DEMO_CLEAR",
                "<color=#00FF00>DEMO CLEAR!</color>\n\n축하합니다!\n체험판의 세 바이옴을 모두 정복했습니다!\n이어지는 모험은 정식 출시에서 만나요!")
            : LocalizationManager.GetUi(
                "UI_GAME_CLEAR",
                "<color=#00FF00>GAME CLEAR!</color>\n\n축하합니다!\n모든 시련을 이겨내고 공허를 정복했습니다!");

        // 클리어 판은 게임오버 판과 같은 오브젝트다. 새 결과 판 모양을 입힐 수 있으면
        // 제목(명판 한 줄)·축하 문구·결과를 나눠 채우고, 아니면 예전처럼 명판 글자에 문구를 통째로 넣는다.
        bool shown = gameOverPanel != null && gameClearPanel == gameOverPanel.gameObject
            && gameOverPanel.SetupGameClear(currentStage, message);
        if (!shown)
        {
            if (gameClearPanel != null)
            {
                gameClearPanel.SetActive(true);
            }

            if (gameClearText != null)
            {
                gameClearText.text = message;
            }
        }

        // 게임을 완전히 클리어했으므로 기존 세이브 데이터는 초기화(삭제)
        if (GameSaveManager.Instance != null)
        {
            GameSaveManager.Instance.DeleteSave();
        }
    }

    private void OnGameClearMainButtonClick()
    {
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby");
    }

    public void ShowLootSelection()
    {
        if (lootSelectionPanel != null)
        {
            lootSelectionPanel.OpenSelection(this);
        }
        else
        {
            PromptShopChoice();
        }
    }

    private void HideResultAfterFailure() { if (!ShopManager.IsShopOpen && !enemy.IsDead) ui?.HideResult(); }


    private IEnumerator HandleDiceChangedDelayed()
    {
        yield return new WaitForSeconds(0.5f);
        isRolling = false;
        HandleDiceChanged();
    }

    void HandleDiceChanged()
    {
        if (TeaserMode.Active) return; // 티저 씬의 연출용 주사위는 보드·버튼 상태와 무관하다

        board.SyncKeepSlots(out int keptCount, out bool hasDiceToRoll);
        UpdateMainUI("");
        bool canAct = !IsDiceInputLocked;

        ui?.SetRollButtonInteractable(canAct && RemainingRerolls > 0 && hasDiceToRoll);

        ui?.SetFinishButtonInteractable(canAct && keptCount == 5);

        OnDeckUpdateNeeded?.Invoke();
    }

    //CombatFlowController 전용 도우미 함수들
    public void InvokeRestartGame(float time) { Invoke(nameof(RestartGame), time); }

    //매개변수가 있는 함수를 안전하게 지연 실행하기 위해 코루틴으로 교체
    public void InvokeStartNewRound(float floatTime) { StartCoroutine(StartNewRoundCoroutine(floatTime)); }
    private IEnumerator StartNewRoundCoroutine(float time)
    {
        yield return new WaitForSeconds(time);
        StartNewRound();
    }
    public void PlayPlayerHurtSound()
    {
        if (playerHurtAudioEvent != null)
        {
            if (AudioControl.Instance != null)
            {
                AudioControl.Instance.PlaySFX(playerHurtAudioEvent);
                return;
            }

            if (sfxSource != null)
                playerHurtAudioEvent.PlayOneShot(sfxSource);
            return;
        }

        Sfx.Play(SfxId.Player_Hurt);
    }

    IEnumerator PlayStageClearSfxDelayed()
    {
        yield return new WaitForSeconds(0.4f);
        Sfx.Play(SfxId.Stage_Clear);
    }

    private readonly MainUIPresenter mainUIPresenter = new MainUIPresenter();

    public void UpdateMainUI(string handName)
    {
        // 기존 호출부 호환을 위해 매개변수를 유지합니다. 표시명은 현재 킵 상태에서 갱신합니다.
        flameDamageThisTurn = figureBonusFlameDamage; // 화상 데미지 상태 저장 연동
        mainUIPresenter.Refresh(this);
    }

    public void PromptShopChoice() { ui?.HideResult(); ui?.ShowShopChoice(); }
    public void GoToShop() { ui?.HideShopChoice(); shopManager?.OpenShop(); }
    // 전투 후 "상점 갈래?" 선택에서 다음으로 넘어가기 버튼(Awake에서 연결). 지도로 돌아가거나 보스 처치 후면 바이옴 선택으로 간다.
    public void SkipShopAndNextStage()
    {
        ui?.HideShopChoice();
        OnShopClosedDuringMap();
    }

    // 바이옴 선택 버튼을 눌렀을 때 실행될 함수
    public void ApplySelectedBiome(BiomeType selectedType)
    {
        if (biomeSelectionPanel != null) biomeSelectionPanel.ClosePanel();

        stageProgression.SetNewBiome(biomeList, selectedType); // 이관된 로직
        // 비차원(Void)도 지도로 진행한다. 적·엘리트 노드는 MapGenerator 가 차원문으로 바꾼다.
        MapTableData table = GetMapTable();
        stageProgression.BeginBiome(table, selectedType);
        MapFlow.ShowMapScreen();

        if (GameSaveManager.Instance != null)
            GameSaveManager.Instance.SaveGame(this, InventoryManager.Instance, shopManager);
    }


    public void GoToMainMenu()
    {
        if (isStartingCombat) return;
        if (GameSaveManager.Instance != null)
        {
            GameSaveManager.Instance.SaveGame(this, InventoryManager.Instance, shopManager);
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene("Lobby");
    }

    //재시작
    public void RestartGame()
    {
        if (isStartingCombat) return;
        permanentFigureMultiplier = 0f;
        permanentFigureChips = 0;
        rewardLegendaryPity = 0;
        //재시작시 가짜 주사위 참조 안전하게 비우기
        currentCombatDebuffs.Clear();
        Debuffs.DropDrawTriggers(); // 골드는 아래에서 초기값으로 다시 맞춘다

        // 낡은 변수 대신 우리가 만든 상태 초기화 함수를 씀
        playerStatus.ResetStatus(StartingMaxHP);

        //덱 초기화 (상점에서 샀던 특수 주사위들을 모두 버리고 캐릭터 주사위 11개 + 여정 주사위 1개로)
        deckManager.InitializeMasterDeck(JourneyDice.FindSource(), StartingCharacterDie, CharacterStatus.Selected?.StartingDeckSlots);

        //골드 초기화 (ShopManager 참조)
        if (shopManager != null)
        {
            shopManager.currentGold = BalanceConfig.Current.startGold; // 초기 소지금
            ui?.UpdateGoldUI(shopManager.currentGold);
            // 재시작 및 메인 이동 시 초기 소지금 카운팅 연출 실행 (또는 초기화용)
            if (GoldCounter.Instance != null) GoldCounter.Instance.SetInstant(shopManager.currentGold);
        }

        //인벤토리 초기화 (방금 만든 함수 호출)
        InventoryManager.Instance?.ClearAllSlots();

        //스낵 및 특수 상태 버프 일괄 초기화
        turnContext.ResetForNewTurn();
        stageContext.ResetForNewStage();
        turnContext.figureBonusRerolls = 0;
        Debug.Log("게임이 완전히 초기화되었습니다. 다시 시작합니다.");
        //티켓으로 올렸던 배수를 다시 기본값으로 돌려줌
        ResetHandMultipliers();

        //몬스터 초기화
        enemy.ResetMonsterIndex();
        stageProgression.InitFirstBiome(biomeList);
        GrantStartingFigure();
        GrantStartingSnacks();
        // 새 지도로 다시 시작
        MapFlow.BeginNewMapRun();
    }

    // 최대 체력을 영구적으로 올리는 곳(피규어, 체력 아이템, 시너지)은 모두 이 함수를 거칩니다.
    // 올라간 뒤 OnMaxHPIncreased 피규어(피안화)를 한 번 발동합니다.
    public void IncreaseMaxHP(int amount, bool healCurrent = true)
    {
        if (amount <= 0) return;

        playerMaxHP += amount;
        if (healCurrent) currentPlayerHP += amount;

        FigureEffectManager.Instance?.EvaluateMaxHPIncreasedTriggers(this, shopManager);
    }

    public IEnumerator ShowGameOverPanelDelayed()
    {
        if (TeaserMode.Active) yield break;
        RemoveCombatDebuffs(temporaryOnly: true);
        currentCombatDebuffs.Clear();
        yield return new WaitForSeconds(1.2f); // "게임 오버"
        Sfx.Play(SfxId.Game_Over);

        if (gameOverPanel != null)
        {
            gameOverPanel.SetupGameOver(currentStage);
        }
    }

    // ===== 지도 =====
    // 지도 진행은 MapFlowController, 지도 화면의 HUD 배치는 TravelHudLayout이 맡습니다.
    // 아래는 바깥 스크립트(MapPanel, RestPanel, LootSelectionPanel 등)가 예전 이름 그대로 부를 수 있게 남긴 연결입니다.
    public MapTableData GetMapTable() => MapFlow.GetMapTable();
    public string GetMapStageLabel(string biomeName) => MapFlow.GetMapStageLabel(biomeName);
    public bool CanRollJourney() => MapFlow.CanRollJourney();
    public bool IsMapNodeSelectable(int nodeId) => MapFlow.IsMapNodeSelectable(nodeId);
    public void EnterMapNode(int nodeId) => MapFlow.EnterMapNode(nodeId);
    // 여정 주사위(찾기·면 그림·굴리기)는 JourneyDice가 맡는다.
    public DiceData1 GetJourneyDiceData() => JourneyDice.FindInDeck(this);
    public Sprite GetJourneyFaceSprite(DiceData1 die, int faceIndex) => JourneyDice.FaceSprite(this, die, faceIndex);
    public Sprite RandomJourneyFaceSprite() => JourneyDice.RandomFaceSprite(this);
    public JourneyRollResult RollJourneyFace() => JourneyDice.Roll(this);
    public bool ApplyJourneyResult(JourneyRollResult result, out int appliedAmount, bool deferGoldUi) => MapFlow.ApplyJourneyResult(result, out appliedAmount, deferGoldUi);
    public void ReturnToMap() => MapFlow.ReturnToMap();
    public void OnMapLootFinished() => MapFlow.OnMapLootFinished();
    public void OnShopClosedDuringMap() => MapFlow.OnShopClosedDuringMap();

    // 디버프 표시처럼 실행 중에 붙는 HUD가 기존 HUD 위치를 기준으로 자리를 잡을 때 씁니다.
    internal RectTransform HudRect(string objectName) => Hud.RectOf(objectName);

    // 이벤트는 선언한 클래스 안에서만 부를 수 있어서 MapFlowController가 이 함수로 알립니다.
    internal void RaiseMapCombatStarted() => MapCombatStarted?.Invoke();

    // 주사위 프리팹의 Dice 컴포넌트. 여정 주사위 굴림 연출이 면을 여러 번 바꿀 때 매번 꺼내지 않도록 한 번만 꺼내 둔다.
    // 이 씬의 DiceManager가 들고 있어서 씬이 바뀌면 같이 정리된다.
    Dice dicePrefabDice;
    internal Dice DicePrefabDice => dicePrefabDice != null ? dicePrefabDice : (dicePrefabDice = dicePrefab != null ? dicePrefab.GetComponent<Dice>() : null);

    public static event UnityAction<int> OnChangeMaxHP;

    /// <summary>
    /// 플레이어의 최대 체력을 변경합니다.
    /// 이벤트를 발생시킵니다.
    /// </summary>
    /// <param name="value"></param>
    public void ChangeMaxHPWithNotification(int value)
    {
        playerMaxHP = value;
        OnChangeMaxHP?.Invoke(value);
    }

    /// <summary>
    /// 플레이어의 최대 체력을 이벤트를 발생시키지 않고 조용히 변경합니다.
    /// </summary>
    /// <param name="value"></param>
    public void ChangeMaxHP(int value)
    {
        playerMaxHP = value;
    }
}
