using UnityEngine;

// Fase 3 del Final Boss: ANILLO DE NIEBLA VENENOSA.
// Un anillo alrededor del boss que se va achicando. Afuera del anillo te envenena y te hace daño:
// te obliga a pelear cerca del boss, donde están todos sus ataques.
public class BossPoisonRing : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Transform _player;
    [Tooltip("Centro del anillo (normalmente el boss). Vacío = este objeto")]
    [SerializeField] private Transform _center;

    [Header("Tamaño")]
    [SerializeField, Min(5f)] private float _startRadius = 45f;
    [SerializeField, Min(3f)] private float _endRadius = 20f;
    [Tooltip("Segundos que tarda en llegar al radio final")]
    [SerializeField, Min(0.5f)] private float _shrinkTime = 20f;
    [Tooltip("Qué tan rápido sigue al boss (0 = queda fijo donde empezó)")]
    [SerializeField, Min(0f)] private float _followSpeed = 1.5f;

    [Header("Daño afuera")]
    [Tooltip("Daño por segundo estando afuera (además del veneno)")]
    [SerializeField, Min(0f)] private float _damagePerSecond = 6f;
    [Tooltip("Cada cuánto aplica el daño")]
    [SerializeField, Min(0.1f)] private float _tickRate = 0.5f;
    [Tooltip("Además te envenena con tu sistema de veneno")]
    [SerializeField] private bool _applyPoison = true;

    [Header("Visual")]
    [SerializeField] private Color _color = new Color(0.45f, 1f, 0.25f, 0.85f);
    [SerializeField, Min(0.1f)] private float _lineWidth = 1.2f;
    [SerializeField, Range(16, 128)] private int _segments = 72;
    [Tooltip("Partículas de niebla (opcional). Se activan con el anillo y se reposicionan sobre el borde")]
    [SerializeField] private ParticleSystem _fogParticles;

    public bool IsActive { get; private set; }

    private LineRenderer _line;
    private Material _mat;
    private Vector3 _ringCenter;
    private float _radius;
    private float _t;
    private float _tickTimer;
    private RT_PlayerHealth _health;
    private PlayerPoison _poison;

    public void Activate()
    {
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }
        if (_player != null)
        {
            _health = _player.GetComponentInParent<RT_PlayerHealth>();
            _poison = _player.GetComponentInParent<PlayerPoison>();
        }
        EnsureLine();
        Transform c = _center != null ? _center : transform;
        _ringCenter = c.position;
        _radius = _startRadius;
        _t = 0f;
        _tickTimer = 0f;
        _line.enabled = true;
        if (_fogParticles != null) _fogParticles.Play(true);
        IsActive = true;
    }

    public void Deactivate()
    {
        IsActive = false;
        if (_line != null) _line.enabled = false;
        if (_fogParticles != null) _fogParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void Update()
    {
        if (!IsActive) return;

        _t += Time.deltaTime;
        _radius = Mathf.Lerp(_startRadius, _endRadius, Mathf.Clamp01(_t / _shrinkTime));

        Transform c = _center != null ? _center : transform;
        if (_followSpeed > 0f)
        {
            Vector3 target = c.position;
            _ringCenter = Vector3.Lerp(_ringCenter, target, _followSpeed * Time.deltaTime);
        }

        float y = _player != null ? _player.position.y + 0.2f : _ringCenter.y;
        DrawRing(new Vector3(_ringCenter.x, y, _ringCenter.z));

        if (_fogParticles != null)
        {
            var shape = _fogParticles.shape;
            shape.radius = _radius;
            _fogParticles.transform.position = new Vector3(_ringCenter.x, y, _ringCenter.z);
        }

        // ¿el player está afuera?
        if (_player == null) return;
        Vector3 d = _player.position - _ringCenter;
        d.y = 0f;
        if (d.magnitude <= _radius) { _tickTimer = 0f; return; }

        _tickTimer += Time.deltaTime;
        if (_tickTimer >= _tickRate)
        {
            _tickTimer = 0f;
            if (_health != null && _damagePerSecond > 0f) _health.TakeDamage(_damagePerSecond * _tickRate);
            if (_applyPoison && _poison != null) _poison.PoisonNow();
        }
    }

    private void DrawRing(Vector3 center)
    {
        if (_line.positionCount != _segments) _line.positionCount = _segments;
        for (int i = 0; i < _segments; i++)
        {
            float a = i * Mathf.PI * 2f / _segments;
            _line.SetPosition(i, center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * _radius);
        }
    }

    private void EnsureLine()
    {
        if (_line != null) return;
        var go = new GameObject("BossPoisonRing");
        _line = go.AddComponent<LineRenderer>();
        var sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        _mat = new Material(sh);
        _line.sharedMaterial = _mat;
        _line.loop = true;
        _line.useWorldSpace = true;
        _line.widthMultiplier = _lineWidth;
        _line.startColor = _color;
        _line.endColor = _color;
        _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _line.receiveShadows = false;
        _line.enabled = false;
    }

    private void OnDisable() => Deactivate();

    private void OnDestroy()
    {
        if (_line != null) Destroy(_line.gameObject);
        if (_mat != null) Destroy(_mat);
    }
}
