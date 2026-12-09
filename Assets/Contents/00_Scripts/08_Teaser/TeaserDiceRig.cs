using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

// 티저용 주사위 줄. 게임의 주사위 프리팹을 그대로 쓰되, 덱·보드와 무관하게
// 눈·코팅·위성·도장·특수 주사위를 지정(또는 무작위)해 굴리고, 아래 굴림 칸 → 위 킵 칸으로 하나씩 옮긴다.
public class TeaserDiceRig : MonoBehaviour
{
    [Tooltip("비우면 DiceManager.dicePrefab")]
    public GameObject dicePrefab;
    [Tooltip("비우면 DiceManager.rollSlotParent 의 자식 위치")]
    public Transform[] slots;
    [Tooltip("비우면 DiceManager.keepSlotParent 의 자식 위치")]
    public Transform[] keepSlots;
    [Tooltip("코팅 색(10_Resources/Data/DiceData/Cotting/*.asset). 비면 기본 색")]
    public List<CoatingItemSO> coatingItems = new List<CoatingItemSO>();
    [Tooltip("무작위로 섞을 특수 주사위(디버프·여정 주사위 제외)")]
    public List<DiceItemSO> specialDice = new List<DiceItemSO>();
    [Tooltip("굴림 효과음(08_Audio/SFX/Dice/Cue_Rolling_Dice.asset)")]
    public AudioEvent rollAudio;
    [Tooltip("주사위끼리 굴림 시작 간격(초)")]
    public float rollStagger = 0.03f;

    [Header("무작위 주사위 확률")]
    [Range(0f, 1f)] public float specialChance = 0.4f;
    [Range(0f, 1f)] public float coatingChance = 0.8f;
    [Range(0f, 1f)] public float satelliteChance = 0.35f;
    [Range(0f, 1f)] public float stampChance = 0.45f;

    readonly List<Dice> dice = new List<Dice>();
    readonly List<int> activeOrder = new List<int>();
    readonly List<Vector3> baseScales = new List<Vector3>();
    Vector3[] positions, keepPositions;
    AudioSource audioSource;

    static readonly DiceType[] Coatings = { DiceType.Prism, DiceType.Gold, DiceType.Dark, DiceType.Ice };
    static readonly SatelliteType[] Satellites = { SatelliteType.Mercury, SatelliteType.Venus, SatelliteType.Mars, SatelliteType.Jupiter };
    static readonly StampType[] Stamps = { StampType.Spade, StampType.Heart, StampType.Clover, StampType.Diamond };

    public int ActiveCount => activeOrder.Count;

    public void Setup(DiceManager dm)
    {
        if (dicePrefab == null && dm != null) dicePrefab = dm.dicePrefab;
        if ((slots == null || slots.Length == 0) && dm != null) slots = Children(dm.rollSlotParent);
        if ((keepSlots == null || keepSlots.Length == 0) && dm != null) keepSlots = Children(dm.keepSlotParent);

        positions = new Vector3[5];
        keepPositions = new Vector3[5];
        for (int i = 0; i < 5; i++)
        {
            positions[i] = slots != null && i < slots.Length && slots[i] != null ? slots[i].position : new Vector3((i - 2) * 1.2f, -2.2f, 0f);
            keepPositions[i] = keepSlots != null && i < keepSlots.Length && keepSlots[i] != null ? keepSlots[i].position : positions[i] + Vector3.up * 1.6f;
        }

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;

        if (dicePrefab == null)
        {
            Debug.LogWarning("[Teaser] 주사위 프리팹이 없어 주사위 컷을 건너뜁니다.");
            return;
        }
        for (int i = 0; i < 5; i++)
        {
            GameObject go = Instantiate(dicePrefab, positions[i], Quaternion.identity, transform);
            go.name = "TeaserDice_" + i;
            var d = go.GetComponent<Dice>();
            // 대기 흔들림(UiHoverIdleJuice)은 매 프레임 주사위를 처음 자리로 되돌려 킵 이동과 싸운다(끊김·제자리 복귀의 원인).
            // 티저 주사위는 연출이 직접 움직이므로 떼어 낸다.
            foreach (var juice in go.GetComponents<UiHoverIdleJuice>()) DestroyImmediate(juice);
            if (d == null) { Destroy(go); continue; }
            dice.Add(d);
            baseScales.Add(go.transform.localScale);
            go.SetActive(false);
        }
    }

    static Transform[] Children(Transform parent)
    {
        if (parent == null) return null;
        var list = new List<Transform>();
        foreach (Transform child in parent) list.Add(child);
        return list.ToArray();
    }

    // cut 의 눈으로 주사위를 아래 굴림 칸에 놓는다. rng 가 있으면 주사위 종류·코팅·위성·도장을 무작위로 고른다.
    // roll 이면 굴림 연출 후 지정 눈에서 멈춘다. atKeep 이면 처음부터 위 킵 칸에 놓는다.
    public void Show(TeaserCut cut, bool roll, System.Random rng = null, bool atKeep = false, float rollSeconds = 0.45f)
    {
        activeOrder.Clear();
        if (dice.Count == 0 || cut == null) return;
        int count = Mathf.Clamp(cut.diceCount, 1, dice.Count);
        int first = count == 1 ? dice.Count / 2 : 0;          // 1개면 가운데 칸
        int satelliteDie = count == 1 ? first : Mathf.Min(2, dice.Count - 1);

        for (int i = 0; i < dice.Count; i++)
        {
            bool on = i >= first && i < first + count;
            var d = dice[i];
            if (!on) { d.gameObject.SetActive(false); continue; }

            int k = i - first;
            int face = cut.FaceAt(k);
            DiceData1 data;
            if (rng != null) data = RandomData(face, rng);
            else
            {
                data = MakeData(cut.CoatingAt(k));
                if (i == satelliteDie && cut.satellites != null) data.activeSatellites = new List<SatelliteType>(cut.satellites);
            }
            int faceIndex = Mathf.Max(0, data.FindFaceIndex(face));

            Vector3 pos = atKeep ? keepPositions[i] : positions[i];
            d.transform.DOKill();
            if (i < baseScales.Count) d.transform.localScale = baseScales[i];
            d.transform.SetPositionAndRotation(pos, Quaternion.identity);
            d.isKept = false;
            d.rollDuration = rollSeconds;
            d.gameObject.SetActive(true);
            d.isKept = false; // SetData 는 킵된 주사위를 무시하므로 잠깐 풀었다가
            d.SetData(data, roll ? data.faceValues[Random.Range(0, data.faceValues.Length)] : face, roll ? -1 : faceIndex);
            if (atKeep) { d.isKept = true; d.RefreshRestoredState(); }
            d.rollPos = pos;
            d.GetComponent<DiceCoatingVFX>()?.ForceRefresh();
            if (roll) StartCoroutine(RollLater(d, face, faceIndex, k * rollStagger));
            activeOrder.Add(i);
        }

        if (roll && rollAudio != null) rollAudio.Play(audioSource);
    }

    IEnumerator RollLater(Dice d, int face, int faceIndex, float delay)
    {
        for (float t = 0f; t < delay; t += Time.unscaledDeltaTime) yield return null;
        if (d != null && d.gameObject.activeInHierarchy) d.PlayRollEffect(face, faceIndex);
    }

    // order 번째(왼쪽부터) 주사위를 위 킵 칸으로 옮긴다.
    public void Keep(int order, float seconds)
    {
        if (order < 0 || order >= activeOrder.Count) return;
        int i = activeOrder[order];
        var d = dice[i];
        if (d == null || !d.gameObject.activeSelf) return;
        var t = d.transform;
        t.DOKill();
        if (i < baseScales.Count) t.localScale = baseScales[i];
        t.localRotation = Quaternion.identity;
        Vector3 from = t.position;
        Vector3 target = keepPositions[i];
        // 실제 게임처럼 누르는 순간 킵 상태(어두워짐)가 되고, 살짝 떠오르는 호를 그리며 킵 칸에 안착한다.
        d.isKept = true;
        d.RefreshRestoredState();
        float lift = Mathf.Min(0.35f, Vector3.Distance(from, target) * 0.18f);
        DOVirtual.Float(0f, 1f, seconds, k =>
        {
            if (t == null) return;
            float e = 1f - (1f - k) * (1f - k) * (1f - k); // OutCubic
            Vector3 p = Vector3.LerpUnclamped(from, target, e);
            p.y += Mathf.Sin(k * Mathf.PI) * lift;
            t.position = p;
        }).SetEase(Ease.Linear).SetUpdate(true).SetTarget(t)
          .OnComplete(() =>
          {
              if (t == null) return;
              t.SetPositionAndRotation(target, Quaternion.identity); // 정확히 킵 칸에
              t.DOPunchScale(Vector3.one * 0.14f, 0.16f, 5, 0.6f).SetUpdate(true); // 안착 순간 톡
          });
        d.rollPos = target;
    }

    // order 번째 주사위가 아직 구르는 중인지(굴림이 끝나면 굴린 자리로 되돌아가므로 그 전에 옮기면 안 된다).
    public bool IsRolling(int order)
    {
        if (order < 0 || order >= activeOrder.Count) return false;
        var d = dice[activeOrder[order]];
        return d != null && d.gameObject.activeSelf && d.IsRollAnimating;
    }

    public bool AnyRolling()
    {
        for (int k = 0; k < activeOrder.Count; k++) if (IsRolling(k)) return true;
        return false;
    }

    // 모든 주사위가 킵 칸에 정확히 있는지
    public bool AllAtKeep()
    {
        for (int k = 0; k < activeOrder.Count; k++)
        {
            int i = activeOrder[k];
            var d = dice[i];
            if (d == null || !d.gameObject.activeSelf) continue;
            if ((d.transform.position - keepPositions[i]).sqrMagnitude > 0.0004f || !d.isKept) return false;
        }
        return true;
    }

    // 남은 이동을 끝내고 모든 주사위를 킵 칸·킵 상태로 고정한다(공격 직전 안전장치).
    public void SnapAllToKeep()
    {
        for (int k = 0; k < activeOrder.Count; k++)
        {
            int i = activeOrder[k];
            var d = dice[i];
            if (d == null || !d.gameObject.activeSelf) continue;
            if ((d.transform.position - keepPositions[i]).sqrMagnitude > 0.0004f)
            {
                d.transform.DOKill(); // 아직 날아가는 중일 때만 끊고 원래 크기로
                if (i < baseScales.Count) d.transform.localScale = baseScales[i];
            }
            d.transform.SetPositionAndRotation(keepPositions[i], Quaternion.identity); // 이미 도착했으면 안착 펀치는 그대로
            d.rollPos = keepPositions[i];
            if (!d.isKept) { d.isKept = true; d.RefreshRestoredState(); }
        }
    }

    // 킵이 끝난 주사위를 게임처럼 '킵된 상태'로 표시한다(킵 칸에서 살짝 어두워짐).
    public void MarkKept(int order)
    {
        if (order < 0 || order >= activeOrder.Count) return;
        var d = dice[activeOrder[order]];
        if (d == null) return;
        if (d.isKept) return;
        d.isKept = true;
        d.RefreshRestoredState();
    }

    // 정산: order 번째 주사위를 튕기고 칩 숫자를 띄운다.
    public void CountDie(int order, int chips)
    {
        if (order < 0 || order >= activeOrder.Count) return;
        var d = dice[activeOrder[order]];
        if (d == null || !d.gameObject.activeSelf) return;
        d.transform.DOComplete();
        d.transform.DOPunchScale(Vector3.one * 0.3f, 0.18f, 6, 0.5f).SetUpdate(true);
        d.ShowFloatingText(chips);
    }

    public DiceType CoatingOf(int order)
    {
        if (order < 0 || order >= activeOrder.Count) return DiceType.Normal;
        var d = dice[activeOrder[order]];
        return d != null && d.myData != null ? d.myData.type : DiceType.Normal;
    }

    // 족보 확정 순간처럼 주사위를 한 번에 튕긴다.
    public void Punch(float strength = 0.25f)
    {
        foreach (var d in dice)
        {
            if (d == null || !d.gameObject.activeSelf) continue;
            d.transform.DOComplete();
            d.transform.DOPunchScale(Vector3.one * strength, 0.25f, 8, 0.6f).SetUpdate(true);
        }
    }

    public void Hide()
    {
        StopAllCoroutines();
        activeOrder.Clear();
        foreach (var d in dice)
        {
            if (d == null) continue;
            d.transform.DOKill();
            d.gameObject.SetActive(false);
        }
    }

    DiceData1 RandomData(int face, System.Random rng)
    {
        DiceData1 data = null;
        if (specialDice.Count > 0 && rng.NextDouble() < specialChance)
        {
            // 원하는 눈이 있는 특수 주사위만 고른다(족보를 지키기 위해).
            var candidates = new List<DiceItemSO>();
            foreach (var item in specialDice)
                if (item != null && item.customFaces != null && System.Array.IndexOf(item.customFaces, face) >= 0) candidates.Add(item);
            if (candidates.Count > 0) data = candidates[rng.Next(candidates.Count)].CreateDiceData();
        }
        if (data == null) data = new DiceData1("Teaser", new[] { 1, 2, 3, 4, 5, 6 });

        if (rng.NextDouble() < coatingChance) ApplyCoating(data, Coatings[rng.Next(Coatings.Length)]);
        if (rng.NextDouble() < satelliteChance)
        {
            int n = 1 + rng.Next(2);
            for (int s = 0; s < n; s++)
            {
                var sat = Satellites[rng.Next(Satellites.Length)];
                if (!data.activeSatellites.Contains(sat)) data.activeSatellites.Add(sat);
            }
        }
        if (rng.NextDouble() < stampChance) data.stampType = Stamps[rng.Next(Stamps.Length)];
        return data;
    }

    DiceData1 MakeData(DiceType coating)
    {
        var data = new DiceData1("Teaser", new[] { 1, 2, 3, 4, 5, 6 });
        ApplyCoating(data, coating);
        return data;
    }

    void ApplyCoating(DiceData1 data, DiceType coating)
    {
        data.type = coating;
        data.isCoated = coating != DiceType.Normal;
        if (!data.isCoated) return;
        foreach (var item in coatingItems)
        {
            if (item != null && item.coatingType == coating)
            {
                data.diceColor = item.coatingColor;
                data.multiplier = item.scoreMultiplier;
                break;
            }
        }
    }
}
