using System;
using System.Collections.Generic;
using UnityEngine;

// 보드 위 주사위와 킵 슬롯, 풀 재사용을 담당합니다. 턴 규칙과 UI는 DiceManager가 결정합니다.
// MonoBehaviour가 아니므로 씬에 컴포넌트를 추가하지 않습니다.
public sealed class DiceBoardController
{
    public List<Dice> ActiveDice { get; }
    public bool HasRollingDice
    {
        get
        {
            foreach (var die in ActiveDice)
                if (die != null && die.IsRollAnimating) return true;
            return false;
        }
    }

    public bool HasUnkeptDice
    {
        get
        {
            foreach (var die in ActiveDice)
                if (die != null && die.gameObject.activeInHierarchy && !die.isKept) return true;
            return false;
        }
    }

    public bool CanReplaceUnkeptFromDeck
    {
        get
        {
            if (!HasUnkeptDice || deckManager == null) return false;
            return deckManager.drawPile.Count + deckManager.discardPile.Count > 0;
        }
    }
    private readonly GameObject dicePrefab;
    private readonly DeckManager deckManager;
    private readonly Transform[] keepSlots;
    private readonly Transform[] rollSlots;
    private readonly Dice[] keepSlotOccupants;
    private readonly List<Dice> dicePool = new List<Dice>();
    private readonly Action<DiceData1> onDiceDrawn;

    public DiceBoardController(GameObject prefab, Transform keepParent, Transform rollParent, List<Dice> activeDice, DeckManager deck, Action<DiceData1> onDraw = null)
    {
        dicePrefab = prefab;
        deckManager = deck;
        onDiceDrawn = onDraw;
        ActiveDice = activeDice;
        keepSlots = ReadSlots(keepParent);
        rollSlots = ReadSlots(rollParent);
        keepSlotOccupants = new Dice[keepSlots.Length];
    }

    private static Transform[] ReadSlots(Transform parent)
    {
        if (parent == null) return Array.Empty<Transform>();
        var slots = new Transform[parent.childCount];
        for (int i = 0; i < slots.Length; i++) slots[i] = parent.GetChild(i);
        return slots;
    }

    // UI 버퍼와 분리된 정산 스냅샷. 슬롯 순서를 유지하고 전달받은 버퍼를 재사용합니다.
    public void CollectKept(List<Dice> dice, List<int> values)
    {
        dice.Clear();
        values.Clear();
        foreach (var d in keepSlotOccupants)
        {
            if (d == null) continue;
            dice.Add(d);
            values.Add(d.currentValue);
        }
    }

    public void RemoveDiceMatching(Predicate<DiceData1> match)
    {
        for (int i = ActiveDice.Count - 1; i >= 0; i--)
        {
            Dice die = ActiveDice[i];
            if (die == null || !match(die.myData)) continue;
            // 장난의 저주로 그 턴만 바뀐 주사위가 지워지면 원래 주사위는 버린 더미로 돌려보낸다.
            if (DevilDiceBoss.IsSwapped(die.myData)) deckManager.discardPile.Add(DevilDiceBoss.OriginalOf(die.myData));
            ReleaseFromKeepSlot(die);
            die.isKept = false;
            die.RefreshHoverJuice();
            die.gameObject.SetActive(false);
            dicePool.Add(die);
            ActiveDice.RemoveAt(i);
        }
    }

    public void ClearBoard(bool returnPreviousDiceToDiscard = false)
    {
        //기존 활성화된 주사위들을 파괴하지 않고 비활성화하여 풀(Pool)에 보관
        foreach (var d in ActiveDice)
        {
            if (d != null)
            {
                d.isKept = false;
                d.RefreshHoverJuice();
                d.currentKeepIndex = -1;
                d.gameObject.SetActive(false);
                dicePool.Add(d);
                if (returnPreviousDiceToDiscard && d.myData != null)
                {
                    // 장난의 저주로 그 턴만 바뀐 주사위는 원래 주사위로 돌아간다.
                    deckManager.discardPile.Add(DevilDiceBoss.OriginalOf(d.myData));
                }
            }

        }
        ActiveDice.Clear();
        Array.Clear(keepSlotOccupants, 0, keepSlotOccupants.Length);
    }

    public void SpawnDice(bool returnPreviousDiceToDiscard, int currentStage, bool applyDrawEffects = true)
    {
        ClearBoard(returnPreviousDiceToDiscard);

        // 덱 리필 검사 로직 한 줄로 압축! (DeckManager에게 위임)
        deckManager.CheckAndRefillDrawPile(5);

        for (int i = 0; i < rollSlots.Length; i++)
        {
            // 복잡했던 덱 리필 및 드로우 로직이 단 한 줄로 끝납니다.
            DiceData1 drawnData = deckManager.DrawOneDice();
            if (drawnData == null) break;
            if (applyDrawEffects) onDiceDrawn?.Invoke(drawnData);

            // Instantiate 대신 풀에서 대기 중인 주사위 꺼내 쓰기
            Dice d;
            if (dicePool.Count > 0)
            {
                d = dicePool[dicePool.Count - 1];
                dicePool.RemoveAt(dicePool.Count - 1);
                d.transform.position = rollSlots[i].position;
                d.gameObject.SetActive(true);
            }
            else
            {
                GameObject go = UnityEngine.Object.Instantiate(dicePrefab, rollSlots[i].position, Quaternion.identity);
                d = go.GetComponent<Dice>();
            }

            d.rollPos = rollSlots[i].position;
            int initialFace = UnityEngine.Random.Range(0, 6);
            int initialVal = drawnData.faceValues[initialFace];

            d.SetData(drawnData, initialVal, initialFace);
            ActiveDice.Add(d);
        }
    }

    // 보드/더미는 전체 덱 인덱스를 저장하여 같은 종류의 주사위도 개별 인스턴스로 구분합니다.
    public void CaptureForSave(SaveData data)
    {
        var indices = new Dictionary<DiceData1, int>(deckManager.masterDeck.Count);
        for (int i = 0; i < deckManager.masterDeck.Count; i++)
        {
            var die = deckManager.masterDeck[i];
            if (die == null || indices.ContainsKey(die)) return;
            indices.Add(die, i);
        }
        for (int i = 0; i < ActiveDice.Count; i++)
        {
            var die = ActiveDice[i];
            // 장난의 저주로 그 턴만 바뀐 주사위는 원래 주사위로 저장한다.
            if (die == null || !die.gameObject.activeInHierarchy || die.myData == null || !indices.TryGetValue(DevilDiceBoss.OriginalOf(die.myData), out int deckIndex)) return;
            data.boardDice.Add(new SavedBoardDie { deckIndex = deckIndex, value = die.currentValue, rollSlotIndex = i, keepSlotIndex = die.isKept ? die.currentKeepIndex : -1 });
        }
        foreach (var die in deckManager.drawPile)
        {
            if (die == null || !indices.TryGetValue(die, out int index)) return;
            data.drawPileIndices.Add(index);
        }
        foreach (var die in deckManager.discardPile)
        {
            if (die == null || !indices.TryGetValue(die, out int index)) return;
            data.discardPileIndices.Add(index);
        }
        data.boardSaveVersion = 1;
        if (!CanRestoreState(data)) data.boardSaveVersion = 0;
    }

    public bool CanRestoreState(SaveData data)
    {
        if (data.boardSaveVersion != 1 || data.boardDice == null || data.boardDice.Count == 0 || data.boardDice.Count > rollSlots.Length || data.drawPileIndices == null || data.discardPileIndices == null) return false;
        int count = deckManager.masterDeck.Count;
        if (data.savedCurrentRerolls < 0 || data.savedMaxRerolls < 0) return false;
        var usedDice = new bool[count];
        var usedRollSlots = new bool[rollSlots.Length];
        var usedKeepSlots = new bool[keepSlots.Length];
        for (int i = 0; i < data.boardDice.Count; i++)
        {
            var saved = data.boardDice[i];
            if (saved == null || saved.deckIndex < 0 || saved.deckIndex >= count || usedDice[saved.deckIndex] || saved.rollSlotIndex < 0 || saved.rollSlotIndex >= rollSlots.Length || usedRollSlots[saved.rollSlotIndex] || saved.keepSlotIndex < -1 || saved.keepSlotIndex >= keepSlots.Length) return false;
            // ActiveDice 순서와 원래 굴림 위치가 일치해야 다음 저장/리롤에서도 위치가 유지됩니다.
            if (saved.rollSlotIndex != i) return false;
            usedDice[saved.deckIndex] = true;
            usedRollSlots[saved.rollSlotIndex] = true;
            if (saved.keepSlotIndex >= 0)
            {
                if (usedKeepSlots[saved.keepSlotIndex]) return false;
                usedKeepSlots[saved.keepSlotIndex] = true;
            }
        }
        foreach (int index in data.drawPileIndices)
        {
            if (index < 0 || index >= count || usedDice[index]) return false;
            usedDice[index] = true;
        }
        foreach (int index in data.discardPileIndices)
        {
            if (index < 0 || index >= count || usedDice[index]) return false;
            usedDice[index] = true;
        }
        return true;
    }

    public bool TryRestoreState(SaveData data)
    {
        if (!CanRestoreState(data)) return false;
        // 기존 오브젝트를 풀에 돌려놓되, 저장에서 복원한 버린 덱은 변경하지 않습니다.
        foreach (var die in ActiveDice)
        {
            if (die == null) continue;
            die.isKept = false;
            die.currentKeepIndex = -1;
            die.gameObject.SetActive(false);
            dicePool.Add(die);
        }
        ActiveDice.Clear();
        Array.Clear(keepSlotOccupants, 0, keepSlotOccupants.Length);
        foreach (var saved in data.boardDice)
        {
            Vector3 rollPosition = rollSlots[saved.rollSlotIndex].position;
            Dice die;
            if (dicePool.Count > 0)
            {
                int last = dicePool.Count - 1;
                die = dicePool[last];
                dicePool.RemoveAt(last);
                die.gameObject.SetActive(true);
            }
            else die = UnityEngine.Object.Instantiate(dicePrefab, rollPosition, Quaternion.identity).GetComponent<Dice>();
            die.isKept = false;
            die.SetData(deckManager.masterDeck[saved.deckIndex], saved.value);
            die.rollPos = rollPosition;
            die.currentKeepIndex = saved.keepSlotIndex;
            die.isKept = saved.keepSlotIndex >= 0;
            die.transform.position = die.isKept ? keepSlots[saved.keepSlotIndex].position : rollPosition;
            die.RefreshRestoredState();
            if (die.isKept) keepSlotOccupants[saved.keepSlotIndex] = die;
            ActiveDice.Add(die);
        }
        return true;
    }

    void AssignToKeepSlot(Dice d)
    {
        int index = Array.IndexOf(keepSlotOccupants, null);
        if (index != -1) { keepSlotOccupants[index] = d; d.currentKeepIndex = index; d.MoveToTarget(keepSlots[index].position); }
    }

    void ReleaseFromKeepSlot(Dice d)
    {
        if (d.currentKeepIndex != -1) { keepSlotOccupants[d.currentKeepIndex] = null; d.currentKeepIndex = -1; d.MoveToTarget(d.rollPos); }
    }

    public void RollUnkept()
    {
        foreach (var d in ActiveDice)
        {
            if (d == null || d.isKept) continue;
            int finalFace = UnityEngine.Random.Range(0, 6);
            int finalResult = d.myData.faceValues[finalFace];

            d.PlayRollEffect(finalResult, finalFace);
        }

    }

    // 킵하지 않은 보드 주사위를 드로우/버린 더미의 주사위로 교체합니다. 보드에 있는 주사위는 더미에 없으므로 먼저 뽑은 뒤 기존 데이터를 되돌립니다.
    public bool ReplaceUnkeptDiceFromDeck()
    {
        if (!CanReplaceUnkeptFromDeck) return false;

        var unkept = new List<Dice>(ActiveDice.Count);
        foreach (var die in ActiveDice)
        {
            if (die == null || !die.gameObject.activeInHierarchy || die.isKept || die.myData == null) continue;
            unkept.Add(die);
        }
        if (unkept.Count == 0) return false;

        // 장난의 저주로 그 턴만 바뀐 주사위는 원래 주사위로 더미에 돌아간다.
        var oldData = new List<DiceData1>(unkept.Count);
        for (int i = 0; i < unkept.Count; i++) oldData.Add(DevilDiceBoss.OriginalOf(unkept[i].myData));

        var replacements = new List<DiceData1>(unkept.Count);
        for (int i = 0; i < unkept.Count; i++)
        {
            DiceData1 drawn = deckManager.DrawOneDice();
            if (drawn == null) break;
            onDiceDrawn?.Invoke(drawn);
            replacements.Add(drawn);
        }

        int reused = 0;
        while (replacements.Count < unkept.Count && reused < oldData.Count)
        {
            replacements.Add(oldData[reused]);
            reused++;
        }

        for (int i = reused; i < oldData.Count; i++)
            deckManager.drawPile.Add(oldData[i]);
        if (deckManager.drawPile.Count > 1)
            deckManager.ShufflePile(deckManager.drawPile);

        for (int i = 0; i < unkept.Count; i++)
        {
            DiceData1 data = replacements[i];
            int finalFace = UnityEngine.Random.Range(0, 6);
            int finalValue = data.faceValues[finalFace];
            unkept[i].SetData(data, finalValue, finalFace);
            unkept[i].PlayRollEffect(finalValue, finalFace);
        }
        return true;
    }

    // 가니쉬 정화 대상: 보드에 놓인(활성) 디버프 주사위. 킵 여부는 따지지 않는다.
    public bool HasDebuffDice
    {
        get
        {
            foreach (var die in ActiveDice)
                if (IsPurifiable(die)) return true;
            return false;
        }
    }

    static bool IsPurifiable(Dice die) => die != null && die.gameObject.activeInHierarchy && die.myData != null && die.myData.IsDebuff;

    // 정화할 디버프 주사위를 무작위로 최대 count개 고른다.
    public List<Dice> PickDebuffDice(int count)
    {
        var candidates = new List<Dice>();
        foreach (var die in ActiveDice)
            if (IsPurifiable(die)) candidates.Add(die);
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }
        if (candidates.Count > count) candidates.RemoveRange(count, candidates.Count - count);
        return candidates;
    }

    // 가니쉬 정화 연출이 닿는 순간: 같은 자리의 주사위를 replacement로 바꾸고 새 눈으로 굴린다. 킵돼 있던 자리면 킵 상태를 유지한다.
    // 그사이 보드에서 빠졌거나 다른 주사위로 바뀌었으면 false.
    public bool PurifyDebuffDice(Dice die, DiceData1 expected, DiceData1 replacement)
    {
        if (die == null || replacement == null || !ActiveDice.Contains(die) || die.myData != expected) return false;
        bool wasKept = die.isKept;
        die.isKept = false; // Dice.SetData·PlayRollEffect는 킵된 주사위를 건너뛰므로 잠시 풀었다가 되돌린다.
        int finalFace = UnityEngine.Random.Range(0, 6);
        int finalValue = replacement.faceValues[finalFace];
        die.SetData(replacement, finalValue, finalFace);
        die.PlayRollEffect(finalValue, finalFace);
        die.isKept = wasKept;
        die.RefreshHoverJuice();
        return true;
    }

    public void SyncKeepSlots(out int keptCount, out bool hasDiceToRoll)
    {
        keptCount = 0;
        hasDiceToRoll = false;
        foreach (var d in ActiveDice)
        {
            if (d == null) continue;
            if (d.isKept) { if (d.currentKeepIndex == -1) AssignToKeepSlot(d); keptCount++; }
            else { if (d.currentKeepIndex != -1) ReleaseFromKeepSlot(d); hasDiceToRoll = true; }
        }
    }
}
