using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Ataque del Final Boss: TENTÁCULOS DESDE ABAJO.
// Aparecen círculos de aviso en el agua (el primero donde vas a estar, los demás alrededor).
// Cuando el círculo se llena, sale un tentáculo de golpe: si estás adentro te daña y te empuja hacia afuera.
// El tentáculo queda un momento como obstáculo y se vuelve a hundir.
public class BossTentacles : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Transform _player;

    [Header("Cantidad")]
    [Tooltip("Tentáculos por ataque (el controller puede pedir otra cantidad por fase)")]
    [SerializeField, Min(1)] private int _defaultCount = 5;
    [Tooltip("Tiempo entre que aparece un aviso y el siguiente")]
    [SerializeField, Min(0f)] private float _timeBetween = 0.35f;

    [Header("Ubicación")]
    [Tooltip("Cuánto se adelanta a hacia dónde vas (el primer tentáculo)")]
    [SerializeField, Range(0f, 1.5f)] private float _lead = 0.6f;
    [Tooltip("Radio alrededor tuyo donde caen los demás")]
    [SerializeField, Min(0f)] private float _spread = 9f;
    [Tooltip("Separación mínima entre tentáculos")]
    [SerializeField, Min(0f)] private float _minSeparation = 4f;

    [Header("Tiempos")]
    [Tooltip("Segundos que tarda en llenarse el aviso (tiempo para salir)")]
    [SerializeField, Min(0.2f)] private float _warnTime = 1.2f;
    [SerializeField, Min(0.05f)] private float _riseTime = 0.15f;
    [Tooltip("Segundos que queda afuera")]
    [SerializeField, Min(0f)] private float _holdTime = 0.8f;
    [SerializeField, Min(0.05f)] private float _sinkTime = 0.5f;

    [Header("Golpe")]
    [Tooltip("Radio del golpe (y del aviso)")]
    [SerializeField, Min(0.3f)] private float _radius = 2.5f;
    [SerializeField, Min(0f)] private float _damage = 20f;
    [Tooltip("Empuje hacia afuera si te pega")]
    [SerializeField, Min(0f)] private float _knockbackForce = 18f;
    [SerializeField, Min(0f)] private float _knockbackTime = 0.25f;
    [Tooltip("Partícula al salir (ParticlePool). Opcional")]
    [SerializeField] private GameObject _eruptVfx;
    [SerializeField] private float _splashSize = 1.8f;

    [Header("Veneno")]
    [Tooltip("Al hundirse, el tentáculo deja una zona de veneno donde estaba")]
    [SerializeField] private bool _leavePoison = true;
    [Tooltip("De dónde saca la configuración del veneno (radio, duración, partículas). Vacío = lo busca en el boss")]
    [SerializeField] private BossPoisonCannons _poisonSource;

    [Header("Visual")]
    [Tooltip("Prefab del tentáculo (pivot en la base, crece hacia +Y). Vacío = uno simple generado")]
    [SerializeField] private GameObject _tentaclePrefab;
    [Tooltip("Alto del tentáculo generado (metros)")]
    [SerializeField, Min(0.5f)] private float _height = 7f;
    [SerializeField] private Color _tentacleColor = new Color(0.35f, 0.15f, 0.4f);
    [SerializeField] private Color _warningColor = new Color(0.75f, 0.3f, 1f, 1f);
    [SerializeField] private Color _warningFillColor = new Color(0.6f, 0.2f, 0.9f, 0.5f);

    [Header("Debug")]
    [SerializeField] private KeyCode _debugKey = KeyCode.None;

    public bool IsAttacking { get; private set; }

    private readonly List<GameObject> _tentacles = new();
    private readonly Dictionary<GameObject, Vector3> _fullScale = new(); // escala "completa" de cada tentáculo
    private readonly List<TowerWarningCircle> _warnings = new();
    private Material _tentacleMat;
    private Rigidbody _playerRb;
    private Coroutine _routine;
    private int _alive; // tentáculos todavía en curso

    private void Awake()
    {
        if (_poisonSource == null) _poisonSource = GetComponentInParent<BossPoisonCannons>();
        if (_poisonSource == null) _poisonSource = GetComponentInChildren<BossPoisonCannons>();
    }

    private void Update()
    {
        if (_debugKey != KeyCode.None && Input.GetKeyDown(_debugKey)) Fire();
    }

    public void Fire() => Fire(_defaultCount);

    public void Fire(int count)
    {
        if (IsAttacking) return;
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }
        if (_playerRb == null) _playerRb = _player.GetComponentInParent<Rigidbody>();
        _routine = StartCoroutine(Routine(Mathf.Max(1, count)));
    }

    private IEnumerator Routine(int count)
    {
        IsAttacking = true;
        var used = new List<Vector3>();

        for (int i = 0; i < count; i++)
        {
            if (_player == null) break;
            Vector3 pos = i == 0 ? Predict() : RandomAround(used);
            used.Add(pos);
            StartCoroutine(TentacleRoutine(pos, _warnTime));
            if (i < count - 1 && _timeBetween > 0f) yield return new WaitForSeconds(_timeBetween);
        }

        // espera a que terminen todos
        while (_alive > 0) yield return null;

        IsAttacking = false;
        _routine = null;
    }

    private Vector3 Predict()
    {
        Vector3 p = _player.position;
        if (_playerRb != null && _lead > 0f)
        {
            Vector3 v = _playerRb.linearVelocity;
            v.y = 0f;
            p += v * (_warnTime * _lead);
        }
        return p;
    }

    private Vector3 RandomAround(List<Vector3> used)
    {
        Vector3 best = _player.position;
        for (int tries = 0; tries < 20; tries++)
        {
            Vector2 r = Random.insideUnitCircle * _spread;
            Vector3 c = _player.position + new Vector3(r.x, 0f, r.y);
            bool ok = true;
            foreach (var u in used)
                if (Vector2.Distance(new Vector2(c.x, c.z), new Vector2(u.x, u.z)) < _minSeparation) { ok = false; break; }
            best = c;
            if (ok) break;
        }
        return best;
    }

    // Tentáculos en posiciones exactas y todos con el mismo aviso (los usa el boss al emerger,
    // para que salgan todos juntos con él). No espera a que termine: IsAttacking se libera solo.
    public void FireAt(IList<Vector3> positions, float warnTime)
    {
        if (positions == null || positions.Count == 0) return;
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            _player = p.transform;
        }
        StartCoroutine(FireAtRoutine(positions, warnTime));
    }

    private IEnumerator FireAtRoutine(IList<Vector3> positions, float warnTime)
    {
        IsAttacking = true;
        foreach (var pos in positions) StartCoroutine(TentacleRoutine(pos, warnTime));
        yield return null;
        while (_alive > 0) yield return null;
        IsAttacking = false;
    }

    private IEnumerator TentacleRoutine(Vector3 pos, float warnTime)
    {
        _alive++;
        float waterY = _player != null ? _player.position.y : pos.y;
        pos.y = waterY;

        // aviso
        var warn = GetWarning();
        warn.Show(pos, _radius);
        float t = 0f;
        while (t < warnTime)
        {
            t += Time.deltaTime;
            warn.SetProgress(t / warnTime);
            yield return null;
        }
        warn.PlayImpact();

        // sale
        var tent = GetTentacle();
        Transform tr = tent.transform;
        tr.position = pos;
        tr.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        tent.SetActive(true);
        Vector3 full = _fullScale.TryGetValue(tent, out var fs) ? fs : Vector3.one;

        Hit(pos);
        WaterImpacts.Spawn(pos, _splashSize);
        if (_eruptVfx != null && ParticlePool.Instance != null) ParticlePool.Instance.GetParticle(_eruptVfx, pos);

        yield return Scale(tr, new Vector3(full.x, 0.01f, full.z), full, _riseTime);
        if (_holdTime > 0f) yield return new WaitForSeconds(_holdTime);

        // deja veneno donde estaba antes de hundirse
        if (_leavePoison && _poisonSource != null) _poisonSource.SpawnPoisonAt(pos);
        yield return Scale(tr, full, new Vector3(full.x, 0.01f, full.z), _sinkTime);

        tent.SetActive(false);
        _alive--;
    }

    private IEnumerator Scale(Transform tr, Vector3 from, Vector3 to, float time)
    {
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            k = 1f - (1f - k) * (1f - k);
            tr.localScale = Vector3.LerpUnclamped(from, to, k);
            yield return null;
        }
        tr.localScale = to;
    }

    private void Hit(Vector3 pos)
    {
        if (_player == null) return;
        Vector3 d = _player.position - pos;
        d.y = 0f;
        if (d.magnitude > _radius) return;

        var health = _player.GetComponentInParent<RT_PlayerHealth>();
        if (health != null) health.TakeDamage(_damage);

        var move = _player.GetComponentInParent<Movement>();
        if (move != null && _knockbackForce > 0f)
        {
            Vector3 dir = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
            move.ApplyKnockback(dir, _knockbackForce, _knockbackTime);
        }
    }

    // ---------- pools ----------

    private TowerWarningCircle GetWarning()
    {
        _warnings.RemoveAll(w => w == null);
        foreach (var w in _warnings) if (w.IsFree) return w;
        var root = new GameObject("TentacleWarning");
        var warn = root.AddComponent<TowerWarningCircle>();
        warn.BuildDefault(_warningColor, _warningFillColor);
        root.SetActive(false);
        _warnings.Add(warn);
        return warn;
    }

    private GameObject GetTentacle()
    {
        _tentacles.RemoveAll(t => t == null);
        foreach (var t in _tentacles) if (!t.activeSelf) return t;

        GameObject go;
        if (_tentaclePrefab != null)
        {
            go = Instantiate(_tentaclePrefab);
            _fullScale[go] = go.transform.localScale;
        }
        else
        {
            go = new GameObject("BossTentacle");
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.5f, 0f); // pivot en la base
            body.transform.localScale = new Vector3(1f, 0.5f, 1f);
            var rend = body.GetComponent<Renderer>();
            if (_tentacleMat == null)
            {
                _tentacleMat = new Material(rend.sharedMaterial);
                if (_tentacleMat.HasProperty("_BaseColor")) _tentacleMat.SetColor("_BaseColor", _tentacleColor);
                if (_tentacleMat.HasProperty("_Color")) _tentacleMat.SetColor("_Color", _tentacleColor);
            }
            rend.sharedMaterial = _tentacleMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _fullScale[go] = new Vector3(_radius * 0.6f, _height, _radius * 0.6f);
        }
        go.SetActive(false);
        _tentacles.Add(go);
        return go;
    }

    public void ResetAttack()
    {
        if (_routine != null) StopCoroutine(_routine);
        StopAllCoroutines();
        _routine = null;
        _alive = 0;
        IsAttacking = false;
        foreach (var t in _tentacles) if (t != null) t.SetActive(false);
        foreach (var w in _warnings) if (w != null) w.Hide();
    }

    private void OnDisable() => ResetAttack();

    private void OnDestroy()
    {
        foreach (var t in _tentacles) if (t != null) Destroy(t);
        foreach (var w in _warnings) if (w != null) Destroy(w.gameObject);
        if (_tentacleMat != null) Destroy(_tentacleMat);
    }
}
