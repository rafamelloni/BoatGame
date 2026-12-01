using System.Collections;
using UnityEngine;

// Intro y muerte del Final Boss.
//  - Intro: el boss emerge desde el fondo con el agua revuelta, tiembla la cámara y aparece el cartel con su nombre.
//  - Muerte: explosiones por partes del barco, temblor, se inclina, se parte y se hunde. Después el controller muestra el cartel final.
public class BossCinematics : MonoBehaviour
{
    [Header("General")]
    [Tooltip("El objeto que sube/baja/se inclina (normalmente el root del boss)")]
    [SerializeField] private Transform _body;
    [Tooltip("Renderers del barco, para saber dónde poner las explosiones. Vacío = los busca solos")]
    [SerializeField] private Renderer[] _renderers;

    [Header("Intro")]
    [SerializeField] private string _bossName = "EL HOLANDÉS ERRANTE";
    [Tooltip("Cuánto arranca debajo del agua")]
    [SerializeField, Min(0f)] private float _introDepth = 12f;
    [SerializeField, Min(0.1f)] private float _introRiseTime = 3f;
    [Tooltip("Pausa al final de la intro antes de empezar a pelear")]
    [SerializeField, Min(0f)] private float _introHold = 1f;
    [SerializeField] private float _introShake = 0.35f;
    [Tooltip("Objeto que se activa durante la intro (burbujas, niebla, etc.). Opcional")]
    [SerializeField] private GameObject _introVfx;

    [Header("Muerte")]
    [SerializeField, Min(0)] private int _explosions = 10;
    [SerializeField, Min(0f)] private float _timeBetweenExplosions = 0.22f;
    [Tooltip("Partícula de explosión (tiene que estar en el ParticlePool). Opcional")]
    [SerializeField] private GameObject _explosionVfx;
    [Tooltip("Explosión grande final (ParticlePool). Opcional")]
    [SerializeField] private GameObject _bigExplosionVfx;
    [SerializeField] private float _explosionShake = 0.4f;
    [Tooltip("Grados que se inclina al hundirse")]
    [SerializeField] private float _sinkTilt = 35f;
    [SerializeField, Min(0f)] private float _sinkDepth = 14f;
    [SerializeField, Min(0.1f)] private float _sinkTime = 3.5f;
    [Tooltip("Pausa al final antes del cartel")]
    [SerializeField, Min(0f)] private float _deathHold = 1f;
    [Tooltip("Objeto que se activa al morir (fuego, humo). Opcional")]
    [SerializeField] private GameObject _deathVfx;

    public bool IsPlaying { get; private set; }

    private followPlayer _cam;

    private void Awake()
    {
        if (_body == null) _body = transform;
        if (_renderers == null || _renderers.Length == 0) _renderers = GetComponentsInChildren<Renderer>();
    }

    // ---------- intro ----------

    public IEnumerator Intro()
    {
        IsPlaying = true;
        if (_introVfx != null) _introVfx.SetActive(true);

        Vector3 end = _body.position;
        Vector3 start = end - Vector3.up * _introDepth;
        Quaternion rot = _body.rotation;
        _body.position = start;

        float waterY = end.y;
        WaterImpacts.Spawn(new Vector3(end.x, waterY, end.z), 4f);
        ShowName();

        float t = 0f;
        float nextSplash = 0f;
        while (t < _introRiseTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / _introRiseTime);
            k = 1f - Mathf.Pow(1f - k, 3f); // sale rápido y frena
            _body.position = Vector3.LerpUnclamped(start, end, k);
            // se mece mientras sube
            _body.rotation = rot * Quaternion.Euler(Mathf.Sin(t * 3f) * 6f * (1f - k), 0f, Mathf.Cos(t * 2.3f) * 8f * (1f - k));
            Shake(_introShake * (1f - k * 0.5f), 0.2f);

            if (t >= nextSplash)
            {
                nextSplash = t + 0.35f;
                Vector2 r = Random.insideUnitCircle * 6f;
                WaterImpacts.Spawn(new Vector3(end.x + r.x, waterY, end.z + r.y), 2.5f);
            }
            yield return null;
        }
        _body.position = end;
        _body.rotation = rot;
        Shake(_introShake * 1.5f, 0.5f);

        if (_introHold > 0f) yield return new WaitForSeconds(_introHold);
        if (_introVfx != null) _introVfx.SetActive(false);
        IsPlaying = false;
    }

    private void ShowName()
    {
        if (string.IsNullOrEmpty(_bossName)) return;
        var text = FindFirstObjectByType<BossArrivalText>(FindObjectsInactive.Include);
        if (text != null) text.Play(_bossName);
    }

    // ---------- muerte ----------

    public IEnumerator Death()
    {
        IsPlaying = true;
        if (_deathVfx != null) _deathVfx.SetActive(true);

        // explosiones por partes
        Bounds b = GetBounds();
        for (int i = 0; i < _explosions; i++)
        {
            Vector3 p = new Vector3(
                Random.Range(b.min.x, b.max.x),
                Random.Range(b.center.y, b.max.y),
                Random.Range(b.min.z, b.max.z));
            if (_explosionVfx != null && ParticlePool.Instance != null) ParticlePool.Instance.GetParticle(_explosionVfx, p);
            WaterImpacts.Spawn(new Vector3(p.x, b.min.y, p.z), 2f);
            Shake(_explosionShake, 0.25f);
            // tiembla en el lugar
            _body.rotation *= Quaternion.Euler(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
            if (_timeBetweenExplosions > 0f) yield return new WaitForSeconds(_timeBetweenExplosions);
        }

        // explosión grande y se hunde inclinándose
        if (_bigExplosionVfx != null && ParticlePool.Instance != null) ParticlePool.Instance.GetParticle(_bigExplosionVfx, b.center);
        Shake(_explosionShake * 2f, 0.8f);

        Vector3 start = _body.position;
        Vector3 end = start - Vector3.up * _sinkDepth;
        Quaternion rot0 = _body.rotation;
        Quaternion rot1 = rot0 * Quaternion.Euler(_sinkTilt, 0f, _sinkTilt * 0.4f);
        float t = 0f;
        float nextSplash = 0f;
        while (t < _sinkTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / _sinkTime);
            _body.position = Vector3.Lerp(start, end, k * k); // empieza lento y se va al fondo
            _body.rotation = Quaternion.Slerp(rot0, rot1, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 1.5f)));
            if (t >= nextSplash)
            {
                nextSplash = t + 0.3f;
                Vector2 r = Random.insideUnitCircle * 5f;
                WaterImpacts.Spawn(new Vector3(start.x + r.x, start.y, start.z + r.y), 2.2f);
            }
            yield return null;
        }

        if (_deathHold > 0f) yield return new WaitForSeconds(_deathHold);
        IsPlaying = false;
    }

    private Bounds GetBounds()
    {
        bool has = false;
        Bounds b = new Bounds(_body.position, Vector3.one * 4f);
        if (_renderers != null)
            foreach (var r in _renderers)
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
        return b;
    }

    private void Shake(float strength, float duration)
    {
        if (strength <= 0f) return;
        if (_cam == null) _cam = FindFirstObjectByType<followPlayer>();
        if (_cam != null) _cam.ApplyShake(strength, duration);
    }
}
