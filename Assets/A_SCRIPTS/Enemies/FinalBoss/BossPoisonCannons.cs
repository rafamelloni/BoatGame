using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Ataque del Final Boss: los cañones son fijos a los costados, así que el boss se pone DE COSTADO
// (andanada) con la banda que tenga más cerca apuntándote, y disparan solo los cañones de esa banda.
// Tiro tenso de cañón (no de mortero). Cada bala, al caer al agua, deja una zona de veneno
// (trigger) + el sistema de partículas de veneno.
public class BossPoisonCannons : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Transform _player;
    [Tooltip("Bocas de los cañones (de donde salen las balas). Vacío = 2 m arriba del boss")]
    [SerializeField] private Transform[] _firePoints;
    [Tooltip("El objeto que hay que rotar para ponerse de costado (normalmente el root del boss)")]
    [SerializeField] private Transform _body;
    [Tooltip("Qué tan rápido gira para ponerse de costado")]
    [SerializeField] private float _rotationSpeed = 4f;
    [Tooltip("Grados de margen: no dispara hasta que la banda esté así de alineada con vos")]
    [SerializeField, Range(1f, 45f)] private float _alignTolerance = 12f;
    [Tooltip("Tiempo máximo girando antes de disparar igual")]
    [SerializeField, Min(0.1f)] private float _maxTurnTime = 1.5f;

    [Header("Salvas")]
    [SerializeField, Min(1)] private int _volleys = 3;
    [Tooltip("Solo si no hay Fire Points: cuántas balas por salva")]
    [SerializeField, Min(1)] private int _shellsPerVolleyFallback = 2;
    [Tooltip("Desfase entre cañón y cañón dentro de una salva (0 = todos exactamente juntos)")]
    [SerializeField, Min(0f)] private float _cannonStagger = 0.06f;
    [Tooltip("Tiempo entre una salva y la siguiente")]
    [SerializeField, Min(0f)] private float _timeBetweenVolleys = 0.9f;
    [Tooltip("Pausa antes de la primera salva (el boss se gira hacia vos)")]
    [SerializeField, Min(0f)] private float _windup = 0.5f;
    [Tooltip("Espera al final, para que el boss no arranque otro ataque mientras siguen cayendo balas")]
    [SerializeField, Min(0f)] private float _recover = 0.5f;

    [Header("Puntería")]
    [Tooltip("Cuánto se adelanta a hacia dónde vas. 0 = donde estás, 1 = donde vas a estar")]
    [SerializeField, Range(0f, 1.5f)] private float _lead = 0.7f;
    [Tooltip("Error de la primera bala de cada salva (metros)")]
    [SerializeField, Min(0f)] private float _aimSpread = 1f;
    [Tooltip("Qué tan desparramadas caen las demás balas (metros)")]
    [SerializeField, Min(0f)] private float _volleySpread = 6f;

    [Header("Trayectoria (tiro de cañón)")]
    [Tooltip("Velocidad horizontal de la bala (m/s). Cañón = rápido")]
    [SerializeField, Min(1f)] private float _shellSpeed = 30f;
    [Tooltip("Tiempo mínimo de vuelo, para que siempre se pueda esquivar")]
    [SerializeField, Min(0.1f)] private float _minFlight = 0.6f;
    [Tooltip("Altura del arco según la distancia. Bajo = tiro tenso de cañón (0.08). 0.25 = mortero")]
    [SerializeField, Range(0.02f, 0.5f)] private float _cannonArc = 0.08f;
    [Tooltip("Altura mínima del arco (metros), para que se lea la caída aunque estés cerca")]
    [SerializeField, Min(0f)] private float _minArcHeight = 0.6f;

    [Header("Impacto")]
    [SerializeField, Min(0f)] private float _damage = 15f;
    [Tooltip("Radio de daño al caer (y tamaño del círculo de aviso)")]
    [SerializeField, Min(0.2f)] private float _blastRadius = 2.5f;
    [Tooltip("Partícula al caer (tiene que estar en el ParticlePool). Opcional")]
    [SerializeField] private GameObject _landingVfx;
    [SerializeField] private float _splashSize = 1.4f;
    [Tooltip("Partícula de disparo en la boca del cañón (ParticlePool). Opcional")]
    [SerializeField] private GameObject _muzzleVfx;

    [Header("Zona de veneno")]
    [Tooltip("Prefab con PoisonZone + trigger (el PoizonZone de la órbita sirve). Se escala solo al radio de abajo")]
    [SerializeField] private GameObject _poisonZonePrefab;
    [Tooltip("Radio de la zona en metros (ojo: el prefab de la órbita mide ~0,8 m)")]
    [SerializeField, Min(0.2f)] private float _poisonRadius = 3f;
    [Tooltip("Tildado: te envenena apenas pasás por arriba (sin tener que quedarte adentro)")]
    [SerializeField] private bool _instantPoison = true;
    [Tooltip("Segundos que dura cada zona")]
    [SerializeField, Min(0.5f)] private float _poisonDuration = 5f;
    [Tooltip("Sistema de partículas de veneno que aparece donde cae la bala (ej. TrailParticles). Se activa y se apaga al terminar la zona")]
    [SerializeField] private GameObject _poisonParticlePrefab;
    [Tooltip("Altura extra de las partículas sobre el agua")]
    [SerializeField] private float _poisonParticleHeight = 0f;
    [Tooltip("Además de las partículas, dibujar el charco verde")]
    [SerializeField] private bool _showPuddle = false;
    [Tooltip("Imagen del charco (ej. PoisonPNG). Vacío = círculo liso")]
    [SerializeField] private Texture2D _poisonTexture;
    [SerializeField] private Color _poisonColor = new Color(0.45f, 1f, 0.2f, 0.6f);
    [Tooltip("Altura del charco sobre el agua (para que no quede tapado por el agua)")]
    [SerializeField] private float _poisonVisualHeight = 0.15f;

    [Header("Visual de la bala")]
    [Tooltip("Prefab con TowerShell. Vacío = esfera con estela")]
    [SerializeField] private TowerShell _shellPrefab;
    [SerializeField, Min(0.05f)] private float _shellSize = 0.9f;
    [SerializeField] private Color _shellColor = new Color(0.25f, 0.45f, 0.15f);
    [Tooltip("Prefab con TowerWarningCircle. Vacío = aviso por defecto")]
    [SerializeField] private TowerWarningCircle _warningPrefab;
    [Tooltip("Verde para que se lea que es veneno")]
    [SerializeField] private Color _warningColor = new Color(0.45f, 1f, 0.25f, 1f);
    [SerializeField] private Color _warningFillColor = new Color(0.4f, 0.9f, 0.2f, 0.5f);

    [Header("Estela (solo si Shell Prefab está vacío)")]
    [SerializeField] private bool _trail = true;
    [SerializeField] private Color _trailColor = new Color(0.6f, 1f, 0.4f, 0.8f);
    [SerializeField, Min(0.01f)] private float _trailTime = 0.35f;
    [SerializeField, Min(0.01f)] private float _trailWidth = 0.55f;

    [Header("Debug")]
    [Tooltip("Tecla para probar el ataque. None = desactivada")]
    [SerializeField] private KeyCode _debugKey = KeyCode.None;

    public bool IsFiring { get; private set; }

    private readonly List<TowerShell> _shells = new();
    private readonly List<TowerWarningCircle> _warnings = new();
    private Material _shellMat, _trailMat;
    private Rigidbody _playerRb;
    private Coroutine _routine;
    private int _nextFirePoint;

    // banda elegida para esta andanada
    private readonly List<Transform> _sideCannons = new();
    private Vector3 _sideLocalDir; // dirección "hacia afuera" de esa banda, en espacio local del body

    // pool de partículas de veneno
    private readonly List<GameObject> _poisonFx = new();
    private readonly List<float> _poisonFxEnd = new();

    private void Awake()
    {
        if (_body == null) _body = transform;
    }

    private void Update()
    {
        if (_debugKey != KeyCode.None && Input.GetKeyDown(_debugKey)) Fire();

        // apaga las partículas de veneno cuya zona ya terminó
        for (int i = 0; i < _poisonFx.Count; i++)
            if (_poisonFx[i] != null && _poisonFx[i].activeSelf && Time.time >= _poisonFxEnd[i])
                _poisonFx[i].SetActive(false);
    }

    public void Fire()
    {
        if (IsFiring) return;
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }
        if (_playerRb == null) _playerRb = _player.GetComponentInParent<Rigidbody>();
        _routine = StartCoroutine(FireRoutine());
    }

    private IEnumerator FireRoutine()
    {
        IsFiring = true;

        PickSide();

        // girar hasta que la banda te apunte (o hasta el tiempo máximo)
        float turn = 0f;
        while (turn < _maxTurnTime && SideAngleToPlayer() > _alignTolerance)
        {
            FaceSide();
            turn += Time.deltaTime;
            yield return null;
        }
        yield return FaceFor(_windup);

        int perVolley = _sideCannons.Count > 0 ? _sideCannons.Count : _shellsPerVolleyFallback;
        for (int v = 0; v < _volleys; v++)
        {
            // dispara cada cañón de la banda una vez; cuál apunta directo a vos va rotando
            int aimed = Random.Range(0, perVolley);
            for (int i = 0; i < perVolley; i++)
            {
                if (_player == null) break;
                FireShell(i == aimed, _sideCannons.Count > 0 ? _sideCannons[i] : null);
                if (i < perVolley - 1 && _cannonStagger > 0f)
                    yield return FaceFor(_cannonStagger);
            }
            if (v < _volleys - 1) yield return FaceFor(_timeBetweenVolleys);
        }

        yield return FaceFor(_recover);

        IsFiring = false;
        _routine = null;
    }

    // Elige la banda (grupo de cañones de un mismo costado) que menos tiene que girar para apuntarte
    private void PickSide()
    {
        _sideCannons.Clear();
        _sideLocalDir = Vector3.right;
        if (_firePoints == null || _body == null) return;

        // dirección "hacia afuera" de cada cañón, en espacio local del body
        var outs = new List<(Transform t, Vector3 dir)>();
        foreach (var fp in _firePoints)
        {
            if (fp == null) continue;
            Vector3 local = _body.InverseTransformPoint(fp.position);
            local.y = 0f;
            if (local.sqrMagnitude < 0.0001f) continue;
            outs.Add((fp, local.normalized));
        }
        if (outs.Count == 0) return;

        // el cañón que menos tiene que girar
        Vector3 toPlayerLocal = _body.InverseTransformDirection(FlatToPlayer());
        toPlayerLocal.y = 0f;
        int best = 0;
        float bestAngle = float.MaxValue;
        for (int i = 0; i < outs.Count; i++)
        {
            float a = Vector3.Angle(outs[i].dir, toPlayerLocal);
            if (a < bestAngle) { bestAngle = a; best = i; }
        }

        // su banda: los cañones que miran más o menos hacia el mismo lado
        Vector3 sum = Vector3.zero;
        foreach (var o in outs)
        {
            if (Vector3.Angle(o.dir, outs[best].dir) <= 90f)
            {
                _sideCannons.Add(o.t);
                sum += o.dir;
            }
        }
        _sideLocalDir = sum.sqrMagnitude > 0.0001f ? sum.normalized : outs[best].dir;
    }

    private Vector3 FlatToPlayer()
    {
        if (_player == null || _body == null) return Vector3.forward;
        Vector3 d = _player.position - _body.position;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : _body.forward;
    }

    // ángulo entre la banda elegida y el player (0 = la banda te apunta justo)
    private float SideAngleToPlayer()
    {
        Vector3 sideWorld = _body.TransformDirection(_sideLocalDir);
        sideWorld.y = 0f;
        return Vector3.Angle(sideWorld, FlatToPlayer());
    }

    // gira el body (solo en Y) para que la banda elegida apunte al player
    private void FaceSide()
    {
        if (_player == null || _body == null) return;
        Vector3 sideWorld = _body.TransformDirection(_sideLocalDir);
        sideWorld.y = 0f;
        if (sideWorld.sqrMagnitude < 0.0001f) return;
        float delta = Vector3.SignedAngle(sideWorld, FlatToPlayer(), Vector3.up);
        Quaternion target = Quaternion.Euler(0f, delta, 0f) * _body.rotation;
        _body.rotation = Quaternion.Slerp(_body.rotation, target, _rotationSpeed * Time.deltaTime);
    }

    // espera manteniendo la banda apuntándote
    private IEnumerator FaceFor(float duration)
    {
        float t = 0f;
        do
        {
            FaceSide();
            t += Time.deltaTime;
            yield return null;
        }
        while (t < duration);
    }

    private void FireShell(bool first, Transform cannon)
    {
        Vector3 from = cannon != null ? cannon.position : NextFirePoint();

        Vector3 target = _player.position;
        if (_playerRb != null && _lead > 0f)
        {
            Vector3 v = _playerRb.linearVelocity;
            v.y = 0f;
            target += v * (GetFlightTime(from, target) * _lead);
        }

        float spread = first ? _aimSpread : _volleySpread;
        if (spread > 0f)
        {
            Vector2 r = Random.insideUnitCircle * spread;
            target += new Vector3(r.x, 0f, r.y);
        }
        target.y = _player.position.y; // altura del agua

        Vector3 flat = target - from;
        flat.y = 0f;
        float flightTime = GetFlightTime(from, target);
        float arcHeight = Mathf.Max(_minArcHeight, flat.magnitude * _cannonArc);

        var shell = GetShell();
        shell.Launch(from, target, flightTime, arcHeight, _damage, _blastRadius, _shellSize,
                     _player, GetWarning(), _landingVfx, _splashSize);
        shell.OnLanded = SpawnPoison; // después de Launch (Launch lo limpia)

        if (_muzzleVfx != null && ParticlePool.Instance != null)
            ParticlePool.Instance.GetParticle(_muzzleVfx, from);
    }

    // Pública para que otros ataques (ej. tentáculos) dejen el mismo veneno, con la misma configuración
    public void SpawnPoisonAt(Vector3 point) => SpawnPoison(point);

    private void SpawnPoison(Vector3 point)
    {
        if (_poisonZonePrefab == null)
        {
            Debug.LogWarning("[BossPoisonCannons] Falta asignar Poison Zone Prefab.", this);
            return;
        }

        var go = Instantiate(_poisonZonePrefab, point, Quaternion.identity);

        // agrando solo el radio del trigger (no la escala del objeto) para que mida _poisonRadius en metros
        if (go.TryGetComponent<SphereCollider>(out var sphere))
        {
            Vector3 ls = go.transform.lossyScale;
            float scale = Mathf.Max(0.0001f, Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z)));
            sphere.radius = _poisonRadius / scale;
        }

        if (go.TryGetComponent<PoisonZone>(out var zone))
        {
            zone.SetDuration(_poisonDuration);
            zone.SetInstantPoison(_instantPoison);
        }

        // sistema de partículas de veneno donde cayó la bala
        if (_poisonParticlePrefab != null)
            PlayPoisonParticles(point + Vector3.up * _poisonParticleHeight);

        if (_showPuddle || _poisonParticlePrefab == null)
        {
            var visual = new GameObject("PoisonPuddle").AddComponent<PoisonPuddleVisual>();
            visual.Play(new Vector3(point.x, point.y + _poisonVisualHeight, point.z), _poisonRadius,
                        _poisonDuration, _poisonColor, _poisonTexture);
        }
    }

    private void PlayPoisonParticles(Vector3 pos)
    {
        int idx = -1;
        for (int i = 0; i < _poisonFx.Count; i++)
            if (_poisonFx[i] != null && !_poisonFx[i].activeSelf) { idx = i; break; }

        if (idx < 0)
        {
            var created = Instantiate(_poisonParticlePrefab);
            created.SetActive(false);
            _poisonFx.Add(created);
            _poisonFxEnd.Add(0f);
            idx = _poisonFx.Count - 1;
        }

        var fx = _poisonFx[idx];
        fx.transform.SetPositionAndRotation(pos, Quaternion.identity);
        fx.SetActive(true);
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Clear(true);
            ps.Play(true); // el prefab tiene Play On Awake apagado
        }
        _poisonFxEnd[idx] = Time.time + _poisonDuration;
    }

    private Vector3 NextFirePoint()
    {
        if (_firePoints != null && _firePoints.Length > 0)
        {
            for (int tries = 0; tries < _firePoints.Length; tries++)
            {
                var p = _firePoints[_nextFirePoint % _firePoints.Length];
                _nextFirePoint++;
                if (p != null) return p.position;
            }
        }
        return transform.position + Vector3.up * 2f;
    }

    private float GetFlightTime(Vector3 from, Vector3 to)
    {
        Vector3 flat = to - from;
        flat.y = 0f;
        return Mathf.Max(_minFlight, flat.magnitude / _shellSpeed);
    }

    // Apaga las balas en vuelo (muerte / reset del boss). Las zonas de veneno las limpia PlayerPoison.ResetPoison
    public void DespawnAll()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        IsFiring = false;
        foreach (var s in _shells) if (s != null && !s.IsFree) s.Despawn();
        foreach (var w in _warnings) if (w != null) w.Hide();
        foreach (var fx in _poisonFx) if (fx != null) fx.SetActive(false);
    }

    private void OnDisable()
    {
        // si el boss se apaga a mitad del ataque (muerte, reset), no dejo balas ni el flag colgado
        DespawnAll();
    }

    // ---------- pools ----------

    private TowerShell GetShell()
    {
        _shells.RemoveAll(s => s == null);
        foreach (var s in _shells) if (s.IsFree) return s;
        TowerShell shell = _shellPrefab != null ? Instantiate(_shellPrefab) : CreateFallbackShell();
        shell.gameObject.SetActive(false);
        _shells.Add(shell);
        return shell;
    }

    private TowerWarningCircle GetWarning()
    {
        _warnings.RemoveAll(w => w == null);
        foreach (var w in _warnings) if (w.IsFree) return w;
        TowerWarningCircle warn;
        if (_warningPrefab != null) warn = Instantiate(_warningPrefab);
        else
        {
            var root = new GameObject("PoisonCannonWarning");
            warn = root.AddComponent<TowerWarningCircle>();
            warn.BuildDefault(_warningColor, _warningFillColor);
        }
        warn.gameObject.SetActive(false);
        _warnings.Add(warn);
        return warn;
    }

    private TowerShell CreateFallbackShell()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "PoisonCannonShell";
        var rend = go.GetComponent<Renderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (_shellMat == null)
        {
            _shellMat = new Material(rend.sharedMaterial);
            if (_shellMat.HasProperty("_BaseColor")) _shellMat.SetColor("_BaseColor", _shellColor);
            if (_shellMat.HasProperty("_Color")) _shellMat.SetColor("_Color", _shellColor);
        }
        rend.sharedMaterial = _shellMat;

        // la estela se agrega ANTES que TowerShell, que la busca en su Awake
        if (_trail)
        {
            var trail = go.AddComponent<TrailRenderer>();
            if (_trailMat == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                _trailMat = new Material(sh);
            }
            trail.sharedMaterial = _trailMat;
            trail.time = _trailTime;
            trail.minVertexDistance = 0.1f;
            trail.widthMultiplier = 1f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, _trailWidth), new Keyframe(1f, 0f));
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(_trailColor, 0f), new GradientColorKey(new Color(0.3f, 0.4f, 0.3f), 1f) },
                new[] { new GradientAlphaKey(_trailColor.a, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
        }

        return go.AddComponent<TowerShell>();
    }

    private void OnDestroy()
    {
        foreach (var s in _shells) if (s != null) Destroy(s.gameObject);
        foreach (var w in _warnings) if (w != null) Destroy(w.gameObject);
        foreach (var fx in _poisonFx) if (fx != null) Destroy(fx);
        if (_shellMat != null) Destroy(_shellMat);
        if (_trailMat != null) Destroy(_trailMat);
    }
}
