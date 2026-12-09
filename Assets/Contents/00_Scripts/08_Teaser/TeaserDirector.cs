using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;

// 홍보 티저 자동 연출 감독. TeaserScene 에만 둔다(Build Settings 에 넣지 않는다).
// 게임 로직은 멈추고(TeaserMode), 시퀀스(TeaserSequenceSO)의 컷을 박자에 맞춰 차례로 무대에 올린다.
// 시작 전 세이브·도감·해금 PlayerPrefs 를 메모리에 백업하고, 끝날 때 그대로 되돌린다(가드가 빠진 곳이 있어도 원본 보존).
//
// 단축키  H: 게임 HUD 숨김/표시   `(백쿼트): 디버그 표시   R: 처음부터   Space: 다음 컷   P: 일시정지   1~9: 구간 점프
[DefaultExecutionOrder(-10000)]
public class TeaserDirector : MonoBehaviour
{
    [Header("시퀀스")]
    [Tooltip("사용할 티저 버전(30초/60초 등 에셋을 갈아끼움)")]
    public TeaserSequenceSO sequence;
    [Tooltip("전체 속도 배율. BGM 이 있으면 음악과 어긋나므로 1 로 둔다")]
    [Range(0.5f, 2f)] public float tempoScale = 1f;
    [Tooltip("Play 하자마자 시작")]
    public bool autoPlay = true;
    [Tooltip("첫 박 전에 검은 화면으로 기다리는 시간(초). 녹화 앞부분을 편집 툴에서 잘라 낸다")]
    public float preRollSeconds = 1f;
    [Tooltip("끝나면 처음부터 다시")]
    public bool loop;
    [Tooltip("컷 전환을 BGM 재생 위치(AudioSource.time)에 맞춘다(프레임 누적 오차 방지)")]
    public bool syncToAudio = true;

    [Header("언어")]
    [Tooltip("티저 동안 쓸 언어(ko/en/ja/zh-Hans). 저장된 언어 설정은 바꾸지 않는다. 비우면 저장된 언어")]
    public string localeCode = "en";

    [Header("화면")]
    [Tooltip("시작할 때 골드·체력·버튼 HUD 를 숨긴다")]
    public bool hideGameplayHUD = true;
    [Tooltip("디버그 표시(컷 이름·시간). 녹화할 땐 끈다")]
    public bool showDebugOverlay;

    [Header("보스 실루엣")]
    [Tooltip("데블 다이스 보스(기본 페이즈). 그림만 검게 쓴다")]
    public MonsterDataSO bossMonster;
    [Tooltip("붉은 눈 위치(보스 그림 크기 기준 비율, 가운데 0,0)")]
    public Vector2 bossEyeOffset = new Vector2(0f, 0.12f);
    public float bossEyeSize = 90f;
    [Range(0f, 1f)] public float bossBackgroundBrightness = 0.15f;


    [Header("참조 (빌더가 채움)")]
    public TeaserStage stage;
    public TeaserDiceRig diceRig;
    public TeaserTransitions transitions;

    [Header("세이브 보호")]
    [Tooltip("기본 키(TrickYacht_Save/CollectionData/TutorialSeen, LoadGame, 해금) 외에 더 백업할 PlayerPrefs 키")]
    public List<string> extraBackupKeys = new List<string>();

    // ── 실행 상태 ──
    struct RuntimeCut { public TeaserCut cut; public float start, duration; public int section; }
    readonly List<RuntimeCut> timeline = new List<RuntimeCut>();
    float totalSeconds;
    int currentIndex = -1;
    float clock;
    bool playing, paused, finished, audioStarted;
    float slowUntil = -1f;
    float secondsPerBeat = 0.5f;
    Coroutine cutRoutine;
    AudioSource bgm;
    float audioZero;
    DiceManager dm;
    System.Random rng;
    bool ready;

    // ── 세이브 백업 ──
    enum PrefKind { Missing, Int, Float, String }
    struct PrefValue { public PrefKind kind; public int i; public float f; public string s; }
    readonly Dictionary<string, PrefValue> prefBackup = new Dictionary<string, PrefValue>();
    bool restored;

    public float Now => clock;
    public float TotalSeconds => totalSeconds;
    public bool Finished => finished;

    void Awake()
    {
        TeaserMode.Begin();
        TeaserMode.LocaleOverride = localeCode;
        BackupPrefs();
    }

    void Start()
    {
        dm = DiceManager.Instance != null ? DiceManager.Instance : FindFirstObjectByType<DiceManager>();
        if (dm == null) Debug.LogWarning("[Teaser] DiceManager 를 찾지 못했습니다. TeaserScene 은 MainScene_Map 복제본이어야 합니다.");

        if (BGMManager.Instance != null) BGMManager.Instance.StopBGM();

        if (stage == null) stage = gameObject.AddComponent<TeaserStage>();
        if (diceRig == null) diceRig = gameObject.AddComponent<TeaserDiceRig>();
        if (transitions == null) transitions = gameObject.AddComponent<TeaserTransitions>();

        stage.Setup(dm);
        diceRig.Setup(dm);
        transitions.Build(Camera.main, FindSceneFont());
        transitions.DebugVisible = showDebugOverlay;
        stage.SetHudHidden(hideGameplayHUD);

        bgm = gameObject.AddComponent<AudioSource>();
        bgm.playOnAwake = false;
        bgm.loop = false;
        if (BGMManager.Instance != null && BGMManager.Instance.bgmMixerGroup != null)
            bgm.outputAudioMixerGroup = BGMManager.Instance.bgmMixerGroup;

        if (bossMonster == null) bossMonster = FindBoss();
        ready = true;

        if (sequence == null)
        {
            Debug.LogWarning("[Teaser] sequence 가 비어 있습니다. TeaserSequence_Main.asset 을 연결하세요.");
            transitions.SetBlack(true);
            return;
        }
        if (autoPlay) Restart();
        else transitions.SetBlack(true);
    }

    // ───────────────────────── 재생 제어 ─────────────────────────

    public void Restart()
    {
        if (!ready || sequence == null) return;
        Time.timeScale = 1f;
        slowUntil = -1f;
        if (cutRoutine != null) { StopCoroutine(cutRoutine); cutRoutine = null; }
        diceRig.Hide();
        stage.CloseOverlays();
        stage.LeaveCombat();
        transitions.ResetAll();
        transitions.SetBlack(true);

        Compile();
        bgm.Stop();
        bgm.clip = sequence.teaserBGM;
        bgm.volume = sequence.bgmVolume;
        audioZero = sequence.bgmStartTime + sequence.bgmFirstBeatOffset;
        audioStarted = false;

        clock = -Mathf.Max(0f, preRollSeconds);
        currentIndex = -1;
        playing = true;
        paused = false;
        finished = false;
        if (clock >= 0f) StartAudioAt(0f);
    }

    void Seek(float t)
    {
        t = Mathf.Clamp(t, 0f, totalSeconds);
        clock = t;
        Time.timeScale = 1f;
        slowUntil = -1f;
        if (bgm.clip != null)
        {
            StartAudioAt(t);
            if (paused) bgm.Pause();
        }
        currentIndex = -1; // 다음 Update 에서 t 위치의 컷을 다시 연다
        finished = false;
        playing = true;
    }

    void StartAudioAt(float t)
    {
        audioStarted = true;
        if (bgm.clip == null) return;
        float pos = audioZero + t;
        if (pos < 0f || pos >= bgm.clip.length) { bgm.Stop(); return; }
        bgm.volume = sequence.bgmVolume;
        bgm.time = pos;
        bgm.Play();
    }

    void SetPaused(bool on)
    {
        paused = on;
        if (bgm.clip == null) return;
        if (on) bgm.Pause();
        else if (audioStarted && clock >= 0f) bgm.UnPause();
    }

    void Update()
    {
        if (!ready) return;
        HandleInput();
        if (!playing || paused) { UpdateDebug(); return; }

        // 시계: 실제 시간으로 진행하고, BGM 이 재생 중이면 BGM 위치로 보정한다.
        clock += Time.unscaledDeltaTime * (bgm.clip == null ? tempoScale : 1f);
        if (!audioStarted && clock >= 0f) StartAudioAt(clock);
        if (syncToAudio && bgm.clip != null && bgm.isPlaying) clock = bgm.time - audioZero;

        // 슬로모션 해제
        if (slowUntil >= 0f && clock >= slowUntil) { Time.timeScale = 1f; slowUntil = -1f; }

        // BGM 페이드아웃
        if (bgm.isPlaying && sequence.bgmFadeOutSeconds > 0f)
        {
            float remain = totalSeconds - clock;
            if (remain < sequence.bgmFadeOutSeconds)
            {
                float k = Mathf.Clamp01(remain / sequence.bgmFadeOutSeconds);
                bgm.volume = sequence.bgmVolume * k * k; // 끝으로 갈수록 부드럽게 잦아든다
            }
        }

        if (clock >= 0f)
        {
            int idx = IndexAt(clock);
            if (idx != currentIndex && idx >= 0)
            {
                currentIndex = idx;
                BeginCut(timeline[idx]);
            }
            if (clock >= totalSeconds) Finish();
        }
        UpdateDebug();
    }

    void Finish()
    {
        if (finished) return;
        finished = true;
        Time.timeScale = 1f;
        bgm.Stop();
        transitions.SetBlack(true);
        transitions.HideLogo();
        Debug.Log($"[Teaser] 시퀀스 끝 ({totalSeconds:0.00}초, 컷 {timeline.Count}개)");
        if (loop) Restart();
        else playing = false;
    }

    int IndexAt(float t)
    {
        if (timeline.Count == 0) return -1;
        for (int i = timeline.Count - 1; i >= 0; i--)
            if (t >= timeline[i].start) return i;
        return 0;
    }

    void HandleInput()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.hKey.wasPressedThisFrame) stage.SetHudHidden(!stage.HudHidden);
        if (kb.backquoteKey.wasPressedThisFrame) transitions.DebugVisible = !transitions.DebugVisible;
        if (kb.rKey.wasPressedThisFrame) Restart();
        if (kb.pKey.wasPressedThisFrame) SetPaused(!paused);
        if (kb.spaceKey.wasPressedThisFrame && timeline.Count > 0)
        {
            int next = Mathf.Max(0, currentIndex + 1);
            if (next < timeline.Count) Seek(timeline[next].start);
        }
        Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
        for (int n = 0; n < digits.Length; n++)
        {
            if (!kb[digits[n]].wasPressedThisFrame) continue;
            foreach (var rc in timeline)
                if (rc.section == n + 1) { Seek(rc.start); break; }
        }
    }

    void UpdateDebug()
    {
        if (transitions == null || !transitions.DebugVisible) return;
        string cut = currentIndex >= 0 && currentIndex < timeline.Count ? $"#{currentIndex + 1} {timeline[currentIndex].cut.label} ({timeline[currentIndex].cut.kind})" : "-";
        string state = finished ? "끝" : paused ? "일시정지" : playing ? "재생" : "대기";
        transitions.SetDebug($"[Teaser] {state}  {clock:0.00}s / {totalSeconds:0.00}s   {cut}\n" +
                             "H HUD  ` 디버그  R 처음부터  Space 다음 컷  P 일시정지  1~9 구간");
    }

    // ───────────────────────── 타임라인 ─────────────────────────

    void Compile()
    {
        timeline.Clear();
        rng = new System.Random(sequence.randomSeed);
        float spb = sequence.SecondsPerBeat / Mathf.Max(0.01f, bgmScale);
        secondsPerBeat = spb;
        float t = 0f;
        int section = 1;
        foreach (var cut in sequence.cuts)
        {
            if (cut == null || cut.beats <= 0f) continue;
            if (cut.section > 0) section = cut.section;
            if (cut.kind == TeaserCutKind.Montage)
            {
                foreach (var sub in ExpandMontage(cut))
                {
                    timeline.Add(new RuntimeCut { cut = sub, start = t, duration = sub.beats * spb, section = section });
                    t += sub.beats * spb;
                }
                continue;
            }
            timeline.Add(new RuntimeCut { cut = cut, start = t, duration = cut.beats * spb, section = section });
            t += cut.beats * spb;
        }
        totalSeconds = t;
    }

    float bgmScale => sequence != null && sequence.teaserBGM != null ? 1f : tempoScale;

    // 피날레: [바이옴 → 몬스터 → 주사위 폭격 → 조우자 → 상점/휴식] 반복, 하위 컷이 점점 짧아진다.
    List<TeaserCut> ExpandMontage(TeaserCut m)
    {
        var result = new List<TeaserCut>();
        float s0 = Mathf.Max(0.125f, m.montageStartBeats), s1 = Mathf.Max(0.125f, m.montageEndBeats);
        int n = Mathf.Max(1, Mathf.RoundToInt(m.beats / ((s0 + s1) * 0.5f)));
        var lengths = new float[n];
        float sum = 0f;
        for (int i = 0; i < n; i++) { lengths[i] = n == 1 ? s0 : Mathf.Lerp(s0, s1, i / (float)(n - 1)); sum += lengths[i]; }
        for (int i = 0; i < n; i++) lengths[i] *= m.beats / sum;

        var biomes = new List<BiomeType>(sequence.montageBiomes);
        if (!sequence.includeSpoilers) biomes.RemoveAll(b => b == BiomeType.Void);
        if (biomes.Count == 0) biomes.Add(BiomeType.Forest);
        var encounters = sequence.montageEncounters.Count > 0 ? sequence.montageEncounters : new List<EncounterType> { EncounterType.Clown };
        DiceType[] coatings = { DiceType.Prism, DiceType.Gold, DiceType.Dark, DiceType.Ice };
        HandRank[] ranks = { HandRank.Triple, HandRank.Straight, HandRank.FourOfAKind, HandRank.Yacht };

        BiomeType biome = biomes[rng.Next(biomes.Count)];
        int shopTurn = 0;
        for (int i = 0; i < n; i++)
        {
            var c = m.Clone();
            c.beats = lengths[i];
            c.section = 0;
            c.transitionIn = i == 0 ? m.transitionIn : (i % 5 == 0 ? TeaserTransition.BlackFrame : TeaserTransition.FlashZoom);
            c.monster = null;
            switch (i % 5)
            {
                case 0:
                    biome = biomes[rng.Next(biomes.Count)];
                    c.kind = TeaserCutKind.Biome; c.biome = biome; c.zoomTo = 0.95f;
                    break;
                case 1:
                    c.kind = TeaserCutKind.MonsterIntro; c.biome = biome; c.elite = rng.Next(2) == 0;
                    break;
                case 2:
                    c.kind = TeaserCutKind.HandHit; c.biome = biome;
                    c.handRank = ranks[rng.Next(ranks.Length)];
                    c.diceFaces = FacesFor(c.handRank);
                    c.diceCoatings = new DiceType[5];
                    for (int k = 0; k < 5; k++) c.diceCoatings[k] = coatings[rng.Next(coatings.Length)];
                    c.shake = Mathf.Max(m.shake, 0.3f);
                    break;
                case 3:
                    c.kind = TeaserCutKind.Encounter; c.encounter = encounters[rng.Next(encounters.Count)];
                    c.variant = rng.Next(3); c.silhouette = false;
                    break;
                default:
                    if (shopTurn++ % 2 == 0) { c.kind = TeaserCutKind.Shop; c.merchant = (ShopManager.MapMerchant)rng.Next(3); }
                    else { c.kind = TeaserCutKind.Rest; c.biome = biome; }
                    break;
            }
            c.label = $"몽타주 {i + 1}/{n} {c.kind}";
            result.Add(c);
        }
        return result;
    }

    int[] FacesFor(HandRank rank)
    {
        int v = rng.Next(1, 7);
        switch (rank)
        {
            case HandRank.Straight: return rng.Next(2) == 0 ? new[] { 1, 2, 3, 4, 5 } : new[] { 2, 3, 4, 5, 6 };
            case HandRank.Triple: return new[] { v, v, v, v % 6 + 1, (v + 2) % 6 + 1 };
            case HandRank.FourOfAKind: return new[] { v, v, v, v, v % 6 + 1 };
            default: return new[] { v, v, v, v, v };
        }
    }

    // ───────────────────────── 컷 실행 ─────────────────────────

    void BeginCut(RuntimeCut rc)
    {
        TeaserCut cut = rc.cut;
        float dur = rc.duration;
        if (cutRoutine != null) { StopCoroutine(cutRoutine); cutRoutine = null; }
        DOTween.Kill(FxTweenId);
        transitions.HideLogo();
        // 로고 엔딩은 앞 화면(보스 실루엣 등) 위로 서서히 어두워져야 하므로 덮개를 바로 걷지 않는다.
        bool logoEnding = cut.kind == TeaserCutKind.Title && string.IsNullOrEmpty(cut.caption) && transitions.HasLogo;
        if (!logoEnding) transitions.ClearPersistent();
        transitions.ResetZoom();
        if (slowUntil >= 0f) { Time.timeScale = 1f; slowUntil = -1f; }

        switch (cut.kind)
        {
            case TeaserCutKind.Black:
                transitions.SetBlack(true);
                break;

            case TeaserCutKind.Biome:
                diceRig.Hide();
                stage.CloseOverlays();
                stage.LeaveCombat();   // 주사위 판·점수 패널·버튼을 내린다
                stage.SetBiome(cut.biome);
                if (cut.showMonsters)
                {
                    stage.ShowLineup(cut.biome, Mathf.Min(0.06f, dur * 0.3f / Mathf.Max(1, stage.lineupMax)));
                    if (dur >= 0.7f) { var b = cut.biome; Later(0.05f, () => PlayCry(b)); } // 몽타주의 짧은 컷에선 생략
                }
                break;

            case TeaserCutKind.MonsterIntro:
                diceRig.Hide();
                stage.SetBiome(cut.biome);
                stage.ShowCombat();
                EnterFight(cut, true);
                Sfx.Play(SfxId.Wood_Impact);
                break;

            case TeaserCutKind.DiceRoll:
            case TeaserCutKind.CoatingBurst:
            case TeaserCutKind.Satellite:
                PrepareCombat(cut, cut.diceCount > 1);
                diceRig.Show(cut, cut.kind != TeaserCutKind.Satellite, cut.randomDice ? rng : null);
                if (cut.kind == TeaserCutKind.CoatingBurst) { Sfx.Play(SfxId.Coating_Apply); diceRig.Punch(0.3f); }
                break;

            case TeaserCutKind.HandHit:
                PrepareCombat(cut, true);
                cutRoutine = StartCoroutine(AttackRoutine(cut, rc.start, dur));
                break;

            case TeaserCutKind.Encounter:
                diceRig.Hide();
                stage.LeaveCombat();
                stage.ShowEncounter(cut.encounter, cut.variant, cut.silhouette, transitions.glowSprite);
                break;

            case TeaserCutKind.Shop:
                diceRig.Hide();
                stage.LeaveCombat();
                stage.ShowShop(cut.merchant);
                PlayClip(shopClip, fxVolume * 0.8f);
                break;

            case TeaserCutKind.Rest:
                diceRig.Hide();
                stage.LeaveCombat();
                stage.SetBiome(cut.biome);
                stage.ShowRest();
                Sfx.Play(SfxId.Snack_Use, 0.6f, 1f);
                break;

            case TeaserCutKind.Title:
                if (logoEnding)
                {
                    // 어두워짐 12% → 로고 나타남 28% → 머묾 28% → 사라짐 26% → 검은 화면 6%
                    Later(dur * 0.14f, () => Sfx.Play(SfxId.Stage_Clear, 0.5f, 0.9f)); // 로고가 떠오를 때 은은한 징글
                    transitions.PlayLogo(dur * 0.12f, dur * 0.28f, dur * 0.28f, dur * 0.26f, () =>
                    {
                        transitions.SetSilhouette(false);
                        transitions.SetWhite(false);
                        diceRig.Hide();
                        stage.CloseOverlays();
                        stage.LeaveCombat();
                    });
                }
                else
                {
                    transitions.SetBlack(true);
                    transitions.ShowCaption(cut.caption);
                }
                break;

            case TeaserCutKind.WhiteOut:
                transitions.SetWhite(true, Mathf.Min(0.15f, dur * 0.3f));
                Sfx.Play(SfxId.Boss_Shatter, 0.4f, 1.1f);
                break;

            case TeaserCutKind.FigureWall:
                diceRig.Hide();
                stage.CloseOverlays();
                stage.LeaveCombat();
                lastFigureTick = -1f;
                transitions.PlayFigureWall(FigureIcons(), rng, dur * 0.72f, dur * 0.28f, (i, n) =>
                {
                    // 하나둘 나타날 땐 한 번씩, 빨라지면 너무 겹치지 않게 간격을 둔다. 음은 점점 올라간다.
                    if (lastFigureTick >= 0f && clock - lastFigureTick < 0.06f) return;
                    lastFigureTick = clock;
                    Sfx.Play(SfxId.Score_Tick, 0.45f, 0.9f + 0.6f * i / Mathf.Max(1, n));
                }, () =>
                {
                    // 화면이 다 채워지는 순간 '뿅!'
                    Sfx.Play(SfxId.Mult_Pop, 0.9f, 1.35f);
                    Sfx.Play(SfxId.Hand_Jackpot_Yacht, 0.35f, 1.15f);
                });
                break;

            case TeaserCutKind.BossSilhouette:
                diceRig.Hide();
                stage.CloseOverlays();
                stage.LeaveCombat();
                var voidBiome = stage.GetBiome(BiomeType.Void);
                transitions.ShowSilhouette(voidBiome != null ? voidBiome.backgroundImage : null, bossBackgroundBrightness,
                                           bossMonster != null ? bossMonster.monsterSprite : null, bossEyeOffset, bossEyeSize);
                Sfx.Play(SfxId.Devil_Eye_Roll, 0.5f, 0.9f);
                Later(dur * 0.35f, () => Sfx.Play(SfxId.Devil_Laugh, 0.3f, 0.85f));
                break;
        }

        if (cut.shake > 0f && cut.kind != TeaserCutKind.HandHit && CameraShake.Instance != null)
            CameraShake.Instance.Shake(cut.shake, Mathf.Min(0.25f, dur));

        bool customZoom = !Mathf.Approximately(cut.zoomTo, 1f);
        transitions.Play(cut.transitionIn, dur, !customZoom);
        TransitionSfx(cut.transitionIn);
        if (customZoom) transitions.SlowZoom(cut.zoomTo, dur);

        // 검은 화면에서 서서히 밝아지며 시작
        if (cut.fadeInBeats > 0f)
        {
            transitions.SetBlack(true);
            transitions.SetBlack(false, Mathf.Min(dur, cut.fadeInBeats * secondsPerBeat));
        }
    }

    // 공격: 굴림 → 아래 굴림 칸에서 위 킵 칸으로 하나씩(킵 상태) → 5개가 모이면 족보 확정 →
    // 주사위마다 칩을 세고 → 배수 → '= 피해' 카운트업 → 공격. 컷이 짧으면(몽타주) 킵 칸에 놓고 곧장 공격한다.
    IEnumerator AttackRoutine(TeaserCut cut, float start, float dur)
    {
        System.Random diceRng = cut.randomDice ? rng : null;
        Score score = MakeScore(cut);
        stage.ShowHandPreview(null, 0, 0f);

        if (!cut.keepSequence || dur < 0.8f)
        {
            diceRig.Show(cut, false, diceRng, atKeep: true);
            diceRig.SnapAllToKeep();
            stage.ShowHandPreview(cut.handRank, score.chips, score.mult);
            Attack(cut, score.damage);
            yield break;
        }

        // 굴림
        float rollSec = Mathf.Clamp(dur * 0.15f, 0.2f, 0.45f);
        diceRig.Show(cut, true, diceRng, atKeep: false, rollSeconds: rollSec);
        stage.SetStageInfo(cut.biome, stageRow, stageTotal, 2, 1);
        float t = start + rollSec + 0.05f;
        while (clock < t) yield return null;
        // 마지막 주사위까지 굴림이 끝나야 킵을 시작한다(굴림이 끝나며 자리를 되돌리기 때문).
        float rollWaitEnd = clock + 0.6f;
        while (diceRig.AnyRolling() && clock < rollWaitEnd) yield return null;
        t = Mathf.Max(t, clock);

        // 아래에서 위로 하나씩 킵
        int count = Mathf.Max(1, diceRig.ActiveCount);
        float step = Mathf.Clamp(dur * 0.2f, 0.25f, 0.6f) / count;
        int keptChips = 0;
        for (int i = 0; i < count; i++)
        {
            diceRig.Keep(i, Mathf.Max(0.16f, step * 1.6f)); // 앞 주사위가 내려앉는 동안 다음 주사위가 떠올라 흐름이 이어진다
            if (keepClip != null) PlayClip(keepClip, fxVolume * 0.7f, 1f + i * 0.06f);
            else Sfx.Play(SfxId.Score_Tick, 0.6f, 1f + i * 0.08f);
            keptChips += cut.FaceAt(i);
            t += step;
            while (clock < t) yield return null;
            diceRig.MarkKept(i);
            // 5개가 다 모여야 족보가 확정된다. 그 전에는 눈 합만 보인다.
            if (i < count - 1) stage.ShowHandPreview(null, keptChips, BaseMult(HandRank.HighCard));
        }
        // 5개가 모두 킵 칸에 정확히 들어가야 정산·공격으로 넘어간다.
        float keepWaitEnd = clock + 0.4f;
        while (!diceRig.AllAtKeep() && clock < keepWaitEnd) yield return null;
        diceRig.SnapAllToKeep();
        t = Mathf.Max(t, clock);
        stage.SetStageInfo(cut.biome, stageRow, stageTotal, 2, 0);
        stage.ShowHandPreview(cut.handRank, keptChips, score.baseMult);
        Sfx.Play(SfxId.Hand_Confirm);
        t += 0.08f;
        while (clock < t) yield return null;

        // 정산: 주사위마다 칩 카운트
        float countStep = Mathf.Clamp(dur * 0.22f, 0.25f, 0.6f) / count;
        int chips = 0;
        for (int i = 0; i < count; i++)
        {
            int c = i < score.dieChips.Length ? score.dieChips[i] : 0;
            chips += c;
            diceRig.CountDie(i, c);
            stage.ShowHandPreview(cut.handRank, chips, score.baseMult);
            if (chipClip != null) PlayClip(chipClip, fxVolume * 0.75f, 1f + i * 0.08f);
            else Sfx.Play(SfxId.Score_Tick, 0.8f, 1.1f + i * 0.1f);
            t += countStep;
            while (clock < t) yield return null;
        }

        // 배수 확정 → 최종 피해 카운트업
        stage.ShowHandPreview(cut.handRank, score.chips, score.mult);
        Sfx.Play(SfxId.Mult_Pop);
        t += Mathf.Clamp(dur * 0.05f, 0.08f, 0.15f);
        while (clock < t) yield return null;
        float countUp = Mathf.Clamp(dur * 0.08f, 0.12f, 0.3f);
        stage.ShowFinalDamage(score.damage, countUp);
        t += countUp + 0.04f;
        while (clock < t) yield return null;

        Attack(cut, score.damage);
        cutRoutine = null;
    }

    void Attack(TeaserCut cut, int damage)
    {
        diceRig.SnapAllToKeep();
        diceRig.Punch(0.35f);
        stage.Hit(cut.handRank, damage, EnemyHitKind.Normal);
        Sfx.Play(SfxFor(cut.handRank));
        if (cut.shake > 0f && CameraShake.Instance != null) CameraShake.Instance.Shake(cut.shake, 0.35f);
        transitions.Flash(0.5f);
        if (cut.slowScale < 1f && cut.slowSeconds > 0f)
        {
            Time.timeScale = cut.slowScale;
            slowUntil = clock + cut.slowSeconds;
        }
    }

    void PrepareCombat(TeaserCut cut, bool needMonster)
    {
        if (stage.CurrentBiome == null || stage.CurrentBiome.biomeType != cut.biome) stage.SetBiome(cut.biome);
        stage.ShowCombat();
        if (!needMonster) { stage.HideMonster(); return; }
        if (!stage.HasMonster) EnterFight(cut, false);
    }

    // 새 전투: 몬스터(현실적인 체력), 스테이지 표시, 무작위 스낵.
    void EnterFight(TeaserCut cut, bool pop)
    {
        stage.ShowMonster(cut.monster != null ? cut.monster : stage.PickMonster(cut.biome, cut.elite, rng), pop, rng);
        stageTotal = 6 + rng.Next(3);
        stageRow = cut.elite ? Mathf.Max(2, stageTotal - 1 - rng.Next(2)) : 1 + rng.Next(Mathf.Max(1, stageTotal - 2));
        stage.SetStageInfo(cut.biome, stageRow, stageTotal, 3, 1);
        stage.ShowHandPreview(null, 0, 0f);
        stage.RandomizeSnacks(rng);
    }

    int stageRow = 1, stageTotal = 7;

    // ── 효과음 ──
    [System.Serializable]
    public struct BiomeCry { public BiomeType biome; public AudioClip clip; }

    [Header("효과음")]
    [Tooltip("바이옴 소개 때 나는 대표 울음소리(바이옴별). 빌더가 08_Audio/SFX/Teaser/Teaser_Cry_NN_* 를 채운다")]
    public List<BiomeCry> biomeCries = new List<BiomeCry>();
    [Range(0f, 1f)] public float cryVolume = 0.3f;
    [Range(0f, 1f)] public float fxVolume = 0.6f;
    public AudioClip keepClip;   // Dice_Keeping
    public AudioClip chipClip;   // Chip_Plus
    public AudioClip shopClip;   // Shop_Reroll
    AudioSource fx;
    const string FxTweenId = "TeaserFx";

    void PlayClip(AudioClip clip, float volume, float pitch = 1f)
    {
        if (clip == null) return;
        if (fx == null)
        {
            fx = gameObject.AddComponent<AudioSource>();
            fx.playOnAwake = false;
            var ac = AudioControl.Instance;
            if (ac != null && ac.sfxSource != null) fx.outputAudioMixerGroup = ac.sfxSource.outputAudioMixerGroup;
            else if (ac != null && ac.masterMixer != null)
            {
                var groups = ac.masterMixer.FindMatchingGroups("SFX");
                if (groups.Length > 0) fx.outputAudioMixerGroup = groups[0];
            }
        }
        // 피치마다 따로 내려고 임시 소스를 쓴다(PlayOneShot 은 소스 피치를 공유).
        var src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.outputAudioMixerGroup = fx.outputAudioMixerGroup;
        src.pitch = pitch;
        src.volume = volume;
        src.clip = clip;
        src.Play();
        Destroy(src, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
    }

    void PlayCry(BiomeType biome)
    {
        foreach (var c in biomeCries)
            if (c.biome == biome && c.clip != null) { PlayClip(c.clip, cryVolume); return; }
    }

    // 정해진 시간 뒤 효과음(컷이 바뀌면 취소)
    void Later(float seconds, System.Action action) =>
        DOVirtual.DelayedCall(seconds, () => action(), true).SetId(FxTweenId);

    void TransitionSfx(TeaserTransition t)
    {
        switch (t)
        {
            case TeaserTransition.Vortex: Sfx.Play(SfxId.Devil_Energy_Rise, 0.45f, 1f); break;
            case TeaserTransition.Shockwave: Sfx.Play(SfxId.Bomb_Explode, 0.3f, 1.1f); break;
            case TeaserTransition.Wipe: Sfx.Play(SfxId.Journey_Step, 0.5f, 1.2f); break;
        }
    }
    float lastFigureTick = -1f;
    List<Sprite> figureIcons;

    // 게임이 실제로 쓰는 아이템 목록(GameSaveManager.masterItemDatabase)의 피규어 아이콘(중복 그림 제외).
    List<Sprite> FigureIcons()
    {
        if (figureIcons != null) return figureIcons;
        figureIcons = new List<Sprite>();
        var db = GameSaveManager.Instance != null ? GameSaveManager.Instance.masterItemDatabase : null;
        if (db == null) return figureIcons;
        foreach (var item in db)
            if (item is FigureItemSO f && f.icon != null && !figureIcons.Contains(f.icon)) figureIcons.Add(f.icon);
        Debug.Log($"[Teaser] 피규어 벽: 아이콘 {figureIcons.Count}종");
        return figureIcons;
    }

    // 정산 숫자. 실제 족보 배수(DiceManager.mult*)에 코팅 보너스를 얹고, 피해가 족보별 100~600 범위에 들어오게 칩을 정한다.
    struct Score { public int[] dieChips; public int chips; public float baseMult, mult; public int damage; }

    Score MakeScore(TeaserCut cut)
    {
        Vector2Int range = DamageRange(cut.handRank);
        int target = rng.Next(range.x, range.y + 1);
        float baseMult = BaseMult(cut.handRank);
        float mult = Mathf.Round((baseMult + 0.5f * rng.Next(1, 4) + (float)rng.NextDouble()) * 10f) / 10f;
        int chips = Mathf.Max(5, Mathf.RoundToInt(target / mult));

        int count = Mathf.Clamp(cut.diceCount, 1, 5);
        int faceSum = 0;
        for (int i = 0; i < count; i++) faceSum += cut.FaceAt(i);
        var dieChips = new int[count];
        int assigned = 0;
        for (int i = 0; i < count; i++)
        {
            dieChips[i] = i == count - 1 ? chips - assigned : Mathf.Max(1, Mathf.RoundToInt(chips * cut.FaceAt(i) / (float)Mathf.Max(1, faceSum)));
            assigned += dieChips[i];
        }
        if (dieChips[count - 1] < 1) dieChips[count - 1] = 1;
        chips = 0;
        foreach (int c in dieChips) chips += c;
        return new Score { dieChips = dieChips, chips = chips, baseMult = baseMult, mult = mult, damage = Mathf.RoundToInt(chips * mult) };
    }

    float BaseMult(HandRank rank)
    {
        if (dm == null) return 1f;
        switch (rank)
        {
            case HandRank.HighCard: return dm.multHighCard;
            case HandRank.OnePair: return dm.multOnePair;
            case HandRank.TwoPair: return dm.multTwoPair;
            case HandRank.Triple: return dm.multTriple;
            case HandRank.FullHouse: return dm.multFullHouse;
            case HandRank.FourOfAKind: return dm.multFourOfAKind;
            case HandRank.Straight: return dm.multStraight;
            case HandRank.Yacht: return dm.multYacht;
            default: return 1f;
        }
    }

    static Vector2Int DamageRange(HandRank rank)
    {
        switch (rank)
        {
            case HandRank.OnePair: return new Vector2Int(100, 160);
            case HandRank.TwoPair: return new Vector2Int(140, 220);
            case HandRank.Triple: return new Vector2Int(180, 300);
            case HandRank.FullHouse: return new Vector2Int(260, 380);
            case HandRank.Straight: return new Vector2Int(300, 440);
            case HandRank.FourOfAKind: return new Vector2Int(360, 500);
            case HandRank.Yacht: return new Vector2Int(480, 600);
            default: return new Vector2Int(100, 140);
        }
    }

    static SfxId SfxFor(HandRank rank)
    {
        switch (rank)
        {
            case HandRank.Yacht: return SfxId.Hand_Jackpot_Yacht;
            case HandRank.Straight: return SfxId.Hand_Jackpot_Straight;
            case HandRank.FullHouse: return SfxId.Hand_Jackpot_Fullhouse;
            case HandRank.FourOfAKind: return SfxId.Hand_Jackpot_FourofKind;
            default: return SfxId.Hand_Confirm;
        }
    }

    MonsterDataSO FindBoss()
    {
        var v = stage.GetBiome(BiomeType.Void);
        if (v != null && v.bossMonster != null) return v.bossMonster;
        foreach (var b in stage.AllBiomes)
            if (b.bossMonster != null && b.bossMonster.bossAbility == BossAbilityType.DevilDice) return b.bossMonster;
        return null;
    }

    static TMP_FontAsset FindSceneFont()
    {
        var t = FindFirstObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        return t != null ? t.font : TMP_Settings.defaultFontAsset;
    }

    // ───────────────────────── 세이브 보호 ─────────────────────────

    IEnumerable<string> BackupKeys()
    {
        foreach (var k in DefaultBackupKeys()) yield return k;
        foreach (var k in extraBackupKeys) if (!string.IsNullOrEmpty(k)) yield return k;
    }

    // 세이브·도감·튜토리얼·이어하기 플래그·언어·해금 진행. 검증 도구(TeaserSceneBuilder)도 같은 목록을 쓴다.
    public static IEnumerable<string> DefaultBackupKeys()
    {
        yield return "TrickYacht_Save";
        yield return "TrickYacht_CollectionData";
        yield return "TrickYacht_TutorialSeen";
        yield return "TrickYacht_Save_DevBackup";
        yield return "TrickYacht_DevKey_Active";
        yield return "LoadGame";
        yield return LocalizationManager.LanguagePrefsKey;
        foreach (var k in UnlockConditionManager.PersistentKeys()) yield return k;
    }

    void BackupPrefs()
    {
        prefBackup.Clear();
        foreach (var key in BackupKeys())
            if (!prefBackup.ContainsKey(key)) prefBackup[key] = ReadPref(key);
        restored = false;
    }

    public static string DescribePref(string key)
    {
        var v = ReadPref(key);
        switch (v.kind)
        {
            case PrefKind.Int: return "i:" + v.i;
            case PrefKind.Float: return "f:" + v.f.ToString("R");
            case PrefKind.String: return "s:" + v.s;
            default: return "-";
        }
    }

    static PrefValue ReadPref(string key)
    {
        if (!PlayerPrefs.HasKey(key)) return new PrefValue { kind = PrefKind.Missing };
        const int intSentinel = int.MinValue + 7;
        int i = PlayerPrefs.GetInt(key, intSentinel);
        if (i != intSentinel) return new PrefValue { kind = PrefKind.Int, i = i };
        float f = PlayerPrefs.GetFloat(key, float.NaN);
        if (!float.IsNaN(f)) return new PrefValue { kind = PrefKind.Float, f = f };
        return new PrefValue { kind = PrefKind.String, s = PlayerPrefs.GetString(key, "") };
    }

    static bool SamePref(PrefValue a, PrefValue b)
    {
        if (a.kind != b.kind) return false;
        switch (a.kind)
        {
            case PrefKind.Int: return a.i == b.i;
            case PrefKind.Float: return a.f.Equals(b.f);
            case PrefKind.String: return a.s == b.s;
            default: return true;
        }
    }

    // 백업과 다른 키를 원래 값으로 되돌린다. 무엇이 바뀌어 있었는지 로그로 남긴다.
    void RestorePrefs()
    {
        if (restored || prefBackup.Count == 0) return;
        restored = true;
        var changed = new StringBuilder();
        foreach (var kv in prefBackup)
        {
            var now = ReadPref(kv.Key);
            if (SamePref(now, kv.Value)) continue;
            changed.Append(kv.Key).Append(' ');
            switch (kv.Value.kind)
            {
                case PrefKind.Missing: PlayerPrefs.DeleteKey(kv.Key); break;
                case PrefKind.Int: PlayerPrefs.SetInt(kv.Key, kv.Value.i); break;
                case PrefKind.Float: PlayerPrefs.SetFloat(kv.Key, kv.Value.f); break;
                case PrefKind.String: PlayerPrefs.SetString(kv.Key, kv.Value.s); break;
            }
        }
        if (changed.Length > 0)
        {
            PlayerPrefs.Save();
            Debug.LogWarning($"[Teaser] 바뀐 세이브 키를 원래대로 되돌렸습니다: {changed}");
        }
        else Debug.Log("[Teaser] 세이브 보존 확인: 바뀐 키 없음");
    }

    void OnApplicationQuit() => Cleanup();
    void OnDestroy() => Cleanup();

    void Cleanup()
    {
        Time.timeScale = 1f;
        RestorePrefs();
        TeaserMode.End();
    }
}
