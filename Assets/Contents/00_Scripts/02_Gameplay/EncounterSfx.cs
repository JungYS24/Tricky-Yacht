using DG.Tweening;

public enum EncounterSfxMoment
{
    Appear,      // 조우자 외형을 띄운 직후
    ChoiceClick, // 선택지 버튼을 누른 순간
    ResultA,     // A 효과를 적용한 직후(페널티 → 0.15초 뒤 보상)
    ResultB      // B 효과를 적용한 직후
}

// 조우자별 상황 효과음 표. 재생 지점은 EncounterEventPanel이 부르고, 어떤 소리를 낼지는 이 표 한 곳에서 정한다.
// 효과 함수 안에서 이미 소리를 내는 경우(연금술사 A의 Coating_Apply, 어릿광대 A 코팅 창의 코팅음)는 여기서 다시 내지 않는다.
public static class EncounterSfx
{
    const float RewardDelay = 0.15f; // 페널티와 보상이 함께면 페널티 → 이 시간 뒤 보상
    const float TickGap = 0.07f;     // 같은 소리를 여러 번 낼 때 간격(골드 틱)

    struct Cue
    {
        public SfxId id;
        public float volume;
        public int repeat;
        public Cue(SfxId id, float volume = 1f, int repeat = 1) { this.id = id; this.volume = volume; this.repeat = repeat; }
    }

    static readonly Cue[] NoCue = new Cue[0];

    // variant: 데블 다이스 거래 종류(0~2), success: 데블 다이스 야바위 당첨 / 사기 주사위 B 거래 성사
    public static void Play(EncounterType type, EncounterSfxMoment moment, int variant = 0, bool success = true)
    {
        switch (moment)
        {
            case EncounterSfxMoment.Appear:
                PlayCues(Appear(type), 0f);
                break;
            case EncounterSfxMoment.ChoiceClick:
                PlayCues(new[] { type == EncounterType.DevilDice ? new Cue(SfxId.Devil_Eye_Roll) : new Cue(SfxId.Hand_Confirm) }, 0f);
                break;
            case EncounterSfxMoment.ResultA:
            case EncounterSfxMoment.ResultB:
            {
                bool a = moment == EncounterSfxMoment.ResultA;
                Cue[] penalty = Penalty(type, a, variant, success);
                PlayCues(penalty, 0f);
                PlayCues(Reward(type, a, variant, success), penalty.Length > 0 ? RewardDelay : 0f);
                break;
            }
        }
    }

    static Cue[] Appear(EncounterType type)
    {
        switch (type)
        {
            case EncounterType.Clown: return new[] { new Cue(SfxId.Game_Start_Door) };
            case EncounterType.AbyssDealer: return new[] { new Cue(SfxId.Devil_Eye_Roll) };
            case EncounterType.BlindFortuneTeller: return new[] { new Cue(SfxId.Devil_Curse_Flicker) };
            case EncounterType.Poacher: return new[] { new Cue(SfxId.Wood_Impact, 0.6f) };
            case EncounterType.SacrificedGirl: return new[] { new Cue(SfxId.Devil_Curse_Flicker, 0.6f) };
            case EncounterType.Alchemist: return new[] { new Cue(SfxId.Mult_Pop) };
            case EncounterType.WishWanderer: return new[] { new Cue(SfxId.Journey_Step) };
            case EncounterType.ForgottenExplorer: return new[] { new Cue(SfxId.Journey_Step) };
            case EncounterType.MadHatter: return new[] { new Cue(SfxId.Snack_Use, 0.7f) };
            case EncounterType.RustyCaptain: return new[] { new Cue(SfxId.Wood_Impact, 0.6f) };
            // 보스전 등장음(Boss_Devour)과 구분해 웃음소리로 등장한다.
            case EncounterType.DevilDice: return new[] { new Cue(SfxId.Devil_Laugh) };
            default: return NoCue;
        }
    }

    static Cue[] Penalty(EncounterType type, bool a, int variant, bool success)
    {
        switch (type)
        {
            case EncounterType.Clown: return a ? new[] { new Cue(SfxId.Player_Hurt) } : NoCue;
            case EncounterType.AbyssDealer: return a ? new[] { new Cue(SfxId.Dice_Burn_Vanish) } : NoCue;
            case EncounterType.BlindFortuneTeller: return a ? new[] { new Cue(SfxId.Devil_Curse_Cast) } : NoCue;
            case EncounterType.Poacher: return a ? new[] { new Cue(SfxId.Stamp_Apply) } : NoCue;
            case EncounterType.SacrificedGirl: return a ? new[] { new Cue(SfxId.Dice_Burn_Vanish) } : NoCue;
            case EncounterType.WishWanderer: return a ? new[] { new Cue(SfxId.Player_Hurt) } : NoCue;
            case EncounterType.ForgottenExplorer: return a ? new[] { new Cue(SfxId.Dice_Burn_Vanish) } : NoCue;
            case EncounterType.MadHatter: return new[] { new Cue(SfxId.Dice_Burn_Vanish) }; // A·B 모두 기존 스낵 파괴
            case EncounterType.RustyCaptain: return a ? new[] { new Cue(SfxId.Player_Hurt) } : NoCue;
            case EncounterType.DevilDice:
                switch (variant)
                {
                    case 0: return a
                        ? new[] { new Cue(SfxId.Devil_Energy_Rise), new Cue(SfxId.Boss_CurseBrand, 0.6f) } // 최대 체력 영구 감소
                        : new[] { new Cue(SfxId.Player_Hurt) };                                             // 현재 체력 지불
                    case 1: return !a || !success ?new[] { new Cue(SfxId.Devil_Curse_Cast) } : NoCue; // 꽝 / 리롤 -1
                    case 2: return a ? new[] { new Cue(SfxId.Devil_Curse_Flicker) } : NoCue;               // 최대 리롤 영구 -1
                }
                return NoCue;
            default: return NoCue;
        }
    }

    static Cue[] Reward(EncounterType type, bool a, int variant, bool success)
    {
        switch (type)
        {
            case EncounterType.AbyssDealer: return a ? new[] { new Cue(SfxId.Gold_Count_Tick, 1f, 3) } : new[] { new Cue(SfxId.Mult_Pop) };
            case EncounterType.BlindFortuneTeller: return a ? new[] { new Cue(SfxId.Hand_Jackpot_Yacht) } : new[] { new Cue(SfxId.Score_Tick) };
            case EncounterType.Poacher: return a ? new[] { new Cue(SfxId.Shop_Purchase) } : NoCue;
            case EncounterType.SacrificedGirl: return a ? new[] { new Cue(SfxId.Stage_Clear) } : new[] { new Cue(SfxId.Gold_Count_Tick, 1f, 3) };
            case EncounterType.Alchemist: return a ? NoCue : new[] { new Cue(SfxId.Score_Tick) }; // A는 효과 함수가 코팅음을 낸다
            case EncounterType.WishWanderer: return a ? new[] { new Cue(SfxId.Stage_Clear) } : NoCue;
            case EncounterType.ForgottenExplorer: return a ? new[] { new Cue(SfxId.Gold_Count_Tick, 1f, 3) } : new[] { new Cue(SfxId.Snack_Use, 0.7f) };
            case EncounterType.MadHatter: return new[] { new Cue(SfxId.Snack_Use, 0.7f) };
            case EncounterType.RustyCaptain: return a ? new[] { new Cue(SfxId.Shop_Purchase) } : NoCue;
            case EncounterType.DevilDice:
                switch (variant)
                {
                    case 0: return a
                        ? new[] { new Cue(SfxId.Coating_Apply), new Cue(SfxId.Stage_Clear) }
                        : new[] { new Cue(SfxId.Coating_Apply) };
                    case 1:
                        if (!a) return new[] { new Cue(SfxId.Mult_Pop) };
                        return success ? new[] { new Cue(SfxId.Hand_Jackpot_FourofKind) } : new[] { new Cue(SfxId.Devil_Laugh) };
                    case 2:
                        if (a) return new[] { new Cue(SfxId.Gold_Count_Tick, 1f, 3), new Cue(SfxId.Snack_Use, 0.7f) };
                        return success ? new[] { new Cue(SfxId.Shop_Purchase) } : NoCue;
                }
                return NoCue;
            // 어릿광대 A는 코팅 창이 코팅할 때마다 코팅음을 낸다.
            default: return NoCue;
        }
    }

    static void PlayCues(Cue[] cues, float delay)
    {
        if (cues == null || cues.Length == 0) return;
        foreach (Cue cue in cues)
        {
            for (int i = 0; i < cue.repeat; i++)
            {
                float at = delay + i * TickGap;
                Cue c = cue;
                if (at <= 0f) PlayOne(c);
                // 조우 창이 바로 닫혀도 소리가 끊기지 않게 패널 코루틴이 아닌 DOTween 지연 호출로 낸다.
                else DOVirtual.DelayedCall(at, () => PlayOne(c)).SetUpdate(true);
            }
        }
    }

    static void PlayOne(Cue cue)
    {
        if (cue.volume >= 0.999f) Sfx.Play(cue.id);
        else Sfx.Play(cue.id, cue.volume, 1f);
    }
}
