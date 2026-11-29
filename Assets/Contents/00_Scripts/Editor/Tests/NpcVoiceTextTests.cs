using NUnit.Framework;

// NPC 대사 목소리: 모음 판별·무음 글자·everyNChars
public class NpcVoiceTextTests
{
    [TestCase('가', NpcVoiceText.A)]
    [TestCase('게', NpcVoiceText.E)]
    [TestCase('기', NpcVoiceText.I)]
    [TestCase('고', NpcVoiceText.O)]
    [TestCase('구', NpcVoiceText.U)]
    [TestCase('의', NpcVoiceText.I)]
    [TestCase('왜', NpcVoiceText.E)]
    [TestCase('냐', NpcVoiceText.A)]
    [TestCase('옹', NpcVoiceText.O)]
    [TestCase('힣', NpcVoiceText.I)]
    public void Hangul_MapsToVowelGroup(char c, int expected)
    {
        Assert.AreEqual(expected, NpcVoiceText.GetVowelGroup(c, NpcVoiceText.Silent));
    }

    [TestCase('a', NpcVoiceText.A)]
    [TestCase('E', NpcVoiceText.E)]
    [TestCase('i', NpcVoiceText.I)]
    [TestCase('O', NpcVoiceText.O)]
    [TestCase('u', NpcVoiceText.U)]
    public void Latin_Vowel_MapsToItself(char c, int expected)
    {
        Assert.AreEqual(expected, NpcVoiceText.GetVowelGroup(c, NpcVoiceText.U));
    }

    [Test]
    public void Latin_Consonant_UsesPreviousVowel_OrA()
    {
        Assert.AreEqual(NpcVoiceText.A, NpcVoiceText.GetVowelGroup('k', NpcVoiceText.Silent));
        Assert.AreEqual(NpcVoiceText.O, NpcVoiceText.GetVowelGroup('k', NpcVoiceText.O));
    }

    [TestCase(' ')]
    [TestCase('\n')]
    [TestCase('7')]
    [TestCase('.')]
    [TestCase('?')]
    [TestCase('!')]
    [TestCase(',')]
    [TestCase('…')]
    [TestCase('~')]
    [TestCase('"')]
    public void SpacesDigitsSymbols_AreSilent(char c)
    {
        Assert.AreEqual(NpcVoiceText.Silent, NpcVoiceText.GetVowelGroup(c, NpcVoiceText.A));
    }

    [Test]
    public void Counter_PlaysEveryNthLetter_StartingWithFirst()
    {
        var counter = new NpcVoiceCounter();
        // 2글자마다: 가(소리) 나(-) 다(소리) 라(-)
        Assert.AreEqual(NpcVoiceText.A, counter.Next('가', 2));
        Assert.AreEqual(NpcVoiceText.Silent, counter.Next('나', 2));
        Assert.AreEqual(NpcVoiceText.A, counter.Next('다', 2));
        Assert.AreEqual(NpcVoiceText.Silent, counter.Next('라', 2));
    }

    [Test]
    public void Counter_SkipsSilentCharsWhenCounting()
    {
        var counter = new NpcVoiceCounter();
        Assert.AreEqual(NpcVoiceText.O, counter.Next('고', 2));
        Assert.AreEqual(NpcVoiceText.Silent, counter.Next(' ', 2));
        Assert.AreEqual(NpcVoiceText.Silent, counter.Next('!', 2));
        Assert.AreEqual(NpcVoiceText.Silent, counter.Next('구', 2)); // 두 번째 글자
        Assert.AreEqual(NpcVoiceText.I, counter.Next('기', 2));      // 세 번째 글자
        Assert.AreEqual(3, counter.Count);
    }

    [Test]
    public void Counter_EveryThree()
    {
        var counter = new NpcVoiceCounter();
        string line = "가나다라마바사";
        int played = 0;
        foreach (char c in line)
            if (counter.Next(c, 3) >= 0) played++;
        Assert.AreEqual(3, played); // 1, 4, 7번째
    }

    [Test]
    public void Counter_EveryOne_PlaysAllLetters()
    {
        var counter = new NpcVoiceCounter();
        int played = 0;
        foreach (char c in "hi, 요트!")
            if (counter.Next(c, 1) >= 0) played++;
        Assert.AreEqual(4, played); // h i 요 트
    }

    [Test]
    public void Counter_Reset_StartsOver()
    {
        var counter = new NpcVoiceCounter();
        counter.Next('가', 2);
        counter.Reset();
        Assert.AreEqual(0, counter.Count);
        Assert.AreEqual(NpcVoiceText.E, counter.Next('게', 2));
    }

    [Test]
    public void Counter_ConsonantAfterHangul_InheritsVowel()
    {
        var counter = new NpcVoiceCounter();
        counter.Next('구', 1);
        Assert.AreEqual(NpcVoiceText.U, counter.Next('k', 1));
    }
}
