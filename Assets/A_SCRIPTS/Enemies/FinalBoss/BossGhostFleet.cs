using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Ataques del Final Boss: FLOTA FANTASMA.
//  - Andanada: emergen barcos fantasma alrededor tuyo, se ponen de costado y te tiran una andanada de cañón.
//  - Bombardeo: caen balas del cielo en una línea que te cruza, una tras otra (como un bombardeo en alfombra),
//    cada una con su aviso en el agua.
public class BossGhostFleet : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Transform _player;

    [Header("Andanada: barcos")]
    [Tooltip("Modelo del barco fantasma (mirando a +Z). Vacío = uno simple generado")]
    [SerializeField] private GameObject _ghostShipPrefab;
    [Tooltip("Corrección si el modelo no mira hacia su +Z")]
    [SerializeField] private float _shipYawOffset = 0f;
    [SerializeField, Min(1)] private int _shipCount = 2;
    [Tooltip("Distancia de los barcos al player")]
    [SerializeField, Min(5f)] private float _shipDistance = 20f;
    [Tooltip("Cuánto están bajo el agua antes de emerger")]
    [SerializeField, Min(0f)] private float _emergeDepth = 6f;
    [SerializeField, Min(0.1f)] private float _emergeTime = 1f;
    [SerializeField, Min(0.1f)] private float _sinkTime = 1f;
    [Tooltip("Altura del barco sobre el agua una vez emergido")]
    [SerializeField] private float _shipHeight = 0f;

    [Header("Andanada: disparo")]
    [SerializeField, Min(1)] private int _shotsPerShip = 4;
    [Tooltip("Largo del costado por donde salen las balas (metros)")]
    [SerializeField, Min(0f)] private float _broadsideLength = 6f;
    [SerializeField, Min(0f)] private float _timeBetweenShots = 0.12f;
    [Tooltip("Pausa entre que emerge y dispara")]
    [SerializeField, Min(0f)] private float _aimTime = 0.6f;
    [SerializeField, Min(0f)] private float _shotSpread = 5f;
    [SerializeField, Min(1f)] private float _shotSpeed = 26f;
    [SerializeField, Range(0.02f, 0.5f)] private float _shotArc = 0.1f;
    [SerializeField, Min(0.1f)] private float _shotMinFlight = 0.7f;

    [Header("Bombardeo")]
    [SerializeField, Min(1)] private int _bombCount = 10;
    [Tooltip("Distancia entre bomba y bomba")]
    [SerializeField, Min(0.5f)] private float _bombSpacing = 3.5f;
    [Tooltip("Tiempo entre que cae una y la siguiente")]
    [SerializeField, Min(0f)] private float _bombInterval = 0.15f;
    [Tooltip("Segundos de aviso de cada bomba (tiempo de caída)")]
    [SerializeField, Min(0.2f)] private float _bombFallTime = 1.2f;
    [Tooltip("Altura desde la que caen")]
    [SerializeField, Min(1f)] private float _bombHeight = 30f;
    [Tooltip("Cantidad de líneas por bombardeo (se cruzan)")]
    [SerializeField, Min(1)] private int _bombLines = 2;

    [Header("Impacto (las dos)")]
    [SerializeField, Min(0f)] private float _damage = 15f;
    [SerializeField, Min(0.2f)] private float _blastRadius = 2.3f;
    [SerializeField] private GameObject _landingVfx;
    [SerializeField] private float _splashSize = 1.4f;
    [SerializeField] private GameObject _muzzleVfx;

    [Header("Visual")]
    [SerializeField, Min(0.05f)] private float _shellSize = 0.8f;
    [SerializeField] private Color _shellColor = new Color(0.3f, 0.35f, 0.4f);
    [SerializeField] private Color _ghostColor = new Color(0.55f, 0.9f, 1f);
    [SerializeField] private Color _warningColor = new Color(0.5f, 0.85f, 1f, 1f);
    [SerializeField] private Color _warningFillColor = new Color(0.4f, 0.8f, 1f, 0.45f);
    [SerializeField] private Color _trailColor = new Color(0.6f, 0.95f, 1f, 0.8f);

    [Header("Debug")]
    [SerializeField] private KeyCode _debugBroadsideKey = KeyCode.None;
    [SerializeField] private KeyCode _debugBombardKey = KeyCode.None;

    public bool IsAttacking { get; private set; }

    private readonly List<TowerShell> _shells = new();
    private readonly List<TowerWarningCircle> _warnings = new();
    private readonly List<GameObject> _ships = new();
    private Material _shellMat, _trailMat, _shipMat;
    private Rigidbody _playerRb;
    private Coroutine _routine;

    private void Update()
    {
        if (_debugBroadsideKey != KeyCode.None && Input.GetKeyDown(_debugBroadsideKey)) FireBroadside();
        if (_debugBombardKey != KeyCode.None && Input.GetKeyDown(_debugBombardKey)) FireBombardment();
    }

    private bool Prepare()
    {
        if (IsAttacking) return false;
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return false;
            _player = p.transform;
        }
        if (_playerRb == null) _playerRb = _player.GetComponentInParent<Rigidbody>();
        return true;
    }

    public void FireBroadside()
    {
        if (!Prepare()) return;
        _routine = StartCoroutine(BroadsideRoutine());
    }

    public void FireBombardment()
    {
        if (!Prepare()) return;
        _routine = StartCoroutine(BombardRoutine());
    }

    // ---------- andanada ----------

    private IEnumerator BroadsideRoutine()
    {
        IsAttacking = true;
        float waterY = _player.position.y;
        var ships = new List<Transform>();
        float baseAngle = Random.Range(0f, 360f);

        // posiciones repartidas alrededor del player
        for (int i = 0; i < _shipCount; i++)
        {
            float ang = baseAngle + 360f * i / _shipCount;
            Vector3 pos = _player.position + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * _shipDistance;
            pos.y = waterY + _shipHeight - _emergeDepth;
            var ship = GetShip().transform;
            ship.position = pos;
            ship.rotation = BroadsideRotation(pos);
            ship.gameObject.SetActive(true);
            ships.Add(ship);
            WaterImpacts.Spawn(new Vector3(pos.x, waterY, pos.z), 3f);
        }

        // emergen
        yield return MoveShips(ships, waterY + _shipHeight - _emergeDepth, waterY + _shipHeight, _emergeTime, true);

        // apuntan (se van acomodando de costado)
        float t = 0f;
        while (t < _aimTime)
        {
            t += Time.deltaTime;
            foreach (var s in ships)
                s.rotation = Quaternion.Slerp(s.rotation, BroadsideRotation(s.position), 6f * Time.deltaTime);
            yield return null;
        }

        // disparan todos a la vez, bala por bala a lo largo del costado
        for (int shot = 0; shot < _shotsPerShip; shot++)
        {
            foreach (var s in ships)
            {
                if (_player == null) break;
                float along = _shotsPerShip > 1 ? Mathf.Lerp(-0.5f, 0.5f, shot / (float)(_shotsPerShip - 1)) : 0f;
                Vector3 shipForward = s.rotation * Quaternion.Euler(0f, -_shipYawOffset, 0f) * Vector3.forward;
                Vector3 from = s.position + shipForward * (along * _broadsideLength) + Vector3.up * 1.5f;
                Vector3 target = PredictPlayer(from, _shotSpeed, _shotMinFlight);
                Vector2 r = Random.insideUnitCircle * _shotSpread;
                target += new Vector3(r.x, 0f, r.y);
                LaunchShell(from, target, _shotSpeed, _shotMinFlight, _shotArc, true);
            }
            if (_timeBetweenShots > 0f) yield return new WaitForSeconds(_timeBetweenShots);
        }

        yield return new WaitForSeconds(0.6f);

        // se hunden
        yield return MoveShips(ships, waterY + _shipHeight, waterY + _shipHeight - _emergeDepth, _sinkTime, false);
        foreach (var s in ships) s.gameObject.SetActive(false);

        IsAttacking = false;
        _routine = null;
    }

    // costado derecho del barco mirando al player
    private Quaternion BroadsideRotation(Vector3 shipPos)
    {
        Vector3 d = _player.position - shipPos;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0001f) d = Vector3.forward;
        Vector3 forward = Quaternion.Euler(0f, -90f, 0f) * d.normalized;
        return Quaternion.LookRotation(forward) * Quaternion.Euler(0f, _shipYawOffset, 0f);
    }

    private IEnumerator MoveShips(List<Transform> ships, float fromY, float toY, float time, bool tiltIn)
    {
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            float e = tiltIn ? 1f - (1f - k) * (1f - k) : k * k;
            foreach (var s in ships)
            {
                Vector3 p = s.position;
                p.y = Mathf.Lerp(fromY, toY, e);
                s.position = p;
            }
            yield return null;
        }
    }

    // ---------- bombardeo ----------

    private IEnumerator BombardRoutine()
    {
        IsAttacking = true;
        float lineAngle = Random.Range(0f, 180f);

        for (int line = 0; line < _bombLines; line++)
        {
            // cada línea cruza el lugar donde vas a estar, con otro ángulo
            Vector3 center = PredictPlayer(_player.position + Vector3.up * _bombHeight, 9999f, _bombFallTime);
            Vector3 dir = Quaternion.Euler(0f, lineAngle + line * (180f / _bombLines), 0f) * Vector3.forward;
            float start = -(_bombCount - 1) * 0.5f * _bombSpacing;

            for (int i = 0; i < _bombCount; i++)
            {
                if (_player == null) break;
                Vector3 target = center + dir * (start + i * _bombSpacing);
                target.y = _player.position.y;
                Vector3 from = target + Vector3.up * _bombHeight + dir * 2f;
                var shell = GetShell();
                shell.Launch(from, target, _bombFallTime, 0f, _damage, _blastRadius, _shellSize,
                             _player, GetWarning(), _landingVfx, _splashSize);
                if (_bombInterval > 0f) yield return new WaitForSeconds(_bombInterval);
            }
            yield return new WaitForSeconds(0.4f);
        }

        // espera a que caigan las últimas
        yield return new WaitForSeconds(_bombFallTime);
        IsAttacking = false;
        _routine = null;
    }

    // ---------- disparo ----------

    private Vector3 PredictPlayer(Vector3 from, float speed, float minFlight)
    {
        Vector3 target = _player.position;
        if (_playerRb != null)
        {
            Vector3 flat = target - from;
            flat.y = 0f;
            float flight = Mathf.Max(minFlight, flat.magnitude / speed);
            Vector3 v = _playerRb.linearVelocity;
            v.y = 0f;
            target += v * flight * 0.7f;
        }
        target.y = _player.position.y;
        return target;
    }

    private void LaunchShell(Vector3 from, Vector3 target, float speed, float minFlight, float arcFactor, bool muzzle)
    {
        target.y = _player.position.y;
        Vector3 flat = target - from;
        flat.y = 0f;
        float flight = Mathf.Max(minFlight, flat.magnitude / speed);
        float arc = Mathf.Max(0.6f, flat.magnitude * arcFactor);
        GetShell().Launch(from, target, flight, arc, _damage, _blastRadius, _shellSize,
                          _player, GetWarning(), _landingVfx, _splashSize);
        if (muzzle && _muzzleVfx != null && ParticlePool.Instance != null)
            ParticlePool.Instance.GetParticle(_muzzleVfx, from);
    }

    // ---------- pools ----------

    private GameObject GetShip()
    {
        _ships.RemoveAll(s => s == null);
        foreach (var s in _ships) if (!s.activeSelf) return s;

        GameObject go;
        if (_ghostShipPrefab != null) go = Instantiate(_ghostShipPrefab);
        else
        {
            go = new GameObject("GhostShip");
            if (_shipMat == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _shipMat = new Material(tmp.GetComponent<Renderer>().sharedMaterial);
                Destroy(tmp);
                if (_shipMat.HasProperty("_BaseColor")) _shipMat.SetColor("_BaseColor", _ghostColor);
                if (_shipMat.HasProperty("_Color")) _shipMat.SetColor("_Color", _ghostColor);
            }
            AddPart(go.transform, PrimitiveType.Cube, new Vector3(0f, 0.6f, 0f), new Vector3(3f, 1.2f, 8f));   // casco
            AddPart(go.transform, PrimitiveType.Cylinder, new Vector3(0f, 3.5f, 0f), new Vector3(0.3f, 3f, 0.3f)); // mástil
            AddPart(go.transform, PrimitiveType.Cube, new Vector3(0f, 4f, 0.2f), new Vector3(3.5f, 2.5f, 0.1f)); // vela
        }
        go.SetActive(false);
        _ships.Add(go);
        return go;
    }

    private void AddPart(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale)
    {
        var p = GameObject.CreatePrimitive(type);
        Destroy(p.GetComponent<Collider>());
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        p.transform.localScale = scale;
        var r = p.GetComponent<Renderer>();
        r.sharedMaterial = _shipMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private TowerShell GetShell()
    {
        _shells.RemoveAll(s => s == null);
        foreach (var s in _shells) if (s.IsFree) return s;

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "GhostFleetShell";
        var rend = go.GetComponent<Renderer>();
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (_shellMat == null)
        {
            _shellMat = new Material(rend.sharedMaterial);
            if (_shellMat.HasProperty("_BaseColor")) _shellMat.SetColor("_BaseColor", _shellColor);
            if (_shellMat.HasProperty("_Color")) _shellMat.SetColor("_Color", _shellColor);
        }
        rend.sharedMaterial = _shellMat;

        // estela (antes que TowerShell, que la busca en su Awake)
        var trail = go.AddComponent<TrailRenderer>();
        if (_trailMat == null)
        {
            var sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            _trailMat = new Material(sh);
        }
        trail.sharedMaterial = _trailMat;
        trail.time = 0.35f;
        trail.minVertexDistance = 0.1f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 0f));
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(_trailColor, 0f), new GradientColorKey(new Color(0.35f, 0.4f, 0.45f), 1f) },
                  new[] { new GradientAlphaKey(_trailColor.a, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.emitting = false;

        var shell = go.AddComponent<TowerShell>();
        go.SetActive(false);
        _shells.Add(shell);
        return shell;
    }

    private TowerWarningCircle GetWarning()
    {
        _warnings.RemoveAll(w => w == null);
        foreach (var w in _warnings) if (w.IsFree) return w;
        var root = new GameObject("GhostFleetWarning");
        var warn = root.AddComponent<TowerWarningCircle>();
        warn.BuildDefault(_warningColor, _warningFillColor);
        root.SetActive(false);
        _warnings.Add(warn);
        return warn;
    }

    public void ResetAttack()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        IsAttacking = false;
        foreach (var s in _ships) if (s != null) s.SetActive(false);
        foreach (var s in _shells) if (s != null && !s.IsFree) s.Despawn();
        foreach (var w in _warnings) if (w != null) w.Hide();
    }

    private void OnDisable() => ResetAttack();

    private void OnDestroy()
    {
        foreach (var s in _ships) if (s != null) Destroy(s);
        foreach (var s in _shells) if (s != null) Destroy(s.gameObject);
        foreach (var w in _warnings) if (w != null) Destroy(w.gameObject);
        if (_shellMat != null) Destroy(_shellMat);
        if (_trailMat != null) Destroy(_trailMat);
        if (_shipMat != null) Destroy(_shipMat);
    }
}
