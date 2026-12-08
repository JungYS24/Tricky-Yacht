using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// 바이옴 안 조우자 중복 방지(EncounterHistory)와 세이브 호환
public class EncounterHistoryTests
{
    static readonly int Devil = (int)EncounterType.DevilDice;
    static readonly List<int> Pool = new List<int>
    {
        (int)EncounterType.Clown, (int)EncounterType.AbyssDealer, (int)EncounterType.Poacher, (int)EncounterType.Alchemist
    };

    // 데블 다이스 판정은 항상 실패(1.0)하고, 범위 난수는 매번 0번을 고르는 고정 난수
    static int PickNoDevil(EncounterHistory h) => h.Pick(Pool, Devil, true, 0.10f, () => 1f, n => 0);

    [Test]
    public void SameBiome_NoDuplicateUntilPoolExhausted()
    {
        var h = new EncounterHistory();
        h.EnsureBiome(0);
        var seen = new HashSet<int>();
        for (int i = 0; i < Pool.Count; i++)
            Assert.IsTrue(seen.Add(PickNoDevil(h)), "같은 바이옴에서 일반 조우자가 겹쳤다");
        CollectionAssert.AreEquivalent(Pool, seen);
    }

    [Test]
    public void PoolExhausted_ResetsAndCycles()
    {
        var h = new EncounterHistory();
        h.EnsureBiome(0);
        for (int i = 0; i < Pool.Count; i++) PickNoDevil(h);
        int next = PickNoDevil(h);
        Assert.Contains(next, Pool);
        Assert.AreEqual(1, h.seenTypes.Count, "순환하면 기록을 비우고 새로 고른 하나만 남는다");
    }

    [Test]
    public void BiomeChange_ClearsHistoryAndPending()
    {
        var h = new EncounterHistory();
        h.EnsureBiome(0);
        PickNoDevil(h);
        h.SetPending(Pool[0], 0);
        h.EnsureBiome(1);
        Assert.AreEqual(1, h.biomeIndex);
        Assert.IsEmpty(h.seenTypes);
        Assert.IsFalse(h.HasPending);
    }

    [Test]
    public void DevilDice_AppearsBelowChance_OncePerBiome()
    {
        var h = new EncounterHistory();
        h.EnsureBiome(0);
        Assert.AreEqual(Devil, h.Pick(Pool, Devil, true, 0.10f, () => 0.05f, n => 0));
        // 같은 바이옴에서는 판정이 성공해도 다시 나오지 않는다.
        Assert.AreNotEqual(Devil, h.Pick(Pool, Devil, true, 0.10f, () => 0.05f, n => 0));
    }

    [Test]
    public void DevilDice_NotPickedAtOrAboveChance_OrOutsideBiome()
    {
        var h = new EncounterHistory();
        h.EnsureBiome(0);
        Assert.AreNotEqual(Devil, h.Pick(Pool, Devil, true, 0.10f, () => 0.10f, n => 0));
        Assert.AreNotEqual(Devil, h.Pick(Pool, Devil, false, 0.10f, () => 0f, n => 0));
    }

    [Test]
    public void NormalCycle_AlsoClearsDevilRecord()
    {
        var h = new EncounterHistory();
        h.EnsureBiome(0);
        h.Pick(Pool, Devil, true, 0.10f, () => 0f, n => 0); // 데블 다이스
        for (int i = 0; i < Pool.Count; i++) PickNoDevil(h);
        PickNoDevil(h); // 일반 풀을 다 만나 순환
        Assert.IsFalse(h.HasSeen(Devil), "순환 초기화는 데블 다이스 기록도 비운다");
    }

    [Test]
    public void EmptyPool_ReturnsNone()
    {
        var h = new EncounterHistory();
        Assert.AreEqual(EncounterHistory.None, h.Pick(new List<int>(), Devil, false, 0.10f, () => 1f, n => 0));
    }

    [Test]
    public void OldSave_DefaultsToNoHistory()
    {
        // 조우 기록 필드가 없는 예전 세이브 JSON
        SaveData data = JsonUtility.FromJson<SaveData>("{\"mapSaveVersion\":1,\"biomeIndex\":2}");
        Assert.AreEqual(-1, data.encounterHistoryBiomeIndex);
        Assert.IsNotNull(data.encounterSeenTypes);
        Assert.IsEmpty(data.encounterSeenTypes);
        Assert.AreEqual(-1, data.pendingEncounterType);
        Assert.AreEqual(0, data.permanentRerollDelta);
        Assert.AreEqual(0, data.nextShopFreeSlots);
    }

    [Test]
    public void SaveRoundTrip_KeepsHistory()
    {
        var data = new SaveData
        {
            encounterHistoryBiomeIndex = 3,
            encounterSeenTypes = new List<int> { 1, 10 },
            pendingEncounterType = 10,
            pendingEncounterVariant = 2
        };
        SaveData back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
        Assert.AreEqual(3, back.encounterHistoryBiomeIndex);
        CollectionAssert.AreEqual(new[] { 1, 10 }, back.encounterSeenTypes);
        Assert.AreEqual(10, back.pendingEncounterType);
        Assert.AreEqual(2, back.pendingEncounterVariant);
    }
}
