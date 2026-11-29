using UnityEngine;

// NPC 대사 목소리(모음 매칭). 모음별 짧은 소리 2개 중 하나를 글자에 맞춰 낸다.
// NPC 마다 같은 클립을 쓰고 basePitch·everyNChars·volume 만 다르게 둔다.
[CreateAssetMenu(fileName = "Voice_", menuName = "TrickyYacht/Npc Voice Profile")]
public class NpcVoiceProfile : ScriptableObject
{
    [Header("모음별 소리 (각 2개)")]
    public AudioClip[] a = new AudioClip[0];
    public AudioClip[] e = new AudioClip[0];
    public AudioClip[] i = new AudioClip[0];
    public AudioClip[] o = new AudioClip[0];
    public AudioClip[] u = new AudioClip[0];

    [Header("음높이·크기")]
    [Range(0.3f, 3f)] public float basePitch = 1f;
    [Range(0f, 0.5f)] public float pitchJitter = 0.06f;
    [Range(0f, 1f)] public float volume = 0.6f;

    [Header("몇 글자마다 한 번 낼지")]
    [Min(1)] public int everyNChars = 2;

    // group: 0아 1에 2이 3오 4우
    public AudioClip[] GetClips(int group)
    {
        switch (group)
        {
            case 0: return a;
            case 1: return e;
            case 2: return i;
            case 3: return o;
            case 4: return u;
            default: return null;
        }
    }
}
