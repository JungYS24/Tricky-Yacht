using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic; // List를 사용하기 위해 추가
using TMPro;
using DG.Tweening;

public class Enemy : MonoBehaviour
{
    [Header("참조 설정")]
    public SpriteRenderer monsterImage;
    public Slider enemyHPSlider;
    public Animator monsterAnimator;
    public GameObject deathParticlePrefab;

    //데미지 텍스트
    [Header("데미지 텍스트 설정")]
    public GameObject damageTextPrefab;
    public Canvas uiCanvas; // 데미지 텍스트가 생성될 부모 캔버스

    //몬스터 공격력을 표시할 텍스트 UI 연결용 변수
    [Header("공격력 텍스트 설정")]
    public TextMeshProUGUI attackPowerText;

    [Header("몬스터 턴 UI")]
    public TextMeshProUGUI turnText;

    [Header("피격 효과")]
    public Color hitColor = Color.red;
    public float hitEffectDuration = 0.18f;

    [Header("사망 연출")]
    public float dissolveDuration = 0.8f;
    public float punchScale = 1.12f;
    public float punchDuration = 0.08f;
    public float edgeGlowPower = 7f;
    public float normalGlowPower = 4f;
    public Color edgeColorPink = new Color(1f, 0.3f, 0.85f, 1f);
    public Color edgeColorMint = new Color(0.4f, 1f, 0.85f, 1f);

    [Header("발밑 그림자")]
    [Tooltip("몬스터를 이만큼 아래로 내려 발끝이 HP 줄 뒤로 살짝 들어가게 합니다 (월드 유닛, 0.065 = 1080p에서 약 7px)")]
    public float footSinkY = 0.065f;
    private GroundShadow footShadow;

    [Header("쉐이더 프로퍼티")]
    public string dissolveProperty = "_DissolveAmount";
    public string edgeColorAProperty = "_EdgeColorA";
    public string edgeColorBProperty = "_EdgeColorB";
    public string edgeGlowPowerProperty = "_EdgeGlowPower";


    //현재 몬스터의 능력
    public BossAbilityType CurrentBossAbility { get; private set; }

    // 세이브를 위해 몬스터가 자기 이름을 기억하게 함
    public string CurrentMonsterName { get; private set; }
    // 지금 싸우는 몬스터 데이터(보스 BGM 등 참조용)
    public MonsterDataSO CurrentMonsterData { get; private set; }
    public int CurrentMonsterIndex { get { return currentMonsterIndex; } }

    // 몬스터 출현 순서 리스트
    // 몇번 째 몬스터인지 체크
    private int currentMonsterIndex = 0;

    // 에디터 창에서는 숨기지만 DiceManager가 읽어갈 수 있도록 HideInInspector 처리
    [HideInInspector] public FigureItemSO dropFigureData;
    [HideInInspector] public float baseDropRate = 0.5f;


    public int MaxHP { get; private set; }
    public int CurrentHP { get; private set; }
    public int AttackPower { get; private set; }
    public bool IsDead { get; private set; } = false;

    //몬스터 턴 카운트 변수
    public int MaxAttackTurn { get; private set; }
    public int CurrentAttackTurn { get; private set; }

    // 예전 세이브·튜토리얼에서 쓰던 고정 공격 턴
    const int LegacyAttackTurn = 2;

    public MonsterGrade Grade { get; private set; } = MonsterGrade.Normal;
    public int DropGold { get; private set; }
    // 보스 체력이 일정 비율 이하로 내려가 공격 턴이 줄어든 상태
    public bool IsBossPhase2 { get; private set; }
    // 공격 패턴이 바뀌기 전 공격력(악마주사위 2페이즈 악마의 눈 기준값)
    public int BaseAttackPower { get; private set; }
    // 악마주사위가 1페이즈를 쓰러뜨리고 각성해 2페이즈(타락한 악마주사위)가 된 상태
    public bool DevilAwakened { get; private set; }
    // 악마주사위 애니메이터(AC_DevilDice) 파라미터
    static readonly int DevilCastHash = Animator.StringToHash("Cast");
    static readonly int DevilAngryHash = Animator.StringToHash("Angry");
    static readonly int DevilCorruptedHash = Animator.StringToHash("Corrupted");
    static readonly int DevilHitHash = Animator.StringToHash("Hit"); // 맞는 동작 트리거이자 상태 이름(AC_DevilDice_P1)
    static readonly int DevilHitDownHash = Animator.StringToHash("HitDown"); // 각성으로 이어지는 마지막 타격: 찡그려 감은 눈으로 멈춤
    static readonly int DevilIdleHash = Animator.StringToHash("IdleA");
    const float DevilIdleBasePose = 0.125f; // 평소 동작(24장)의 3번째 장: 눈 뜨고 날개 접은 기본 자세
    float devilHeldSpeed = -1f; // 등장 대사 동안 멈춰 둔 애니메이터의 원래 속도(-1이면 멈춰 있지 않음)
    bool devilAngry;
    bool devilCorrupted;

    private Material monsterRuntimeMat;
    private Vector3 originalScale;
    private Vector3 originalPosition;
    public bool useExternalDeathSequence = false;
    [Tooltip("악마주사위 최종 처치 때 일반 사망 연출 대신 재생할 파괴 이펙트")]
    [SerializeField] private DevilDiceDestroyFx devilDestroyFxPrefab;
    private Coroutine hitEffectCoroutine;
    private Coroutine hpCoroutine;
    private HpBarFx hpBarFx;
    private bool deathPresentationStarted;
    private bool deathAnimatorPaused;
    private bool deathAnimatorWasEnabled;

    //최초 크기는 무조건 Awake에서 딱 한 번만 저장!
    void Awake()
    {
        originalScale = transform.localScale;
        transform.position += Vector3.down * footSinkY;
        originalPosition = transform.position;

        // 바닥에 서 있는 느낌이 나도록 발밑 그림자 (몬스터가 바뀔 때마다 발 위치를 다시 잡음)
        footShadow = GroundShadow.Attach(monsterImage, 0.44f, 0.06f, 0.016f, 0.47f);

        // 기존 체력바 자동 할당 코드
        if (enemyHPSlider == null)
        {
            GameObject sliderObj = GameObject.Find("EnemyHPSlider");
            if (sliderObj != null)
            {
                enemyHPSlider = sliderObj.GetComponent<Slider>();
            }
        }

        BindHpBarFx();

        //공격력 텍스트 자동 할당 코드
        if (attackPowerText == null)
        {
            GameObject attackTextObj = GameObject.Find("AttackPowerText");
            if (attackTextObj != null)
            {
                attackPowerText = attackTextObj.GetComponent<TextMeshProUGUI>();
            }
        }

        if (uiCanvas == null)
        {
            GameObject canvasObj = GameObject.Find("Canvas");
            if (canvasObj != null)
            {
                uiCanvas = canvasObj.GetComponent<Canvas>();
            }
        }

        if (turnText == null)
        {
            GameObject turnTextObj = GameObject.Find("EnemyTurnText");
            if (turnTextObj != null)
            {
                turnText = turnTextObj.GetComponent<TextMeshProUGUI>();
            }
        }
    }

    public void ResetMonsterIndex()
    {
        currentMonsterIndex = 0;
    }

    public void Initialize(int currentStage, BiomeDataSO currentBiome)
    {
        StopAttackPresentation();
        ResetDeathPresentation();
        GetComponent<MonsterHitFeedback>()?.Stop();
        //만약의 사태를 대비한 기본 체력 (리스트가 비어있을 때 등)
        int finalMaxHP = 40;
        int finalAttack = 10;

        DiceManager dice = DiceManager.Instance;
        // 어떤 몬스터를 낼지는 MonsterSpawnRules가 정한다(튜토리얼 → 강제 몬스터 → 보스 → 엘리트·일반).
        MonsterDataSO nextMonsterData = MonsterSpawnRules.PickMonster(dice, currentBiome);

        CurrentMonsterData = null;
        devilCorrupted = false;
        // 선택된 몬스터(보스 혹은 일반)의 데이터를 덮어씌웁니다.
        if (nextMonsterData != null)
        {
            //이름 기억하기
            CurrentMonsterName = nextMonsterData.monsterName;
            //초기화할 때 몬스터의 능력 기억
            CurrentBossAbility = nextMonsterData.bossAbility;
            CurrentMonsterData = nextMonsterData;

            if (monsterAnimator != null && nextMonsterData.animatorController != null)
            {
                monsterAnimator.runtimeAnimatorController = nextMonsterData.animatorController;
            }
            else
            {
                if (monsterAnimator != null) monsterAnimator.runtimeAnimatorController = null;
                if (monsterImage != null) monsterImage.sprite = nextMonsterData.monsterSprite;
            }
            SetupBossPresentation(nextMonsterData);
            if (footShadow != null) footShadow.Refit(nextMonsterData.monsterSprite);

            dropFigureData = PickDropFigure(nextMonsterData);
            baseDropRate = nextMonsterData.dropRate;
            DropGold = nextMonsterData.dropGold;

            if (dropFigureData != null && CollectionDataManager.Instance != null)
                CollectionDataManager.Instance.EncounterFigure(dropFigureData);

            finalMaxHP = nextMonsterData.maxHp;
            finalAttack = nextMonsterData.baseAtk;

            currentMonsterIndex++;
        }
        else DropGold = 0;
        Grade = MonsterSpawnRules.ResolveGrade(nextMonsterData);

        // 바이옴 성장, 눈먼 점술가 패널티, 튜토리얼 체력 상한은 MonsterSpawnRules가 계산한다.
        // 악마주사위는 바이옴 단계 배율 대신 BalanceConfig.devilDiceTierHp(1.95)를 쓴다.
        MonsterSpawnRules.ScaleStats(dice, currentStage, ref finalMaxHP, ref finalAttack,
            nextMonsterData != null && CurrentBossAbility == BossAbilityType.DevilDice);
        // 테스트(DiceManager.testDevilBossHp): 악마주사위 1페이즈 체력을 고정한다.
        if (dice != null && dice.testDevilBossHp > 0 && CurrentBossAbility == BossAbilityType.DevilDice && !TutorialMode.Active)
            finalMaxHP = dice.testDevilBossHp;
        // 개발자 키(madhatter) 보스전 입장 모드: 프리셋의 보스 체력으로 1페이즈 체력을 고정한다(2페이즈는 배수대로 따라간다).
        else if (DevKeyState.IsActive && CurrentBossAbility == BossAbilityType.DevilDice && !TutorialMode.Active)
        {
            int devBossHp = DevBossHp();
            if (devBossHp > 0) finalMaxHP = devBossHp;
        }
        BalanceConfig cfg = BalanceConfig.Current;

        // 여기서 최종적으로 체력을 확정(덮어씌워지는 문제 해결)
        MaxHP = finalMaxHP;
        CurrentHP = finalMaxHP;
        AttackPower = finalAttack;
        BaseAttackPower = finalAttack;
        DevilAwakened = false;
        IsDead = false;
        useExternalDeathSequence = false;

        MaxAttackTurn = TutorialMode.Active ? LegacyAttackTurn : cfg.AttackTurnFor(Grade);
        IsBossPhase2 = false;
        CurrentAttackTurn = MaxAttackTurn;
        UpdateTurnUI();

        //몬스터가 등장할 때(초기화될 때) 공격력 텍스트를 업데이트
        if (attackPowerText != null)
        {
            attackPowerText.text = $"{AttackPower}";
        }

        //시각적 초기화 (크기, 색상, 디졸브 등)
        transform.position = originalPosition;
        transform.localScale = originalScale;

        if (monsterImage != null)
        {
            gameObject.SetActive(true);
            monsterImage.color = Color.white;

            // 머티리얼 인스턴스화 (원본 보호)
            if (monsterRuntimeMat == null)
            {
                monsterRuntimeMat = Instantiate(monsterImage.material);
                monsterImage.material = monsterRuntimeMat;
            }

            monsterRuntimeMat.SetFloat(dissolveProperty, 0f);
            monsterRuntimeMat.SetFloat(edgeGlowPowerProperty, normalGlowPower);
            monsterRuntimeMat.SetColor(edgeColorAProperty, edgeColorPink);
            monsterRuntimeMat.SetColor(edgeColorBProperty, edgeColorMint);
        }

        UpdateDevilAngry();
        UpdateHPBar(true);

        // 계열별 등장 울음소리
        MonsterCrySfx.PlaySpawn(CurrentMonsterData);

        // 새 전투: 지난 전투에서 영혼 포식으로 삼킨 주사위 기록을 비운다(처치 때 튀어나오는 주사위).
        DevilDiceBoss.ClearDevoured();

        // 테스트(DiceManager.testDevilBossPhase2): 악마주사위를 처음부터 2페이즈(타락한 악마주사위)로 시작한다. 각성 컷신은 없다.
        if (dice != null && dice.testDevilBossPhase2 && DevilDiceBoss.ShouldAwaken(this))
        {
            AwakenDevil(DevilPhase2Hp(MaxHP), playFx: false);
            DevilDiceBoss.RollPattern(this);
        }
    }


    // 불꽃이 커지는 프레임까지 예고만 재생하고, 실제 피해는 기존 TakeDamage를 한 번 호출합니다.
    public IEnumerator PlayFlameDamage(int damage, System.Action onDeathCallback)
    {
        if (IsDead || damage <= 0 || !isActiveAndEnabled) yield break;
        StopAttackPresentation();
        int monsterIndex = currentMonsterIndex;
        var feedback = MonsterHitFeedback.Get(this);
        float hitStrength = 1f + 0.35f * Mathf.Clamp01((float)damage / Mathf.Max(1, MaxHP));
        feedback.Play(monsterImage, false, monsterAnimator, hitStrength, EnemyHitKind.Flame, prepareFlame: true);
        yield return new WaitForSecondsRealtime(feedback.FlameContactDelay);
        if (IsDead || !isActiveAndEnabled || currentMonsterIndex != monsterIndex) yield break;
        TakeDamage(damage, onDeathCallback, hitKind: EnemyHitKind.Flame, preserveFlameVisual: true);
    }

    // 적이 실제로 입은 피해(체력 초과분 제외)와 피해 종류. 해금 진행도 집계용(UnlockConditionManager).
    public static event System.Action<int, EnemyHitKind> OnDamaged;

    // damageTextOffsetX: 피해 숫자를 좌우로 옮길 거리(월드 단위). 폭탄 연쇄처럼 연달아 맞을 때 숫자가 겹치지 않게 한다.
    public void TakeDamage(int damage,System.Action onDeathCallback,bool isFirstNormalAttack = false, EnemyHitKind hitKind = EnemyHitKind.Other, bool includesDark = false, bool preserveFlameVisual = false, float damageTextOffsetX = 0f)
    {
        if (IsDead || damage <= 0) return;
        StopAttackPresentation();
        var currentFeedback = GetComponent<MonsterHitFeedback>();
        bool continueFlame = preserveFlameVisual && hitKind == EnemyHitKind.Flame && currentFeedback != null && currentFeedback.IsFlamePlaying;
        // 폭탄 연쇄 피해는 진행 중인 피격 연출(일반 공격 등)을 끊지 않는다.
        if (!continueFlame && hitKind != EnemyHitKind.Bomb) currentFeedback?.Stop();

        // 적 체력보다 큰 공격도 실제 감소한 체력까지만 피해로 인정
        int previousHP = CurrentHP;
        int actualDamage = Mathf.Min(CurrentHP, damage);
        CurrentHP -= actualDamage;
        OnDamaged?.Invoke(actualDamage, hitKind);
        CheckBossPhase2();
        UpdateDevilAngry();

        // 사망 콜백 전에 지급해야 마지막 공격의 효과도 적용됨
        DiceManager dm = DiceManager.Instance;

        if (dm != null && dm.enemy == this)
        {
            FigureEffectManager.Instance?.EvaluateEnemyDamageTriggers(dm,actualDamage,isFirstNormalAttack);
        }

        // 데미지를 입었으니 HP바를 갱신한다. 연출 컴포넌트가 있으면 그쪽으로 넘긴다.
        BindHpBarFx();
        if (hpBarFx != null)
        {
            if (hpCoroutine != null)
            {
                StopCoroutine(hpCoroutine);
                hpCoroutine = null;
            }
            hpBarFx.OnHpChanged(previousHP, CurrentHP, MaxHP);
        }
        else
        {
            if (hpCoroutine != null) StopCoroutine(hpCoroutine);
            hpCoroutine = StartCoroutine(ShrinkHPBarRoutine());
        }

        if (damage > 0)
        {
            if (hitEffectCoroutine != null) StopCoroutine(hitEffectCoroutine);
            // 폭탄은 기본 피격처럼 빨갛게 한 번 번쩍이기만 한다(폭발 그림은 BombFeedback이 그린다).
            bool lightHit = hitKind == EnemyHitKind.Other || hitKind == EnemyHitKind.Bomb;
            // 악마주사위 1페이즈를 쓰러뜨리는 타격: 죽지 않고 각성 컷신으로 이어지므로, 체력 0의 새빨간 색으로 바꾸지 않고
            // 맞기 전 색을 그대로 둔다(컷신이 눈을 감으며 원래 색으로 되돌린다).
            // 타락한 악마주사위(2페이즈)를 쓰러뜨리는 타격도 같다: 뒤로 밀렸다가 돌아온 뒤 처치 시트(원래 색)로 이어진다.
            bool awakening = CurrentHP <= 0 && (DevilDiceBoss.ShouldAwaken(this) || IsDevilFinalKill);
            // 악마주사위 1페이즈: 맞을 때마다 맞는 동작(Hit)을 한 번. 각성으로 이어지는 마지막 타격은 눈을 다시 뜨지 않고
            // 찡그려 감은 채 멈추는 동작(HitDown)이고, 각성 컷신이 그 모습 그대로 쓰러뜨린다.
            if (CurrentHP > 0) PlayDevilHit(false);
            else if (awakening) PlayDevilHit(true);
            if (!lightHit)
            {
                // 피해 종류별 오버레이를 사용하고 바탕색은 현재 체력에 맞춥니다.
                if (monsterImage != null && !awakening) monsterImage.color = Color.Lerp(Color.red, Color.white, MaxHP > 0 ? (float)CurrentHP / MaxHP : 0f);
                hitEffectCoroutine = null;
            }
            else hitEffectCoroutine = StartCoroutine(HitEffectRoutine());
            // 종류에 맞는 연출을 재생합니다. 치명타는 사망 확대와 충돌하지 않게 밀림을 생략합니다.
            // 악마주사위 1페이즈는 쓰러져도 죽지 않고 각성 컷신으로 이어지므로 마지막 타격에도 밀린다(2페이즈 처치도 밀린 뒤 처치 시트).
            if (!lightHit)
                {
                float strength = 1f + 0.35f * Mathf.Clamp01((float)damage / Mathf.Max(1, MaxHP));
                bool recoil = CurrentHP > 0 || awakening;
                if (continueFlame) currentFeedback.ShowFlameContact();
                else MonsterHitFeedback.Get(this).Play(monsterImage, recoil, monsterAnimator, strength, hitKind, includesDark);
                if (hitKind == EnemyHitKind.Normal) CameraShake.Instance?.ShakeImpact(strength);
                else if (hitKind == EnemyHitKind.Dark) CameraShake.Instance?.ShakeElemental();
            }

            // 재질별 피격음: 피격 연출과 같은 프레임. 처치 타격에도 낸다.
            PlayHitSfx(actualDamage, hitKind, CurrentHP <= 0 && IsDevilFinalKill);

            // ===== 데미지 텍스트 생성 호출 =====
            ShowDamageText(damage, hitKind == EnemyHitKind.Flame, damageTextOffsetX);

        }

        if (CurrentHP <= 0)
        {
            IsDead = true;
            // 계열별 울음소리를 낮은 피치로 늘여 비명처럼 낸다. 악마주사위 1페이즈 각성 타격은 죽음이 아니라 건너뛴다.
            if (!DevilDiceBoss.ShouldAwaken(this)) MonsterCrySfx.PlayDeath(CurrentMonsterData);

            // 게임 진행 중에는 DiceManager가 포획 여부를 판정한 뒤 연출을 하나만 선택합니다.
            // 정산 중 피규어 피해의 null 콜백은 CombatFlowController의 사망 확인까지 기다립니다.
            if ((dm != null && dm.enemy == this) || useExternalDeathSequence)
            {
                onDeathCallback?.Invoke();
            }
            else if (BeginDeathPresentation())
            {
                // DiceManager 없이 사용하는 테스트 몬스터는 기존 일반 사망 동작을 유지합니다.
                StartCoroutine(MonsterDeathRoutine(onDeathCallback));
            }
        }
    }

    private float lastHitSfxTime = float.NegativeInfinity;

    // 연달아 맞으면(MonsterHitSfx.MinInterval 안) 첫 타격의 소리만 낸다.
    private void PlayHitSfx(int actualDamage, EnemyHitKind hitKind, bool devilFinalKill)
    {
        if (actualDamage <= 0) return;
        float now = Time.unscaledTime;
        if (now - lastHitSfxTime < MonsterHitSfx.MinInterval) return;
        lastHitSfxTime = now;
        MonsterHitSound kind = CurrentMonsterData != null ? CurrentMonsterData.hitSound : MonsterHitSound.Flesh;
        Sfx.Play(MonsterHitSfx.ToSfxId(kind), MonsterHitSfx.Volume(actualDamage, MaxHP, hitKind, devilFinalKill), MonsterHitSfx.Pitch);
    }

    // 데미지 텍스트 생성 함수
    private void ShowDamageText(int damage, bool smallFlame = false, float offsetX = 0f)
    {
        if (damageTextPrefab == null || uiCanvas == null) return;

        // 몬스터의 약간 위쪽에 생성되도록 오프셋 추가
        Vector3 spawnPosition = transform.position + new Vector3(offsetX, 1f, 0);

        // 텍스트를 담을 캔버스(uiCanvas)의 자식으로 생성
        GameObject textObj = Instantiate(damageTextPrefab, spawnPosition, Quaternion.identity, uiCanvas.transform);
        DamageText dmgTextScript = textObj.GetComponent<DamageText>();

        if (dmgTextScript != null)
        {
            // 데미지 수치에 따라 크기 배율 결정
            // 예: 기준 데미지를 20으로 잡고, 데미지가 클수록 배율 증가
            float sizeMultiplier = smallFlame ? 0.85f : 1f + (damage / 20f) * 0.5f;
            dmgTextScript.Setup(damage, sizeMultiplier);
        }
    }

    [Header("플레이어를 향한 공격 연출")]
    public float attackPrepareDuration = 0.12f;
    public float attackLungeDuration = 0.10f;
    public float attackReturnDuration = 0.18f;
    public float attackScale = 1.12f;
    public float attackTravelRatio = 0.12f;
    public float AttackContactDelay => Mathf.Max(0.01f, attackPrepareDuration) + Mathf.Max(0.01f, attackLungeDuration);

    private Sequence attackTween;
    private SpriteRenderer attackVisual;
    private bool attackWasHidden;
    private bool attackVisualActive;

    public void PlayAttackAnim()
    {
        StopAttackPresentation();
        GetComponent<MonsterHitFeedback>()?.Stop();
        if (monsterImage == null || IsDead) return;

        // 외형만 복제해 움직이므로 몬스터 HP바, 루트, 대기 Animator는 건드리지 않습니다.
        if (attackVisual == null)
        {
            GameObject visual = new GameObject("Attack Visual");
            visual.transform.SetParent(monsterImage.transform, false);
            attackVisual = visual.AddComponent<SpriteRenderer>();
        }
        attackVisual.sprite = monsterImage.sprite;
        attackVisual.sharedMaterial = monsterImage.sharedMaterial;
        attackVisual.color = monsterImage.color;
        attackVisual.flipX = monsterImage.flipX;
        attackVisual.flipY = monsterImage.flipY;
        attackVisual.sortingLayerID = monsterImage.sortingLayerID;
        attackVisual.sortingOrder = monsterImage.sortingOrder;
        attackVisual.gameObject.layer = monsterImage.gameObject.layer;
        attackVisual.gameObject.SetActive(true);
        attackWasHidden = monsterImage.forceRenderingOff;
        attackVisualActive = true;
        monsterImage.forceRenderingOff = true;
        Transform visualTransform = attackVisual.transform;
        visualTransform.localPosition = Vector3.zero;
        visualTransform.localScale = Vector3.one;
        float travel = monsterImage.sprite != null ? monsterImage.sprite.bounds.size.y * attackTravelRatio : 0.1f;
        float prepare = Mathf.Max(0.01f, attackPrepareDuration);
        float lunge = Mathf.Max(0.01f, attackLungeDuration);
        attackTween = DOTween.Sequence();
        attackTween.Append(visualTransform.DOScale(0.96f, prepare).SetEase(Ease.OutSine));
        attackTween.Join(visualTransform.DOLocalMoveY(travel * 0.25f, prepare));
        attackTween.Append(visualTransform.DOScale(attackScale, lunge).SetEase(Ease.InQuad));
        attackTween.Join(visualTransform.DOLocalMoveY(-travel, lunge).SetEase(Ease.InQuad));
        attackTween.Append(visualTransform.DOScale(1f, Mathf.Max(0.01f, attackReturnDuration)).SetEase(Ease.OutSine));
        attackTween.Join(visualTransform.DOLocalMoveY(0f, Mathf.Max(0.01f, attackReturnDuration)).SetEase(Ease.OutSine));
        attackTween.OnKill(RestoreAttackVisual);
    }

    private void RestoreAttackVisual()
    {
        if (attackVisualActive && monsterImage != null) monsterImage.forceRenderingOff = attackWasHidden;
        attackVisualActive = false;
        if (attackVisual != null) attackVisual.gameObject.SetActive(false);
        attackTween = null;
    }

    private void StopAttackPresentation()
    {
        attackTween?.Kill();
        RestoreAttackVisual();
    }

    private void OnDisable()
    {
        StopAttackPresentation();
    }

    void BindHpBarFx()
    {
        if (hpBarFx == null && enemyHPSlider != null)
            hpBarFx = enemyHPSlider.GetComponent<HpBarFx>();
    }

    private void UpdateHPBar(bool immediate)
    {
        if (enemyHPSlider == null) return;
        BindHpBarFx();
        enemyHPSlider.maxValue = MaxHP;
        if (!immediate) return;
        enemyHPSlider.value = CurrentHP;
        if (hpBarFx == null) return;
        // 사망 연출이 이미 재생 중이면 BeginDeathPresentation의 즉시 갱신이 페이드를 지우지 않게 둔다.
        if (CurrentHP <= 0 && hpBarFx.IsDeathSequenceActive) return;
        hpBarFx.SetImmediate(CurrentHP, MaxHP);
    }

    private IEnumerator HitEffectRoutine()
    {
        if (monsterImage == null) yield break;
        Color before = monsterImage.color;
        monsterImage.color = hitColor;
        float hpPercent = MaxHP > 0 ? (float)CurrentHP / MaxHP : 0f;
        // 악마주사위 1페이즈·2페이즈를 쓰러뜨리는 타격은 맞기 전 색으로 돌아간다(각성 컷신·처치 시트가 이어진다).
        Color targetColor = CurrentHP <= 0 && (DevilDiceBoss.ShouldAwaken(this) || IsDevilFinalKill) ? before : Color.Lerp(Color.red, Color.white, hpPercent);

        float elapsed = 0f;
        while (elapsed < hitEffectDuration)
        {
            elapsed += Time.deltaTime;
            monsterImage.color = Color.Lerp(hitColor, targetColor, elapsed / hitEffectDuration);
            yield return null;
        }
        monsterImage.color = targetColor;
    }

    // 포획/일반 사망이 Transform과 색상을 독점하도록 기존 피격·공격 연출을 종료합니다.
    public IEnumerator WaitForHitPresentation()
    {
        var feedback = GetComponent<MonsterHitFeedback>();
        while (isActiveAndEnabled && IsDead && feedback != null && feedback.IsPlaying) yield return null;
    }

    public bool BeginDeathPresentation()
    {
        if (!IsDead || deathPresentationStarted) return false;
        deathPresentationStarted = true;
        StopAttackPresentation();
        GetComponent<MonsterHitFeedback>()?.Stop();
        StopAllCoroutines();
        hitEffectCoroutine = null;
        hpCoroutine = null;
        UpdateHPBar(true);
        if (monsterAnimator != null)
        {
            deathAnimatorWasEnabled = monsterAnimator.enabled;
            deathAnimatorPaused = true;
            monsterAnimator.enabled = false;
        }
        return true;
    }

    public IEnumerator PlayNormalDeathPresentation()
    {
        // DiceManager의 코루틴에서 실행하므로 몬스터 비활성화 후에도 클리어 처리가 이어집니다.
        // 타락한 악마주사위(2페이즈) 처치: 빨간 타락 모습 그대로 금이 가 터지는 처치 시트(DebuffFeedback.PlayDevilDeath).
        // 시트가 없으면 아래 예전 파괴 애니메이션을 쓴다.
        if (CurrentBossAbility == BossAbilityType.DevilDice && DevilAwakened && DebuffFeedback.HasDevilDeathFrames(this))
        {
            yield return DebuffFeedback.PlayDevilDeath(this);
            gameObject.SetActive(false);
            yield break;
        }
        if (CurrentBossAbility == BossAbilityType.DevilDice && devilDestroyFxPrefab != null && monsterImage != null && monsterImage.sprite != null)
        {
            yield return DevilDestroyRoutine();
            yield break;
        }
        yield return MonsterDeathRoutine(null);
    }

    // 악마주사위 최종 처치: 보스 그림을 숨기고 같은 자리에 파괴 애니메이션(0프레임이 온전한 주사위)을 재생한다.
    private IEnumerator DevilDestroyRoutine()
    {
        DevilDiceDestroyFx fx = Instantiate(devilDestroyFxPrefab);
        fx.PlaceOver(monsterImage);
        bool wasHidden = monsterImage.forceRenderingOff;
        monsterImage.forceRenderingOff = true;

        // 클립 끝 이벤트를 기다린다. 이벤트가 오지 않아도 멈추지 않게 시간 제한을 둔다.
        float timeout = 3f;
        while (fx != null && !fx.IsFinished && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        if (fx != null) Destroy(fx.gameObject);

        monsterImage.forceRenderingOff = wasHidden;
        gameObject.SetActive(false);
    }

    private void ResetDeathPresentation()
    {
        if (deathAnimatorPaused && monsterAnimator != null) monsterAnimator.enabled = deathAnimatorWasEnabled;
        deathAnimatorPaused = false;
        deathPresentationStarted = false;
    }

    private IEnumerator MonsterDeathRoutine(System.Action onFinished)
    {
        if (monsterRuntimeMat != null)
            monsterRuntimeMat.SetFloat(edgeGlowPowerProperty, edgeGlowPower);

        float elapsed = 0f;
        Vector3 bigScale = originalScale * punchScale;
        while (elapsed < punchDuration)
        {
            elapsed += Time.deltaTime;
            transform.localScale = Vector3.Lerp(originalScale, bigScale, elapsed / punchDuration);
            yield return null;
        }

        if (deathParticlePrefab != null)
        {
            GameObject particle = Instantiate(deathParticlePrefab, monsterImage.bounds.center, Quaternion.identity);
            ParticleSystem ps = particle.GetComponent<ParticleSystem>();
            if (ps != null) ps.Play();
        }

        elapsed = 0f;
        while (elapsed < dissolveDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / dissolveDuration;
            if (monsterRuntimeMat != null) monsterRuntimeMat.SetFloat(dissolveProperty, t);
            transform.localScale = Vector3.Lerp(bigScale, Vector3.zero, t);
            yield return null;
        }

        gameObject.SetActive(false);
        onFinished?.Invoke();
    }

    private IEnumerator ShrinkHPBarRoutine()
    {
        float duration = 0.3f, elapsed = 0f;
        float startValue = enemyHPSlider.value;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            enemyHPSlider.value = Mathf.Lerp(startValue, CurrentHP, elapsed / duration);
            yield return null;
        }
        enemyHPSlider.value = CurrentHP;
    }

    // devilAwakened: 최종보스 2페이즈(타락)에서 저장했는지. baseAttack: 악마의 눈이 바꾸기 전 공격력(0이면 attack 사용).
    // savedDropFigureId: 저장 당시 뽑혀 있던 드롭 피규어 ID. 비어 있거나 후보가 아니면 다시 뽑는다.
    public void RestoreMonster(MonsterDataSO monsterData, int hp, int maxHp, int attack, int index, int currentTurn, int maxTurn, bool devilAwakened = false, int baseAttack = 0, string savedDropFigureId = null)
    {
        StopAttackPresentation();
        ResetDeathPresentation();
        GetComponent<MonsterHitFeedback>()?.Stop();
        CurrentMonsterName = monsterData.monsterName;
        currentMonsterIndex = index;

        //세이브 파일에서 불러올 때도 능력 기억하기
        CurrentBossAbility = monsterData.bossAbility;
        CurrentMonsterData = monsterData;

        if (monsterAnimator != null && monsterData.animatorController != null)
            monsterAnimator.runtimeAnimatorController = monsterData.animatorController;
        else
        {
            if (monsterAnimator != null) monsterAnimator.runtimeAnimatorController = null;
            if (monsterImage != null) monsterImage.sprite = monsterData.monsterSprite;
        }
        SetupBossPresentation(monsterData);
        if (footShadow != null) footShadow.Refit(monsterData.monsterSprite);

        dropFigureData = FindDropCandidate(monsterData, savedDropFigureId) ?? PickDropFigure(monsterData);
        baseDropRate = monsterData.dropRate;
        DropGold = monsterData.dropGold;
        Grade = MonsterSpawnRules.ResolveGrade(monsterData);

        if (dropFigureData != null && CollectionDataManager.Instance != null)
            CollectionDataManager.Instance.EncounterFigure(dropFigureData);

        MaxHP = maxHp;
        CurrentHP = hp;
        AttackPower = attack;
        BaseAttackPower = baseAttack > 0 ? baseAttack : attack;
        // 2페이즈(타락)에서 저장했으면 효과음 없이 타락 모습과 2페이즈 BGM만 맞춘다.
        DevilAwakened = devilAwakened && CurrentBossAbility == BossAbilityType.DevilDice;
        if (DevilAwakened) EnterDevilCorrupted(playFx: false);
        IsDead = false;
        useExternalDeathSequence = false;

        //세이브 파일에 턴이 없으면(옛날 세이브면) 등급 기본값으로 복구
        int defaultTurn = TutorialMode.Active ? LegacyAttackTurn : BalanceConfig.Current.AttackTurnFor(Grade);
        MaxAttackTurn = maxTurn > 0 ? maxTurn : defaultTurn;
        CurrentAttackTurn = currentTurn > 0 ? Mathf.Min(currentTurn, MaxAttackTurn) : MaxAttackTurn;
        // 2페이즈 중에 저장했으면 줄어든 턴이 그대로 저장되어 있다. 1페이즈 세이브라도 체력 조건을 다시 확인한다.
        // 타락한 악마주사위는 악마의 눈이 턴을 정하므로 체력 비율로 턴을 줄이지 않는다.
        IsBossPhase2 = DevilAwakened;
        CheckBossPhase2();
        UpdateTurnUI();

        transform.position = originalPosition;
        transform.localScale = originalScale;

        if (monsterImage != null)
        {
            gameObject.SetActive(true);
            monsterImage.color = Color.white;
            if (monsterRuntimeMat == null)
            {
                monsterRuntimeMat = Instantiate(monsterImage.material);
                monsterImage.material = monsterRuntimeMat;
            }
            monsterRuntimeMat.SetFloat(dissolveProperty, 0f);
        }

        if (attackPowerText != null) attackPowerText.text = $"{AttackPower}";
        UpdateDevilAngry();
        UpdateHPBar(true);
    }


    // 턴이 변할 때마다 화면의 글씨를 바꿔주는 함수
    private void UpdateTurnUI()
    {
        if (turnText != null)
        {
            turnText.text = CurrentAttackTurn.ToString();
        }
    }

    // 스테이지 시작 시 최대 체력을 낮추는 효과용
    public void ReduceMaxHP(int amount)
    {
        if (IsDead || amount <= 0) return;

        // 최대 체력 감소만으로 적이 죽지는 않도록 최소 1 유지
        MaxHP = Mathf.Max(1, MaxHP - amount);
        CurrentHP = Mathf.Min(CurrentHP, MaxHP);
        CheckBossPhase2();
        UpdateDevilAngry();

        // 이전 체력바 애니메이션이 새 값을 덮어쓰지 않도록 중단
        if (hpCoroutine != null)
        {
            StopCoroutine(hpCoroutine);
            hpCoroutine = null;
        }

        UpdateHPBar(true);
    }

    // 보스 체력이 기준 비율 이하가 되면 공격 턴을 줄인다. 남은 턴이 새 최대치보다 많으면 함께 줄인다.
    void CheckBossPhase2()
    {
        if (IsBossPhase2 || Grade != MonsterGrade.Boss || IsDead || CurrentHP <= 0 || TutorialMode.Active) return;
        BalanceConfig cfg = BalanceConfig.Current;
        if (CurrentHP > MaxHP * cfg.bossPhase2HpRatio) return;

        IsBossPhase2 = true;
        int previousMax = MaxAttackTurn;
        MaxAttackTurn = Mathf.Max(1, Mathf.Min(MaxAttackTurn, cfg.bossPhase2AttackTurn));
        CurrentAttackTurn = Mathf.Min(CurrentAttackTurn, MaxAttackTurn);
        UpdateTurnUI();
        // 2페이즈 턴이 1페이즈와 같으면(설정으로 끈 경우) 연출하지 않는다.
        if (turnText != null && MaxAttackTurn < previousMax)
        {
            turnText.transform.DOKill(true);
            turnText.transform.DOPunchScale(Vector3.one * 0.4f, 0.4f, 6, 0.6f);
        }
    }

    // 악마주사위 1페이즈를 쓰러뜨렸을 때 각성한다: 타락한 모습·2페이즈 BGM으로 바뀌고 체력바가 0에서 새 최대 체력까지 차오른다.
    // 처치 보상은 주지 않는다(DiceManager.OnEnemyKilled가 대신 부른다). 각성 컷신(DebuffFeedback.PlayDevilAwaken)이 흰 플래시 아래에서 부른다.
    // playFx: 변신음(Devil_Energy_Rise)을 여기서 낼지. 컷신은 껍질이 터질 때 직접 내므로 false로 부른다.
    // refillBar가 false면 체력 바를 빈 채로 두고, 각성 컷신이 나중에 RefillDevilHpBar로 천천히 채운다.
    public void AwakenDevil(int phase2MaxHp, bool playFx = true, bool refillBar = true)
    {
        if (CurrentBossAbility != BossAbilityType.DevilDice || DevilAwakened) return;
        StopAttackPresentation();
        GetComponent<MonsterHitFeedback>()?.Stop();
        if (hitEffectCoroutine != null) { StopCoroutine(hitEffectCoroutine); hitEffectCoroutine = null; }
        if (hpCoroutine != null) { StopCoroutine(hpCoroutine); hpCoroutine = null; }

        DevilAwakened = true;
        IsDead = false;
        // 타락한 뒤에는 악마의 눈이 공격 턴을 정하므로 체력 비율로 턴을 줄이지 않는다.
        IsBossPhase2 = true;
        int from = Mathf.Max(0, CurrentHP);
        MaxHP = Mathf.Max(1, phase2MaxHp);
        CurrentHP = MaxHP;
        if (monsterImage != null) monsterImage.color = Color.white;

        EnterDevilCorrupted(playFx);
        UpdateDevilAngry();

        if (!refillBar) return;
        BindHpBarFx();
        if (hpBarFx != null)
        {
            if (enemyHPSlider != null) enemyHPSlider.maxValue = MaxHP;
            hpBarFx.OnHpChanged(from, CurrentHP, MaxHP); // 회복 연출로 차오르며 사망 페이드도 풀린다
        }
        else UpdateHPBar(true);
    }

    // 타락한 악마주사위(2페이즈)이고 처치 시트가 있으면 true: 마지막 타격에 밀리고 색을 유지한 뒤 처치 시트를 재생한다.
    bool IsDevilFinalKill => CurrentBossAbility == BossAbilityType.DevilDice && DevilAwakened && DebuffFeedback.HasDevilDeathFrames(this);

    // 각성 컷신: 빈 체력 바를 2페이즈 체력까지 seconds초 동안 천천히 채운다(다 차면 바가 툭 튄다). 0 이하면 바로 맞춘다.
    public void RefillDevilHpBar(float seconds)
    {
        BindHpBarFx();
        if (hpBarFx != null)
        {
            if (enemyHPSlider != null) enemyHPSlider.maxValue = MaxHP;
            hpBarFx.PlayRefill(CurrentHP, MaxHP, seconds);
        }
        else UpdateHPBar(true);
    }

    // 몬스터를 세팅할 때 타락 상태(애니메이터·붉은 배경)를 풀고, 보스 전용 BGM이 있으면 튼다.
    void SetupBossPresentation(MonsterDataSO data)
    {
        devilCorrupted = false;
        if (HasDevilAnimator()) monsterAnimator.SetBool(DevilCorruptedHash, false);
        DebuffFeedback.SetDevilBackground(false);
        if (data != null && data.bossBGM != null) BGMManager.Instance?.ChangeBGM(data.bossBGM);
    }

    // 악마주사위가 타락한 모습으로 바뀐다. 애니메이터는 Corrupted 상태로 고정되고 BGM은 2페이즈 곡으로, 전투 배경은 붉게 바뀐다.
    // 1페이즈를 쓰러뜨린 각성(AwakenDevil)과 2페이즈 이어하기(RestoreMonster)에서 부른다.
    public void EnterDevilCorrupted(bool playFx)
    {
        if (devilCorrupted || CurrentBossAbility != BossAbilityType.DevilDice) return;
        devilCorrupted = true;
        if (HasDevilAnimator()) monsterAnimator.SetBool(DevilCorruptedHash, true);
        DebuffFeedback.SetDevilBackground(true);
        if (playFx) Sfx.Play(SfxId.Devil_Energy_Rise);
        if (CurrentMonsterData != null && CurrentMonsterData.bossPhase2BGM != null)
            BGMManager.Instance?.ChangeBGM(CurrentMonsterData.bossPhase2BGM);
    }

    // 효과음을 잠시 뒤에 재생한다(겹침 방지용).
    public void PlaySfxDelayed(SfxId id, float delay)
    {
        if (delay <= 0f || !isActiveAndEnabled) { Sfx.Play(id); return; }
        StartCoroutine(PlaySfxAfter(id, delay));
    }

    IEnumerator PlaySfxAfter(SfxId id, float delay)
    {
        yield return new WaitForSeconds(delay);
        Sfx.Play(id);
    }

    // 악마주사위가 저주를 걸 때 시전(IdleB) 애니메이션을 한 번 재생한다. 화난 상태(IdleC)에서는 트리거가 남지 않게 건너뛴다.
    public void PlayDevilCast()
    {
        if (!HasDevilAnimator() || devilAngry || devilCorrupted) return;
        monsterAnimator.SetTrigger(DevilCastHash);
    }

    // 악마주사위 1페이즈가 맞을 때 맞는 동작(Hit)을 한 번 재생한다(연달아 맞으면 처음부터 다시). 끝나면 평소 동작으로 돌아간다.
    // down: 각성으로 이어지는 마지막 타격. 맞는 동작의 앞부분(찡그려 감은 눈까지, HitDown)만 재생하고 그 장에서 멈춘다.
    // 타락한 모습(2페이즈)과 Hit이 없는 애니메이터(원래 AC_DevilDice)에서는 건너뛴다.
    void PlayDevilHit(bool down)
    {
        if (!HasDevilAnimator() || devilCorrupted) return;
        int hash = down && HasAnimatorParameter(DevilHitDownHash) ? DevilHitDownHash : DevilHitHash;
        if (!HasAnimatorParameter(hash)) return;
        monsterAnimator.SetTrigger(hash);
    }

    // 맞는 동작이 재생 중이거나 곧 시작되는지. 각성 컷신이 마지막 타격의 동작(HitDown)이 찡그려 감은 장에 닿을 때까지 기다린다.
    public bool IsDevilHitPlaying
    {
        get
        {
            if (!HasDevilAnimator() || !HasAnimatorParameter(DevilHitHash)) return false;
            bool hasDown = HasAnimatorParameter(DevilHitDownHash);
            // 아직 넘어가지 않은 트리거
            if (monsterAnimator.GetBool(DevilHitHash) || (hasDown && monsterAnimator.GetBool(DevilHitDownHash))) return true;
            AnimatorStateInfo state = monsterAnimator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash == DevilHitHash) return true;
            if (hasDown && state.shortNameHash == DevilHitDownHash && state.normalizedTime < 1f) return true; // 끝나면 마지막 장에서 멈춰 있다
            if (!monsterAnimator.IsInTransition(0)) return false;
            int next = monsterAnimator.GetNextAnimatorStateInfo(0).shortNameHash;
            return next == DevilHitHash || (hasDown && next == DevilHitDownHash);
        }
    }

    // 보스방 등장 대사 동안 악마주사위를 평소 동작의 기본 자세(눈 뜸, 날개 접음)로 멈춘다. hold가 false면 원래 속도로 다시 움직인다.
    public void HoldDevilIntroPose(bool hold)
    {
        if (hold)
        {
            if (devilHeldSpeed >= 0f || !HasDevilAnimator() || devilCorrupted) return;
            devilHeldSpeed = monsterAnimator.speed > 0f ? monsterAnimator.speed : 1f;
            monsterAnimator.Play(DevilIdleHash, 0, DevilIdleBasePose);
            monsterAnimator.Update(0f);
            monsterAnimator.speed = 0f;
            return;
        }
        if (devilHeldSpeed < 0f) return;
        if (monsterAnimator != null) monsterAnimator.speed = devilHeldSpeed;
        devilHeldSpeed = -1f;
    }

    // 개발자 키 프리셋(Resources/DevBossPreset). 한 번 읽어 둔다.
    static DevBossPreset devBossPreset;
    static DevBossPreset LoadDevBossPreset()
    {
        if (devBossPreset == null) devBossPreset = Resources.Load<DevBossPreset>(DevBossPreset.ResourcePath);
        return devBossPreset;
    }

    // 개발자 키 모드의 1페이즈 체력. 프리셋이 없거나 0이면 0(원래 체력을 쓴다).
    static int DevBossHp()
    {
        DevBossPreset preset = LoadDevBossPreset();
        return preset != null ? preset.bossHP : 0;
    }

    // 악마주사위 2페이즈 체력: 1페이즈 최대 체력 × BalanceConfig 배수.
    // 개발자 키(madhatter) 모드면 프리셋의 2페이즈 체력을 쓴다(0이면 배수 그대로).
    internal static int DevilPhase2Hp(int phase1MaxHp)
    {
        int hp = Mathf.Max(1, Mathf.RoundToInt(phase1MaxHp * BalanceConfig.Current.devilPhase2HpMultiplier));
        if (DevKeyState.IsActive && !TutorialMode.Active)
        {
            DevBossPreset preset = LoadDevBossPreset();
            if (preset != null && preset.bossPhase2HP > 0) hp = preset.bossPhase2HP;
        }
        return hp;
    }

    bool HasAnimatorParameter(int hash)
    {
        foreach (AnimatorControllerParameter parameter in monsterAnimator.parameters)
            if (parameter.nameHash == hash) return true;
        return false;
    }

    // 악마주사위 1페이즈는 체력과 관계없이 평소 아이들(IdleA, 날개만 흔들림)을 쓰고, 저주를 걸 때만 시전(IdleB)을 한 번 재생한다.
    // 화난 아이들(IdleC)은 쓰지 않으므로 Angry는 항상 끈다. 타락 여부는 애니메이터가 다시 세팅될 때를 위해 함께 맞춘다.
    void UpdateDevilAngry()
    {
        devilAngry = false;
        if (!HasDevilAnimator()) return;
        monsterAnimator.SetBool(DevilAngryHash, devilAngry);
        // 몬스터가 꺼진 상태에서 세팅되면 파라미터가 초기화되므로 타락 여부도 함께 다시 맞춘다.
        monsterAnimator.SetBool(DevilCorruptedHash, devilCorrupted);
    }

    bool HasDevilAnimator()
    {
        return CurrentBossAbility == BossAbilityType.DevilDice && monsterAnimator != null
            && monsterAnimator.runtimeAnimatorController != null && monsterAnimator.isActiveAndEnabled;
    }

    // 공격 턴 수와 공격력 배율을 바꾼다(악마주사위 2페이즈 악마의 눈). 화면의 턴·공격력 표시도 갱신한다.
    public void SetAttackPattern(int turns, float attackMultiplier)
    {
        MaxAttackTurn = Mathf.Max(1, turns);
        CurrentAttackTurn = MaxAttackTurn;
        AttackPower = Mathf.Max(1, Mathf.RoundToInt(BaseAttackPower * attackMultiplier));
        UpdateTurnUI();
        if (attackPowerText != null) attackPowerText.text = $"{AttackPower}";
        if (turnText != null)
        {
            turnText.transform.DOKill(true);
            turnText.transform.DOPunchScale(Vector3.one * 0.4f, 0.4f, 6, 0.6f);
        }
    }

    public void DecreaseTurn()
    {
        CurrentAttackTurn--;
        UpdateTurnUI(); // 턴 깎일 때 UI 업데이트
    }

    public void ResetTurn()
    {
        CurrentAttackTurn = MaxAttackTurn;
        UpdateTurnUI(); // 턴 초기화될 때 UI 업데이트
    }

    // 기본 드롭(dropFigureData)과 추가 드롭(extraDropFigures) 중 하나를 균등 확률로 고른다.
    // 이미 가진 피규어는 후보에서 빼고, 후보가 비면 기본 드롭을 쓴다.
    public static FigureItemSO PickDropFigure(MonsterDataSO data)
    {
        if (data == null) return null;
        var owned = InventoryManager.Instance != null ? InventoryManager.Instance.ownedFigures : null;
        return PickDropFigure(data, owned, UnityEngine.Random.Range);
    }

    // rangeExclusive(min, max): [min, max) 정수 난수. 테스트에서 시드 난수를 넣을 수 있게 분리했다.
    public static FigureItemSO PickDropFigure(MonsterDataSO data, ICollection<FigureItemSO> owned, System.Func<int, int, int> rangeExclusive)
    {
        if (data == null) return null;
        if (data.extraDropFigures == null || data.extraDropFigures.Length == 0) return data.dropFigureData;

        var candidates = new List<FigureItemSO>();
        AddDropCandidate(candidates, data.dropFigureData, owned);
        foreach (FigureItemSO extra in data.extraDropFigures)
            AddDropCandidate(candidates, extra, owned);

        if (candidates.Count == 0) return data.dropFigureData;
        return candidates[rangeExclusive(0, candidates.Count)];
    }

    static void AddDropCandidate(List<FigureItemSO> candidates, FigureItemSO figure, ICollection<FigureItemSO> owned)
    {
        if (figure == null || candidates.Contains(figure)) return;
        if (owned != null && owned.Contains(figure)) return;
        candidates.Add(figure);
    }

    // 저장된 드롭 피규어 ID가 이 몬스터의 드롭 후보일 때만 그 피규어를 돌려준다.
    static FigureItemSO FindDropCandidate(MonsterDataSO data, string figureId)
    {
        if (data == null || string.IsNullOrEmpty(figureId)) return null;
        if (data.dropFigureData != null && data.dropFigureData.Item_ID == figureId) return data.dropFigureData;
        if (data.extraDropFigures != null)
        {
            foreach (FigureItemSO extra in data.extraDropFigures)
                if (extra != null && extra.Item_ID == figureId) return extra;
        }
        return null;
    }
}
