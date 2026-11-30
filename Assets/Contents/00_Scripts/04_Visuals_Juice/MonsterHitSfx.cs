using UnityEngine;

// 몬스터가 공격당할 때 내는 재질별 피격음. Enemy.TakeDamage 가 실제 피해가 들어간 프레임에 부른다.
public static class MonsterHitSfx
{
    // 세기: BaseVolume + DamageVolume × clamp01(실제 피해 / 최대 체력), 최대 MaxVolume
    public const float BaseVolume = 0.85f;
    public const float DamageVolume = 0.3f;
    public const float MaxVolume = 1.0f;
    public const float FlameTickVolume = 0.5f;      // 화염 지속 피해
    public const float BombChainVolume = 0.6f;      // 폭탄 연쇄(폭발음이 따로 난다)
    public const float DevilFinalKillVolume = 0.6f; // 2페이즈 악마주사위 처치 타격(Boss_Shatter 가 따로 난다)
    public const float Pitch = 1f;
    // 같은 몬스터가 이 시간 안에 다시 맞으면 소리를 생략한다(첫 것만 낸다).
    public const float MinInterval = 0.06f;

    public static float Volume(int actualDamage, int maxHp, EnemyHitKind hitKind, bool devilFinalKill)
    {
        float volume = Mathf.Min(MaxVolume, BaseVolume + DamageVolume * Mathf.Clamp01((float)actualDamage / Mathf.Max(1, maxHp)));
        if (hitKind == EnemyHitKind.Flame) volume *= FlameTickVolume;
        else if (hitKind == EnemyHitKind.Bomb) volume *= BombChainVolume;
        if (devilFinalKill) volume *= DevilFinalKillVolume;
        return volume;
    }

    public static SfxId ToSfxId(MonsterHitSound kind)
    {
        switch (kind)
        {
            case MonsterHitSound.Armor: return SfxId.Hit_Armor;
            case MonsterHitSound.Stone: return SfxId.Hit_Stone;
            case MonsterHitSound.Soft: return SfxId.Hit_Soft;
            case MonsterHitSound.Spirit: return SfxId.Hit_Spirit;
            default: return SfxId.Hit_Flesh;
        }
    }
}
