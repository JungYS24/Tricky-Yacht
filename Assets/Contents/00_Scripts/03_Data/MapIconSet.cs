using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "MapIconSet", menuName = "TrickyYacht/Map Icon Set")]
public class MapIconSet : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string iconKey;
        public Sprite sprite;
        public Color fallbackColor = Color.white;
    }

    public List<Entry> entries = new List<Entry>();

    [Header("노드 상태 고리(노드 크기의 1.75배)")]
    public Sprite nextRing;     // 선택 가능 노드의 크림 점선 고리
    public Sprite currentRing;  // 현재 노드의 금색 이중 고리

    [Header("길(Tiled, Wrap Repeat)")]
    public Sprite pathIdle;     // 기본 길
    public Sprite pathNext;     // 갈 수 있는 길
    public Sprite pathVisited;  // 지나온 길

    // 키에 실제 스프라이트가 연결돼 있는지(없으면 부르는 쪽이 폴백 키를 쓴다)
    public bool HasSprite(string iconKey)
    {
        Entry entry = Find(iconKey);
        return entry != null && entry.sprite != null;
    }

    readonly Dictionary<string, Sprite> generated = new Dictionary<string, Sprite>();

    void OnEnable()
    {
        if (entries == null || entries.Count == 0)
            FillDefaultColors();
    }

    public void FillDefaultColors()
    {
        entries = new List<Entry>
        {
            New("Icon_Map_Enemy", new Color(0.85f, 0.25f, 0.22f)),
            New("Icon_Map_Elite", new Color(0.75f, 0.15f, 0.18f)),
            New("Icon_Map_Boss", new Color(0.55f, 0.2f, 0.75f)),
            New("Icon_Map_Encounter", new Color(0.95f, 0.75f, 0.2f)),
            New("Icon_Map_Shop_Nyaon", new Color(0.25f, 0.7f, 0.4f)),
            New("Icon_Map_Shop_Ronan", new Color(0.85f, 0.65f, 0.25f)),
            New("Icon_Map_Shop_Opel", new Color(0.3f, 0.55f, 0.95f)),
            New("Icon_Map_Portal", new Color(0.35f, 0.45f, 0.95f)),
            New("Icon_Map_Rest", new Color(0.75f, 0.85f, 0.95f))
        };
    }

    static Entry New(string key, Color color)
    {
        return new Entry { iconKey = key, fallbackColor = color };
    }

    public Sprite GetSprite(string iconKey, out Color tint)
    {
        tint = Color.white;
        Entry entry = Find(iconKey);
        if (entry != null)
        {
            if (entry.sprite != null) return entry.sprite;
            tint = entry.fallbackColor;
        }
        if (string.IsNullOrEmpty(iconKey)) return null;
        if (generated.TryGetValue(iconKey, out Sprite cached) && cached != null)
            return cached;

        Sprite created = MakeCircle(entry != null ? entry.fallbackColor : Color.gray);
        generated[iconKey] = created;
        return created;
    }

    Entry Find(string iconKey)
    {
        if (entries == null) return null;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] != null && entries[i].iconKey == iconKey)
                return entries[i];
        }
        return null;
    }

    static Sprite MakeCircle(Color color)
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        var clear = new Color(0f, 0f, 0f, 0f);
        float radius = 13.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - 15.5f;
                float dy = y - 15.5f;
                texture.SetPixel(x, y, dx * dx + dy * dy <= radius * radius ? color : clear);
            }
        }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
