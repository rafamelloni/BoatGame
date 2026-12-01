using System.Collections;
using UnityEngine;

// Ataque del Final Boss: REMOLINO.
// Marca un círculo en el agua cerca tuyo; cuando se llena, se abre un remolino que te arrastra
// hacia el centro (y te hace girar alrededor). En el centro deja veneno.
// Hay que remar en contra mientras pasan otras cosas.
public class BossWhirlpool : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Transform _player;
    [Tooltip("De dónde saca la configuración del veneno del centro. Vacío = lo busca en el boss")]
    [SerializeField] private BossPoisonCannons _poisonSource;

    [Header("Ubicación")]
    [Tooltip("Distancia del centro del remolino al player al aparecer (0 = justo debajo tuyo)")]
    [SerializeField, Min(0f)] private float _offsetFromPlayer = 6f;

    [Header("Remolino")]
    [SerializeField, Min(1f)] private float _radius = 14f;
    [Tooltip("Segundos de aviso antes de que empiece a tirar")]
    [SerializeField, Min(0.2f)] private float _warnTime = 1.2f;
    [Tooltip("Segundos que dura activo")]
    [SerializeField, Min(0.5f)] private float _duration = 6f;
    [Tooltip("Velocidad hacia el centro (m/s) en el borde; crece hacia el centro")]
    [SerializeField, Min(0f)] private float _pullSpeed = 5f;
    [Tooltip("Multiplicador de tirón cerca del centro")]
    [SerializeField, Min(1f)] private float _centerPullMultiplier = 2f;
    [Tooltip("Velocidad de giro alrededor del centro (m/s)")]
    [SerializeField, Min(0f)] private float _swirlSpeed = 4f;
    [Tooltip("Veneno en el centro")]
    [SerializeField] private bool _poisonCenter = true;

    [Header("Visual")]
    [SerializeField] private Color _color = new Color(0.3f, 0.75f, 0.9f, 0.55f);
    [SerializeField] private Color _warningColor = new Color(0.4f, 0.8f, 1f, 1f);
    [SerializeField] private Color _warningFillColor = new Color(0.3f, 0.7f, 1f, 0.4f);
    [Tooltip("Grados por segundo que gira el dibujo")]
    [SerializeField] private float _visualSpin = 160f;
    [Tooltip("Partículas extra en el remolino (opcional, se activan/desactivan)")]
    [SerializeField] private GameObject _vfxPrefab;

    [Header("Debug")]
    [SerializeField] private KeyCode _debugKey = KeyCode.None;

    public bool IsAttacking { get; private set; }
    // true mientras el remolino tira (los combos del boss pueden seguir atacando en paralelo)
    public bool IsPulling { get; private set; }

    private Movement _playerMove;
    private Vector3 _center;
    private float _strength; // 0..1 (aparece y desaparece suave)
    private Transform _visual;
    private Renderer _visualRend;
    private Material _mat;
    private GameObject _vfx;
    private TowerWarningCircle _warning;
    private MaterialPropertyBlock _mpb;
    private Coroutine _routine;
    private static Texture2D _spiralTex;
    private static readonly int ColorID = Shader.PropertyToID("_Color");

    private void Awake()
    {
        if (_poisonSource == null) _poisonSource = GetComponentInParent<BossPoisonCannons>();
        if (_poisonSource == null) _poisonSource = GetComponentInChildren<BossPoisonCannons>();
    }

    private void Update()
    {
        if (_debugKey != KeyCode.None && Input.GetKeyDown(_debugKey)) Fire();
        if (_visual != null && _visual.gameObject.activeSelf)
            _visual.Rotate(0f, -_visualSpin * Time.deltaTime, 0f, Space.World);
    }

    private void FixedUpdate()
    {
        if (!IsPulling || _playerMove == null || _strength <= 0f) return;

        Vector3 d = _center - _player.position;
        d.y = 0f;
        float dist = d.magnitude;
        if (dist > _radius || dist < 0.3f) return;

        float k = 1f - dist / _radius; // 0 en el borde, 1 en el centro
        Vector3 inward = d / dist;
        Vector3 tangent = Vector3.Cross(Vector3.up, inward); // gira en sentido antihorario visto desde arriba
        float pull = _pullSpeed * Mathf.Lerp(1f, _centerPullMultiplier, k);
        _playerMove.AddExternalVelocity((inward * pull + tangent * _swirlSpeed * (0.5f + k)) * _strength);
    }

    public void Fire()
    {
        if (IsAttacking) return;
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }
        _playerMove = _player.GetComponentInParent<Movement>();
        EnsureVisuals();
        _routine = StartCoroutine(Routine());
    }

    private IEnumerator Routine()
    {
        IsAttacking = true;

        Vector2 r = Random.insideUnitCircle.normalized * _offsetFromPlayer;
        _center = _player.position + new Vector3(r.x, 0f, r.y);
        _center.y = _player.position.y;

        // ── aviso ──
        _warning.Show(_center, _radius);
        float t = 0f;
        while (t < _warnTime)
        {
            t += Time.deltaTime;
            _warning.SetProgress(t / _warnTime);
            yield return null;
        }
        _warning.Hide();

        // ── activo ──
        _visual.position = _center + Vector3.up * 0.12f;
        _visual.localScale = Vector3.one * _radius * 2f;
        _visual.gameObject.SetActive(true);
        if (_vfx != null) { _vfx.transform.position = _center; _vfx.SetActive(true); }
        if (_poisonCenter && _poisonSource != null) _poisonSource.SpawnPoisonAt(_center);
        WaterImpacts.Spawn(_center, 3f);

        IsPulling = true;
        t = 0f;
        while (t < _duration)
        {
            t += Time.deltaTime;
            // aparece en 0.5 s y se apaga en el último segundo
            _strength = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((_duration - t) / 1f);
            Color c = _color;
            c.a *= _strength;
            _mpb.SetColor(ColorID, c);
            _visualRend.SetPropertyBlock(_mpb);
            yield return null;
        }

        Stop();
    }

    private void Stop()
    {
        IsPulling = false;
        _strength = 0f;
        if (_visual != null) _visual.gameObject.SetActive(false);
        if (_vfx != null) _vfx.SetActive(false);
        if (_warning != null) _warning.Hide();
        IsAttacking = false;
        _routine = null;
    }

    // ---------- visuales ----------

    private void EnsureVisuals()
    {
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        if (_visual == null)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "BossWhirlpool";
            Destroy(quad.GetComponent<Collider>());
            var holder = new GameObject("BossWhirlpoolRoot").transform;
            quad.transform.SetParent(holder, false);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _visual = holder;
            _visualRend = quad.GetComponent<Renderer>();
            var sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            _mat = new Material(sh) { mainTexture = GetSpiral(), renderQueue = 3100 };
            _visualRend.sharedMaterial = _mat;
            _visualRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _visualRend.receiveShadows = false;
            holder.gameObject.SetActive(false);
        }

        if (_vfx == null && _vfxPrefab != null)
        {
            _vfx = Instantiate(_vfxPrefab);
            _vfx.SetActive(false);
        }

        if (_warning == null)
        {
            var go = new GameObject("WhirlpoolWarning");
            _warning = go.AddComponent<TowerWarningCircle>();
            _warning.BuildDefault(_warningColor, _warningFillColor);
            go.SetActive(false);
        }
    }

    // espiral blanca con alpha, generada una sola vez
    private static Texture2D GetSpiral()
    {
        if (_spiralTex != null) return _spiralTex;
        const int size = 128;
        _spiralTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 1f) { px[y * size + x] = new Color32(255, 255, 255, 0); continue; }
                float ang = Mathf.Atan2(dy, dx);
                // 4 brazos de espiral
                float s = Mathf.Sin(ang * 4f + d * 14f);
                float arms = Mathf.Clamp01((s - 0.2f) / 0.8f);
                float edge = Mathf.Clamp01((1f - d) / 0.2f);
                float center = Mathf.Clamp01(1f - d / 0.25f) * 0.6f;
                float a = Mathf.Clamp01(arms * 0.7f * edge + center);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * a));
            }
        _spiralTex.SetPixels32(px);
        _spiralTex.Apply();
        return _spiralTex;
    }

    public void ResetAttack()
    {
        if (_routine != null) StopCoroutine(_routine);
        Stop();
    }

    private void OnDisable() => ResetAttack();

    private void OnDestroy()
    {
        if (_visual != null) Destroy(_visual.gameObject);
        if (_vfx != null) Destroy(_vfx);
        if (_warning != null) Destroy(_warning.gameObject);
        if (_mat != null) Destroy(_mat);
    }
}
