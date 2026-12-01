using System.Collections;
using UnityEngine;

// Ataque del Final Boss: TENTÁCULO GIGANTE QUE BARRE.
// Marca en el agua un abanico (el área que va a barrer). Cuando se llena, sale un tentáculo enorme
// desde un costado y barre el abanico de punta a punta. Si te agarra: daño + te tira para el costado.
// Se esquiva saliendo del abanico (alejándote del pivote o yéndote por detrás del barrido).
public class BossTentacleSweep : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Transform _player;

    [Header("Forma del barrido")]
    [Tooltip("Distancia del pivote (de donde sale el tentáculo) al player")]
    [SerializeField, Min(2f)] private float _pivotDistance = 14f;
    [Tooltip("Cuánto se pasa el tentáculo más allá del player")]
    [SerializeField, Min(0f)] private float _reachBeyond = 8f;
    [Tooltip("Ángulo total que barre (grados)")]
    [SerializeField, Range(20f, 220f)] private float _arc = 110f;
    [Tooltip("Grosor del tentáculo (y margen para pegarte)")]
    [SerializeField, Min(0.3f)] private float _thickness = 2.2f;

    [Header("Tiempos")]
    [Tooltip("Segundos que tarda en llenarse el aviso")]
    [SerializeField, Min(0.2f)] private float _warnTime = 1.4f;
    [SerializeField, Min(0.05f)] private float _riseTime = 0.35f;
    [Tooltip("Segundos que tarda en barrer el abanico entero")]
    [SerializeField, Min(0.1f)] private float _sweepTime = 0.9f;
    [SerializeField, Min(0.05f)] private float _sinkTime = 0.5f;

    [Header("Golpe")]
    [SerializeField, Min(0f)] private float _damage = 25f;
    [SerializeField, Min(0f)] private float _knockbackForce = 22f;
    [SerializeField, Min(0f)] private float _knockbackTime = 0.35f;
    [SerializeField] private float _shakeStrength = 0.5f;

    [Header("Visual")]
    [Tooltip("Prefab del tentáculo acostado: pivot en la base, largo hacia +Z, mide 1 de largo (se estira). Vacío = generado")]
    [SerializeField] private GameObject _tentaclePrefab;
    [SerializeField] private Color _tentacleColor = new Color(0.35f, 0.15f, 0.4f);
    [SerializeField] private Color _warningColor = new Color(0.8f, 0.3f, 1f, 0.45f);

    [Header("Debug")]
    [SerializeField] private KeyCode _debugKey = KeyCode.None;

    public bool IsAttacking { get; private set; }

    private Transform _root;      // gira en Y alrededor del pivote
    private Transform _visual;
    private Material _tentacleMat, _fanMat;
    private MeshFilter _fanFilter;
    private MeshRenderer _fanRenderer;
    private Mesh _fanMesh;
    private MaterialPropertyBlock _mpb;
    private Coroutine _routine;
    private followPlayer _cam;
    private static readonly int ColorID = Shader.PropertyToID("_Color");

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

    private IEnumerator Routine()
    {
        IsAttacking = true;
        float waterY = _player.position.y;
        float length = _pivotDistance + _reachBeyond;

        // pivote a un costado del player (dirección random)
        float side = Random.Range(0f, 360f);
        Vector3 pivot = _player.position + Quaternion.Euler(0f, side, 0f) * Vector3.forward * _pivotDistance;
        pivot.y = waterY;

        Vector3 toPlayer = _player.position - pivot;
        toPlayer.y = 0f;
        float centerYaw = Quaternion.LookRotation(toPlayer.normalized).eulerAngles.y;
        float dirSign = Random.value < 0.5f ? 1f : -1f;
        float startYaw = centerYaw - dirSign * _arc * 0.5f;
        float endYaw = centerYaw + dirSign * _arc * 0.5f;

        // ── 1. aviso: abanico que se va llenando ──
        BuildFan(length, _arc);
        _fanRenderer.transform.SetPositionAndRotation(pivot + Vector3.up * 0.15f, Quaternion.Euler(0f, centerYaw, 0f));
        _fanRenderer.gameObject.SetActive(true);
        float t = 0f;
        while (t < _warnTime)
        {
            t += Time.deltaTime;
            float k = t / _warnTime;
            Color c = _warningColor;
            c.a = _warningColor.a * Mathf.Lerp(0.25f, 1f, k) * (0.85f + 0.15f * Mathf.Sin(t * 20f));
            _mpb.SetColor(ColorID, c);
            _fanRenderer.SetPropertyBlock(_mpb);
            yield return null;
        }

        // ── 2. sale el tentáculo ──
        _root.position = pivot;
        _root.rotation = Quaternion.Euler(0f, startYaw, 0f);
        _visual.localScale = new Vector3(_thickness, _thickness, length);
        _root.gameObject.SetActive(true);
        WaterImpacts.Spawn(pivot, 2.5f);
        Shake(_shakeStrength * 0.6f, 0.3f);

        yield return MoveY(_root, waterY - _thickness * 2f, waterY, _riseTime);

        // ── 3. barre ──
        bool hit = false;
        float prevYaw = startYaw;
        t = 0f;
        while (t < _sweepTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / _sweepTime);
            k = k * k * (3f - 2f * k); // arranca y frena suave
            float yaw = Mathf.LerpAngle(startYaw, endYaw, k);
            _root.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (!hit && CheckHit(pivot, length, prevYaw, yaw))
            {
                hit = true;
                ApplyHit(pivot, yaw, dirSign);
            }
            prevYaw = yaw;
            yield return null;
        }
        _fanRenderer.gameObject.SetActive(false);

        // ── 4. se hunde ──
        yield return MoveY(_root, waterY, waterY - _thickness * 2f, _sinkTime);
        _root.gameObject.SetActive(false);

        IsAttacking = false;
        _routine = null;
    }

    // ¿el tentáculo pasó por encima del player entre el frame anterior y este?
    private bool CheckHit(Vector3 pivot, float length, float prevYaw, float yaw)
    {
        Vector3 d = _player.position - pivot;
        d.y = 0f;
        float dist = d.magnitude;
        if (dist > length + _thickness * 0.5f) return false;

        float playerYaw = Quaternion.LookRotation(d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward).eulerAngles.y;
        // margen angular por el grosor del tentáculo a esa distancia
        float margin = Mathf.Rad2Deg * Mathf.Atan2(_thickness * 0.5f, Mathf.Max(dist, 0.5f));
        float a = Mathf.DeltaAngle(prevYaw, playerYaw);
        float b = Mathf.DeltaAngle(yaw, playerYaw);
        // el player quedó entre las dos posiciones (cambió de lado) o está pegado al tentáculo
        return (Mathf.Sign(a) != Mathf.Sign(b) && Mathf.Abs(a) < 90f) || Mathf.Abs(b) <= margin;
    }

    private void ApplyHit(Vector3 pivot, float yaw, float dirSign)
    {
        var health = _player.GetComponentInParent<RT_PlayerHealth>();
        if (health != null) health.TakeDamage(_damage);

        var move = _player.GetComponentInParent<Movement>();
        if (move != null && _knockbackForce > 0f)
        {
            // para el lado hacia donde barre
            Vector3 tangent = Quaternion.Euler(0f, yaw + 90f * dirSign, 0f) * Vector3.forward;
            move.ApplyKnockback(tangent, _knockbackForce, _knockbackTime);
        }
        Shake(_shakeStrength, 0.4f);
    }

    private IEnumerator MoveY(Transform tr, float from, float to, float time)
    {
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            Vector3 p = tr.position;
            p.y = Mathf.Lerp(from, to, 1f - (1f - k) * (1f - k));
            tr.position = p;
            yield return null;
        }
    }

    private void Shake(float strength, float duration)
    {
        if (strength <= 0f) return;
        if (_cam == null) _cam = FindFirstObjectByType<followPlayer>();
        if (_cam != null) _cam.ApplyShake(strength, duration);
    }

    // ---------- visuales ----------

    private void EnsureVisuals()
    {
        if (_mpb == null) _mpb = new MaterialPropertyBlock();

        if (_root == null)
        {
            _root = new GameObject("BossTentacleSweep").transform;
            if (_tentaclePrefab != null)
            {
                _visual = Instantiate(_tentaclePrefab, _root).transform;
            }
            else
            {
                _visual = new GameObject("Visual").transform;
                _visual.SetParent(_root, false);
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Destroy(body.GetComponent<Collider>());
                body.transform.SetParent(_visual, false);
                // cápsula acostada a lo largo de +Z, de 0 a 1
                body.transform.localPosition = new Vector3(0f, 0f, 0.5f);
                body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.transform.localScale = new Vector3(1f, 0.5f, 1f);
                var rend = body.GetComponent<Renderer>();
                _tentacleMat = new Material(rend.sharedMaterial);
                if (_tentacleMat.HasProperty("_BaseColor")) _tentacleMat.SetColor("_BaseColor", _tentacleColor);
                if (_tentacleMat.HasProperty("_Color")) _tentacleMat.SetColor("_Color", _tentacleColor);
                rend.sharedMaterial = _tentacleMat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _root.gameObject.SetActive(false);
        }

        if (_fanRenderer == null)
        {
            var go = new GameObject("TentacleSweepWarning");
            _fanFilter = go.AddComponent<MeshFilter>();
            _fanRenderer = go.AddComponent<MeshRenderer>();
            var sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            _fanMat = new Material(sh) { renderQueue = 3100 };
            _fanRenderer.sharedMaterial = _fanMat;
            _fanRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _fanRenderer.receiveShadows = false;
            _fanMesh = new Mesh { name = "SweepFan" };
            _fanFilter.sharedMesh = _fanMesh;
            go.SetActive(false);
        }
    }

    // abanico plano centrado en +Z
    private void BuildFan(float radius, float arc)
    {
        const int segs = 32;
        var verts = new Vector3[segs + 2];
        var tris = new int[segs * 3];
        verts[0] = Vector3.zero;
        for (int i = 0; i <= segs; i++)
        {
            float a = Mathf.Deg2Rad * (-arc * 0.5f + arc * i / segs);
            verts[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
        }
        for (int i = 0; i < segs; i++)
        {
            tris[i * 3] = 0;
            tris[i * 3 + 1] = i + 1;
            tris[i * 3 + 2] = i + 2;
        }
        _fanMesh.Clear();
        _fanMesh.vertices = verts;
        _fanMesh.triangles = tris;
        _fanMesh.RecalculateBounds();
    }

    public void ResetAttack()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        IsAttacking = false;
        if (_root != null) _root.gameObject.SetActive(false);
        if (_fanRenderer != null) _fanRenderer.gameObject.SetActive(false);
    }

    private void OnDisable() => ResetAttack();

    private void OnDestroy()
    {
        if (_root != null) Destroy(_root.gameObject);
        if (_fanRenderer != null) Destroy(_fanRenderer.gameObject);
        if (_tentacleMat != null) Destroy(_tentacleMat);
        if (_fanMat != null) Destroy(_fanMat);
        if (_fanMesh != null) Destroy(_fanMesh);
    }
}
