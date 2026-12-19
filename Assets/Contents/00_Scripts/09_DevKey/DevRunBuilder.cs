#if ENABLE_DEV_KEY && (UNITY_EDITOR || DEVELOPMENT_BUILD)
using System.Collections.Generic;
using UnityEngine;

// DevBossPreset으로 "비차원 보스 직전 칸에 서 있는" 런 세이브(SaveData)를 만든다.
// 로비에서 부르므로 DiceManager·InventoryManager 없이 데이터만으로 만든다. RNG는 쓰지 않는다(지도는 고정 시드).
public static class DevRunBuilder
{
    // DiceManager 기본 족보 배수(하이카드 ~ 야추). 세이브에 0이 들어가면 복원 때 배수가 0이 되므로 채워 둔다.
    static readonly float[] DefaultHandMult = { 1.0f, 1.2f, 1.4f, 1.5f, 1.7f, 1.8f, 2.0f, 2.5f };

    public static SaveData Build(DevBossPreset preset)
    {
        if (preset == null) throw new System.ArgumentNullException(nameof(preset));
        var data = new SaveData
        {
            isDevRun = true,
            debuffSaveVersion = 1,
            boardSaveVersion = 0,
            savedFakeDiceIndex = -1,
        };

        // 캐릭터: 체력 가득(프리셋 체력이 있으면 그 값), 프리셋 골드
        int hp = preset.playerHP > 0
            ? preset.playerHP
            : preset.character != null && preset.character.InitialHP > 0
                ? preset.character.InitialHP
                : BalanceConfig.Current.playerMaxHP;
        data.playerMaxHP = hp;
        data.currentPlayerHP = hp;
        data.currentGold = preset.gold;

        data.multHighCard = DefaultHandMult[0]; data.multOnePair = DefaultHandMult[1];
        data.multTwoPair = DefaultHandMult[2]; data.multTriple = DefaultHandMult[3];
        data.multFullHouse = DefaultHandMult[4]; data.multFourOfAKind = DefaultHandMult[5];
        data.multStraight = DefaultHandMult[6]; data.multYacht = DefaultHandMult[7];

        foreach (DiceData1 die in BuildDeck(preset)) data.deckDiceList.Add(ToSaved(die));

        foreach (string id in preset.figureIds)
            if (!string.IsNullOrEmpty(id)) data.ownedFigureIDs.Add(id);

        // 스낵: 예전 형식(이름 목록)으로 넣으면 복원 때 빈 칸에 순서대로 들어간다.
        data.snackSlotSaveVersion = 0;
        foreach (SnackItemSO snack in preset.snacks)
            if (snack != null) data.ownedSnackIDs.Add(snack.itemName);

        WriteMap(preset, data);
        return data;
    }

    // 여정 주사위 + 프리셋 주사위(코팅·위성·스탬프 부착). 게임의 시작 덱처럼 여정 주사위가 맨 앞이다.
    public static List<DiceData1> BuildDeck(DevBossPreset preset)
    {
        var deck = new List<DiceData1> { JourneyDice.Create(preset.journeyDie) };
        foreach (DevDiceEntry entry in preset.dice)
        {
            if (entry == null) continue;
            DiceData1 die = entry.source != null ? entry.source.CreateDiceData() : new DiceData1();
            if (entry.coating != null)
            {
                // CoatingSelectionPanel.Confirm과 같은 값
                die.isCoated = true;
                die.type = entry.coating.coatingType;
                die.multiplier = entry.coating.scoreMultiplier;
                die.diceColor = entry.coating.coatingColor;
            }
            die.activeSatellites = new List<SatelliteType>(entry.satellites ?? new List<SatelliteType>());
            die.stampType = entry.stamp;
            deck.Add(die);
        }
        return deck;
    }

    // GameSaveManager.WriteDeck과 같은 형식
    static SavedDiceData ToSaved(DiceData1 d)
    {
        var s = new SavedDiceData
        {
            diceName = d.diceName,
            faceValues = d.faceValues != null ? (int[])d.faceValues.Clone() : null,
            specialEffect = (int)d.specialEffect,
            debuffType = (int)d.debuffType,
            isJourneyDice = d.isJourneyDice,
            isCoated = d.isCoated,
            type = (int)d.type,
            multiplier = d.multiplier,
            diceColor = d.diceColor,
            stampType = (int)d.stampType,
            activeSatellites = new List<int>(),
        };
        if (d.faceEffects != null && d.faceEffects.Length > 0)
        {
            s.faceEffects = new int[d.faceEffects.Length];
            for (int i = 0; i < s.faceEffects.Length; i++) s.faceEffects[i] = (int)d.faceEffects[i];
        }
        if (d.activeSatellites != null)
            foreach (SatelliteType sat in d.activeSatellites) s.activeSatellites.Add((int)sat);
        return s;
    }

    // 고정 시드로 비차원 지도를 만들고, 보스와 이어진 마지막 일반 칸까지 걸어온 상태로 둔다.
    // 다음 이동은 1칸으로 남겨 두어 노드 선택 화면에서 고를 수 있는 칸은 보스뿐이다.
    static void WriteMap(DevBossPreset preset, SaveData data)
    {
        MapTableData table = preset.mapTable != null ? MapTableData.Parse(preset.mapTable.text) : new MapTableData();
        var stage = new StageManager { runSeed = preset.mapSeed, biomeIndex = preset.biomeIndex };
        MapData map = MapGenerator.Generate(stage.runSeed, stage.biomeIndex, preset.biome, table);
        stage.currentMap = map;

        List<int> path = PathToBossNeighbor(map, table.Config.MaxPathLength - 1);
        var visited = new List<int>();
        var passed = new List<int>();
        int last = path.Count - 1;
        for (int i = 0; i < path.Count; i++)
        {
            MapNode node = map.nodes[path[i]];
            // 끝 칸부터 두 칸마다 멈춘 것으로 친다(여정 주사위 평균 이동 2). 상인 고정층은 항상 멈춘다.
            if ((last - i) % 2 == 0 || node.isShopRow) visited.Add(node.id);
            else passed.Add(node.id);
        }

        MapNode current = map.nodes[path[last]];
        stage.ApplyNodeDifficulty(current, table.Config);

        data.mapSaveVersion = 1;
        data.runSeed = stage.runSeed;
        data.biomeIndex = stage.biomeIndex;
        data.savedBiomeType = (int)preset.biome;
        data.currentStage = stage.currentStage;
        data.currentNodeId = current.id;
        data.currentNodeCleared = true;
        data.visitedNodeIds = visited;
        data.passedNodeIds = passed;
        data.pendingJourneyMove = 1;
    }

    // 0행에서 보스와 이어진 lastRow 칸까지의 경로(노드 id). 결정적으로 고른다.
    static List<int> PathToBossNeighbor(MapData map, int lastRow)
    {
        MapNode boss = map.nodes[map.bossId];
        int bossCol = boss.col;
        MapNode target = null;
        foreach (int parentId in boss.parents)
        {
            MapNode n = map.nodes[parentId];
            if (n == null || n.row != lastRow) continue;
            if (target == null || Better(n, target, bossCol)) target = n;
        }
        if (target == null) throw new System.Exception("[DevKey] 보스와 이어진 마지막 칸이 없습니다.");

        var path = new List<int> { target.id };
        MapNode cur = target;
        while (cur.row > 0)
        {
            MapNode next = null;
            foreach (int parentId in cur.parents)
            {
                MapNode p = map.nodes[parentId];
                if (p == null) continue;
                // 지름길이 아닌 칸, 가까운 행, 낮은 id 순으로 고른다.
                if (next == null
                    || (next.isShortcut && !p.isShortcut)
                    || (next.isShortcut == p.isShortcut && (p.row > next.row || (p.row == next.row && p.id < next.id))))
                    next = p;
            }
            if (next == null) break;
            path.Add(next.id);
            cur = next;
        }
        path.Reverse();
        return path;
    }

    static bool Better(MapNode a, MapNode b, int bossCol)
    {
        int da = Mathf.Abs(a.col - bossCol), db = Mathf.Abs(b.col - bossCol);
        return da != db ? da < db : a.id < b.id;
    }
}
#endif
