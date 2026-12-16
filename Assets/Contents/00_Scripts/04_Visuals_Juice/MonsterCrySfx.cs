using UnityEngine;

// 몬스터 계열별 울음소리. 등장(Enemy.Initialize)과 사망(Enemy.TakeDamage 처치 타격)에 낸다.
// 사망은 같은 울음소리를 낮은 피치로 늘여 비명처럼 들리게 한다.
public static class MonsterCrySfx
{
    public const float SpawnVolume = 1f;
    public const float SpawnPitch = 1f;
    public const float DeathVolume = 1.1f;
    public const float DeathPitch = 0.68f;

    public static void PlaySpawn(MonsterDataSO data)
    {
        if (TryGetId(data, out SfxId id)) Sfx.Play(id, SpawnVolume, SpawnPitch);
    }

    public static void PlayDeath(MonsterDataSO data)
    {
        if (TryGetId(data, out SfxId id)) Sfx.Play(id, DeathVolume, DeathPitch);
    }

    static bool TryGetId(MonsterDataSO data, out SfxId id)
    {
        id = SfxId.Cry_Goblin;
        if (data == null || data.cry == MonsterCry.None) return false;
        id = SfxId.Cry_Goblin + ((int)data.cry - (int)MonsterCry.Goblin);
        return true;
    }
}
