using System.Collections;
using UnityEngine;

public class MortarBossController : MonoBehaviour
{
    public enum BossAttack
    {
        Rain,        // lluvia de morteros hacia vos
        Cross,       // cruz de 4 brazos centrada en vos
        Cross8,      // cruz de 8 brazos
        Ring,        // anillo que te encierra
        Sweep,       // barrido: filas que caen en orden y te pasan por encima
        ChargeBurst, // se acerca girando sin disparar y te descarga al llegar
        ChargeSpin   // se acerca girando y disparando (más tranquilo)
    }

    [Header("Ataques")]
    [SerializeField] private BossMortarVolley _volley;
    [SerializeField] private BossChargeAttack _chargeAttack;

    [Header("Secuencia de ataques por fase (se repite en loop, reordenalas como quieras)")]
    [SerializeField] private BossAttack[] _fase1Sequence =
    {
        BossAttack.Rain, BossAttack.Cross, BossAttack.ChargeBurst,
        BossAttack.Sweep, BossAttack.Rain, BossAttack.ChargeSpin
    };
    [SerializeField] private BossAttack[] _fase2Sequence =
    {
        BossAttack.Ring, BossAttack.ChargeSpin, BossAttack.Cross8,
        BossAttack.ChargeBurst, BossAttack.Sweep, BossAttack.ChargeSpin
    };

    [Header("Cooldowns por fase")]
    [SerializeField] private float _cooldownFase1 = 2.5f;
    [SerializeField] private float _cooldownFase2 = 1.5f;

    [Header("Espera después de terminar una salva (antes del cooldown)")]
    [SerializeField] private float _afterVolleyDelay = 0.5f;

    [Header("Fase 2")]
    [Tooltip("Porcentaje de vida en el que pasa a fase 2")]
    [SerializeField, Range(0f, 1f)] private float _fase2Threshold = 0.3f;

    [Header("UI")]
    [SerializeField] private GameObject _UIShipUpgrade;

    private MortarBossHealth _health;
    private BossMovement _movement;

    private enum State { Idle, Attacking, Cooldown, Dead }
    private State _state = State.Idle;

    private int _fase = 1;
    private int _attackIndex = 0;

    private void Awake()
    {
        _health = GetComponent<MortarBossHealth>();
        _movement = GetComponent<BossMovement>();

        // si no están asignados en el Inspector, los busca en el mismo objeto
        if (_volley == null) _volley = GetComponentInChildren<BossMortarVolley>();
        if (_chargeAttack == null) _chargeAttack = GetComponentInChildren<BossChargeAttack>();
        if (_volley == null) Debug.LogError("[MortarBoss] Falta BossMortarVolley.", this);
    }

    private void OnEnable()
    {
        if (_health == null) return;

        _health.OnHealthChanged -= HandleHealthChanged;
        _health.OnDeath -= HandleDeath;
        _health.OnHealthChanged += HandleHealthChanged;
        _health.OnDeath += HandleDeath;

        if (_movement != null) _movement.Paused = false;
        StartCoroutine(BossLoop());
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (_movement != null) _movement.Paused = true;
    }

    private void OnDestroy()
    {
        if (_health == null) return;
        _health.OnHealthChanged -= HandleHealthChanged;
        _health.OnDeath -= HandleDeath;
    }

    private IEnumerator BossLoop()
    {
        yield return new WaitForSeconds(1f);

        while (!_health.IsDead)
        {
            _state = State.Attacking;

            var sequence = _fase == 1 ? _fase1Sequence : _fase2Sequence;
            if (sequence == null || sequence.Length == 0)
            {
                Debug.LogWarning($"[MortarBoss] La secuencia de la fase {_fase} está vacía.", this);
                yield return new WaitForSeconds(1f);
                continue;
            }

            BossAttack attack = sequence[_attackIndex % sequence.Length];
            yield return DoAttack(attack);

            _attackIndex++;
            _state = State.Cooldown;
            yield return new WaitForSeconds(_fase == 1 ? _cooldownFase1 : _cooldownFase2);
        }
    }

    private IEnumerator DoAttack(BossAttack attack)
    {
        switch (attack)
        {
            case BossAttack.ChargeBurst:
            case BossAttack.ChargeSpin:
                var mode = attack == BossAttack.ChargeSpin
                    ? BossChargeAttack.ChargeMode.SpinAndFire
                    : BossChargeAttack.ChargeMode.SpinThenFire;
                _chargeAttack.DoCharge(mode);
                yield return new WaitUntil(() => !_chargeAttack.IsCharging);
                yield break;

            case BossAttack.Rain:   _volley.FireRain(); break;
            case BossAttack.Cross:  _volley.FireCross(); break;
            case BossAttack.Cross8: _volley.FireCross(true); break;
            case BossAttack.Ring:   _volley.FireRing(); break;
            case BossAttack.Sweep:  _volley.FireSweep(); break;
        }

        yield return new WaitUntil(() => !_volley.IsFiring);
        yield return new WaitForSeconds(_afterVolleyDelay);
    }

    private void HandleHealthChanged(float percent)
    {
        int nuevaFase = percent > _fase2Threshold ? 1 : 2;

        if (nuevaFase != _fase)
        {
            _fase = nuevaFase;
            _attackIndex = 0;
            Debug.Log($"[MortarBoss] Fase {_fase} — HP: {percent:P0}");
        }
    }

    private void HandleDeath()
    {
        _state = State.Dead;
        StopAllCoroutines();

        _chargeAttack.ResetBoss();
        if (_movement != null) _movement.Paused = true;
        _volley.DespawnAll();

        _UIShipUpgrade.SetActive(true);
    }

    public void ResetBoss()
    {
        StopAllCoroutines();

        _state = State.Idle;
        _fase = 1;
        _attackIndex = 0;

        _chargeAttack.ResetBoss();
        _volley.DespawnAll();
        if (_movement != null) _movement.Paused = true;

        _UIShipUpgrade.SetActive(false);
        if (_health == null) return;

        _health.ResetHealth();
    }
}
