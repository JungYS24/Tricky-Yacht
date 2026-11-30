// 디버프 연출(DebuffFeedback의 일부): 악마주사위 보스전 효과음 세기. 볼륨·피치는 Cue 의 범위에 곱하는 배율이다.
// 연출 코루틴·시퀀스가 끊기면(건너뛰기·전투 종료) 아직 나지 않은 소리는 내지 않는다(이미 난 소리는 그대로 둔다).
public static partial class DebuffFeedback
{
    public static class BossSfx
    {
        // 영혼 포식: 콱 다무는 순간 한 번, 이어지는 씹기는 다물 때마다 작고 조금 높게
        public const float DevourBiteVolume = 1f;
        public const float DevourBitePitch = 1f;
        public const float DevourChewVolume = 0.45f;
        public const float DevourChewPitch = 1.1f;

        // 타락의 낙인: 연기 속에 첫 디버프 주사위가 나타나는 순간 한 번, 나머지는 작게(주사위 등장 간격 SpitDieStagger 를 따른다)
        public const float BrandFirstVolume = 1f;
        public const float BrandNextVolume = 0.5f;
        public const float BrandPitch = 1f;

        // 2페이즈 처치: 폭발 첫 장(흰 번쩍임과 같은 프레임)
        public const float ShatterVolume = 1f;
        public const float ShatterPitch = 1f;
    }
}
