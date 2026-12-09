using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

// 조우자 종류를 구분하기 위한 Enum. 세이브에 int로 들어가므로 새 값은 맨 뒤에만 추가한다.
// DevilDice: 일반 풀과 따로 확률(BalanceConfig.devilDiceEncounterChance)로 나오는 조우자. 보스전 데블 다이스와 같은 그림을 쓴다.
public enum EncounterType
{
    Clown, AbyssDealer, BlindFortuneTeller, Poacher,
    SacrificedGirl, Alchemist, WishWanderer, ForgottenExplorer,
    MadHatter, RustyCaptain, DevilDice
}

// 인스펙터에서 조우자 데이터를 쉽게 세팅하기 위한 클래스
[System.Serializable]
public class EncounterData
{
    public EncounterType type;
    public string encounterName;
    public List<BiomeType> appearBiomes; // 등장 가능한 바이옴 리스트

    [Header("조우자 외형 (이미지 & 애니메이션)")]
    public Sprite encounterSprite; // 조우자의 기본 일러스트
    public RuntimeAnimatorController animatorController; // 조우자 전용 애니메이터 컨트롤러

    [TextArea(2, 4)] public string[] dialogues; // 3~4줄의 대사 배열
    [Tooltip("대사 목소리(모음 매칭). 비우면 Resources/NpcVoice/Voice_{type}, 없으면 Voice_Default")]
    public NpcVoiceProfile voiceProfile;
    public string choiceAText; // 하이리스크 하이리턴 텍스트
    public string choiceBText; // 안전/거절 텍스트
}

public class EncounterEventPanel : MonoBehaviour
{
    [Header("참조 설정")]
    public DiceManager diceManager;

    [Header("특수 보상 아이템 (ScriptableObject)")]
    public DiceItemSO eightyEightDiceSO;     // 88주사위 데이터
    public FigureItemSO sacrificedGirlFigureSO;    // 제물소녀 전용 피규어
    public FigureItemSO wishWandererFigureSO;      // 방랑자 전용 피규어


    [Header("조우자 데이터베이스")]
    public List<EncounterData> encounterDatabase = new List<EncounterData>();
    private EncounterData currentEncounter;

    [Header("테스트")]
    [Tooltip("켜면 조우 칸마다 데블 다이스가 나온다(바이옴 기록·확률 무시)")]
    public bool testForceDevilDice;
    [Tooltip("데블 다이스 거래 종류 고정. -1 이면 무작위 (0 영혼의 판돈 / 1 악마의 야바위 / 2 사기 주사위 거래)")]
    public int testDevilDiceVariant = -1;

    const int DevilDiceVariantCount = 3;
    const int DevilDiceCommonLines = 3; // 데블 다이스 공통 등장 대사 줄 수(그 뒤에 변형 대사가 이어진다)
    // 보스 그림 한 칸(352x256)을 다른 조우자(256x256 → 512x512)와 같은 2배로 보여 준다.
    static readonly Vector2 DevilDiceImageSize = new Vector2(704f, 512f);

    int currentVariant;  // 데블 다이스 거래 종류
    bool resultPhase;    // 데블 다이스: 선택 뒤 결과 대사 한 줄을 보여 주는 중

    // 보스 애니메이션(SpriteRenderer용)을 조우 화면(UI Image)에 그대로 보여 주기 위한 거울
    Image encounterImage;
    SpriteRenderer spriteMirror;
    bool mirrorSprite;
    Vector2 encounterImageBaseSize;
    bool encounterImageBaseSaved;
    bool encounterImageBasePreserve;

    [Header("전체 화면 및 대화 UI")]
    public GameObject fullScreenBackground;
    public Animator encounterAnimator;
    public GameObject dialogueRoot;
    public TextMeshProUGUI dialogueText;
    public Button nextDialogueButton;
    [Tooltip("대사 창 오른쪽 아래 '다음' 표시. 마지막 대사에서는 숨깁니다.")]
    public Graphic nextIndicator;
    public SpriteRenderer encounterSpriteRenderer;

    [Header("선택지 UI")]
    public GameObject choiceRoot;
    public Button choiceAButton;
    public TextMeshProUGUI choiceAText;
    public Button choiceBButton;
    public TextMeshProUGUI choiceBText;

    [Header("대화창 스킨")]
    public Sprite dialogPanelSprite;
    [Tooltip("값이 클수록 9슬라이스 테두리가 얇아집니다. 2 = 테두리 24px 스프라이트가 화면에서 12px.")]
    public float dialogBorderScale = 2f;
    [Tooltip("대사·선택지 글자 크기 배율. 씬에 저장된 원래 크기에 곱합니다.")]
    public float encounterTextScale = 0.85f;

    static readonly Vector4 DialogueTextMargin = new Vector4(32f, 24f, 32f, 24f);
    const float NextIndicatorBob = 6f;
    const float NextIndicatorPeriod = 0.7f;
    const float NextIndicatorMinAlpha = 0.35f;
    const float DialogueCharsPerSecond = 34f; // 대사가 한 글자씩 나오는 빠르기(보스 대사창과 같음)

    private int dialogueIndex = 0;
    Color choiceATextColor = Color.white;
    Color choiceBTextColor = Color.white;
    bool encounterTextScaleApplied;
    Vector2 nextIndicatorBasePos;
    bool nextIndicatorBaseSaved;
    Coroutine typingRoutine;
    bool hasNextLine;

    private void Awake()
    {
        if (nextDialogueButton != null) nextDialogueButton.onClick.AddListener(OnNextDialogue);
        if (choiceAButton != null) choiceAButton.onClick.AddListener(OnChoiceASelected);
        if (choiceBButton != null) choiceBButton.onClick.AddListener(OnChoiceBSelected);

        if (choiceAText != null) choiceATextColor = choiceAText.color;
        if (choiceBText != null) choiceBTextColor = choiceBText.color;

        // 선택지는 조우자별 효과음(EncounterSfx)을 내므로 일반 버튼 클릭음과 겹치지 않게 끈다.
        MuteButtonClick(choiceAButton);
        MuteButtonClick(choiceBButton);

        ApplyDialogSkin();
        ApplyEncounterTextScale();

        if (fullScreenBackground != null) fullScreenBackground.SetActive(false);
        if (dialogueRoot != null) dialogueRoot.SetActive(false);
        if (choiceRoot != null) choiceRoot.SetActive(false);
    }

    void OnDisable()
    {
        // 창이 닫히거나 씬이 바뀌면 타이핑과 목소리를 멈춘다.
        StopTyping();
    }

    // ───── 티저(TeaserScene) 전용 미리보기 ─────
    // 선택지 효과·세이브·조우 기록 없이 외형과 대사 1줄(선택하면 선택지 문구까지)만 보여 준다. 버튼은 눌리지 않게 막는다.
    bool previewing;
    Color previewImageColor = Color.white, previewRendererColor = Color.white;
    Image previewBacklight;

    // backlight: 실루엣 뒤에 깔 밝은 후광(어두운 배경에서 윤곽이 묻히지 않게). null 이면 후광 없음.
    public void PreviewEncounter(EncounterType type, int variant = 0, bool silhouette = false, bool showChoices = false, Sprite backlight = null)
    {
        EncounterData data = encounterDatabase.Find(e => e != null && e.type == type);
        if (data == null)
        {
            Debug.LogWarning($"[Teaser] 조우자 데이터 없음: {type}");
            return;
        }

        gameObject.SetActive(true);
        StopTyping();
        currentEncounter = data;
        currentVariant = Mathf.Clamp(variant, 0, DevilDiceVariantCount - 1);
        dialogueIndex = 0;
        resultPhase = false;

        ApplyEncounterLook(data);
        if (encounterImage == null && encounterAnimator != null) encounterImage = encounterAnimator.GetComponent<Image>();
        if (!previewing)
        {
            if (encounterImage != null) previewImageColor = encounterImage.color;
            if (encounterSpriteRenderer != null) previewRendererColor = encounterSpriteRenderer.color;
        }
        previewing = true;
        if (encounterImage != null) encounterImage.color = silhouette ? Color.black : previewImageColor;
        if (encounterSpriteRenderer != null) encounterSpriteRenderer.color = silhouette ? Color.black : previewRendererColor;
        SetPreviewBacklight(silhouette ? backlight : null);
        SetPreviewButtonsInteractable(false);

        EncounterSfx.Play(type, EncounterSfxMoment.Appear, currentVariant);
        if (fullScreenBackground != null) fullScreenBackground.SetActive(true);

        // 실루엣은 정체를 숨기므로 대사·선택지를 띄우지 않는다.
        bool talk = !silhouette;
        if (dialogueRoot != null) dialogueRoot.SetActive(talk);
        if (talk && dialogueText != null)
        {
            string line = GetDialogueLine(0);
            hasNextLine = false;
            if (!string.IsNullOrEmpty(line)) StartTyping(line);
        }

        if (choiceRoot != null) choiceRoot.SetActive(talk && showChoices);
        if (talk && showChoices)
        {
            string locA = GetEncounterChoice(type, true, currentVariant);
            string locB = GetEncounterChoice(type, false, currentVariant);
            if (choiceAText != null) choiceAText.text = !string.IsNullOrEmpty(locA) ? locA : data.choiceAText;
            if (choiceBText != null) choiceBText.text = !string.IsNullOrEmpty(locB) ? locB : data.choiceBText;
        }
    }

    public void HidePreview()
    {
        StopTyping();
        if (previewing)
        {
            if (encounterImage != null) encounterImage.color = previewImageColor;
            if (encounterSpriteRenderer != null) encounterSpriteRenderer.color = previewRendererColor;
            SetPreviewButtonsInteractable(true);
            SetPreviewBacklight(null);
            previewing = false;
        }
        if (fullScreenBackground != null) fullScreenBackground.SetActive(false);
        if (dialogueRoot != null) dialogueRoot.SetActive(false);
        if (choiceRoot != null) choiceRoot.SetActive(false);
        gameObject.SetActive(false);
    }

    void SetPreviewBacklight(Sprite sprite)
    {
        if (sprite == null || encounterImage == null)
        {
            if (previewBacklight != null) previewBacklight.gameObject.SetActive(false);
            return;
        }
        if (previewBacklight == null)
        {
            var go = new GameObject("TeaserBacklight", typeof(RectTransform), typeof(Image));
            previewBacklight = go.GetComponent<Image>();
            previewBacklight.raycastTarget = false;
        }
        RectTransform target = encounterImage.rectTransform;
        RectTransform rt = previewBacklight.rectTransform;
        rt.SetParent(target.parent, false);
        rt.SetSiblingIndex(target.GetSiblingIndex()); // 조우자 그림 바로 뒤
        rt.anchorMin = target.anchorMin; rt.anchorMax = target.anchorMax; rt.pivot = target.pivot;
        rt.anchoredPosition = target.anchoredPosition;
        rt.sizeDelta = target.sizeDelta * 1.9f;
        previewBacklight.sprite = sprite;
        previewBacklight.color = new Color(1f, 0.93f, 0.8f, 1f);
        previewBacklight.gameObject.SetActive(true);
    }

    void SetPreviewButtonsInteractable(bool on)
    {
        if (nextDialogueButton != null) nextDialogueButton.interactable = on;
        if (choiceAButton != null) choiceAButton.interactable = on;
        if (choiceBButton != null) choiceBButton.interactable = on;
    }

    public void StartEvent(BiomeType currentBiome)
    {
        gameObject.SetActive(true);
        dialogueIndex = 0;
        resultPhase = false;

        currentEncounter = PickEncounter(currentBiome, out currentVariant);
        if (currentEncounter == null)
        {
            Debug.LogWarning("현재 바이옴에 등장 가능한 조우자가 없습니다!");
            EndEvent();
            return;
        }

        ApplyEncounterLook(currentEncounter);
        EncounterSfx.Play(currentEncounter.type, EncounterSfxMoment.Appear, currentVariant);

        if (fullScreenBackground != null) fullScreenBackground.SetActive(true);
        if (dialogueRoot != null) dialogueRoot.SetActive(true);
        if (choiceRoot != null) choiceRoot.SetActive(false);

        // 뽑은 조우자(선택 전)를 바로 저장해, 이어하기로 다시 뽑아 좋은 조우자를 고르는 일을 막는다.
        if (!TutorialMode.Active && GameSaveManager.Instance != null && diceManager != null)
            GameSaveManager.Instance.SaveGame(diceManager, InventoryManager.Instance, diceManager.shopManager);

        UpdateDialogue();
    }

    // 이번 바이옴에서 아직 만나지 않은 조우자를 뽑는다(EncounterHistory). 선택 전 조우자가 저장돼 있으면 그 조우자를 다시 띄운다.
    EncounterData PickEncounter(BiomeType biome, out int variant)
    {
        variant = 0;
        List<EncounterData> inBiome = encounterDatabase
            .Where(e => e != null && e.appearBiomes != null && e.appearBiomes.Contains(biome))
            .ToList();
        EncounterData devil = inBiome.Find(e => e.type == EncounterType.DevilDice);
        List<EncounterData> normal = inBiome.Where(e => e.type != EncounterType.DevilDice).ToList();

        // 튜토리얼은 기록을 쓰지 않고 예전처럼 일반 조우자 중 무작위(데블 다이스 없음).
        if (TutorialMode.Active || diceManager == null)
            return normal.Count > 0 ? normal[Random.Range(0, normal.Count)] : null;

        EncounterHistory history = diceManager.encounterHistory ??= new EncounterHistory();
        history.EnsureBiome(diceManager.stageProgression.biomeIndex);

        if (testForceDevilDice && devil != null)
        {
            variant = RollDevilVariant();
            history.MarkSeen((int)EncounterType.DevilDice);
            history.SetPending((int)EncounterType.DevilDice, variant);
            return devil;
        }

        if (history.HasPending)
        {
            EncounterData resumed = inBiome.Find(e => (int)e.type == history.pendingType);
            if (resumed != null)
            {
                variant = Mathf.Clamp(history.pendingVariant, 0, DevilDiceVariantCount - 1);
                return resumed;
            }
            history.ClearPending();
        }

        int picked = history.Pick(
            normal.Select(e => (int)e.type).ToList(),
            (int)EncounterType.DevilDice,
            devil != null,
            BalanceConfig.Current.devilDiceEncounterChance,
            () => Random.value,
            n => Random.Range(0, n));
        if (picked < 0) return null;

        EncounterData data = inBiome.Find(e => (int)e.type == picked);
        if (data != null && data.type == EncounterType.DevilDice) variant = RollDevilVariant();
        history.SetPending(picked, variant);
        return data;
    }

    int RollDevilVariant()
    {
        if (testDevilDiceVariant >= 0) return Mathf.Clamp(testDevilDiceVariant, 0, DevilDiceVariantCount - 1);
        return Random.Range(0, DevilDiceVariantCount);
    }

    // 선택된 조우자의 외형으로 UI 교체
    void ApplyEncounterLook(EncounterData data)
    {
        if (encounterSpriteRenderer != null && data.encounterSprite != null)
            encounterSpriteRenderer.sprite = data.encounterSprite;

        bool devil = data.type == EncounterType.DevilDice;
        ApplyDevilDiceImage(devil, data.encounterSprite);

        if (encounterAnimator != null)
        {
            if (data.animatorController != null)
            {
                // 전용 애니메이션이 있다면 컨트롤러를 갈아끼우고 재생
                encounterAnimator.runtimeAnimatorController = data.animatorController;
                encounterAnimator.enabled = true;
                encounterAnimator.speed = 1f;
            }
            else
            {
                // 전용 애니메이션이 없다면 (정지 일러스트라면) 애니메이터 끄기
                encounterAnimator.enabled = false;
            }
        }
    }

    // 데블 다이스는 보스전 기본 페이즈 애니메이션(AC_DevilDice_P1)을 그대로 쓴다. 그 애니메이션은 SpriteRenderer 그림을 바꾸므로
    // 조우 그림 오브젝트에 보이지 않는 SpriteRenderer를 붙여 받아 두고, 매 프레임 UI Image에 옮겨 그린다(에셋 복제 없음).
    // 그림 한 칸이 가로로 길어서 데블 다이스일 때만 Image 크기를 바꾸고, 다른 조우자는 원래 크기로 되돌린다.
    void ApplyDevilDiceImage(bool devil, Sprite firstSprite)
    {
        if (encounterAnimator == null) return;
        if (encounterImage == null) encounterImage = encounterAnimator.GetComponent<Image>();
        if (encounterImage == null) return;

        RectTransform rect = encounterImage.rectTransform;
        if (!encounterImageBaseSaved)
        {
            encounterImageBaseSize = rect.sizeDelta;
            encounterImageBasePreserve = encounterImage.preserveAspect;
            encounterImageBaseSaved = true;
        }

        mirrorSprite = devil;
        if (devil)
        {
            if (spriteMirror == null)
            {
                spriteMirror = encounterAnimator.GetComponent<SpriteRenderer>();
                if (spriteMirror == null) spriteMirror = encounterAnimator.gameObject.AddComponent<SpriteRenderer>();
            }
            spriteMirror.enabled = false; // 그림만 받고 직접 그리지는 않는다
            spriteMirror.sprite = firstSprite;
            if (firstSprite != null) encounterImage.sprite = firstSprite;
            rect.sizeDelta = DevilDiceImageSize;
            encounterImage.preserveAspect = true;
        }
        else
        {
            rect.sizeDelta = encounterImageBaseSize;
            encounterImage.preserveAspect = encounterImageBasePreserve;
        }
    }

    void LateUpdate()
    {
        if (!mirrorSprite || spriteMirror == null || encounterImage == null) return;
        Sprite sprite = spriteMirror.sprite;
        if (sprite != null && encounterImage.sprite != sprite) encounterImage.sprite = sprite;
    }

    static void MuteButtonClick(Button button)
    {
        if (button == null) return;
        ButtonSoundPlayer player = button.GetComponent<ButtonSoundPlayer>();
        if (player != null) player.clickSound = null;
    }

    private void UpdateDialogue()
    {
        if (currentEncounter == null)
        {
            ShowChoices();
            return;
        }

        string line = GetDialogueLine(dialogueIndex);
        if (!string.IsNullOrEmpty(line))
        {
            hasNextLine = !string.IsNullOrEmpty(GetDialogueLine(dialogueIndex + 1));
            StartTyping(line);
            return;
        }

        StopTyping();
        SetNextIndicator(false);
        if (dialogueRoot != null) dialogueRoot.SetActive(false);
        ShowChoices();
    }

    string GetDialogueLine(int index)
    {
        string locLine = GetEncounterDialogue(currentEncounter.type, index, currentVariant);
        if (!string.IsNullOrEmpty(locLine))
            return locLine;

        if (currentEncounter.dialogues != null && index < currentEncounter.dialogues.Length)
            return currentEncounter.dialogues[index];
        return null;
    }

    // 다음 대사가 있을 때만 ▼ 를 보이고 위아래로 천천히 깜빡인다.
    void SetNextIndicator(bool visible)
    {
        if (nextIndicator == null) return;
        RectTransform rect = nextIndicator.rectTransform;
        if (!nextIndicatorBaseSaved)
        {
            nextIndicatorBasePos = rect.anchoredPosition;
            nextIndicatorBaseSaved = true;
        }

        rect.DOKill();
        nextIndicator.DOKill();
        rect.anchoredPosition = nextIndicatorBasePos;
        Color color = nextIndicator.color;
        color.a = 1f;
        nextIndicator.color = color;
        nextIndicator.gameObject.SetActive(visible);
        if (!visible) return;

        rect.DOAnchorPosY(nextIndicatorBasePos.y - NextIndicatorBob, NextIndicatorPeriod)
            .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        nextIndicator.DOFade(NextIndicatorMinAlpha, NextIndicatorPeriod)
            .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
    }

    private void OnNextDialogue()
    {
        // 글자가 나오는 중이면 이 줄을 한 번에 다 보여 주고 목소리를 멈춘다.
        if (typingRoutine != null)
        {
            FinishTyping();
            return;
        }

        // 데블 다이스 결과 대사를 다 봤으면 닫는다.
        if (resultPhase)
        {
            resultPhase = false;
            StopTyping();
            EndEvent();
            return;
        }

        dialogueIndex++;
        UpdateDialogue();
    }

    // 한 글자씩 보여 주며 글자가 늘 때마다 목소리를 낸다(한 프레임에 여러 글자면 마지막 글자 하나만).
    void StartTyping(string line)
    {
        StopTyping();
        dialogueText.text = line;
        dialogueText.maxVisibleCharacters = 0;
        dialogueText.ForceMeshUpdate();
        SetNextIndicator(false);
        DialogueVoicePlayer.Shared.Begin(GetVoiceProfile(currentEncounter));
        typingRoutine = StartCoroutine(TypeRoutine());
    }

    // 조우 DB 항목에 넣은 목소리 → 없으면 Resources/NpcVoice/Voice_{조우자 종류} → 그것도 없으면 Voice_Default
    static NpcVoiceProfile GetVoiceProfile(EncounterData data)
    {
        if (data == null) return DialogueVoicePlayer.DefaultProfile;
        if (data.voiceProfile != null) return data.voiceProfile;
        return DialogueVoicePlayer.Load("Voice_" + data.type);
    }

    IEnumerator TypeRoutine()
    {
        int total = dialogueText.textInfo.characterCount;
        float typing = 0f;
        int shown = 0;
        while (shown < total)
        {
            if (UIManager.IsSettingsOpen) { yield return null; continue; } // 설정창이 열려 있으면 글자 나오기를 멈춘다
            typing += Time.unscaledDeltaTime;
            int next = Mathf.Min(total, Mathf.FloorToInt(typing * DialogueCharsPerSecond) + 1);
            if (next > shown)
            {
                dialogueText.maxVisibleCharacters = next;
                DialogueVoicePlayer.Shared.OnTextRevealed(dialogueText, shown, next);
                shown = next;
            }
            yield return null;
        }

        typingRoutine = null;
        SetNextIndicator(hasNextLine);
    }

    void FinishTyping()
    {
        StopTyping();
        if (dialogueText != null) dialogueText.maxVisibleCharacters = 99999; // TMP 기본값(제한 없음)
        SetNextIndicator(hasNextLine);
    }

    void StopTyping()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }
        DialogueVoicePlayer.StopShared();
    }

    private void ShowChoices()
    {
        if (encounterAnimator != null && encounterAnimator.enabled)
            encounterAnimator.speed = 0f; // 대화가 끝나고 선택지가 나오면 애니메이션 정지

        string locA = GetEncounterChoice(currentEncounter.type, true, currentVariant);
        string locB = GetEncounterChoice(currentEncounter.type, false, currentVariant);
        // 데블 다이스 사기 주사위 B: 골드가 모자라면 "그냥 떠나기"로 보여 준다.
        if (currentEncounter.type == EncounterType.DevilDice && currentVariant == 2
            && diceManager.shopManager.currentGold < EncounterChoiceEffects.DevilCrookedSlotCost)
            locB = GetEncounterText(GetEncounterKeyPrefix(EncounterType.DevilDice) + "_V2_CHOICE_B_POOR") ?? locB;
        if (choiceAText != null) choiceAText.text = !string.IsNullOrEmpty(locA) ? locA : currentEncounter.choiceAText;
        if (choiceBText != null) choiceBText.text = !string.IsNullOrEmpty(locB) ? locB : currentEncounter.choiceBText;

        choiceAButton.interactable = CheckChoiceACondition(currentEncounter.type);
        choiceBButton.interactable = true;
        RefreshChoiceATextAlpha();

        if (choiceAButton != null) choiceAButton.gameObject.SetActive(true);
        if (choiceBButton != null) choiceBButton.gameObject.SetActive(true);

        // 노란 호버 테두리: 다음 조우에서 켜진 채로 나오지 않게 끄고 시작한다(A가 회색이면 켜지지도 않는다).
        SetChoiceHover(choiceAButton, false);
        SetChoiceHover(choiceBButton, false);

        if (choiceRoot != null) choiceRoot.SetActive(true);
    }

    static void SetChoiceHover(Button button, bool on)
    {
        if (button == null) return;
        UiHoverHighlight hover = button.GetComponent<UiHoverHighlight>();
        if (hover != null) hover.Set(on);
    }

    void EnsureSkinSprites()
    {
#if UNITY_EDITOR
        if (dialogPanelSprite == null)
            dialogPanelSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/Contents/06_UI/Sprites/Encounter/Encounter_Dialog_Navy.png");
#endif
    }

    void ApplyDialogSkin()
    {
        EnsureSkinSprites();

        float borderMul = Mathf.Max(0.01f, dialogBorderScale);
        ApplyPanelImage(dialogueRoot, dialogPanelSprite, borderMul);
        ApplyPanelImage(choiceRoot, dialogPanelSprite, borderMul);

        if (dialogueText != null)
            dialogueText.margin = DialogueTextMargin;

        ApplyChoiceButtonColors(choiceAButton, borderMul);
        ApplyChoiceButtonColors(choiceBButton, borderMul);
    }

    void ApplyEncounterTextScale()
    {
        if (encounterTextScaleApplied) return;
        encounterTextScaleApplied = true;

        ScaleEncounterText(dialogueText);
        ScaleEncounterText(choiceAText);
        ScaleEncounterText(choiceBText);
    }

    void ScaleEncounterText(TextMeshProUGUI label)
    {
        if (label == null) return;

        float originalSize = label.fontSize;
        label.fontSize = originalSize * encounterTextScale;

        if (!label.enableAutoSizing) return;
        label.fontSizeMax *= encounterTextScale;
        label.fontSizeMin *= encounterTextScale;
    }

    static void ApplyPanelImage(GameObject root, Sprite sprite, float borderMul)
    {
        if (root == null || sprite == null) return;
        Image image = root.GetComponent<Image>();
        if (image == null) return;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = Color.white;
        image.fillCenter = true;
        image.pixelsPerUnitMultiplier = borderMul;
    }

    static void ApplyChoiceButtonColors(Button button, float borderMul)
    {
        if (button == null) return;

        // 선택지 배경(Risk/Safe)도 대화창과 같은 테두리 두께로 보이게 한다.
        Image background = button.targetGraphic as Image;
        if (background != null && background.type == Image.Type.Sliced)
            background.pixelsPerUnitMultiplier = borderMul;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.selectedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
        colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 1f);
        button.colors = colors;
    }

    void RefreshChoiceATextAlpha()
    {
        if (choiceAText == null || choiceAButton == null) return;
        Color color = choiceATextColor;
        color.a = choiceAButton.interactable ? choiceATextColor.a : choiceATextColor.a * 0.5f;
        choiceAText.color = color;
    }

    private static string GetEncounterKeyPrefix(EncounterType type)
    {
        switch (type)
        {
            case EncounterType.Clown: return "ENC_CLOWN";
            case EncounterType.AbyssDealer: return "ENC_ABYSS_DEALER";
            case EncounterType.BlindFortuneTeller: return "ENC_BLIND_FORTUNE_TELLER";
            case EncounterType.Poacher: return "ENC_POACHER";
            case EncounterType.SacrificedGirl: return "ENC_SACRIFICED_GIRL";
            case EncounterType.Alchemist: return "ENC_ALCHEMIST";
            case EncounterType.WishWanderer: return "ENC_WISH_WANDERER";
            case EncounterType.ForgottenExplorer: return "ENC_FORGOTTEN_EXPLORER";
            case EncounterType.MadHatter: return "ENC_MAD_HATTER";
            case EncounterType.RustyCaptain: return "ENC_RUSTY_CAPTAIN";
            // 보스전 대사(ENC_DEVIL_DICE_INTRO_*)와 키가 겹치지 않게 _ENC 를 붙인다.
            case EncounterType.DevilDice: return "ENC_DEVIL_DICE_ENC";
            default: return null;
        }
    }

    // 데블 다이스는 공통 등장 대사(_DLG_01~03) 뒤에 거래 종류별 대사(_V{n}_DLG_01~)가 이어진다. 다른 조우자는 variant를 쓰지 않는다.
    private static string GetEncounterDialogue(EncounterType type, int index, int variant)
    {
        string prefix = GetEncounterKeyPrefix(type);
        if (string.IsNullOrEmpty(prefix))
            return null;

        string key;
        if (type == EncounterType.DevilDice && index >= DevilDiceCommonLines)
            key = prefix + "_V" + variant + "_DLG_" + (index - DevilDiceCommonLines + 1).ToString("D2");
        else
            key = prefix + "_DLG_" + (index + 1).ToString("D2");
        return GetEncounterText(key);
    }

    private static string GetEncounterChoice(EncounterType type, bool choiceA, int variant)
    {
        string prefix = GetEncounterKeyPrefix(type);
        if (string.IsNullOrEmpty(prefix))
            return null;

        if (type == EncounterType.DevilDice) prefix += "_V" + variant;
        return GetEncounterText(prefix + (choiceA ? "_CHOICE_A" : "_CHOICE_B"));
    }

    private static string GetEncounterText(string key)
    {
        LocalizationManager.TryGetLocalized(LocalizationManager.EncounterTable, key, out string value);
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private bool CheckChoiceACondition(EncounterType type)
    {
        switch (type)
        {
            case EncounterType.Clown: return diceManager.masterDeck.Count >= 4;
            // 여정 주사위는 희생할 수 없으므로 지울 수 있는 주사위가 2개 이상 있어야 한다.
            case EncounterType.SacrificedGirl: return diceManager.deckManager.RemovableCount() >= 2;
            // 데블 다이스 야바위 A는 150골드가 있어야 건다.
            case EncounterType.DevilDice:
                return currentVariant != 1 || diceManager.shopManager.currentGold >= EncounterChoiceEffects.DevilShellGameCost;
            default: return true;
        }
    }

    // 선택지를 고르면 이어하기용 "선택 전 조우자" 기록을 지운다.
    void BeginChoice()
    {
        if (diceManager != null && diceManager.encounterHistory != null)
            diceManager.encounterHistory.ClearPending();
        EncounterSfx.Play(currentEncounter.type, EncounterSfxMoment.ChoiceClick, currentVariant);
    }

    // 데블 다이스: 거래 효과를 적용하고 결과 대사 한 줄을 보여 준 뒤(다음 누르면) 닫는다.
    void ResolveDevilDice(bool choiceA)
    {
        bool success = true;
        string suffix;
        switch (currentVariant)
        {
            case 0:
                if (choiceA) EncounterChoiceEffects.DevilSoulStakeA(diceManager);
                else EncounterChoiceEffects.DevilSoulStakeB(diceManager);
                suffix = choiceA ? "_RESULT_A" : "_RESULT_B";
                break;
            case 1:
                if (choiceA)
                {
                    success = EncounterChoiceEffects.DevilShellGameA(diceManager);
                    suffix = success ? "_RESULT_A_WIN" : "_RESULT_A_LOSE";
                }
                else
                {
                    EncounterChoiceEffects.DevilShellGameB(diceManager);
                    suffix = "_RESULT_B";
                }
                break;
            default:
                if (choiceA)
                {
                    EncounterChoiceEffects.DevilCrookedTradeA(diceManager);
                    suffix = "_RESULT_A";
                }
                else
                {
                    success = EncounterChoiceEffects.DevilCrookedTradeB(diceManager);
                    suffix = success ? "_RESULT_B" : "_RESULT_B_POOR";
                }
                break;
        }

        EncounterSfx.Play(EncounterType.DevilDice, choiceA ? EncounterSfxMoment.ResultA : EncounterSfxMoment.ResultB, currentVariant, success);
        UpdateUIAfterChoice();

        string line = GetEncounterText(GetEncounterKeyPrefix(EncounterType.DevilDice) + "_V" + currentVariant + suffix);
        if (string.IsNullOrEmpty(line))
        {
            EndEvent();
            return;
        }

        if (choiceRoot != null) choiceRoot.SetActive(false);
        if (dialogueRoot != null) dialogueRoot.SetActive(true);
        if (encounterAnimator != null && encounterAnimator.enabled) encounterAnimator.speed = 1f;
        resultPhase = true;
        hasNextLine = true; // ▼ 를 보여 "누르면 닫힘"을 알린다
        StartTyping(line);
    }

    // 선택지 A: 효과는 EncounterChoiceEffects가 적용하고, 연출이 필요한 조우자(어릿광대·제물 소녀)는 여기서 연출을 띄운다.
    private void OnChoiceASelected()
    {
        if (choiceAButton != null) choiceAButton.gameObject.SetActive(false);
        if (choiceBButton != null) choiceBButton.gameObject.SetActive(false);
        BeginChoice();

        if (currentEncounter.type == EncounterType.DevilDice)
        {
            ResolveDevilDice(true);
            return;
        }

        bool waitCoroutine = false; // 코루틴 대기를 위한 플래그

        switch (currentEncounter.type)
        {
            case EncounterType.Clown:
                EncounterChoiceEffects.ClownA(diceManager);
                // 선택창을 4번 연속 띄우기 위해 코루틴 실행
                waitCoroutine = true;
                StartCoroutine(ClownCoatingRoutine());
                break;

            case EncounterType.AbyssDealer:
                EncounterChoiceEffects.AbyssDealerA(diceManager);
                break;

            case EncounterType.BlindFortuneTeller:
                EncounterChoiceEffects.BlindFortuneTellerA(diceManager, eightyEightDiceSO);
                break;

            case EncounterType.RustyCaptain:
                EncounterChoiceEffects.RustyCaptainA(diceManager);
                break;

            case EncounterType.Poacher:
                EncounterChoiceEffects.PoacherA(diceManager);
                break;

            case EncounterType.SacrificedGirl:
            {
                EncounterChoiceEffects.SacrificedGirlA(diceManager, sacrificedGirlFigureSO, out List<Sprite> offeredSprites, out List<Color> offeredTints);
                // 바친 주사위가 소녀에게 빨려 들어가는 연출을 보여 준 뒤 지도로 돌아간다.
                if (offeredSprites.Count > 0)
                {
                    waitCoroutine = true;
                    StartCoroutine(SacrificeRoutine(offeredSprites, offeredTints));
                }
                break;
            }

            case EncounterType.Alchemist:
                EncounterChoiceEffects.AlchemistA(diceManager);
                break;

            case EncounterType.WishWanderer:
                EncounterChoiceEffects.WishWandererA(diceManager, wishWandererFigureSO);
                break;

            case EncounterType.ForgottenExplorer:
                EncounterChoiceEffects.ForgottenExplorerA(diceManager);
                break;

            case EncounterType.MadHatter:
                EncounterChoiceEffects.MadHatterA(diceManager);
                break;
        }

        EncounterSfx.Play(currentEncounter.type, EncounterSfxMoment.ResultA, currentVariant);

        // 코루틴으로 대기해야 하는 조우자(어릿광대)가 아닐 때만 즉시 UI 갱신 및 이벤트 종료
        if (!waitCoroutine)
        {
            UpdateUIAfterChoice();
            EndEvent();
        }
    }

    // 선택지 B: 효과는 EncounterChoiceEffects가 적용한다. 연출이 필요한 B는 없다.
    private void OnChoiceBSelected()
    {
        BeginChoice();

        if (currentEncounter.type == EncounterType.DevilDice)
        {
            if (choiceAButton != null) choiceAButton.gameObject.SetActive(false);
            if (choiceBButton != null) choiceBButton.gameObject.SetActive(false);
            ResolveDevilDice(false);
            return;
        }

        switch (currentEncounter.type)
        {
            case EncounterType.AbyssDealer:
                EncounterChoiceEffects.AbyssDealerB(diceManager);
                break;
            case EncounterType.BlindFortuneTeller:
                EncounterChoiceEffects.BlindFortuneTellerB(diceManager);
                break;
            case EncounterType.SacrificedGirl:
                EncounterChoiceEffects.SacrificedGirlB(diceManager);
                break;
            case EncounterType.RustyCaptain:
                //전투 없이 그냥 이동
                break;
            case EncounterType.Alchemist:
                EncounterChoiceEffects.AlchemistB(diceManager);
                break;
            case EncounterType.ForgottenExplorer:
                EncounterChoiceEffects.ForgottenExplorerB(diceManager);
                break;
            case EncounterType.MadHatter:
                EncounterChoiceEffects.MadHatterB(diceManager);
                break;
        }

        EncounterSfx.Play(currentEncounter.type, EncounterSfxMoment.ResultB, currentVariant);
        UpdateUIAfterChoice();
        EndEvent();
    }

    // 제물이 된 소녀 A: 선택지 창을 내리고, 바친 주사위가 녹아 소녀에게 빨려 들어가는 연출을 본 뒤 지도로 돌아간다.
    private IEnumerator SacrificeRoutine(List<Sprite> sprites, List<Color> tints)
    {
        if (choiceRoot != null) choiceRoot.SetActive(false);
        // 선택지에서 멈췄던 소녀 애니메이션을 다시 움직여 연출 동안 살아 있게 한다.
        if (encounterAnimator != null && encounterAnimator.enabled) encounterAnimator.speed = 1f;

        Graphic girl = encounterAnimator != null ? encounterAnimator.GetComponent<Graphic>() : null;
        if (girl == null && fullScreenBackground != null) girl = fullScreenBackground.GetComponent<Graphic>();
        yield return DebuffFeedback.PlaySacrifice(sprites, tints, girl);

        UpdateUIAfterChoice();
        EndEvent();
    }

    // 어릿광대용 코팅 4번 띄우기 코루틴
    private IEnumerator ClownCoatingRoutine()
    {
        for (int i = 0; i < 4; i++)
        {
            // 1. 코팅창 열기
            diceManager.shopManager.ShowCoatingSelection(DiceType.Dark, 1.0f, new Color32(43, 42, 26, 255));

            // 패널이 활성화될 때까지 1프레임 대기
            yield return null;

            // 패널이 화면에 떠 있는 동안 무한 대기
            while (diceManager.shopManager.coatingSelectionPanel.panelRoot.activeSelf)
            {
                yield return null;
            }

            // 주사위를 선택해서 창이 닫힌 후 0.5초 대기
            yield return new WaitForSeconds(0.2f);
        }

        UpdateUIAfterChoice();
        EndEvent();
    }

    private void UpdateUIAfterChoice()
    {
        if (diceManager.currentPlayerHP > diceManager.playerMaxHP)
            diceManager.currentPlayerHP = diceManager.playerMaxHP;

        if (diceManager.ui != null)
            diceManager.ui.UpdateGoldUI(diceManager.shopManager.currentGold);
        if (GoldCounter.Instance != null)
            GoldCounter.Instance.SetGold(diceManager.shopManager.currentGold);

        diceManager.ForceUpdateUI();
    }

    private void EndEvent()
    {
        if (fullScreenBackground != null) fullScreenBackground.SetActive(false);
        if (choiceRoot != null) choiceRoot.SetActive(false);
        gameObject.SetActive(false);

        // 조우가 끝나면 지도로 돌아간다(조우자는 지도의 조우 칸에서만 나온다).
        if (diceManager != null)
            diceManager.ReturnToMap();
    }
}
