#if UNITY_EDITOR && ENABLE_DEV_KEY
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// 개발자 키 보스전 프리셋 검증 (DevKey_BossEntry_Spec 3-5장).
// DevBossPreset의 덱·강화·피규어(실제 FigureNode 데이터)로 비차원 보스(악마주사위)만 반복해서 싸운다.
// 결산 순서는 CombatFlowController.ResolveTurn/ProcessTurnResolution을 따른다:
//   가시 → 피규어 족보 트리거(즉시 피해·칩·배수) → 점수 → 일반 공격+다크 → 추가 공격 → 폭탄 → 가시 면
//   → (2페이즈) 영혼 포식 → 화상(누적 스택 × 용광로) → 적 공격(OnDamaged) → 간식 시간/심연의 숨결.
// 단순화: 스낵은 쓰지 않는다(보수적). 리롤은 봇이 몬테카를로로 기대 피해가 가장 큰 쪽을 고른다.
// 배치모드: -executeMethod BalanceSimulator.RunDevBossBatch [-simRuns 1000] [-simSeed 1] [-simOut Docs/Balancing/DevBossSim.md]
public static partial class BalanceSimulator
{
    const string DevBossOut = "Docs/Balancing/DevBossSim.md";
    const int DevBossMaxTurns = 40;
    const int RerollSamples = 16;

    public static void RunDevBossBatch()
    {
        string[] args = Environment.GetCommandLineArgs();
        RunDevBoss(ArgInt(args, "-simRuns", 1000), ArgInt(args, "-simSeed", 1), ArgString(args, "-simOut", DevBossOut));
    }

    [MenuItem("Tools/Balance/Simulate Dev Boss (1000)")]
    public static void RunDevBossFromMenu() => EditorUtility.RevealInFinder(RunDevBoss(1000, 1, DevBossOut));

    // ---------------- 준비 ----------------

    class FigEntry { public FigureItemSO fig; public FigureNode node; }

    class DevWorld
    {
        public BalanceConfig cfg;
        public DevBossPreset preset;
        public MonsterDataSO boss;
        public int bossMaxHp, bossAtk, combatsInBiome, stage;
        public List<FigureItemSO> figures = new List<FigureItemSO>();
        public Dictionary<FigureTriggerType, List<FigEntry>> triggers = new Dictionary<FigureTriggerType, List<FigEntry>>();
        public float bombMult = 1f, flameMult = 1f, iceMultExtra, iceChipsExtra;
        public int reduceTaken;
        public int playerHp;
    }

    static DevWorld LoadDevWorld()
    {
        var w = new DevWorld { cfg = BalanceConfig.Current };
        w.preset = AssetDatabase.LoadAssetAtPath<DevBossPreset>("Assets/Resources/DevBossPreset.asset");
        if (w.preset == null) throw new Exception("DevBossPreset 없음");
        BiomeDataSO voidBiome = AssetDatabase.FindAssets("t:BiomeDataSO", new[] { BiomeFolder })
            .Select(g => AssetDatabase.LoadAssetAtPath<BiomeDataSO>(AssetDatabase.GUIDToAssetPath(g)))
            .First(b => b != null && b.biomeType == w.preset.biome);
        w.boss = voidBiome.bossMonster;

        // 개발자 런 세이브와 같은 지도 위치에서 바이옴 안 전투 수를 센다(보스 체력 성장에 쓰인다).
        SaveData save = DevRunBuilder.Build(w.preset);
        MapTableData table = MapTableData.Parse(w.preset.mapTable.text);
        MapData map = MapGenerator.Generate(save.runSeed, save.biomeIndex, w.preset.biome, table);
        w.combatsInBiome = save.visitedNodeIds.Count(id => MapTableData.IsCombatNode(map.nodes[id].type) || map.nodes[id].type == MapNodeType.Boss);
        w.stage = save.currentStage + 1;
        w.bossMaxHp = w.cfg.ScaleHp(w.boss.maxHp, save.biomeIndex, w.combatsInBiome, w.stage);
        w.bossAtk = w.cfg.ScaleAtk(w.boss.baseAtk, save.biomeIndex, w.combatsInBiome, w.stage);
        w.playerHp = save.playerMaxHP;

        var byId = new Dictionary<string, FigureItemSO>();
        foreach (string g in AssetDatabase.FindAssets("t:FigureItemSO", new[] { "Assets/Contents/05_DataSO/FiguresSO" }))
        {
            var f = AssetDatabase.LoadAssetAtPath<FigureItemSO>(AssetDatabase.GUIDToAssetPath(g));
            if (f != null && !string.IsNullOrEmpty(f.Item_ID)) byId[f.Item_ID] = f;
        }
        foreach (string id in w.preset.figureIds)
        {
            if (!byId.TryGetValue(id, out FigureItemSO fig)) throw new Exception("피규어 없음: " + id);
            w.figures.Add(fig);
            foreach (FigureNode node in fig.figureNodes)
            {
                if (!w.triggers.TryGetValue(node.triggerType, out var list)) w.triggers[node.triggerType] = list = new List<FigEntry>();
                list.Add(new FigEntry { fig = fig, node = node });
                if (node.triggerType != FigureTriggerType.Always) continue;
                foreach (var e in node.effects)
                {
                    switch (e.effectType)
                    {
                        case FigureEffectType.IncreaseBombDamagePercent: w.bombMult += e.effectValue / 100f; break;
                        case FigureEffectType.IncreaseFlameDamagePercent: w.flameMult += e.effectValue / 100f; break;
                        case FigureEffectType.AddIceMultiplier: w.iceMultExtra += e.effectValue; break;
                        case FigureEffectType.AddIceChips: w.iceChipsExtra += e.effectValue; break;
                        case FigureEffectType.ReduceDamageTaken: if (e.calcType == EffectCalcType.Flat) w.reduceTaken += Mathf.FloorToInt(e.effectValue); break;
                    }
                }
            }
        }
        return w;
    }

    // ---------------- 전투 상태 ----------------

    class DevFight
    {
        public System.Random rng;
        public int hp, maxHp, shield;
        public int bossHp, bossMaxHp, bossBaseAtk, bossAtk, bossTurnMax, bossTurnLeft;
        public bool phase2;
        public float stageMult, permMult;
        public int flameStack, pendingFigureFlame, extraAttacks;
        public List<DiceData1> deck, draw = new List<DiceData1>(), discard = new List<DiceData1>();
        public int turns;
        public int maxTurnDamage;
        public bool won;
        public string loseCause;
    }

    // 한 결산의 결과(봇 판단과 실제 적용이 같은 계산을 쓴다)
    struct TurnOutcome
    {
        public int figureDamage, attack, darkDamage, bomb, flameAdd, heal, selfDamage, spine, shieldGain;
        public float combatMultAdd, permMultAdd;
        public int extraAttacks;
        public HandRank rank;
        public int Immediate => figureDamage + attack * (1 + extraAttacks) + bomb;
    }

    static readonly float[] DevHandMult = { 1.0f, 1.2f, 1.4f, 1.5f, 1.7f, 1.8f, 2.0f, 2.5f };

    static HandRank RankOf(int[] v, out float mult)
    {
        var counts = v.GroupBy(x => x).Select(g => g.Count()).OrderByDescending(c => c).ToList();
        bool straight = v.Length == 5 && v.Distinct().Count() == 5 && !v.Contains(0) && v.Max() - v.Min() == 4;
        HandRank r;
        if (counts[0] == 5) r = HandRank.Yacht;
        else if (straight) r = HandRank.Straight;
        else if (counts[0] == 4) r = HandRank.FourOfAKind;
        else if (counts[0] == 3 && counts.Count > 1 && counts[1] == 2) r = HandRank.FullHouse;
        else if (counts[0] == 3) r = HandRank.Triple;
        else if (counts[0] == 2 && counts.Count > 1 && counts[1] == 2) r = HandRank.TwoPair;
        else if (counts[0] == 2) r = HandRank.OnePair;
        else r = HandRank.HighCard;
        mult = DevHandMult[RankIndex(r)];
        return r;
    }

    static int RankIndex(HandRank r)
    {
        switch (r)
        {
            case HandRank.OnePair: return 1; case HandRank.TwoPair: return 2; case HandRank.Triple: return 3;
            case HandRank.FullHouse: return 4; case HandRank.FourOfAKind: return 5; case HandRank.Straight: return 6;
            case HandRank.Yacht: return 7; default: return 0;
        }
    }

    static FigureTriggerType HandTrigger(HandRank r)
    {
        switch (r)
        {
            case HandRank.OnePair: return FigureTriggerType.OnePair; case HandRank.TwoPair: return FigureTriggerType.TwoPair;
            case HandRank.Triple: return FigureTriggerType.Triple; case HandRank.FullHouse: return FigureTriggerType.FullHouse;
            case HandRank.FourOfAKind: return FigureTriggerType.FourOfAKind; case HandRank.Straight: return FigureTriggerType.Straight;
            case HandRank.Yacht: return FigureTriggerType.Yacht; default: return FigureTriggerType.None;
        }
    }

    static bool Hit(System.Random rng, float probability) => probability <= 0f || rng.NextDouble() * 100.0 < probability;

    // 손 5개와 눈으로 결산 결과를 계산한다. 적 체력 변화는 f를 바꾸지 않는다(봇 평가와 실제 적용에 같이 쓴다).
    static TurnOutcome Evaluate(DevWorld w, DevFight f, List<DiceData1> hand, int[] v, System.Random rng)
    {
        var o = new TurnOutcome();
        float handMult;
        o.rank = RankOf(v, out handMult);
        int enemyHp = f.bossHp;

        // 가시 디버프 주사위: 결산 시작에 눈×2 피해
        for (int i = 0; i < 5; i++) if (hand[i].debuffType == DebuffDiceType.Spine) o.spine += Mathf.Max(0, v[i]) * 2;

        // 피규어 족보·같은 눈 3개 트리거
        int figChips = 0; float figMult = 0f;
        var trig = new List<FigureTriggerType>();
        for (int n = 1; n <= 6; n++) if (v.Count(x => x == n) >= 3) trig.Add(FigureTriggerType.ThreeOf1 + (n - 1));
        if (HandTrigger(o.rank) != FigureTriggerType.None) trig.Add(HandTrigger(o.rank));
        foreach (var t in trig)
        {
            if (!w.triggers.TryGetValue(t, out var list)) continue;
            foreach (var entry in list)
                foreach (var e in entry.node.effects)
                {
                    if (!Hit(rng, e.probability)) continue;
                    float val = e.effectValue;
                    if (e.calcType == EffectCalcType.EnemyHP) val = enemyHp * e.effectValue / 100f;
                    else if (e.calcType == EffectCalcType.EnemyMaxHP) val = f.bossMaxHp * e.effectValue / 100f;
                    else if (e.calcType == EffectCalcType.OwnedFigures) val = w.figures.Count * e.effectValue;
                    switch (e.effectType)
                    {
                        case FigureEffectType.AddChips: figChips += Mathf.FloorToInt(val); break;
                        case FigureEffectType.AddMultiplier: figMult += val; break;
                        case FigureEffectType.DamageEnemy: { int d = Mathf.Min(enemyHp, Mathf.FloorToInt(val)); o.figureDamage += d; enemyHp -= d; } break;
                        case FigureEffectType.AddShield: o.shieldGain += Mathf.FloorToInt(val); break;
                        case FigureEffectType.AddFlameDamage: o.flameAdd += Mathf.FloorToInt(val); break;
                        case FigureEffectType.AddCombatMultiplier: o.combatMultAdd += val; break;
                        case FigureEffectType.AddPermanentMultiplier: o.permMultAdd += val; break;
                        case FigureEffectType.AddExtraAttack: o.extraAttacks += Mathf.FloorToInt(val); break;
                        case FigureEffectType.HealHP: o.heal += Mathf.FloorToInt(val); break;
                    }
                }
        }

        // 주사위 효과 (TurnCalculator.CalculateDiceEffects)
        int chips = 0, stampDamage = 0, bombRaw = 0, bombCount = 0, darkCount = 0;
        float mult = 0f, curse = 1f;
        bool[] used = UsedInHand(o.rank, v);
        for (int i = 0; i < 5; i++)
        {
            DiceData1 d = hand[i];
            int val = v[i];
            chips += val;
            if (d.debuffType == DebuffDiceType.Curse) curse *= Mathf.Clamp01(1f - val * 0.05f);
            int face = d.FindFaceIndex(val);
            switch (d.GetFaceEffect(face))
            {
                case SpecialDieEffect.Heart: o.heal += val; break;
                case SpecialDieEffect.Flame: o.flameAdd += val * 2; break;
                case SpecialDieEffect.Thorn: o.selfDamage += val; break;
                case SpecialDieEffect.Bomb: if (val > 0) { int b = val * TurnCalculator.BombDamagePerPip; if (val >= TurnCalculator.BombCritFace) b *= TurnCalculator.BombCritMultiplier; bombRaw += b; bombCount++; } break;
                case SpecialDieEffect.Odd: if (val > 0) chips += TurnCalculator.OddChipsPerDie; break;
                case SpecialDieEffect.Even: if (val > 0) mult += TurnCalculator.EvenMultPerDie; break;
            }
            if (d.isCoated)
            {
                switch (d.type)
                {
                    case DiceType.Prism: mult += d.multiplier - 1f; break;
                    case DiceType.Ice: chips += 10 + Mathf.FloorToInt(w.iceChipsExtra); mult += w.iceMultExtra; break;
                    case DiceType.Dark: darkCount++; break;
                }
            }
            foreach (var sat in d.activeSatellites)
            {
                if (sat == SatelliteType.Mercury) chips += 15;
                else if (sat == SatelliteType.Mars) mult += 1.1f;
                else if (sat == SatelliteType.Jupiter) o.heal += 2;
            }
            if (d.stampType == StampType.Spade) { if (used[i]) chips += TurnCalculator.SpadeChips; else stampDamage += Mathf.Max(0, val); }
            else if (d.stampType == StampType.Heart) o.shieldGain += TurnCalculator.HeartShield;
        }

        chips += figChips;
        float totalMult = (handMult + figMult + f.stageMult + o.combatMultAdd + mult + f.permMult + o.permMultAdd) * curse;
        int attack = Mathf.FloorToInt(chips * totalMult) + stampDamage;
        int dark = 0;
        for (int k = 0; k < darkCount; k++) { int drop = Mathf.FloorToInt(enemyHp * 0.1f); dark += drop; enemyHp -= drop; }
        if (f.phase2 && (o.rank == HandRank.OnePair || o.rank == HandRank.TwoPair)) { attack = 0; dark = 0; }
        o.attack = attack + dark;
        o.darkDamage = dark;
        o.bomb = TurnCalculator.ApplyBombDamageMultiplier(TurnCalculator.ApplyBombChain(bombRaw, bombCount), w.bombMult);
        return o;
    }

    // HandRankUtil.IsUsedInHand 근사: 스트레이트·야추는 전부, 그 외는 2개 이상인 눈
    static bool[] UsedInHand(HandRank r, int[] v)
    {
        var used = new bool[v.Length];
        for (int i = 0; i < v.Length; i++)
            used[i] = r == HandRank.Straight || r == HandRank.Yacht || (r != HandRank.HighCard && v.Count(x => x == v[i]) >= 2);
        return used;
    }

    static int Roll(DiceData1 d, System.Random rng) => d.faceValues[rng.Next(d.faceValues.Length)];

    // 봇 평가 점수: 이번 턴에 바로 들어가는 피해 + 쌓이는 화상의 다음 턴 가치
    static float Score(DevWorld w, TurnOutcome o) => o.Immediate + o.flameAdd * w.flameMult;

    static int[] ChooseRerolls(DevWorld w, DevFight f, List<DiceData1> hand, int[] values, int rerolls)
    {
        int[] v = (int[])values.Clone();
        for (int r = 0; r < rerolls; r++)
        {
            float current = Score(w, Evaluate(w, f, hand, v, new System.Random(1)));
            if (f.bossHp - Evaluate(w, f, hand, v, new System.Random(1)).Immediate <= 0) break;
            int bestMask = 0; float best = current;
            for (int mask = 1; mask < 32; mask++)
            {
                float sum = 0f;
                for (int s = 0; s < RerollSamples; s++)
                {
                    int[] t = (int[])v.Clone();
                    for (int i = 0; i < 5; i++) if ((mask & (1 << i)) != 0) t[i] = Roll(hand[i], f.rng);
                    sum += Score(w, Evaluate(w, f, hand, t, f.rng));
                }
                float avg = sum / RerollSamples;
                if (avg > best) { best = avg; bestMask = mask; }
            }
            if (bestMask == 0) break;
            for (int i = 0; i < 5; i++) if ((bestMask & (1 << i)) != 0) v[i] = Roll(hand[i], f.rng);
        }
        return v;
    }

    static void DevShuffle<T>(List<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
    }

    static DiceData1 MakeDebuff(DebuffDiceType type)
    {
        var d = new DiceData1(type == DebuffDiceType.Curse ? "저주 주사위" : "가시 주사위", new[] { 1, 2, 3, 4, 5, 6 });
        d.debuffType = type;
        return d;
    }

    // 보스에게 피해. 1페이즈가 0이 되면 각성(체력 재충전), 2페이즈가 0이면 승리.
    static void DamageBoss(DevWorld w, DevFight f, int amount)
    {
        if (amount <= 0 || f.won) return;
        f.bossHp -= amount;
        if (f.bossHp > 0) return;
        if (!f.phase2)
        {
            f.phase2 = true;
            f.bossHp = Mathf.Max(1, Mathf.RoundToInt(f.bossMaxHp * w.cfg.devilPhase2HpMultiplier));
            RollEye(f);
            AddBrand(w, f);
        }
        else { f.bossHp = 0; f.won = true; }
    }

    static void RollEye(DevFight f)
    {
        int face = f.rng.Next(6);
        int[] turns = { 1, 1, 2, 2, 3, 3 };
        float[] mult = { 0.6f, 0.6f, 1f, 1f, 1.8f, 1.8f };
        f.bossTurnMax = turns[face];
        f.bossTurnLeft = f.bossTurnMax;
        f.bossAtk = Math.Max(1, Mathf.RoundToInt(f.bossBaseAtk * mult[face]));
    }

    static void AddBrand(DevWorld w, DevFight f)
    {
        for (int i = 0; i < w.cfg.devilBrandCount; i++)
        {
            DiceData1 d = MakeDebuff(f.rng.Next(2) == 0 ? DebuffDiceType.Spine : DebuffDiceType.Curse);
            f.deck.Add(d);
            f.draw.Insert(f.rng.Next(f.draw.Count + 1), d);
        }
    }

    static void HurtPlayer(DevFight f, int dmg)
    {
        int blocked = Math.Min(f.shield, dmg);
        f.shield -= blocked;
        f.hp -= dmg - blocked;
    }

    static DevFight Fight(DevWorld w, int seed)
    {
        var f = new DevFight
        {
            rng = new System.Random(seed),
            hp = w.playerHp, maxHp = w.playerHp,
            bossMaxHp = w.bossMaxHp, bossHp = w.bossMaxHp, bossBaseAtk = w.bossAtk, bossAtk = w.bossAtk,
            bossTurnMax = w.cfg.AttackTurnFor(MonsterGrade.Boss),
        };
        f.bossTurnLeft = f.bossTurnMax;
        f.deck = DevRunBuilder.BuildDeck(w.preset);
        f.draw = new List<DiceData1>(f.deck);
        DevShuffle(f.draw, f.rng);

        // 전투 시작 피규어
        if (w.triggers.TryGetValue(FigureTriggerType.OnCombatStart, out var start))
            foreach (var entry in start)
                foreach (var e in entry.node.effects)
                {
                    float val = e.calcType == EffectCalcType.EnemyMaxHP ? f.bossMaxHp * e.effectValue / 100f : e.effectValue;
                    if (e.effectType == FigureEffectType.ReduceEnemyMaxHP) { f.bossMaxHp = Math.Max(1, f.bossMaxHp - Mathf.FloorToInt(val)); f.bossHp = Math.Min(f.bossHp, f.bossMaxHp); }
                    else if (e.effectType == FigureEffectType.AddFlameDamage) f.pendingFigureFlame += Mathf.FloorToInt(val);
                    else if (e.effectType == FigureEffectType.AddShield) f.shield += Mathf.FloorToInt(val);
                }

        int roundRerollBonus = 0;
        if (w.triggers.TryGetValue(FigureTriggerType.OnRoundStart, out var round))
            foreach (var entry in round)
                foreach (var e in entry.node.effects)
                    if (e.effectType == FigureEffectType.AddReroll) roundRerollBonus += Mathf.FloorToInt(e.effectValue);

        while (!f.won && f.hp > 0 && f.turns < DevBossMaxTurns)
        {
            f.turns++;
            int bossBefore = f.bossHp + (f.phase2 ? 0 : f.bossMaxHp); // 두 페이즈 합산 남은 체력

            if (f.draw.Count < 5) { f.draw.AddRange(f.discard); f.discard.Clear(); DevShuffle(f.draw, f.rng); }
            var hand = f.draw.Take(5).ToList();
            f.draw.RemoveRange(0, hand.Count);
            var original = new List<DiceData1>(hand);

            // 1페이즈 장난의 저주: 보드 주사위 하나를 그 턴만 저주·가시 주사위로 바꾼다
            if (!f.phase2)
            {
                var cand = Enumerable.Range(0, 5).Where(i => !hand[i].IsDebuff && !hand[i].isJourneyDice).ToList();
                if (cand.Count > 0) hand[cand[f.rng.Next(cand.Count)]] = MakeDebuff(f.rng.Next(2) == 0 ? DebuffDiceType.Curse : DebuffDiceType.Spine);
            }

            int[] values = hand.Select(d => Roll(d, f.rng)).ToArray();
            values = ChooseRerolls(w, f, hand, values, w.cfg.maxRerolls + roundRerollBonus);

            TurnOutcome o = Evaluate(w, f, hand, values, f.rng);
            o.flameAdd += f.pendingFigureFlame;
            f.pendingFigureFlame = 0;

            // 가시 디버프 → 회복·보호막
            f.hp -= o.spine;
            if (f.hp <= 0) { f.loseCause = "가시"; break; }
            f.hp = Math.Min(f.maxHp, f.hp + o.heal);
            f.shield += o.shieldGain;
            f.permMult += o.permMultAdd;
            f.stageMult += o.combatMultAdd;
            f.flameStack += o.flameAdd;

            DamageBoss(w, f, o.figureDamage);
            bool phase2AtAttack = f.phase2;
            if (!f.won)
            {
                DamageBoss(w, f, o.attack);
                for (int i = 0; i < o.extraAttacks && !f.won; i++) DamageBoss(w, f, o.attack);
                DamageBoss(w, f, o.bomb);
            }
            // 가시 면(여정 주사위 해골): 적을 잡은 판이면 1 아래로 내려가지 않는다
            if (o.selfDamage > 0) f.hp = f.won ? Math.Max(1, f.hp - o.selfDamage) : f.hp - o.selfDamage;

            f.discard.AddRange(original);
            bool awakenedThisTurn = !phase2AtAttack && f.phase2;

            if (!f.won && f.hp > 0 && !awakenedThisTurn)
            {
                // 2페이즈 영혼 포식
                if (f.phase2)
                {
                    int remaining = f.deck.Count(d => !d.IsDebuff && !d.isJourneyDice);
                    var cand = original.Where(d => !d.IsDebuff && !d.isJourneyDice).ToList();
                    if (remaining >= 5 && cand.Count > 0)
                    {
                        DiceData1 eaten = cand[f.rng.Next(cand.Count)];
                        f.deck.Remove(eaten); f.discard.Remove(eaten);
                    }
                }
                // 화상
                int flameHit = f.flameStack * Mathf.RoundToInt(w.flameMult * 100f) / 100;
                bool phaseBefore = f.phase2;
                DamageBoss(w, f, flameHit);
                if (!f.won && phaseBefore == f.phase2)
                {
                    f.bossTurnLeft--;
                    if (f.bossTurnLeft <= 0)
                    {
                        int atk = Math.Max(0, f.bossAtk - w.reduceTaken);
                        HurtPlayer(f, atk);
                        if (atk > 0 && w.triggers.TryGetValue(FigureTriggerType.OnDamaged, out var dmgList))
                            foreach (var entry in dmgList)
                                foreach (var e in entry.node.effects)
                                    if (e.effectType == FigureEffectType.AddCombatMultiplier) f.stageMult += e.effectValue;
                                    else if (e.effectType == FigureEffectType.AddFlameDamage) f.pendingFigureFlame += Mathf.FloorToInt(e.effectValue);
                        if (f.phase2) RollEye(f); else f.bossTurnLeft = f.bossTurnMax;
                        if (f.hp <= 0) f.loseCause = f.phase2 ? "2페이즈 공격" : "1페이즈 공격";
                    }
                    if (f.hp > 0)
                    {
                        int extra = f.phase2
                            ? w.cfg.devilBreathDamage + f.deck.Count(d => d.IsDebuff) * w.cfg.devilBreathPerDebuff
                            : w.cfg.devilSnackDamage;
                        HurtPlayer(f, extra);
                        if (f.hp <= 0) f.loseCause = f.phase2 ? "심연의 숨결" : "간식 시간";
                    }
                    if (f.phase2 && f.hp > 0) AddBrand(w, f);
                }
            }
            if (f.hp <= 0 && f.loseCause == null) f.loseCause = "가시 면";

            int bossAfter = f.won ? 0 : f.bossHp + (f.phase2 ? 0 : f.bossMaxHp);
            f.maxTurnDamage = Math.Max(f.maxTurnDamage, bossBefore - bossAfter);
        }
        if (!f.won && f.hp > 0) f.loseCause = "턴 초과";
        return f;
    }

    public static string RunDevBoss(int runs, int seed, string outputPath)
    {
        DevWorld w = LoadDevWorld();
        var results = new List<DevFight>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < runs; i++) results.Add(Fight(w, seed * 100003 + i));
        sw.Stop();

        var wins = results.Where(r => r.won).ToList();
        float winRate = 100f * wins.Count / runs;
        double avgTurns = wins.Count > 0 ? wins.Average(r => r.turns) : 0;
        int half = w.bossMaxHp / 2;
        int bigHitRuns = results.Count(r => r.maxTurnDamage >= half);
        var turnHist = wins.GroupBy(r => r.turns).OrderBy(g => g.Key).Select(g => $"{g.Key}턴 {g.Count()}");
        var loses = results.Where(r => !r.won).GroupBy(r => r.loseCause).Select(g => $"{g.Key} {g.Count()}");

        var sb = new StringBuilder();
        sb.AppendLine("# 개발자 키 보스전 프리셋 시뮬 (DevBossSim)");
        sb.AppendLine();
        sb.AppendLine($"- 실행: {runs}회, 시드 {seed}, {sw.Elapsed.TotalSeconds:F1}초");
        sb.AppendLine($"- 보스: {w.boss.monsterName} 1페이즈 최대 체력 {w.bossMaxHp}(바이옴 안 전투 {w.combatsInBiome}회), 공격력 {w.bossAtk}, 2페이즈 체력 배율 {w.cfg.devilPhase2HpMultiplier}");
        sb.AppendLine($"- 플레이어: 체력 {w.playerHp}, 덱 {DevRunBuilder.BuildDeck(w.preset).Count}개, 피규어 {w.figures.Count}개, 스낵 미사용(보수적)");
        sb.AppendLine();
        sb.AppendLine("| 지표 | 목표 | 결과 | 판정 |");
        sb.AppendLine("|---|---|---|---|");
        sb.AppendLine($"| 보스 처치율 | 98% 이상 | {winRate:F1}% | {(winRate >= 98f ? "충족" : "미달")} |");
        sb.AppendLine($"| 처치까지 플레이어 턴(평균, 두 페이즈 합) | 2~4턴 | {avgTurns:F2}턴 | {(avgTurns >= 2 && avgTurns <= 4 ? "충족" : "미달")} |");
        sb.AppendLine($"| 한 턴 피해 ≥ 보스 최대 체력 50%({half}) | 한 번 이상 | {100f * bigHitRuns / runs:F1}%의 판에서 발생, 판별 최고 피해 평균 {results.Average(r => r.maxTurnDamage):F0} | {(bigHitRuns > runs / 2 ? "충족" : "미달")} |");
        sb.AppendLine();
        sb.AppendLine($"- 처치 턴 분포: {string.Join(", ", turnHist)}");
        sb.AppendLine($"- 패배 원인: {(loses.Any() ? string.Join(", ", loses) : "없음")}");
        string report = sb.ToString();

        string full = Path.IsPathRooted(outputPath) ? outputPath : Path.Combine(Directory.GetParent(Application.dataPath).FullName, outputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, report, new UTF8Encoding(false));
        Debug.Log($"[DevBoss Sim] 완료 → {full}\n{report}");
        return full;
    }
}
#endif
