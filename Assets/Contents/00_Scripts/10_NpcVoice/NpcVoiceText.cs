// 대사 글자 → 모음 그룹(0아 1에 2이 3오 4우). 소리를 내지 않는 글자는 -1.
public static class NpcVoiceText
{
    public const int Silent = -1;
    public const int A = 0, E = 1, I = 2, O = 3, U = 4;

    const int HangulFirst = 0xAC00;
    const int HangulLast = 0xD7A3;

    // 한글 중성 21개(ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ) → 모음 그룹
    static readonly int[] JungseongGroup = { 0, 1, 0, 1, 0, 1, 0, 1, 3, 0, 1, 1, 3, 4, 0, 1, 2, 4, 4, 2, 2 };

    // previousGroup: 직전에 소리 낸 글자의 모음 그룹(없으면 -1). 영문 자음 같은 글자가 이어받는다.
    public static int GetVowelGroup(char c, int previousGroup)
    {
        if (c >= HangulFirst && c <= HangulLast)
            return JungseongGroup[((c - HangulFirst) % 588) / 28];

        switch (char.ToLowerInvariant(c))
        {
            case 'a': return A;
            case 'e': return E;
            case 'i': return I;
            case 'o': return O;
            case 'u': return U;
        }

        // 공백·숫자·기호(. ? ! , … 포함)는 소리 없음
        if (!char.IsLetter(c)) return Silent;

        // 그 밖의 글자(영문 자음, 가나·한자 등)는 직전 모음, 없으면 아
        return previousGroup >= 0 ? previousGroup : A;
    }
}

// 글자 수를 세어 everyNChars 번째 글자마다 소리 낼 모음 그룹을 돌려준다. 첫 글자에서 바로 소리 낸다.
public class NpcVoiceCounter
{
    int count;
    int lastGroup = NpcVoiceText.Silent;

    public int Count => count;

    public void Reset()
    {
        count = 0;
        lastGroup = NpcVoiceText.Silent;
    }

    // 소리 낼 차례면 모음 그룹, 아니면 -1. 소리 없는 글자는 세지 않는다.
    public int Next(char c, int everyNChars)
    {
        int group = NpcVoiceText.GetVowelGroup(c, lastGroup);
        if (group < 0) return NpcVoiceText.Silent;

        lastGroup = group;
        count++;
        int n = everyNChars < 1 ? 1 : everyNChars;
        return (count - 1) % n == 0 ? group : NpcVoiceText.Silent;
    }
}
