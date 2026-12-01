using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Morteros de arriba del MortarBoss: cada uno tira una bala en parábola hacia el player.
// Reusa TowerShell + TowerWarningCircle (el mismo aviso que la torre y el MortarEnemy).
public class BossMortarVolley : MonoBehaviour
{
    [Header("Morteros")]
    [Tooltip("Padre que tiene todos los morteros como hijos directos. Si está asignado, llena Mortars solo")]
    [SerializeField] private Transform _mortarsParent;
    [Tooltip("Opcional: si los morteros no son hijos directos, busca en toda la jerarquía del padre los que tengan este texto en el nombre (ej. \"Mortar\")")]
    [SerializeField] private string _mortarNameFilter = "";
    [Tooltip("La punta de cada mortero (de ahí sale la bala). Si hay más balas que morteros, se repiten")]
    [SerializeField] private Transform[] _mortars;

    [Header("Generar bocas (si todos los morteros son un solo mesh)")]
    [Tooltip("El MeshFilter que tiene todos los morteros juntos. Después: 3 puntitos > Generar bocas desde el mesh")]
    [SerializeField] private MeshFilter _mortarsMesh;
    [Tooltip("Cuántos morteros tiene el modelo. 0 = todos los que encuentre")]
    [SerializeField, Min(0)] private int _expectedMortars = 20;
    [Tooltip("Piezas del mesh más cerca que esto (en % del ancho del mesh) se toman como el mismo mortero")]
    [SerializeField, Range(0.001f, 0.2f)] private float _mergeDistance = 0.02f;
    [SerializeField] private Transform _player;
    [Tooltip("Tiempo entre un mortero y el siguiente (efecto cascada). 0 = todos a la vez")]
    [SerializeField, Min(0f)] private float _timeBetweenShots = 0.05f;
    [Tooltip("Mezcla el orden de los morteros en cada salva")]
    [SerializeField] private bool _shuffleMortars = true;
    [Tooltip("Partícula en la boca del mortero al disparar (tiene que estar en el ParticlePool). Opcional")]
    [SerializeField] private GameObject _muzzleVfx;

    [Header("Trayectoria")]
    [Tooltip("Velocidad horizontal de la bala (m/s). Más alto = cae más rápido")]
    [SerializeField, Min(1f)] private float _horizontalSpeed = 18f;
    [Tooltip("Tiempo mínimo de vuelo, para que siempre se pueda esquivar")]
    [SerializeField, Min(0.2f)] private float _minFlightTime = 1f;
    [Tooltip("Altura del arco según la distancia. 0.25 = sale a 45°, más alto = más vertical")]
    [SerializeField, Range(0.1f, 1f)] private float _arcFactor = 0.25f;

    [Header("Lluvia (todas hacia vos, desparramadas)")]
    [SerializeField, Min(1)] private int _rainShells = 20;
    [Tooltip("Cuánto se adelanta a hacia dónde vas. 0 = donde estás, 1 = donde vas a estar")]
    [SerializeField, Range(0f, 1.5f)] private float _lead = 0.7f;
    [Tooltip("Qué tan desparramadas caen (metros)")]
    [SerializeField, Min(0f)] private float _rainSpread = 7f;
    [Tooltip("Cada cuántas balas una cae justo donde vas a estar. 0 = ninguna")]
    [SerializeField, Min(0)] private int _aimedEvery = 4;

    [Header("Cruz (centrada en vos)")]
    [SerializeField, Min(1)] private int _crossShellsPerArm = 4;
    [SerializeField, Min(0.5f)] private float _crossSpacing = 3f;

    [Header("Anillo (te encierra)")]
    [SerializeField, Min(3)] private int _ringShells = 12;
    [SerializeField, Min(1f)] private float _ringRadius = 7f;
    [Tooltip("Una bala extra en el centro para que no te quedes quieto")]
    [SerializeField] private bool _ringCenterShell = true;

    [Header("Barrido (filas que caen en orden, desde antes tuyo hasta detrás tuyo)")]
    [SerializeField, Min(1)] private int _sweepRows = 7;
    [SerializeField, Min(1)] private int _sweepShellsPerRow = 3;
    [Tooltip("Distancia entre filas")]
    [SerializeField, Min(0.5f)] private float _sweepRowSpacing = 3f;
    [Tooltip("Distancia entre balas de una misma fila")]
    [SerializeField, Min(0.5f)] private float _sweepShellSpacing = 2.5f;
    [Tooltip("Cuántas filas caen antes de llegar a vos (el resto cae detrás)")]
    [SerializeField, Min(0)] private int _sweepRowsBeforePlayer = 3;
    [Tooltip("Tiempo entre fila y fila")]
    [SerializeField, Min(0f)] private float _sweepRowDelay = 0.15f;

    [Header("Impacto")]
    [SerializeField, Min(0f)] private float _damage = 20f;
    [Tooltip("Radio de daño (y tamaño del círculo de aviso)")]
    [SerializeField, Min(0.2f)] private float _blastRadius = 2.5f;
    [Tooltip("Partícula al caer (tiene que estar en el ParticlePool). Opcional")]
    [SerializeField] private GameObject _landingVfx;
    [SerializeField] private float _splashSize = 1.4f;

    [Header("Visual de la bala")]
    [Tooltip("Prefab con TowerShell. Vacío = esfera simple")]
    [SerializeField] private TowerShell _shellPrefab;
    [SerializeField, Min(0.05f)] private float _shellSize = 0.8f;
    [Tooltip("Prefab con TowerWarningCircle. Vacío = aviso por defecto")]
    [SerializeField] private TowerWarningCircle _warningPrefab;
    [SerializeField] private Color _warningColor = new Color(1f, 0.3f, 0.18f, 1f);
    [SerializeField] private Color _warningFillColor = new Color(1f, 0.42f, 0.2f, 0.55f);
    [SerializeField] private Color _shellColor = new Color(0.15f, 0.15f, 0.15f);

    [Header("Estela (solo si Shell Prefab está vacío; si usás prefab, ponele un TrailRenderer)")]
    [SerializeField] private bool _trail = true;
    [Tooltip("Inicio de la estela (el final se desvanece)")]
    [SerializeField] private Color _trailColor = new Color(1f, 0.85f, 0.6f, 0.8f);
    [Tooltip("Segundos que dura la estela (= qué tan larga es)")]
    [SerializeField, Min(0.01f)] private float _trailTime = 0.35f;
    [Tooltip("Ancho de la estela al salir de la bala")]
    [SerializeField, Min(0.01f)] private float _trailWidth = 0.55f;

    [Header("Debug")]
    [Tooltip("Tecla para probar la lluvia sin esperar al loop del boss. None = desactivada")]
    [SerializeField] private KeyCode _debugRainKey = KeyCode.M;
    [SerializeField] private KeyCode _debugSweepKey = KeyCode.N;

    public bool IsFiring { get; private set; }

    private readonly List<TowerShell> _shells = new();
    private readonly List<TowerWarningCircle> _warnings = new();
    private Rigidbody _playerRb;
    private Coroutine _routine;
    private int[] _order;
    private int _orderIndex;

    private void Awake()
    {
        if (_mortarsParent != null) LoadMortarsFromParent();
    }

    // También se puede apretar desde el menú del componente (los 3 puntitos) para verlos cargados en el Inspector
    [ContextMenu("Cargar morteros del padre")]
    private void LoadMortarsFromParent()
    {
        if (_mortarsParent == null) return;

        var found = new List<Transform>();
        if (string.IsNullOrEmpty(_mortarNameFilter))
        {
            for (int i = 0; i < _mortarsParent.childCount; i++)
                found.Add(_mortarsParent.GetChild(i));
        }
        else
        {
            foreach (var t in _mortarsParent.GetComponentsInChildren<Transform>(true))
                if (t != _mortarsParent && t.name.IndexOf(_mortarNameFilter, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    found.Add(t);
        }

        _mortars = found.ToArray();
        _order = null; // que el orden se rearme con la cantidad nueva
    }

    private void Update()
    {
        if (_debugRainKey != KeyCode.None && Input.GetKeyDown(_debugRainKey))
            FireRain();
        if (_debugSweepKey != KeyCode.None && Input.GetKeyDown(_debugSweepKey))
            FireSweep();
    }


    // Para cuando los morteros son un solo mesh: separa el mesh en piezas sueltas (cada mortero suele ser
    // una pieza que no toca a las demás), junta las piezas del mismo mortero y pone un empty en la parte
    // más alta de cada uno. Los empties quedan como hijos del mesh en "MortarMouths" y se pueden mover a mano.
    [ContextMenu("Generar bocas desde el mesh")]
    private void GenerateMouthsFromMesh()
    {
#if UNITY_EDITOR
        if (_mortarsMesh == null || _mortarsMesh.sharedMesh == null)
        {
            Debug.LogWarning("[BossMortarVolley] Asigná Mortars Mesh (el MeshFilter con todos los morteros).", this);
            return;
        }

        Mesh mesh = _mortarsMesh.sharedMesh;
        Vector3[] verts = mesh.vertices;
        int[] tris = mesh.triangles;

        // 1. soldar vértices por posición (los bordes duros duplican vértices)
        var welded = new Dictionary<Vector3Int, int>();
        int[] key = new int[verts.Length];
        for (int i = 0; i < verts.Length; i++)
        {
            var k = new Vector3Int(Mathf.RoundToInt(verts[i].x * 10000f), Mathf.RoundToInt(verts[i].y * 10000f), Mathf.RoundToInt(verts[i].z * 10000f));
            if (!welded.TryGetValue(k, out int id)) { id = welded.Count; welded[k] = id; }
            key[i] = id;
        }

        // 2. piezas conectadas (union-find por triángulos)
        int[] parent = new int[welded.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[a] = b; }
        for (int t = 0; t < tris.Length; t += 3)
        {
            Union(key[tris[t]], key[tris[t + 1]]);
            Union(key[tris[t]], key[tris[t + 2]]);
        }

        var islands = new Dictionary<int, List<Vector3>>();
        for (int i = 0; i < verts.Length; i++)
        {
            int r = Find(key[i]);
            if (!islands.TryGetValue(r, out var list)) islands[r] = list = new List<Vector3>();
            list.Add(verts[i]);
        }

        // 3. juntar piezas cercanas en XZ (anillos, bocas, etc. del mismo mortero)
        Bounds b = mesh.bounds;
        float merge = Mathf.Max(b.size.x, b.size.z) * _mergeDistance;
        var groups = new List<List<Vector3>>();
        var centers = new List<Vector2>();
        foreach (var isl in islands.Values)
        {
            Vector2 c = Vector2.zero;
            foreach (var p in isl) c += new Vector2(p.x, p.z);
            c /= isl.Count;

            int g = centers.FindIndex(o => Vector2.Distance(o, c) < merge);
            if (g < 0) { groups.Add(new List<Vector3>(isl)); centers.Add(c); }
            else groups[g].AddRange(isl);
        }

        // 4. boca = promedio de los vértices más altos de cada grupo
        var mouths = new List<Vector3>();
        foreach (var grp in groups)
        {
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in grp) { minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
            float thr = maxY - (maxY - minY) * 0.1f;
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var p in grp) if (p.y >= thr) { sum += p; n++; }
            mouths.Add(sum / Mathf.Max(1, n));
        }
        // los morteros están arriba: me quedo con los más altos
        mouths.Sort((a, c) => c.y.CompareTo(a.y));
        if (_expectedMortars > 0 && mouths.Count > _expectedMortars)
            mouths.RemoveRange(_expectedMortars, mouths.Count - _expectedMortars);

        // 5. crear los empties
        var old = _mortarsMesh.transform.Find("MortarMouths");
        if (old != null) UnityEditor.Undo.DestroyObjectImmediate(old.gameObject);

        var root = new GameObject("MortarMouths");
        UnityEditor.Undo.RegisterCreatedObjectUndo(root, "Generar bocas");
        root.transform.SetParent(_mortarsMesh.transform, false);
        for (int i = 0; i < mouths.Count; i++)
        {
            var m = new GameObject($"Mouth_{i:00}");
            m.transform.SetParent(root.transform, false);
            m.transform.localPosition = mouths[i];
        }

        UnityEditor.Undo.RecordObject(this, "Generar bocas");
        _mortarsParent = root.transform;
        _mortarNameFilter = "";
        LoadMortarsFromParent();
        UnityEditor.EditorUtility.SetDirty(this);

        if (_expectedMortars > 0 && groups.Count < _expectedMortars)
            Debug.LogWarning($"[BossMortarVolley] Encontré solo {groups.Count} piezas (esperaba {_expectedMortars}). Puede que los morteros estén pegados al barco en el mesh: bajá Merge Distance o ubicá los empties a mano.", this);
        else
            Debug.Log($"[BossMortarVolley] Generé {mouths.Count} bocas ({groups.Count} piezas en el mesh). Revisalas en la escena: son las esferitas naranjas.", this);
#endif
    }

    // ---------- API ----------

    public void FireRain()
    {
        if (!CanFire()) return;
        Begin(RainRoutine());
    }

    public void FireCross(bool diagonals = false)
    {
        if (!CanFire()) return;
        Begin(TargetsRoutine(GetCrossTargets(PredictPlayer(transform.position), diagonals)));
    }

    public void FireRing()
    {
        if (!CanFire()) return;
        Begin(TargetsRoutine(GetRingTargets(_player.position)));
    }

    // Barrido: filas perpendiculares a la línea boss→player que van cayendo en orden y te pasan por encima.
    // Se esquiva moviéndose de costado.
    public void FireSweep()
    {
        if (!CanFire()) return;

        Vector3 center = PredictPlayer(transform.position);
        Vector3 fwd = center - transform.position;
        fwd.y = 0f;
        fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

        var rows = new List<List<Vector3>>();
        for (int i = 0; i < _sweepRows; i++)
        {
            Vector3 rowCenter = center + fwd * ((i - _sweepRowsBeforePlayer) * _sweepRowSpacing);
            var row = new List<Vector3>();
            for (int j = 0; j < _sweepShellsPerRow; j++)
                row.Add(rowCenter + right * ((j - (_sweepShellsPerRow - 1) * 0.5f) * _sweepShellSpacing));
            rows.Add(row);
        }
        Begin(RowsRoutine(rows));
    }

    // Apaga todas las balas y avisos que queden volando (muerte / reset)
    public void DespawnAll()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        IsFiring = false;
        foreach (var s in _shells) if (s != null && !s.IsFree) s.Despawn();
        foreach (var w in _warnings) if (w != null) w.Hide();
    }

    // ---------- salvas ----------

    private bool CanFire()
    {
        if (_mortars == null || _mortars.Length == 0)
        {
            Debug.LogWarning("[BossMortarVolley] No hay morteros asignados: asigná Mortars Parent (y si están anidados, Mortar Name Filter).", this);
            return false;
        }
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return false;
            _player = p.transform;
        }
        if (_playerRb == null) _playerRb = _player.GetComponentInParent<Rigidbody>();
        return true;
    }

    private void Begin(IEnumerator routine)
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(Run(routine));
    }

    private IEnumerator Run(IEnumerator routine)
    {
        IsFiring = true;
        ShuffleOrder();
        yield return routine;
        IsFiring = false;
        _routine = null;
    }

    private IEnumerator RainRoutine()
    {
        for (int i = 0; i < _rainShells; i++)
        {
            Transform mortar = NextMortar();
            // se calcula al momento de cada disparo, así la cascada te va siguiendo
            Vector3 target = PredictPlayer(mortar.position);
            bool aimed = _aimedEvery > 0 && i % _aimedEvery == 0;
            if (!aimed && _rainSpread > 0f)
            {
                Vector2 r = Random.insideUnitCircle * _rainSpread;
                target += new Vector3(r.x, 0f, r.y);
            }
            FireShell(mortar, target);
            if (_timeBetweenShots > 0f) yield return new WaitForSeconds(_timeBetweenShots);
        }
    }

    private IEnumerator TargetsRoutine(List<Vector3> targets)
    {
        foreach (var t in targets)
        {
            FireShell(NextMortar(), t);
            if (_timeBetweenShots > 0f) yield return new WaitForSeconds(_timeBetweenShots);
        }
    }

    private IEnumerator RowsRoutine(List<List<Vector3>> rows)
    {
        foreach (var row in rows)
        {
            foreach (var t in row) FireShell(NextMortar(), t);
            if (_sweepRowDelay > 0f) yield return new WaitForSeconds(_sweepRowDelay);
        }
    }

    private void FireShell(Transform mortar, Vector3 target)
    {
        if (_player == null) return;

        Vector3 from = mortar.position;
        target.y = _player.position.y; // altura del agua

        Vector3 flat = target - from;
        flat.y = 0f;
        float dist = flat.magnitude;
        float flightTime = Mathf.Max(_minFlightTime, dist / _horizontalSpeed);
        float arcHeight = Mathf.Max(1.5f, dist * _arcFactor);

        GetShell().Launch(from, target, flightTime, arcHeight, _damage, _blastRadius, _shellSize,
                          _player, GetWarning(), _landingVfx, _splashSize);

        if (_muzzleVfx != null && ParticlePool.Instance != null)
            ParticlePool.Instance.GetParticle(_muzzleVfx, from);
    }

    private Vector3 PredictPlayer(Vector3 from)
    {
        Vector3 target = _player.position;
        if (_playerRb != null && _lead > 0f)
        {
            Vector3 flat = target - from;
            flat.y = 0f;
            float flightTime = Mathf.Max(_minFlightTime, flat.magnitude / _horizontalSpeed);
            Vector3 v = _playerRb.linearVelocity;
            v.y = 0f;
            target += v * (flightTime * _lead);
        }
        return target;
    }

    // ---------- patrones ----------

    private List<Vector3> GetCrossTargets(Vector3 center, bool diagonals)
    {
        var list = new List<Vector3> { center };

        Vector3 fwd = center - transform.position;
        fwd.y = 0f;
        fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
        Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

        var dirs = new List<Vector3> { fwd, -fwd, right, -right };
        if (diagonals)
        {
            dirs.Add((fwd + right).normalized);
            dirs.Add((fwd - right).normalized);
            dirs.Add((-fwd + right).normalized);
            dirs.Add((-fwd - right).normalized);
        }

        // de adentro hacia afuera, así con la cascada se abre desde el centro
        for (int i = 1; i <= _crossShellsPerArm; i++)
            foreach (var d in dirs)
                list.Add(center + d * (i * _crossSpacing));

        return list;
    }

    private List<Vector3> GetRingTargets(Vector3 center)
    {
        var list = new List<Vector3>();
        float offset = Random.Range(0f, 360f);
        for (int i = 0; i < _ringShells; i++)
        {
            float angle = offset + i * 360f / _ringShells;
            list.Add(center + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * _ringRadius);
        }
        if (_ringCenterShell) list.Add(center);
        return list;
    }

    // ---------- orden de morteros ----------

    private void ShuffleOrder()
    {
        if (_order == null || _order.Length != _mortars.Length)
        {
            _order = new int[_mortars.Length];
            for (int i = 0; i < _order.Length; i++) _order[i] = i;
        }
        if (_shuffleMortars)
        {
            for (int i = _order.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (_order[i], _order[j]) = (_order[j], _order[i]);
            }
        }
        _orderIndex = 0;
    }

    private Transform NextMortar()
    {
        Transform m = _mortars[_order[_orderIndex % _order.Length]];
        _orderIndex++;
        return m != null ? m : transform;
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
            var root = new GameObject("BossMortarWarning");
            warn = root.AddComponent<TowerWarningCircle>();
            warn.BuildDefault(_warningColor, _warningFillColor);
        }
        warn.gameObject.SetActive(false);
        _warnings.Add(warn);
        return warn;
    }

    private Material _shellMat, _trailMat;

    private TowerShell CreateFallbackShell()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "BossMortarShell";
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
                new[] { new GradientColorKey(_trailColor, 0f), new GradientColorKey(new Color(0.35f, 0.35f, 0.38f), 1f) },
                new[] { new GradientAlphaKey(_trailColor.a, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;
        }

        return go.AddComponent<TowerShell>();
    }

    private void OnDisable()
    {
        // si el boss se apaga a mitad de salva, que no quede trabado en IsFiring
        _routine = null;
        IsFiring = false;
    }

    private void OnDestroy()
    {
        foreach (var s in _shells) if (s != null) Destroy(s.gameObject);
        foreach (var w in _warnings) if (w != null) Destroy(w.gameObject);
        if (_shellMat != null) Destroy(_shellMat);
        if (_trailMat != null) Destroy(_trailMat);
    }

    private void OnDrawGizmosSelected()
    {
        if (_mortars == null) return;
        Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.8f);
        foreach (var m in _mortars) if (m != null) Gizmos.DrawWireSphere(m.position, 0.25f);
        Gizmos.color = new Color(1f, 0.2f, 0.1f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, _ringRadius);
    }
}
