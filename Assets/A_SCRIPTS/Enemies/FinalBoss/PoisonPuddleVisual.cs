using System.Collections.Generic;
using UnityEngine;

// Charco de veneno visible sobre el agua: aparece creciendo, queda, y se desvanece antes de desaparecer.
// Lo crea BossPoisonCannons junto con cada PoisonZone (que es solo el trigger, invisible).
public class PoisonPuddleVisual : MonoBehaviour
{
    private const float GrowTime = 0.25f;
    private const float FadeTime = 0.7f;

    // un material compartido por textura (no se crea uno por charco)
    private static readonly Dictionary<Texture, Material> _mats = new();
    private static Texture2D _circleTex;
    private static readonly int ColorID = Shader.PropertyToID("_Color");

    private Renderer _rend;
    private MaterialPropertyBlock _mpb;
    private Color _color;
    private float _size, _duration, _age;

    public void Play(Vector3 position, float radius, float duration, Color color, Texture2D texture)
    {
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(transform, false);
        quad.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f); // acostado, rotación random

        _rend = quad.GetComponent<Renderer>();
        _rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _rend.receiveShadows = false;
        _rend.sharedMaterial = GetMaterial(texture != null ? texture : GetCircleTexture());
        _mpb = new MaterialPropertyBlock();

        transform.position = position;
        _size = radius * 2f;
        _duration = Mathf.Max(duration, GrowTime + FadeTime);
        _color = color;
        _age = 0f;
        Apply();
    }

    private void Update()
    {
        _age += Time.deltaTime;
        if (_age >= _duration) { Destroy(gameObject); return; }
        Apply();
    }

    private void Apply()
    {
        float grow = Mathf.Clamp01(_age / GrowTime);
        grow = 1f - (1f - grow) * (1f - grow); // ease out
        float fade = Mathf.Clamp01((_duration - _age) / FadeTime);

        transform.localScale = Vector3.one * (_size * Mathf.Lerp(0.3f, 1f, grow));
        Color c = _color;
        c.a *= fade;
        _mpb.SetColor(ColorID, c);
        _rend.SetPropertyBlock(_mpb);
    }

    private static Material GetMaterial(Texture tex)
    {
        if (_mats.TryGetValue(tex, out var m) && m != null) return m;
        var sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        m = new Material(sh) { mainTexture = tex, renderQueue = 3100 }; // después del agua
        _mats[tex] = m;
        return m;
    }

    // círculo blanco con borde suave, para cuando no hay textura asignada
    private static Texture2D GetCircleTexture()
    {
        if (_circleTex != null) return _circleTex;
        const int size = 64;
        _circleTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01((1f - d) / 0.15f);   // borde suave
                float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.1f); // aro más marcado en el borde
                byte alpha = (byte)(255 * Mathf.Clamp01(a * 0.55f + rim * 0.45f));
                px[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        _circleTex.SetPixels32(px);
        _circleTex.Apply();
        return _circleTex;
    }
}
