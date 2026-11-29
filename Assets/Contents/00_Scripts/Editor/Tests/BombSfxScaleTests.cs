using NUnit.Framework;
using UnityEngine;

// 폭탄 폭발음 볼륨·피치 배율 (BombVisualProfile 기본값 기준)
public class BombSfxScaleTests
{
    BombVisualProfile profile;

    [SetUp]
    public void SetUp() => profile = ScriptableObject.CreateInstance<BombVisualProfile>();

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(profile);

    [Test]
    public void SingleBomb_IsLast()
    {
        profile.GetExplodeSfxScale(0, true, false, out float v, out float p);
        Assert.AreEqual(1.25f, v, 1e-4);
        Assert.AreEqual(0.9f, p, 1e-4);
    }

    [Test]
    public void ThreeChain_PitchDropsThenLastBig()
    {
        profile.GetExplodeSfxScale(0, false, false, out float v0, out float p0);
        profile.GetExplodeSfxScale(1, false, false, out float v1, out float p1);
        profile.GetExplodeSfxScale(2, true, false, out float v2, out float p2);
        Assert.AreEqual(1f, v0, 1e-4); Assert.AreEqual(1f, p0, 1e-4);
        Assert.AreEqual(1f, v1, 1e-4); Assert.AreEqual(0.96f, p1, 1e-4);
        Assert.AreEqual(1.25f, v2, 1e-4); Assert.AreEqual(0.9f, p2, 1e-4);
    }

    [Test]
    public void LongChain_PitchFloorsAt085()
    {
        profile.GetExplodeSfxScale(10, false, false, out _, out float p);
        Assert.AreEqual(0.85f, p, 1e-4);
    }

    [Test]
    public void MiddleCrit()
    {
        profile.GetExplodeSfxScale(1, false, true, out float v, out float p);
        Assert.AreEqual(1.3f, v, 1e-4);
        Assert.AreEqual(0.96f * 0.85f, p, 1e-4);
    }

    [Test]
    public void LastCrit_MultipliesBoth_FinalVolumeCappedAt1()
    {
        profile.GetExplodeSfxScale(2, true, true, out float v, out float p);
        Assert.AreEqual(1.25f * 1.3f, v, 1e-4);
        Assert.AreEqual(0.9f * 0.85f, p, 1e-4);

        // 큐 볼륨 범위를 크게 잡아도 최종 볼륨은 1을 넘지 않는다.
        var cue = ScriptableObject.CreateInstance<AudioEvent>();
        var go = new GameObject("src");
        try
        {
            cue.clips = new[] { AudioClip.Create("t", 4410, 1, 44100, false) };
            cue.volumeRange = new Vector2(0.9f, 0.9f);
            var src = go.AddComponent<AudioSource>();
            Assert.IsTrue(cue.PlayScaled(src, v, p));
            Assert.LessOrEqual(src.volume, 1f);
            Assert.AreEqual(p, src.pitch, 1e-4);
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(cue.clips[0]);
            Object.DestroyImmediate(cue);
        }
    }
}
