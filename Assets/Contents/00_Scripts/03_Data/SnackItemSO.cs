using System.Collections.Generic;
using UnityEngine;

public enum SnackType { Cherry, Pancake, LimeJuice, Steak, Garnish, Peppermint, FortuneCookie }

[CreateAssetMenu(fileName = "NewSnack", menuName = "Shop/Items/Snack")]
public class SnackItemSO : BaseItemDataSO
{
    public const string ResourceFolder = "Snacks";

    [Header("--- 스낵 전용 스펙 ---")]
    public SnackType snackType;

    public override void ApplyItemEffect(DiceManager diceManager)
    {
        if (diceManager == null) return;

        float snackMultiplier = FigureEffectManager.Instance != null ? FigureEffectManager.Instance.GetSnackEffectMultiplier() : 1f;

        int hpBeforeSnack = diceManager.currentPlayerHP;
        switch (snackType)
        {
            case SnackType.Cherry:
                // [체리] 최종 데미지 배수 +0.2 (합연산)
                diceManager.snackBonusMult += 0.2f * snackMultiplier;
                break;

            case SnackType.Pancake:
                // [팬케이크] 기본 칩 수 +30
                diceManager.snackBonusChips +=
                    Mathf.FloorToInt(30f * snackMultiplier);
                break;

            case SnackType.LimeJuice:
                // [라임 주스] 리롤 기회 +1
                diceManager.snackBonusRerolls +=
                    Mathf.FloorToInt(1f * snackMultiplier);
                break;

            case SnackType.Steak:
                {
                    // [스테이크] 체력 10 회복
                    // 스낵 배율과 도도새의 고글의 회복 배율을 각각 한 번 적용
                    float healMultiplier = FigureEffectManager.Instance != null
                        ? FigureEffectManager.Instance.GetHealMultiplier()
                        : 1f;

                    int healAmount = Mathf.FloorToInt(
                        10f * snackMultiplier * healMultiplier);

                    diceManager.playerStatus.Heal(healAmount);
                    if (diceManager.currentPlayerHP > hpBeforeSnack && healMultiplier > 1f) FigureEffectManager.Instance?.NotifyPassiveApplied(FigureEffectType.IncreaseHealMultiplier);
                    break;
                }

            case SnackType.Garnish:
                {
                    // [가니쉬] 손(보드)의 디버프 주사위를 정화해 이번 전투 한정 무작위 주사위로 바꾼다. 스낵 배율만큼 개수 증가
                    int count = Mathf.Max(1, Mathf.FloorToInt(1f * snackMultiplier));
                    diceManager.TryPurifyDebuffDice(count, diceManager.pendingSnackOrigin);
                    break;
                }

            case SnackType.Peppermint:
                // [페퍼민트] 포획 활성화만 수행. 스낵 배율 적용 제외
                diceManager.isPeppermintActive = true;
                break;

            case SnackType.FortuneCookie:
                // [포춘쿠키] 킵하지 않은 주사위를 덱의 주사위로 교체. 스낵 배율 적용 제외
                diceManager.TryReplaceUnkeptDiceFromDeck();
                break;
        }

        bool snackApplied = snackType != SnackType.Peppermint
            && snackType != SnackType.FortuneCookie
            && (snackType != SnackType.Steak || diceManager.currentPlayerHP > hpBeforeSnack);
        if (snackApplied && snackMultiplier > 1f) FigureEffectManager.Instance?.NotifyPassiveApplied(FigureEffectType.MultiplySnackEffects);

        GameLog.Log($"스낵 [{itemName}] 사용! 효과가 적용되었습니다.");

        // 아이템 사용 후 화면에 바뀐 데미지/횟수/확률 등을 즉시 반영
        diceManager.ForceUpdateUI();
    }

    public static void RegisterResourceSnacks(List<BaseItemDataSO> pool)
    {
        if (pool == null) return;
        SnackItemSO[] loaded = Resources.LoadAll<SnackItemSO>(ResourceFolder);
        for (int i = 0; i < loaded.Length; i++)
        {
            SnackItemSO snack = loaded[i];
            if (snack == null || ContainsSnack(pool, snack)) continue;
            pool.Add(snack);
        }
    }

    public static void RegisterResourceSnacks(List<SnackItemSO> pool)
    {
        if (pool == null) return;
        SnackItemSO[] loaded = Resources.LoadAll<SnackItemSO>(ResourceFolder);
        for (int i = 0; i < loaded.Length; i++)
        {
            SnackItemSO snack = loaded[i];
            if (snack == null || ContainsSnack(pool, snack)) continue;
            pool.Add(snack);
        }
    }

    private static bool ContainsSnack(List<BaseItemDataSO> pool, SnackItemSO snack)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] == snack) return true;
            if (pool[i] is SnackItemSO other && IsSameSnack(other, snack)) return true;
        }
        return false;
    }

    private static bool ContainsSnack(List<SnackItemSO> pool, SnackItemSO snack)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] == snack || IsSameSnack(pool[i], snack)) return true;
        }
        return false;
    }

    // 같은 스낵인지. 상점 품목과 Resources 복사본처럼 에셋이 달라도 ID나 이름이 같으면 같은 스낵으로 본다.
    public static bool IsSameSnack(SnackItemSO a, SnackItemSO b)
    {
        if (a == null || b == null) return false;
        if (a == b) return true;
        if (!string.IsNullOrEmpty(a.Item_ID) && a.Item_ID == b.Item_ID) return true;
        if (!string.IsNullOrEmpty(a.itemName) && a.itemName == b.itemName) return true;
        return false;
    }
}
