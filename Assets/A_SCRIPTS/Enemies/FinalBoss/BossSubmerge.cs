using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Ataque del Final Boss: SE HUNDE Y EMERGE DEBAJO TUYO.
// 1) Se hunde (no se le puede pegar mientras está abajo).
// 2) Viaja por debajo del agua hacia vos: se ve la estela de burbujas/ondas avanzando.
// 3) Aparece un círculo rojo grande donde va a salir + un anillo de avisos de tentáculos alrededor.
// 4) Sale con todo: si estás en el círculo te daña y te tira para afuera, y al mismo tiempo salen todos los tentáculos.
public class BossSubmerge : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Transform _player;
    [Tooltip("El objeto que se hunde y sale (normalmente el root del boss)")]
    [SerializeField] private Transform _body;
    [Tooltip("Para los tentáculos que salen con él. Vacío = lo busca en el boss")]
    [SerializeField] private BossTentacles _tentacles;

    [Header("Hundirse")]
    [SerializeField, Min(1f)] private float _depth = 14f;
    [SerializeField, Min(0.1f)] private float _sinkTime = 1.2f;
    [Tooltip("Apaga los colliders del boss mientras está abajo (no se le puede pegar)")]
    [SerializeField] private bool _invulnerableWhileUnder = true;

    [Header("Viaje por abajo")]
    [Tooltip("Segundos que tarda en llegar abajo tuyo (se ve la estela avanzando)")]
    [SerializeField, Min(0.1f)] private float _travelTime = 1.6f;
    [Tooltip("Cada cuánto deja una onda en el agua mientras viaja")]
    [SerializeField, Min(0.05f)] private float _rippleInterval = 0.12f;
    [SerializeField] private float _rippleSize = 2.5f;
    [Tooltip("Burbujas/espuma que siguen al boss mientras viaja (opcional)")]
    [SerializeField] private GameObject _travelVfxPrefab;

    [Header("Aviso de salida")]
    [Tooltip("Segundos del aviso (tiempo para salir del círculo). Los tentáculos usan el mismo")]
    [SerializeField, Min(0.3f)] private float _warnTime = 1.4f;
    [Tooltip("Cuánto se adelanta a hacia dónde vas al elegir el punto de salida")]
    [SerializeField, Range(0f, 1.5f)] private float _lead = 0.5f;
    [Tooltip("Durante este % del aviso el círculo te sigue; después queda fijo")]
    [SerializeField, Range(0f, 1f)] private float _trackPortion = 0.35f;
    [SerializeField] private Color _warningColor = new Color(1f, 0.25f, 0.2f, 1f);
    [SerializeField] private Color _warningFillColor = new Color(1f, 0.3f, 0.2f, 0.45f);

    [Header("Salida")]
    [Tooltip("Radio del golpe al salir (y del círculo rojo)")]
    [SerializeField, Min(1f)] private float _emergeRadius = 7f;
    [SerializeField, Min(0.05f)] private float _riseTime = 0.35f;
    [SerializeField, Min(0f)] private float _damage = 30f;
    [SerializeField, Min(0f)] private float _knockbackForce = 26f;
    [SerializeField, Min(0f)] private float _knockbackTime = 0.4f;
    [SerializeField] private float _shake = 0.7f;
    [Tooltip("Partícula grande al salir (ParticlePool). Opcional")]
    [SerializeField] private GameObject _emergeVfx;
    [Tooltip("Pausa después de salir antes de volver a pelear")]
    [SerializeField, Min(0f)] private float _recover = 1f;

    [Header("Tentáculos al salir")]
    [SerializeField] private bool _withTentacles = true;
    [SerializeField, Min(1)] private int _tentacleCount = 6;
    [Tooltip("Distancia de los tentáculos al punto de salida")]
    [SerializeField, Min(1f)] private float _tentacleRingRadius = 11f;
    [Tooltip("Además, un tentáculo justo donde estás (para que no te quedes quieto afuera del círculo)")]
    [SerializeField] private bool _tentacleOnPlayer = true;

    [Header("Debug")]
    [SerializeField] private KeyCode _debugKey = KeyCode.None;

    public bool IsAttacking { get; private set; }

    private TowerWarningCircle _warning;
    private GameObject _travelVfx;
    private Rigidbody _playerRb;
    private Coroutine _routine;
    private followPlayer _cam;
    private readonly List<Collider> _disabledColliders = new();
    private Vector3 _surfacePos; // para restaurar si se corta a mitad
    private bool _under;
    private int _tentacleOverride = -1; // -1 = usa Tentacle Count del Inspector

    private void Awake()
    {
        if (_body == null) _body = transform;
        if (_tentacles == null) _tentacles = GetComponentInChildren<BossTentacles>();
        if (_tentacles == null) _tentacles = GetComponentInParent<BossTentacles>();
    }

    private void Update()
    {
        if (_debugKey != KeyCode.None && Input.GetKeyDown(_debugKey)) Fire();
    }

    // con cantidad de tentáculos (el controller pasa la de la fase actual)
    public void Fire(int tentacleCount)
    {
        _tentacleOverride = tentacleCount;
        Fire();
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
        if (_playerRb == null) _playerRb = _player.GetComponentInParent<Rigidbody>();
        EnsureVisuals();
        _routine = StartCoroutine(Routine());
    }

    private IEnumerator Routine()
    {
        IsAttacking = true;
        float surfaceY = _body.position.y;
        _surfacePos = _body.position;
        float waterY = _player.position.y;

        // ── 1. se hunde ──
        Splash(_body.position, waterY, 4f);
        Shake(_shake * 0.4f, 0.4f);
        yield return MoveY(surfaceY, surfaceY - _depth, _sinkTime, true);
        SetInvulnerable(true);

        // ── 2. viaja por abajo hacia vos ──
        Vector3 from = _body.position;
        Vector3 target = Predict(waterY);
        if (_travelVfx != null) { _travelVfx.transform.position = Flat(from, waterY); _travelVfx.SetActive(true); }
        float t = 0f, nextRipple = 0f;
        while (t < _travelTime)
        {
            t += Time.deltaTime;
            target = Predict(waterY); // te sigue mientras viaja
            float k = Mathf.SmoothStep(0f, 1f, t / _travelTime);
            Vector3 p = Vector3.Lerp(from, new Vector3(target.x, from.y, target.z), k);
            _body.position = p;
            if (_travelVfx != null) _travelVfx.transform.position = Flat(p, waterY);
            if (t >= nextRipple)
            {
                nextRipple = t + _rippleInterval;
                WaterImpacts.Spawn(Flat(p, waterY), _rippleSize);
            }
            yield return null;
        }

        // ── 3. aviso: círculo rojo + anillo de tentáculos ──
        target = Predict(waterY);
        _warning.Show(target, _emergeRadius);
        bool tentaclesLaunched = false;
        t = 0f;
        while (t < _warnTime)
        {
            t += Time.deltaTime;

            // el círculo te sigue al principio y después queda fijo
            if (t < _warnTime * _trackPortion)
            {
                target = Predict(waterY);
                _warning.transform.position = new Vector3(target.x, _warning.transform.position.y, target.z);
            }
            else if (!tentaclesLaunched)
            {
                // cuando el círculo queda fijo, arrancan los avisos de tentáculos (salen todos junto con el boss)
                tentaclesLaunched = true;
                LaunchTentacles(target, _warnTime - t);
            }

            Vector3 bp = _body.position;
            _body.position = new Vector3(target.x, bp.y, target.z);
            if (_travelVfx != null) _travelVfx.transform.position = target;
            _warning.SetProgress(t / _warnTime);
            yield return null;
        }
        if (!tentaclesLaunched) LaunchTentacles(target, 0.05f);
        _warning.PlayImpact();
        if (_travelVfx != null) _travelVfx.SetActive(false);

        // ── 4. sale con todo ──
        SetInvulnerable(false);
        _body.position = new Vector3(target.x, surfaceY - _depth, target.z);
        Splash(target, waterY, 5f);
        if (_emergeVfx != null && ParticlePool.Instance != null) ParticlePool.Instance.GetParticle(_emergeVfx, target);
        Shake(_shake, 0.6f);
        HitPlayer(target);

        yield return MoveY(surfaceY - _depth, surfaceY, _riseTime, false);

        // olas alrededor
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI * 2f / 6f;
            WaterImpacts.Spawn(target + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * _emergeRadius * 0.8f, 2.5f);
        }

        if (_recover > 0f) yield return new WaitForSeconds(_recover);
        _under = false;
        IsAttacking = false;
        _routine = null;
    }

    private void LaunchTentacles(Vector3 center, float warnTime)
    {
        if (!_withTentacles || _tentacles == null) return;
        var positions = new List<Vector3>();
        float offset = Random.Range(0f, 360f);
        int count = _tentacleOverride > 0 ? _tentacleOverride : _tentacleCount;
        _tentacleOverride = -1;
        for (int i = 0; i < count; i++)
        {
            float a = (offset + i * 360f / count) * Mathf.Deg2Rad;
            positions.Add(center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * _tentacleRingRadius);
        }

        // uno donde estás, si estás afuera del círculo del boss
        if (_tentacleOnPlayer && _player != null)
        {
            Vector3 pp = _player.position;
            Vector3 d = pp - center;
            d.y = 0f;
            if (d.magnitude > _emergeRadius + 1f) positions.Add(pp);
        }

        _tentacles.FireAt(positions, Mathf.Max(0.3f, warnTime));
    }

    private void HitPlayer(Vector3 center)
    {
        Vector3 d = _player.position - center;
        d.y = 0f;
        if (d.magnitude > _emergeRadius) return;

        var health = _player.GetComponentInParent<RT_PlayerHealth>();
        if (health != null) health.TakeDamage(_damage);

        var move = _player.GetComponentInParent<Movement>();
        if (move != null && _knockbackForce > 0f)
        {
            Vector3 dir = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward;
            move.ApplyKnockback(dir, _knockbackForce, _knockbackTime);
        }
    }

    private Vector3 Predict(float waterY)
    {
        Vector3 p = _player.position;
        if (_playerRb != null && _lead > 0f)
        {
            Vector3 v = _playerRb.linearVelocity;
            v.y = 0f;
            p += v * (_warnTime * _lead);
        }
        p.y = waterY;
        return p;
    }

    private IEnumerator MoveY(float from, float to, float time, bool easeIn)
    {
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            k = easeIn ? k * k : 1f - (1f - k) * (1f - k);
            Vector3 p = _body.position;
            p.y = Mathf.Lerp(from, to, k);
            _body.position = p;
            yield return null;
        }
        Vector3 e = _body.position;
        e.y = to;
        _body.position = e;
    }

    private void SetInvulnerable(bool on)
    {
        _under = on;
        if (!_invulnerableWhileUnder) return;
        if (on)
        {
            _disabledColliders.Clear();
            foreach (var c in _body.GetComponentsInChildren<Collider>())
                if (c.enabled) { c.enabled = false; _disabledColliders.Add(c); }
        }
        else
        {
            foreach (var c in _disabledColliders) if (c != null) c.enabled = true;
            _disabledColliders.Clear();
        }
    }

    private static Vector3 Flat(Vector3 p, float y) => new Vector3(p.x, y, p.z);

    private void Splash(Vector3 p, float waterY, float size) => WaterImpacts.Spawn(Flat(p, waterY), size);

    private void Shake(float strength, float duration)
    {
        if (strength <= 0f) return;
        if (_cam == null) _cam = FindFirstObjectByType<followPlayer>();
        if (_cam != null) _cam.ApplyShake(strength, duration);
    }

    private void EnsureVisuals()
    {
        if (_warning == null)
        {
            var go = new GameObject("SubmergeWarning");
            _warning = go.AddComponent<TowerWarningCircle>();
            _warning.BuildDefault(_warningColor, _warningFillColor);
            go.SetActive(false);
        }
        if (_travelVfx == null && _travelVfxPrefab != null)
        {
            _travelVfx = Instantiate(_travelVfxPrefab);
            _travelVfx.SetActive(false);
        }
    }

    // Si se corta a mitad (muerte, reset): lo deja arriba y con los colliders prendidos
    public void ResetAttack()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        if (_under && _body != null)
        {
            Vector3 p = _body.position;
            p.y = _surfacePos.y;
            _body.position = p;
        }
        SetInvulnerable(false);
        if (_warning != null) _warning.Hide();
        if (_travelVfx != null) _travelVfx.SetActive(false);
        IsAttacking = false;
    }

    private void OnDisable() => ResetAttack();

    private void OnDestroy()
    {
        if (_warning != null) Destroy(_warning.gameObject);
        if (_travelVfx != null) Destroy(_travelVfx);
    }
}
