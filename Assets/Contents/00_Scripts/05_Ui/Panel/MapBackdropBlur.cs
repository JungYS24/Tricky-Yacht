using UnityEngine;

// 지도 화면 뒤에 까는 흐린 바이옴 배경. 셰이더 없이 축소 렌더링(Bilinear)으로 흐리게 만든다.
// 원본 → 1/8 → 1/16 → 1/8 순서로 Blit한다. 바이옴 원본 그림은 건드리지 않는다(스타일 가이드의 "블러 금지"는 원본 그림 규칙이고, 지도 오버레이는 예외).
public static class MapBackdropBlur
{
    public const int FirstDivisor = 8;
    public const int SecondDivisor = 16;

    // 만든 RenderTexture 는 부르는 쪽이 Release 로 해제한다. 그림이 없으면 null.
    public static RenderTexture Create(Sprite source)
    {
        if (source == null || source.texture == null) return null;
        Texture2D texture = source.texture;
        Rect rect = source.textureRect;
        int w = Mathf.Max(1, Mathf.RoundToInt(rect.width) / FirstDivisor);
        int h = Mathf.Max(1, Mathf.RoundToInt(rect.height) / FirstDivisor);
        int w2 = Mathf.Max(1, Mathf.RoundToInt(rect.width) / SecondDivisor);
        int h2 = Mathf.Max(1, Mathf.RoundToInt(rect.height) / SecondDivisor);

        var result = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32)
        {
            name = "MapBackdropBlur",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            useMipMap = false
        };
        result.Create();
        RenderTexture half = RenderTexture.GetTemporary(w2, h2, 0, RenderTextureFormat.ARGB32);
        half.filterMode = FilterMode.Bilinear;

        // 아틀라스에 들어간 스프라이트라도 자기 칸만 옮기도록 UV 범위를 준다.
        Vector2 scale = new Vector2(rect.width / texture.width, rect.height / texture.height);
        Vector2 offset = new Vector2(rect.x / texture.width, rect.y / texture.height);
        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(texture, result, scale, offset);
        Graphics.Blit(result, half);
        Graphics.Blit(half, result);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(half);
        return result;
    }

    public static void Release(ref RenderTexture texture)
    {
        if (texture == null) return;
        texture.Release();
        if (Application.isPlaying) Object.Destroy(texture);
        else Object.DestroyImmediate(texture);
        texture = null;
    }
}
