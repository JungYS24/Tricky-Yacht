using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

// 티저 화면 배치 헬퍼. 게임 흐름은 돌리지 않고, 씬에 이미 있는 화면 요소(배경·몬스터·패널)를 직접 켜고 끈다.
// 게임 코드가 런 데이터(덱·체력 등)를 기대하는 곳은 try/catch 로 감싸 한 컷이 실패해도 시퀀스는 계속된다.
public class TeaserStage : MonoBehaviour
{
    [Header("몬스터 표시값")]
    [Tooltip("몬스터 체력 범위(공격 피해 100~600 보다 커서 한 번에 죽지 않게)")]
    public Vector2Int monsterHpRange = new Vector2Int(650, 1100);

    [Header("스낵")]
    [Tooltip("전투마다 스낵칸에 무작위로 채울 스낵(10_Resources/Data/DiceData/Snack)")]
    public List<SnackItemSO> snacks = new List<SnackItemSO>();

    [Header("숨길 HUD (hideGameplayHUD)")]
    [Tooltip("시작할 때 숨길 게임 HUD 오브젝트(골드·체력·버튼 등). H 키로 다시 켜고 끌 수 있다")]
    public List<GameObject> hudObjects = new List<GameObject>();

    [Header("바이옴 컷에서 내릴 보드·패널")]
    [Tooltip("바이옴 소개 컷에서 숨길 주사위 판·점수 패널(DiceTable, ScorePanel 등). 전투 컷에서 다시 켠다")]
    public List<GameObject> boardObjects = new List<GameObject>();

    [System.Serializable]
    public struct MonsterHome { public MonsterDataSO monster; public BiomeType home; }

    [Header("몬스터 고유 바이옴")]
    [Tooltip("몬스터별 고유 바이옴(05_DataSO/MonstersSO/NN_바이옴 폴더 번호). 라인업·전투는 그 바이옴 고유 몬스터만 쓴다. 비면 바이옴 목록 그대로")]
    public List<MonsterHome> monsterHomes = new List<MonsterHome>();

    [Header("바이옴 몬스터 라인업")]
    [Tooltip("한 화면에 세울 최대 몬스터 수")]
    public int lineupMax = 4;
    [Tooltip("몬스터 키(카메라 세로 크기 대비)")]
    [Range(0.1f, 0.8f)] public float lineupHeight = 0.36f;
    [Tooltip("화면 가로 중 몬스터를 펼칠 비율")]
    [Range(0.3f, 1f)] public float lineupWidth = 0.86f;
    [Tooltip("발 위치(카메라 세로 기준, -1 아래 ~ 1 위)")]
    [Range(-1f, 1f)] public float lineupFootY = -0.55f;

    public DiceManager Dice { get; private set; }
    public BiomeDataSO CurrentBiome { get; private set; }

    readonly Dictionary<BiomeType, BiomeDataSO> biomes = new Dictionary<BiomeType, BiomeDataSO>();
    readonly List<SpriteRenderer> lineup = new List<SpriteRenderer>();
    bool combatScreen;
    bool hudHidden;

    public void Setup(DiceManager dm)
    {
        Dice = dm;
        if (dm != null && dm.biomeList != null)
            foreach (var b in dm.biomeList)
                if (b != null && !biomes.ContainsKey(b.biomeType)) biomes[b.biomeType] = b;

        // 지도·휴식·조우·상점이 켜진 채 저장된 씬이어도 처음엔 모두 닫는다.
        Safe("초기 패널 닫기", () =>
        {
            if (dm == null) return;
            if (dm.mapPanel != null) dm.mapPanel.Hide();
            if (dm.restPanel != null) dm.restPanel.Hide();
            if (dm.encounterEventPanel != null) dm.encounterEventPanel.HidePreview();
            if (dm.shopManager != null) dm.shopManager.HideForTeaser();
            if (dm.ui != null && dm.ui.resultPanel != null) dm.ui.resultPanel.SetActive(false);
        });
    }

    // 바이옴 대표 몬스터 lineupMax(4)마리: 그 바이옴 고유 몬스터 중 일반 → 정예 순(정예는 1마리 이상 꼭 포함),
    // 고유 일반·정예가 모자라면 그 바이옴 보스로 채운다. 매번 같은 구성이다.
    public List<MonsterDataSO> LineupFor(BiomeType type)
    {
        var result = new List<MonsterDataSO>();
        var biome = GetBiome(type);
        var normals = new List<MonsterDataSO>();
        var elites = new List<MonsterDataSO>();
        var bosses = new List<MonsterDataSO>();
        void Consider(MonsterDataSO m)
        {
            if (m == null || !IsNative(m, type) || normals.Contains(m) || elites.Contains(m) || bosses.Contains(m)) return;
            if (m.monsterGrade == MonsterGrade.Boss || (biome != null && m == biome.bossMonster)) bosses.Add(m);
            else if (m.monsterGrade == MonsterGrade.Elite) elites.Add(m);
            else normals.Add(m);
        }
        if (biome != null && biome.biomeMonsters != null) foreach (var m in biome.biomeMonsters) Consider(m); // 게임 순서 우선
        foreach (var h in monsterHomes) if (h.home == type) Consider(h.monster);                               // 목록에 없는 고유 몬스터
        if (biome != null) Consider(biome.bossMonster);

        int want = Mathf.Max(1, lineupMax);
        int eliteSlots = elites.Count > 0 ? 1 : 0;
        for (int i = 0; i < normals.Count && result.Count < want - eliteSlots; i++) result.Add(normals[i]);
        for (int i = 0; i < elites.Count && result.Count < want; i++) result.Add(elites[i]);
        for (int i = 0; i < bosses.Count && result.Count < want; i++) result.Add(bosses[i]);
        return result;
    }

    Dictionary<MonsterDataSO, BiomeType> homeMap;

    // 이 바이옴이 고유 바이옴인 몬스터인가(다른 바이옴에서 넘어온 몬스터 제외). 매핑에 없는 몬스터는 제외.
    bool IsNative(MonsterDataSO m, BiomeType biome)
    {
        if (monsterHomes == null || monsterHomes.Count == 0) return true;
        if (homeMap == null)
        {
            homeMap = new Dictionary<MonsterDataSO, BiomeType>();
            foreach (var h in monsterHomes) if (h.monster != null) homeMap[h.monster] = h.home;
        }
        return homeMap.TryGetValue(m, out var home) && home == biome;
    }

    public BiomeDataSO GetBiome(BiomeType type) => biomes.TryGetValue(type, out var b) ? b : null;

    public IEnumerable<BiomeDataSO> AllBiomes => biomes.Values;

    public void SetHudHidden(bool hidden)
    {
        hudHidden = hidden;
        foreach (var go in hudObjects) if (go != null) go.SetActive(!hidden);
        ApplyButtons();
    }

    public bool HudHidden => hudHidden;

    // 바이옴 배경만 바꾼다(지도/전투 공통).
    public void SetBiome(BiomeType type)
    {
        var biome = GetBiome(type);
        if (biome == null) { Debug.LogWarning($"[Teaser] 바이옴 데이터 없음: {type}"); return; }
        CurrentBiome = biome;
        Safe("바이옴 배경", () =>
        {
            Dice.currentBiome = biome; // 몬스터·패널 쪽이 현재 바이옴을 참조하는 경우 대비
            var bg = Dice.biomeBackgroundImage;
            if (bg != null && biome.backgroundImage != null)
            {
                bg.gameObject.SetActive(true);
                bg.enabled = true;
                bg.sprite = biome.backgroundImage;
                bg.color = Color.white;
            }
        });
    }

    // 전투 화면(주사위 칸·몬스터 자리). 버튼은 HUD 숨김 상태를 따른다.
    public void ShowCombat()
    {
        CloseOverlays();
        HideLineup();
        foreach (var go in boardObjects) if (go != null) go.SetActive(true);
        if (!combatScreen)
        {
            Safe("전투 화면", () => Dice.MapFlow.ShowCombatScreen());
            combatScreen = true;
        }
        SetHudHidden(hudHidden); // 전투 화면 전환이 HUD 를 다시 켜므로 숨김 상태를 다시 적용

    }

    // 전투 화면을 걷는다: 몬스터·주사위 칸·버튼·점수 패널·주사위 판을 모두 내린다.
    public void LeaveCombat()
    {
        HideLineup();
        HideMonster();
        combatScreen = false;
        if (Dice == null) return;
        Safe("보드 내리기", () =>
        {
            if (Dice.rollSlotParent != null) Dice.rollSlotParent.gameObject.SetActive(false);
            if (Dice.keepSlotParent != null) Dice.keepSlotParent.gameObject.SetActive(false);
            if (Dice.ui != null && Dice.ui.flameStackRoot != null) Dice.ui.flameStackRoot.SetActive(false);
            Dice.Hud.SetCombatHud(false);
        });
        foreach (var go in boardObjects) if (go != null) go.SetActive(false);
        SetHudHidden(hudHidden); // SetCombatHud(false) 가 이동용 HUD 를 다시 켜므로 숨김 상태를 다시 적용
    }

    // 바이옴 일반·엘리트 몬스터를 한 줄로 세운다(보스 제외). 배경은 SetBiome 으로 먼저 바꾼다.
    public void ShowLineup(BiomeType type, float popStagger)
    {
        HideLineup();
        var monsters = LineupFor(type);
        if (monsters.Count == 0) return;

        Camera cam = Camera.main;
        float ortho = cam != null && cam.orthographic ? cam.orthographicSize : 5f;
        float aspect = cam != null ? cam.aspect : 16f / 9f;
        Vector3 center = cam != null ? cam.transform.position : Vector3.zero;
        float width = ortho * 2f * aspect * lineupWidth;
        float footY = center.y + ortho * lineupFootY;
        float targetH = ortho * 2f * lineupHeight;
        float maxW = width / monsters.Count * 0.95f;

        SpriteRenderer reference = Dice != null && Dice.enemy != null ? Dice.enemy.monsterImage : null;
        for (int i = 0; i < monsters.Count; i++)
        {
            var sr = LineupRenderer(i, reference);
            var m = monsters[i];
            var anim = sr.GetComponent<Animator>();
            sr.sprite = m.monsterSprite;
            sr.color = Color.white;
            anim.runtimeAnimatorController = m.animatorController;
            anim.enabled = m.animatorController != null;
            if (anim.enabled) anim.Update(0f);

            Vector2 size = sr.sprite != null ? (Vector2)sr.sprite.bounds.size : Vector2.one;
            float scale = Mathf.Min(targetH / Mathf.Max(0.01f, size.y), maxW / Mathf.Max(0.01f, size.x));
            if (m.monsterGrade == MonsterGrade.Elite) scale *= 1.12f;
            float x = center.x - width * 0.5f + width * (i + 0.5f) / monsters.Count;
            // 피벗이 가운데여도 발이 같은 줄에 오게 맞춘다.
            float pivotFromBottom = sr.sprite != null ? sr.sprite.pivot.y / sr.sprite.pixelsPerUnit : size.y * 0.5f;
            var t = sr.transform;
            t.position = new Vector3(x, footY + pivotFromBottom * scale, reference != null ? reference.transform.position.z : 0f);
            t.DOKill();
            t.localScale = Vector3.zero;
            t.DOScale(Vector3.one * scale, 0.25f).SetEase(Ease.OutBack).SetDelay(i * popStagger).SetUpdate(true);
            sr.gameObject.SetActive(true);
        }
    }

    public void HideLineup()
    {
        foreach (var sr in lineup)
        {
            if (sr == null) continue;
            sr.transform.DOKill();
            sr.gameObject.SetActive(false);
        }
    }

    SpriteRenderer LineupRenderer(int index, SpriteRenderer reference)
    {
        while (lineup.Count <= index)
        {
            var go = new GameObject("TeaserLineup_" + lineup.Count, typeof(SpriteRenderer), typeof(Animator));
            go.transform.SetParent(transform, false);
            var sr = go.GetComponent<SpriteRenderer>();
            if (reference != null)
            {
                sr.sortingLayerID = reference.sortingLayerID;
                sr.sortingOrder = reference.sortingOrder;
            }
            go.SetActive(false);
            lineup.Add(sr);
        }
        return lineup[index];
    }

    void ApplyButtons()
    {
        if (Dice == null || Dice.ui == null) return;
        bool show = combatScreen && !hudHidden;
        if (Dice.ui.rollButton != null) Dice.ui.rollButton.gameObject.SetActive(show);
        if (Dice.ui.finishButton != null) Dice.ui.finishButton.gameObject.SetActive(show);
    }

    public MonsterDataSO PickMonster(BiomeType type, bool elite, System.Random rng)
    {
        var biome = GetBiome(type);
        if (biome == null || biome.biomeMonsters == null) return null;
        var pool = new List<MonsterDataSO>();
        foreach (var m in biome.biomeMonsters)
        {
            if (m == null || m == biome.bossMonster || m.monsterGrade == MonsterGrade.Boss) continue;
            if (!IsNative(m, type)) continue;
            if (elite && m.monsterGrade != MonsterGrade.Elite) continue;
            pool.Add(m);
        }
        if (pool.Count == 0 && elite) return PickMonster(type, false, rng);
        if (pool.Count == 0) return null;
        return pool[rng.Next(pool.Count)];
    }

    // 몬스터를 등장시킨다(게임과 같은 Enemy 오브젝트·체력바 사용). pop 이면 스케일 팝.
    public void ShowMonster(MonsterDataSO monster, bool pop, System.Random rng = null)
    {
        if (monster == null || Dice == null || Dice.enemy == null) return;
        var enemy = Dice.enemy;
        int hp = rng != null ? rng.Next(monsterHpRange.x, monsterHpRange.y + 1) : (monsterHpRange.x + monsterHpRange.y) / 2;
        hp = Mathf.RoundToInt(hp / 10f) * 10;
        Safe("몬스터 표시", () =>
        {
            enemy.gameObject.SetActive(true);
            enemy.RestoreMonster(monster, hp, hp, Mathf.Max(1, monster.baseAtk), 0, 3, 3);
        });
        if (pop)
        {
            var t = enemy.transform;
            Vector3 baseScale = t.localScale;
            t.DOKill();
            t.localScale = baseScale * 0.6f;
            t.DOScale(baseScale, 0.28f).SetEase(Ease.OutBack).SetUpdate(true);
        }
    }

    // 왼쪽 점수판의 스테이지 이름(예: "Swamp 3/7")·굴림 수·끝내기 수. 실제 게임과 같은 형식, 현재 언어로.
    public void SetStageInfo(BiomeType biome, int row, int total, int rerollsLeft, int finishesLeft)
    {
        if (Dice == null || Dice.ui == null) return;
        Safe("점수판 갱신", () =>
        {
            string label = $"{LocalizationManager.GetBiomeDisplayName(biome)} {row}/{total}";
            var e = Dice.enemy;
            Dice.ui.UpdateGameUI(label, e != null ? e.CurrentHP : 0, e != null ? e.MaxHP : 0, 80, 80, rerollsLeft, "", "", null, finishesLeft);
        });
    }

    // 족보 이름 + 칩 × 배수 미리보기(카운트업). handName 이 비면 칸을 비운다.
    public void ShowHandPreview(HandRank? rank, int chips, float mult)
    {
        if (Dice == null || Dice.ui == null) return;
        Safe("족보 미리보기", () =>
            Dice.ui.ShowTurnPreview(rank.HasValue ? LocalizationManager.GetHandDisplayName(rank.Value) : "", chips, mult, 0, 0, 0));
    }

    // 정산 마지막: '= 피해' 숫자 카운트업
    public void ShowFinalDamage(int damage, float seconds)
    {
        if (Dice == null || Dice.ui == null || Dice.ui.finalDamageText == null) return;
        Safe("최종 피해 표시", () =>
        {
            Dice.ui.ApplyFinalDamageStyle();
            UiCountUpText.On(Dice.ui.finalDamageText, UiCountUpText.FormatKind.Integer)?.Play(damage, seconds);
        });
    }

    // 스낵칸에 무작위 스낵을 채운다(1~2개씩, 빈 칸도 섞임).
    public void RandomizeSnacks(System.Random rng)
    {
        var inv = InventoryManager.Instance;
        if (inv == null || inv.snackSlots == null || snacks.Count == 0 || rng == null) return;
        Safe("스낵칸", () =>
        {
            var pool = new List<SnackItemSO>(snacks);
            int capacity = Mathf.Min(inv.snackSlots.Length, Mathf.Max(1, inv.SnackCapacity));
            int filled = Mathf.Clamp(capacity - rng.Next(2), 1, capacity); // 가끔 한 칸 비움
            for (int i = 0; i < inv.snackSlots.Length; i++)
            {
                var slot = inv.snackSlots[i];
                if (slot == null) continue;
                if (i < filled && pool.Count > 0)
                {
                    int k = rng.Next(pool.Count);
                    slot.SetItem(pool[k], 1 + (rng.Next(3) == 0 ? 1 : 0));
                    pool.RemoveAt(k);
                }
                else slot.ClearSlot();
            }
        });
    }

    public bool HasMonster => Dice != null && Dice.enemy != null && Dice.enemy.gameObject.activeSelf && Dice.enemy.CurrentMonsterData != null;

    public void HideMonster()
    {
        if (Dice == null || Dice.enemy == null) return;
        Dice.enemy.transform.DOKill();
        Dice.enemy.gameObject.SetActive(false);
    }

    // 족보 VFX + 몬스터 피격(피해 숫자·체력바·피격음 포함).
    public void Hit(HandRank rank, int damage, EnemyHitKind kind, bool playVfx = true)
    {
        if (Dice == null) return;
        if (playVfx) Safe("족보 VFX", () => { if (Dice.handVFXManager != null) Dice.handVFXManager.PlayHandVFX(rank); });
        if (!HasMonster) return;
        var enemy = Dice.enemy;
        bool ok = Safe("몬스터 피격", () => enemy.TakeDamage(damage, null, false, kind));
        if (!ok && enemy.monsterImage != null)
            MonsterHitFeedback.Get(enemy).Play(enemy.monsterImage, true, enemy.monsterAnimator, 1.3f, EnemyHitKind.Normal);
    }

    public void ShowEncounter(EncounterType type, int variant, bool silhouette, Sprite backlight = null)
    {
        CloseOverlays();
        if (Dice == null || Dice.encounterEventPanel == null) return;
        Safe("조우자 미리보기", () => Dice.encounterEventPanel.PreviewEncounter(type, variant, silhouette, false, backlight));
    }

    public void ShowShop(ShopManager.MapMerchant merchant)
    {
        CloseOverlays();
        if (Dice == null || Dice.shopManager == null) return;
        Safe("상점 열기", () => Dice.shopManager.OpenMapShop(merchant));
    }

    public void ShowRest()
    {
        CloseOverlays();
        if (Dice == null || Dice.restPanel == null) return;
        Safe("휴식 패널", () => Dice.restPanel.Open(Dice));
    }

    // 조우·상점·휴식 패널을 닫는다(배경·몬스터는 그대로).
    public void CloseOverlays()
    {
        if (Dice == null) return;
        if (Dice.encounterEventPanel != null) Safe("조우 닫기", () => Dice.encounterEventPanel.HidePreview());
        if (Dice.shopManager != null) Safe("상점 닫기", () => Dice.shopManager.HideForTeaser());
        if (Dice.restPanel != null) Safe("휴식 닫기", () => Dice.restPanel.Hide());
    }

    static bool Safe(string what, System.Action action)
    {
        try { action(); return true; }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[Teaser] {what} 실패(건너뜀): {e.GetType().Name} {e.Message}");
            return false;
        }
    }
}
