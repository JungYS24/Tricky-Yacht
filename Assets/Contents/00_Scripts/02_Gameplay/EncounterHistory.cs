using System.Collections.Generic;

// 한 바이옴 안에서 이미 만난 조우자 기록. 같은 바이옴에서는 일반 조우자를 다 만날 때까지 겹치지 않게 뽑는다(비복원 추출).
// 일반 조우자를 다 만나면 기록을 비우고 다시 섞는다. 데블 다이스는 일반 풀과 따로 확률로 나오고, 한 바이옴에서 한 번만 나온다.
// DiceManager가 들고 있고, 세이브에는 SaveData.encounterHistoryBiomeIndex / encounterSeenTypes / pendingEncounter* 로 들어간다.
[System.Serializable]
public class EncounterHistory
{
    public const int None = -1;

    public int biomeIndex = None;
    public List<int> seenTypes = new List<int>();
    // 조우 칸에 들어가 뽑았지만 아직 선택지를 고르지 않은 조우자. 이어하기 때 같은 조우자로 다시 연다.
    public int pendingType = None;
    public int pendingVariant = None;

    public bool HasPending => pendingType >= 0;

    public void Reset(int newBiomeIndex)
    {
        biomeIndex = newBiomeIndex;
        seenTypes.Clear();
        ClearPending();
    }

    // 바이옴이 바뀌었으면 기록을 비운다.
    public void EnsureBiome(int currentBiomeIndex)
    {
        if (biomeIndex != currentBiomeIndex) Reset(currentBiomeIndex);
    }

    public bool HasSeen(int type) => seenTypes.Contains(type);

    public void MarkSeen(int type)
    {
        if (!seenTypes.Contains(type)) seenTypes.Add(type);
    }

    public void SetPending(int type, int variant)
    {
        pendingType = type;
        pendingVariant = variant;
    }

    public void ClearPending()
    {
        pendingType = None;
        pendingVariant = None;
    }

    // 다음 조우자를 고르고 기록한다. 고를 수 있는 조우자가 없으면 None.
    // normalPool: 이 바이옴에 나오는 일반 조우자(데블 다이스 제외), devilType: 데블 다이스 종류 값,
    // devilInBiome: 데블 다이스가 이 바이옴에 나올 수 있는지, value01: 0~1 난수, range: [0, n) 정수 난수
    public int Pick(IList<int> normalPool, int devilType, bool devilInBiome, float devilChance,
        System.Func<float> value01, System.Func<int, int> range)
    {
        bool devilAvailable = devilInBiome && !HasSeen(devilType);
        if (devilAvailable && value01() < devilChance)
        {
            MarkSeen(devilType);
            return devilType;
        }

        if (normalPool == null || normalPool.Count == 0)
            return None;

        var candidates = new List<int>();
        for (int i = 0; i < normalPool.Count; i++)
            if (!HasSeen(normalPool[i]) && !candidates.Contains(normalPool[i])) candidates.Add(normalPool[i]);

        if (candidates.Count == 0)
        {
            // 일반 조우자를 다 만났다 → 데블 다이스 기록까지 비우고 다시 섞는다.
            seenTypes.Clear();
            for (int i = 0; i < normalPool.Count; i++)
                if (!candidates.Contains(normalPool[i])) candidates.Add(normalPool[i]);
        }

        int pick = candidates[range(candidates.Count)];
        MarkSeen(pick);
        return pick;
    }
}
