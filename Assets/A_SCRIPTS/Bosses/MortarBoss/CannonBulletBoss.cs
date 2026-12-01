using UnityEngine;

public class CannonBulletBoss : BulletsBase
{
    [Header("Agua")]
    [Tooltip("Altura del agua relativa al player (el player flota en el agua). 0 = misma altura que el player")]
    [SerializeField] private float _waterLevelOffset = 0f;
    [Tooltip("Partícula al caer al agua (tiene que estar en el ParticlePool). Opcional")]
    [SerializeField] private GameObject _waterSplashVfx;
    [Tooltip("Tamaño del anillo de espuma al caer al agua")]
    [SerializeField] private float _splashSize = 1f;

    private static Transform _player;

    private Rigidbody _rb;
    private TrailRenderer _trail;
    private RT_CannonData _rtData;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _trail = GetComponent<TrailRenderer>();
    }

    public override void TurnOff()
    {
        gameObject.SetActive(false);
        if (_trail != null) _trail.Clear();
    }

    public void Setup(Transform point, RT_CannonData rtData, Vector3 direction)
    {
        _rtData = rtData;
        Launch(point, direction);
    }

    private void Launch(Transform point, Vector3 direction)
    {
        transform.position = point.position;
        _rb.linearVelocity = Vector3.zero;
        _rb.angularVelocity = Vector3.zero;
        _rb.position = point.position;

        direction.y = 0f;
        direction.Normalize();

        Vector3 shootDir = (direction + Vector3.up * _rtData.verticalArc).normalized;
        _rb.linearVelocity = shootDir * _rtData.bulletSpeed;
    }

    private void FixedUpdate()
    {
        // si cae por debajo del agua, salpica y vuelve al pool (no atraviesa el piso)
        if (_rb.linearVelocity.y > 0f) return;

        float waterY = GetWaterY();
        if (_rb.position.y > waterY) return;

        Vector3 splash = new Vector3(_rb.position.x, waterY, _rb.position.z);
        if (_waterSplashVfx != null && ParticlePool.Instance != null)
            ParticlePool.Instance.GetParticle(_waterSplashVfx, splash);
        WaterImpacts.Spawn(splash, _splashSize);

        Pool.Return(this);
    }

    private float GetWaterY()
    {
        if (_player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) _player = p.transform;
        }
        return (_player != null ? _player.position.y : 0f) + _waterLevelOffset;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            Vector3 explosionPoint = other.ClosestPoint(transform.position);
            ParticlePool.Instance.GetParticle(_rtData.explosionVFX, explosionPoint);
            other.GetComponent<RT_PlayerHealth>().TakeDamage(20f);
            Pool.Return(this);
        }
    }
}
