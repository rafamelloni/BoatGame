using System.Collections;
using UnityEngine;

// Ataque del Final Boss: ARPÓN CON CADENA.
// 1) Marca una franja en el agua hacia donde estás (la línea queda fija: se esquiva moviéndose de costado).
// 2) Tira el arpón por esa línea. Si te toca: daño + te arrastra hacia el boss.
// 3) Si no te toca, llega al final y vuelve recogiendo la cadena.
public class BossHarpoon : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Transform _player;
    [Tooltip("De dónde sale el arpón (proa del barco). Vacío = centro del boss")]
    [SerializeField] private Transform _launchPoint;
    [Tooltip("El objeto que gira para apuntar (normalmente el root del boss)")]
    [SerializeField] private Transform _body;
    [SerializeField] private float _turnSpeed = 5f;
    [Tooltip("Corrección si el modelo no mira hacia su +Z")]
    [SerializeField] private float _modelYawOffset = 0f;

    [Header("Aviso")]
    [Tooltip("Segundos que tarda en llenarse la franja (tiempo para salir de la línea)")]
    [SerializeField, Min(0.1f)] private float _telegraphTime = 1f;
    [Tooltip("Durante este % del aviso la línea te sigue; después queda fija")]
    [SerializeField, Range(0f, 1f)] private float _trackPortion = 0.5f;
    [SerializeField, Min(0.2f)] private float _telegraphWidth = 2f;
    [SerializeField] private Color _telegraphColor = new Color(1f, 0.25f, 0.2f, 1f);

    [Header("Arpón")]
    [Tooltip("Largo máximo del tiro (metros)")]
    [SerializeField, Min(1f)] private float _range = 35f;
    [SerializeField, Min(1f)] private float _harpoonSpeed = 55f;
    [Tooltip("Qué tan cerca tiene que pasar para engancharte")]
    [SerializeField, Min(0.1f)] private float _hitRadius = 1.8f;
    [SerializeField, Min(1f)] private float _retractSpeed = 40f;
    [Tooltip("Prefab del arpón (apuntando a +Z). Vacío = uno simple generado")]
    [SerializeField] private GameObject _harpoonPrefab;

    [Header("Si te engancha")]
    [SerializeField, Min(0f)] private float _damage = 15f;
    [Tooltip("Velocidad a la que te arrastra (m/s)")]
    [SerializeField, Min(1f)] private float _pullSpeed = 25f;
    [Tooltip("Te suelta a esta distancia del boss")]
    [SerializeField, Min(0f)] private float _pullStopDistance = 8f;

    [Header("Cadena")]
    [SerializeField] private Color _chainColor = new Color(0.25f, 0.22f, 0.2f, 1f);
    [SerializeField, Min(0.02f)] private float _chainWidth = 0.25f;

    [Header("Debug")]
    [SerializeField] private KeyCode _debugKey = KeyCode.None;

    public bool IsAttacking { get; private set; }

    private Transform _harpoon;
    private LineRenderer _chain;
    private DashLineTelegraph _telegraph;
    private Material _chainMat;
    private Coroutine _routine;

    private void Awake()
    {
        if (_body == null) _body = transform;
    }

    private void Update()
    {
        if (_debugKey != KeyCode.None && Input.GetKeyDown(_debugKey)) Fire();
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
        EnsureVisuals();
        _routine = StartCoroutine(Routine());
    }

    private Vector3 LaunchPos => _launchPoint != null ? _launchPoint.position : _body.position + Vector3.up * 1.5f;

    private IEnumerator Routine()
    {
        IsAttacking = true;

        // ── 1. Aviso: la franja te sigue un rato y después queda fija ──
        Vector3 dir = FlatDir(_player.position - LaunchPos);
        _telegraph = DashLineTelegraph.Spawn(LaunchPos, LaunchPos + dir * _range, _telegraphTime, _telegraphWidth, _telegraphColor);

        float t = 0f;
        while (t < _telegraphTime)
        {
            if (t < _telegraphTime * _trackPortion)
                dir = FlatDir(_player.position - LaunchPos);
            Face(dir);
            if (_telegraph != null) _telegraph.UpdatePath(LaunchPos, LaunchPos + dir * _range);
            t += Time.deltaTime;
            yield return null;
        }
        if (_telegraph != null) { _telegraph.Fire(); _telegraph = null; }

        // ── 2. Tiro ──
        Vector3 start = LaunchPos;
        Vector3 pos = start;
        float traveled = 0f;
        bool hooked = false;
        _harpoon.gameObject.SetActive(true);
        _chain.enabled = true;
        _harpoon.rotation = Quaternion.LookRotation(dir);

        while (traveled < _range)
        {
            float step = _harpoonSpeed * Time.deltaTime;
            traveled += step;
            pos += dir * step;
            _harpoon.position = pos;
            DrawChain(pos);

            Vector3 toPlayer = _player.position - pos;
            toPlayer.y = 0f;
            if (toPlayer.magnitude <= _hitRadius) { hooked = true; break; }
            yield return null;
        }

        // ── 3a. Enganchado: daño y te arrastra ──
        if (hooked)
        {
            var health = _player.GetComponentInParent<RT_PlayerHealth>();
            if (health != null) health.TakeDamage(_damage);

            var move = _player.GetComponentInParent<Movement>();
            Vector3 toBoss = FlatDir(_body.position - _player.position);
            float dist = Vector3.Distance(Flat(_body.position), Flat(_player.position));
            float pullDist = Mathf.Max(0f, dist - _pullStopDistance);
            float pullTime = pullDist / _pullSpeed;
            if (move != null && pullTime > 0f) move.ApplyKnockback(toBoss, _pullSpeed, pullTime);

            float e = 0f;
            while (e < pullTime)
            {
                Vector3 hp = _player.position + Vector3.up * 0.5f;
                _harpoon.position = hp;
                DrawChain(hp);
                e += Time.deltaTime;
                yield return null;
            }
            pos = _harpoon.position;
        }

        // ── 3b. Recoge la cadena ──
        while (true)
        {
            Vector3 target = LaunchPos;
            pos = Vector3.MoveTowards(pos, target, _retractSpeed * Time.deltaTime);
            _harpoon.position = pos;
            DrawChain(pos);
            if ((pos - target).sqrMagnitude < 0.25f) break;
            yield return null;
        }

        HideVisuals();
        IsAttacking = false;
        _routine = null;
    }

    private void Face(Vector3 dir)
    {
        if (_body == null || dir.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, _modelYawOffset, 0f);
        _body.rotation = Quaternion.Slerp(_body.rotation, target, _turnSpeed * Time.deltaTime);
    }

    private void DrawChain(Vector3 end)
    {
        _chain.SetPosition(0, LaunchPos);
        _chain.SetPosition(1, end);
    }

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    private Vector3 FlatDir(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : _body.forward;
    }

    // ---------- visuales ----------

    private void EnsureVisuals()
    {
        if (_harpoon == null)
        {
            if (_harpoonPrefab != null) _harpoon = Instantiate(_harpoonPrefab).transform;
            else
            {
                var root = new GameObject("BossHarpoon").transform;
                var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(shaft.GetComponent<Collider>());
                shaft.transform.SetParent(root, false);
                shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                shaft.transform.localScale = new Vector3(0.25f, 1.2f, 0.25f);
                var tip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(tip.GetComponent<Collider>());
                tip.transform.SetParent(root, false);
                tip.transform.localPosition = new Vector3(0f, 0f, 1.3f);
                tip.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                tip.transform.localScale = new Vector3(0.6f, 0.15f, 0.6f);
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _harpoon = root;
            }
            _harpoon.gameObject.SetActive(false);
        }

        if (_chain == null)
        {
            var go = new GameObject("BossHarpoonChain");
            _chain = go.AddComponent<LineRenderer>();
            var sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            _chainMat = new Material(sh);
            _chain.sharedMaterial = _chainMat;
            _chain.positionCount = 2;
            _chain.widthMultiplier = _chainWidth;
            _chain.startColor = _chainColor;
            _chain.endColor = _chainColor;
            _chain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _chain.receiveShadows = false;
            _chain.enabled = false;
        }
    }

    private void HideVisuals()
    {
        if (_harpoon != null) _harpoon.gameObject.SetActive(false);
        if (_chain != null) _chain.enabled = false;
        if (_telegraph != null) { _telegraph.Cancel(); _telegraph = null; }
    }

    public void ResetAttack()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        HideVisuals();
        IsAttacking = false;
    }

    private void OnDisable() => ResetAttack();

    private void OnDestroy()
    {
        if (_harpoon != null) Destroy(_harpoon.gameObject);
        if (_chain != null) Destroy(_chain.gameObject);
        if (_chainMat != null) Destroy(_chainMat);
    }
}
