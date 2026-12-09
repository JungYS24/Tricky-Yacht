using System;
using UnityEngine;

public class UnlockConditionManager : MonoBehaviour
{
    public static UnlockConditionManager Instance { get; private set; }

    private static readonly UnlockFlag rangeMask = GetMask();

    private static UnlockFlag unlockedFlag = 0;

    private static readonly string UNLOCKED_KEY = "unlock";

    [SerializeField] private UnlockFlag initialFlag = 0;
#if UNITY_EDITOR
    [SerializeField] private bool useUserData;

    [Tooltip("0보다 크면 모든 고유 피규어 B 해금 목표를 이 값으로 바꾼다(테스트용). 예: 1")]
    [SerializeField] private int figureBTargetOverride = 0;
#else
    private bool useUserData = true;
    private int figureBTargetOverride = 0;
#endif

    private static RuntimeConditions rc;

    /// <summary>
    /// 여러 조건 플래그를 하나의 플래그 값으로 합쳐줍니다.
    /// </summary>
    /// <param name="flags"></param>
    /// <returns></returns>
    public static UnlockFlag CombineFlags(params UnlockFlag[] flags)
    {
        var result = UnlockFlag.None;
        foreach (var flag in flags)
        {
            result |= flag;
        }
        return result;
    }

    /// <summary>
    /// 조건이 해금되었는지 확인합니다.
    /// </summary>
    /// <param name="flag"></param>
    /// <returns></returns>
    public static bool IsUnlocked(UnlockFlag flag)
    {
        // 개발자 키 모드: 모든 조건을 해금된 것처럼 보이게 한다(저장 값은 그대로).
        if (DevKeyState.IsActive) return true;
        return flag == UnlockFlag.None || (unlockedFlag & flag) == flag;
    }

    /// <summary>
    /// 조건 플래그 값을 변경합니다.
    /// </summary>
    /// <param name="flag"></param>
    /// <param name="isUnlocked"></param>
    [Obsolete(nameof(Unlock) + " 함수를 사용하십시오.", false)]
    public static void SetUnlockCondition(UnlockFlag flag, bool isUnlocked)
    {
        Unlock(flag);
    }

    /// <summary>
    /// 조건을 해금합니다.
    /// </summary>
    /// <param name="flag"></param>
    public static void Unlock(UnlockFlag flag)
    {
        // 개발자 런의 결과는 프로필 해금에 남기지 않는다.
        if (DevKeyState.IsActive) return;

        if ((flag & ~rangeMask) != 0)
        {
            Debug.LogWarning("정의되지 않은 조건: " + Convert.ToString((int)flag, 2));
            flag &= rangeMask;
        }

        if (flag == UnlockFlag.None)
        {
            Debug.LogWarning($"{UnlockFlag.None}은 조건이 될 수 없습니다.");
            return;
        }

        // 티저 녹화 씬에서는 해금 기록을 남기지 않는다.
        if (TeaserMode.Active) return;
        unlockedFlag |= flag;
        PlayerPrefs.SetInt(UNLOCKED_KEY, (int)unlockedFlag);
    }

    /// <summary>
    /// 새 런을 시작할 때 런 단위 집계(골드 사용량 등)를 초기화합니다. 판을 넘어 누적되는 고유 피규어 B 진행도는 유지됩니다.
    /// </summary>
    public static void Initialize()
    {
        rc?.Dispose();
        rc = new();
    }

    private static UnlockFlag GetMask()
    {
        var flag = UnlockFlag.None;
        foreach (UnlockFlag f in Enum.GetValues(typeof(UnlockFlag)))
        {
            flag |= f;
        }
        return flag;
    }

    // 도메인 리로드를 끈 에디터에서도 정적 이벤트 구독이 플레이마다 겹치지 않게 지운다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        rc?.Dispose();
        rc = null;
        figureBTargetOverrideStatic = 0;
    }

    // 이 컴포넌트는 캐릭터 선택 씬에만 있다. 로비에서 이어하기로 바로 지도 씬에 들어가도
    // 저장된 해금 값을 먼저 읽어 두어야 Unlock이 기존 해금을 덮어쓰지 않고, 런 집계도 돌아간다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        unlockedFlag = (UnlockFlag)PlayerPrefs.GetInt(UNLOCKED_KEY, 0);
        rc ??= new();
    }

    private void Awake()
    {
        unlockedFlag = useUserData ? (UnlockFlag)PlayerPrefs.GetInt(UNLOCKED_KEY, 0) : initialFlag;
        figureBTargetOverrideStatic = Mathf.Max(0, figureBTargetOverride);
    }

    // ================= 고유 피규어 B 해금 =================
    // 캐릭터별 목표·집계 종류. 진행도는 PlayerPrefs unlock_progress_{CHAR}에 판을 넘어 누적한다.
    // 그 캐릭터로 플레이할 때만 집계하고, 개발자 키 런·튜토리얼 런은 집계하지 않는다.

    private enum FigureBStat { Damage, FlameDamage, ShopPurchase, Heal, BombChain4 }

    private sealed class FigureBRule
    {
        public readonly string charId;
        public readonly UnlockFlag flag;
        public readonly FigureBStat stat;
        public readonly int target;
        public readonly string figureNameFallback;
        public readonly string conditionFallback; // {0}=현재, {1}=목표

        public FigureBRule(string charId, UnlockFlag flag, FigureBStat stat, int target, string figureNameFallback, string conditionFallback)
        {
            this.charId = charId;
            this.flag = flag;
            this.stat = stat;
            this.target = target;
            this.figureNameFallback = figureNameFallback;
            this.conditionFallback = conditionFallback;
        }

        public string ProgressKey => PROGRESS_KEY_PREFIX + charId;
        public int Target => figureBTargetOverrideStatic > 0 ? figureBTargetOverrideStatic : target;
    }

    private const string PROGRESS_KEY_PREFIX = "unlock_progress_";

    // 티저 씬이 시작 전에 백업했다가 끝날 때 되돌리는 해금 관련 PlayerPrefs 키
    internal static System.Collections.Generic.IEnumerable<string> PersistentKeys()
    {
        yield return UNLOCKED_KEY;
        foreach (var rule in figureBRules) yield return rule.ProgressKey;
    }
    private const int BombChainThreshold = 4;

    private static int figureBTargetOverrideStatic;

    // 목표값: 번트헤드·클로비스·코비코는 추정치(시뮬로 확정 필요).
    private static readonly FigureBRule[] figureBRules =
    {
        new("PAWN",      UnlockFlag.FigureB_Pawn,      FigureBStat.Damage,       1000, "기사의 맹세", "폰 바르한으로 적에게 누적 피해 {1} 입히기 ({0} / {1})"),
        new("BURNTHEAD", UnlockFlag.FigureB_Burnthead, FigureBStat.FlameDamage,   600, "불씨 심장",   "번트헤드로 화상 피해 누적 {1} 입히기 ({0} / {1})"),
        new("CHRISTINA", UnlockFlag.FigureB_Christina, FigureBStat.ShopPurchase,   25, "여우 구슬",   "크리스티나로 상점에서 아이템 {1}개 구매하기 ({0} / {1})"),
        new("CLOVIS",    UnlockFlag.FigureB_Clovis,    FigureBStat.Heal,          500, "윤회의 염주", "클로비스로 체력 누적 {1} 회복하기 ({0} / {1})"),
        new("COBICO",    UnlockFlag.FigureB_Cobico,    FigureBStat.BombChain4,     10, "마룡의 심장", "코비코 크림슨으로 폭탄 4개 이상 연쇄 {1}번 터뜨리기 ({0} / {1})"),
    };

    // 에셋 이름 CHAR_PAWN → PAWN (CharacterApply와 같은 규칙)
    public static string CharacterIdOf(CharacterData character)
    {
        string assetName = character != null ? character.name : string.Empty;
        return assetName.StartsWith("CHAR_") ? assetName[5..] : assetName;
    }

    private static FigureBRule FindRule(string charId)
    {
        if (string.IsNullOrEmpty(charId)) return null;
        foreach (var rule in figureBRules)
            if (rule.charId == charId) return rule;
        return null;
    }

    /// <summary>캐릭터의 고유 피규어 B 해금 플래그. 규칙이 없는 캐릭터는 None(항상 해금).</summary>
    public static UnlockFlag GetFigureBFlag(CharacterData character) => FindRule(CharacterIdOf(character))?.flag ?? UnlockFlag.None;

    /// <summary>고유 피규어 B 해금 진행도. 규칙이 없으면 false.</summary>
    public static bool TryGetFigureBProgress(CharacterData character, out int current, out int target)
    {
        FigureBRule rule = FindRule(CharacterIdOf(character));
        current = 0;
        target = 0;
        if (rule == null) return false;

        target = rule.Target;
        current = Mathf.Min(PlayerPrefs.GetInt(rule.ProgressKey, 0), target);
        return true;
    }

    /// <summary>캐릭터 선택창에 띄울 해금 조건 + 진행도 문구(UI_CHARSELECT_{CHAR}_FIGURE_B_UNLOCK, {0}=현재 {1}=목표).</summary>
    public static string GetFigureBConditionText(CharacterData character)
    {
        FigureBRule rule = FindRule(CharacterIdOf(character));
        if (rule == null || !TryGetFigureBProgress(character, out int current, out int target)) return string.Empty;
        return LocalizationManager.GetUi($"UI_CHARSELECT_{rule.charId}_FIGURE_B_UNLOCK", rule.conditionFallback, current, target);
    }

    // 지금 런의 캐릭터가 stat을 집계하는 캐릭터면 그 규칙을 돌려준다.
    private static FigureBRule ActiveRule(FigureBStat stat)
    {
        if (DevKeyState.IsActive || TutorialMode.Active) return null;

        FigureBRule rule = FindRule(CharacterStatus.Selected?.Id);
        if (rule == null || rule.stat != stat) return null;
        if ((unlockedFlag & rule.flag) == rule.flag) return null; // 이미 해금
        return rule;
    }

    private static void AddFigureBProgress(FigureBStat stat, int amount)
    {
        if (amount <= 0) return;
        if (TeaserMode.Active) return;
        FigureBRule rule = ActiveRule(stat);
        if (rule == null) return;

        long sum = (long)PlayerPrefs.GetInt(rule.ProgressKey, 0) + amount;
        int progress = (int)Math.Min(sum, int.MaxValue);
        PlayerPrefs.SetInt(rule.ProgressKey, progress);

        if (progress < rule.Target) return;

        Unlock(rule.flag);
        PlayerPrefs.Save();

        // 달성 순간(전투 중 포함) 알림. 선택은 다음 판부터 가능하다.
        string figureName = LocalizationManager.GetUi($"UI_CHARSELECT_{rule.charId}_FIGURE_B_NAME", rule.figureNameFallback);
        if (ToastPopupController.Instance != null)
            ToastPopupController.Instance.ShowToast(LocalizationManager.GetSys("SYS_FIGURE_B_UNLOCKED", "{0} 해금!", figureName));
    }

    private class RuntimeConditions : IDisposable
    {
        public int UsedGolds { get; private set; } = 0;

        private bool disposed;

        public RuntimeConditions()
        {
            ShopManager.OnChangeGoldAmount += AddUsedGold;
            DiceManager.OnChangeMaxHP += ChangeMaxHP;

            Enemy.OnDamaged += OnEnemyDamaged;
            PlayerStatus.OnHealed += OnPlayerHealed;
            ShopManager.OnItemPurchased += OnItemPurchased;
            TurnCalculator.OnBombChainSettled += OnBombChainSettled;
        }

        // 정적 이벤트가 이 객체를 붙잡고 있어 소멸자는 불리지 않는다. 교체할 때 직접 해제한다.
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            ShopManager.OnChangeGoldAmount -= AddUsedGold;
            DiceManager.OnChangeMaxHP -= ChangeMaxHP;

            Enemy.OnDamaged -= OnEnemyDamaged;
            PlayerStatus.OnHealed -= OnPlayerHealed;
            ShopManager.OnItemPurchased -= OnItemPurchased;
            TurnCalculator.OnBombChainSettled -= OnBombChainSettled;
        }

        public void AddUsedGold(int amount)
        {
            UsedGolds += Mathf.Max(0, amount);
            if (UsedGolds >= 7777)
            {
                Unlock(UnlockFlag.Spend7777GoldInRun);
            }
        }

        public void ChangeMaxHP(int value)
        {
            if (value >= 300)
            {
                Unlock(UnlockFlag.MaxHPThreshold300);
            }
        }

        private void OnEnemyDamaged(int actualDamage, EnemyHitKind hitKind)
        {
            AddFigureBProgress(FigureBStat.Damage, actualDamage);
            if (hitKind == EnemyHitKind.Flame)
                AddFigureBProgress(FigureBStat.FlameDamage, actualDamage);
        }

        private void OnPlayerHealed(int healed) => AddFigureBProgress(FigureBStat.Heal, healed);

        private void OnItemPurchased() => AddFigureBProgress(FigureBStat.ShopPurchase, 1);

        private void OnBombChainSettled(int bombCount)
        {
            if (bombCount >= BombChainThreshold)
                AddFigureBProgress(FigureBStat.BombChain4, 1);
        }
    }
}
