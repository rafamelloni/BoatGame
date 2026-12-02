using System.Collections;
using UnityEngine;

public class FinalBossController : MonoBehaviour
{
    // OJO: no reordenar, solo agregar al final (los valores ya guardados en la escena son números)
    public enum BossAttack
    {
        Orbit,               // media vuelta a tu alrededor dejando veneno
        Dash,                // embestida (después queda encallado: ventana para pegarle)
        PoisonCannons,       // andanada de costado, las balas dejan veneno
        Harpoon,             // arpón con cadena que te arrastra
        Tentacles,           // tentáculos que salen del agua
        TentaclesAndCerco,   // combo: tentáculos + cerco de enemigos
        Cerco,               // spawnea grupos en círculos que se cierran
        LineaFuego,          // filas de grupos que vienen hacia vos
        DashEnemies,         // filas de DashEnemies
        Spin,                // (viejo) gira escupiendo balas
        Curtain,             // (viejo) cortina de balas con hueco
        TentacleSweep,       // tentáculo gigante que barre un abanico
        Whirlpool,           // remolino que te arrastra al centro (con veneno)
        GhostBroadside,      // barcos fantasma emergen y te tiran andanada
        Bombardment,         // bombardeo en línea desde el cielo
        HarpoonThenDash,     // combo: te engancha y te embiste
        TentaclesAndCannons, // combo: tentáculos + cañones de veneno
        WhirlpoolAndBombardment, // combo: remolino + bombardeo
        SweepAndTentacles,   // combo: barrido + tentáculos
        GhostBroadsideAndCannons, // combo: barcos fantasma + cañones de veneno
        Submerge             // se hunde, viaja por abajo y sale debajo tuyo con tentáculos
    }

    [Header("Referencias")]
    [SerializeField] private Transform _player;
    [SerializeField] private FinalBossDash _dash;
    [SerializeField] private BossSpinAttack _spinAttack;
    [SerializeField] private BossCurtainAttack _curtainAttack;
    [SerializeField] private BossSpawnPattern _spawnPattern;
    [SerializeField] private BossOrbitAttack _orbitAttack;
    [SerializeField] private BossPoisonCannons _poisonCannons;
    [SerializeField] private BossHarpoon _harpoon;
    [SerializeField] private BossTentacles _tentacles;
    [SerializeField] private BossTentacleSweep _tentacleSweep;
    [SerializeField] private BossWhirlpool _whirlpool;
    [SerializeField] private BossGhostFleet _ghostFleet;
    [SerializeField] private BossSubmerge _submerge;
    [SerializeField] private BossPoisonRing _poisonRing;
    [SerializeField] private BossCinematics _cinematics;
    [SerializeField] private MortarBossHealth _health;
    [SerializeField] private GameObject _cannons;
    [SerializeField] private GameObject finalcanvas;

    [Header("Orden de ataques por fase (se repite en loop, reordenalo como quieras)")]
    [Tooltip("Fase 1 \"Despierta\": presenta los ataques de a uno")]
    [SerializeField] private BossAttack[] _fase1Order =
    {
        BossAttack.Harpoon, BossAttack.PoisonCannons, BossAttack.Dash, BossAttack.Tentacles,
        BossAttack.Orbit, BossAttack.TentacleSweep, BossAttack.Dash
    };
    [Tooltip("Fase 2 \"La flota maldita\": suma flota, remolino, bombardeo y hundirse")]
    [SerializeField] private BossAttack[] _fase2Order =
    {
        BossAttack.GhostBroadside, BossAttack.Harpoon, BossAttack.Dash, BossAttack.Whirlpool,
        BossAttack.TentaclesAndCerco, BossAttack.Bombardment, BossAttack.Submerge,
        BossAttack.TentacleSweep, BossAttack.Dash
    };
    [Tooltip("Fase 3 \"Desesperación\": solo combos, con el anillo de niebla cerrándose")]
    [SerializeField] private BossAttack[] _fase3Order =
    {
        BossAttack.HarpoonThenDash, BossAttack.WhirlpoolAndBombardment, BossAttack.Submerge,
        BossAttack.SweepAndTentacles, BossAttack.GhostBroadsideAndCannons, BossAttack.Dash
    };

    [Header("Intro")]
    [SerializeField] private bool _playIntro = true;

    [Header("Fase 2")]
    [SerializeField, Range(0f, 1f)] private float _fase2Threshold = 0.6f;
    [Tooltip("Al entrar en fase 2 se hunde y emerge debajo tuyo (si tiene BossSubmerge)")]
    [SerializeField] private bool _fase2EntersWithSubmerge = true;
    [Tooltip("Pausa al entrar en fase 2 (solo si no entra hundiéndose)")]
    [SerializeField, Min(0f)] private float _fase2Pause = 2f;
    [Tooltip("Se activa al entrar en fase 2 (aura fantasma, etc.). Opcional")]
    [SerializeField] private GameObject _fase2Vfx;
    [SerializeField, Range(0.2f, 1f)] private float _fase2CooldownMultiplier = 0.7f;

    [Header("Fase 3 (desesperación)")]
    [SerializeField, Range(0f, 1f)] private float _fase3Threshold = 0.2f;
    [SerializeField, Min(0f)] private float _fase3Pause = 2.5f;
    [Tooltip("Se activa al entrar en fase 3. Opcional")]
    [SerializeField] private GameObject _fase3Vfx;
    [SerializeField, Range(0.1f, 1f)] private float _fase3CooldownMultiplier = 0.4f;
    [Tooltip("Lo que se hunde en fase 3 (el modelo, no el root, así no cambia la altura de los ataques). Opcional")]
    [SerializeField] private Transform _fase3SinkTarget;
    [Tooltip("Cuánto se hunde el modelo en fase 3")]
    [SerializeField] private float _fase3SinkDepth = 1.2f;
    [Tooltip("Cuánto queda escorado en fase 3 (grados)")]
    [SerializeField] private float _fase3Tilt = 10f;

    [Header("Tentáculos por fase")]
    [SerializeField, Min(1)] private int _tentaclesFase1 = 4;
    [SerializeField, Min(1)] private int _tentaclesFase2 = 6;
    [SerializeField, Min(1)] private int _tentaclesFase3 = 8;

    [Header("Después del dash")]
    [Tooltip("Respiro: segundos que queda quieto e inclinado después de embestir (fases 1 y 2). 0 = sigue de una")]
    [SerializeField, Min(0f)] private float _dashBreather = 1f;
    [Tooltip("Respiro en fase 3 (sin respiro: es la fase de desesperación)")]
    [SerializeField, Min(0f)] private float _dashBreatherFase3 = 0f;
    [SerializeField] private GameObject _stunVfx;
    [SerializeField] private float _stunTilt = 8f;

    [Header("Cooldowns")]
    [SerializeField] private float _cooldownMax = 3f;
    [SerializeField] private float _cooldownMin = 1f;

    [Header("Orbita Base")]
    [SerializeField] private float _baseOrbitRadius = 14f;
    [SerializeField] private float _baseOrbitSpeed = 15f;

    public int Fase => _fase;
    public bool LoopPaused { get; private set; }

    private float _orbitAngle = 0f;
    private bool _isBusy = false;
    private bool _dying = false;
    private int _attackIndex = 0;
    private int _fase = 1;

    private void Awake()
    {
        if (_poisonCannons == null) _poisonCannons = GetComponentInChildren<BossPoisonCannons>();
        if (_harpoon == null) _harpoon = GetComponentInChildren<BossHarpoon>();
        if (_tentacles == null) _tentacles = GetComponentInChildren<BossTentacles>();
        if (_tentacleSweep == null) _tentacleSweep = GetComponentInChildren<BossTentacleSweep>();
        if (_whirlpool == null) _whirlpool = GetComponentInChildren<BossWhirlpool>();
        if (_ghostFleet == null) _ghostFleet = GetComponentInChildren<BossGhostFleet>();
        if (_submerge == null) _submerge = GetComponentInChildren<BossSubmerge>();
        if (_poisonRing == null) _poisonRing = GetComponentInChildren<BossPoisonRing>();
        if (_cinematics == null) _cinematics = GetComponentInChildren<BossCinematics>();
    }

    private void OnEnable()
    {
        _attackIndex = 0;
        _isBusy = false;
        _dying = false;
        _fase = 1;
        LoopPaused = false;
        if (_fase2Vfx != null) _fase2Vfx.SetActive(false);
        if (_fase3Vfx != null) _fase3Vfx.SetActive(false);
        if (_stunVfx != null) _stunVfx.SetActive(false);
        _health.OnDeath += HandleDeath;

        Vector3 dir = transform.position - _player.position;
        dir.y = 0f;
        _orbitAngle = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        StartCoroutine(BossLoop());
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        _isBusy = false;
        if (_stunVfx != null) _stunVfx.SetActive(false);
        if (_poisonRing != null) _poisonRing.Deactivate();
        if (_health != null) _health.OnDeath -= HandleDeath;
    }

    private void Update()
    {
        if (!_isBusy && !_dying)
            DoBaseOrbit();
    }

    private void DoBaseOrbit()
    {
        Vector3 dir = (_player.position - transform.position);
        dir.y = 0f;

        float dist = dir.magnitude;
        if (dist > _baseOrbitRadius)
        {
            Vector3 targetPos = transform.position + dir.normalized * _baseOrbitSpeed * Time.deltaTime;
            transform.position = Vector3.Lerp(transform.position, targetPos, 0.1f);
        }

        if (dir.sqrMagnitude > 0.01f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 2f * Time.deltaTime);
        }
    }

    // ---------- loop ----------

    private IEnumerator BossLoop()
    {
        yield return null; // deja que el spawner lo posicione antes de la intro

        if (_playIntro && _cinematics != null)
        {
            _isBusy = true;
            yield return _cinematics.Intro();
            _isBusy = false;
        }
        else yield return new WaitForSeconds(2f);

        while (!_health.IsDead)
        {
            yield return new WaitForSeconds(GetCooldown());
            while (LoopPaused) yield return null;

            // cambios de fase
            if (_fase < 3 && _health.HealthPercent <= _fase3Threshold) yield return EnterFase(3);
            else if (_fase < 2 && _health.HealthPercent <= _fase2Threshold) yield return EnterFase(2);

            var sequence = _fase == 1 ? _fase1Order : _fase == 2 ? _fase2Order : _fase3Order;
            if (sequence == null || sequence.Length == 0) { yield return null; continue; }

            BossAttack attack = sequence[_attackIndex % sequence.Length];
            yield return RunAttack(attack);
            _attackIndex++;
        }
    }

    private IEnumerator RunAttack(BossAttack attack)
    {
        // los ataques "a distancia" dejan que el boss se siga moviendo
        _isBusy = UsesBody(attack);
        yield return ExecuteAttack(attack);
        _isBusy = false;
    }

    private bool UsesBody(BossAttack a)
    {
        switch (a)
        {
            case BossAttack.Tentacles:
            case BossAttack.TentacleSweep:
            case BossAttack.Whirlpool:
            case BossAttack.GhostBroadside:
            case BossAttack.Bombardment:
            case BossAttack.Cerco:
            case BossAttack.LineaFuego:
            case BossAttack.DashEnemies:
            case BossAttack.TentaclesAndCerco:
            case BossAttack.WhirlpoolAndBombardment:
            case BossAttack.SweepAndTentacles:
                return false;
            default:
                return true;
        }
    }

    private IEnumerator EnterFase(int fase)
    {
        _isBusy = true;
        int previous = _fase;
        _fase = fase;
        _attackIndex = 0;
        Debug.Log($"[FinalBoss] Fase {fase}");

        if (fase >= 2 && _fase2Vfx != null) _fase2Vfx.SetActive(true);

        if (fase == 3)
        {
            if (_fase3Vfx != null) _fase3Vfx.SetActive(true);
            if (_poisonRing != null) _poisonRing.Activate();
            if (_fase3SinkTarget != null && previous < 3) StartCoroutine(SinkModel());
            yield return new WaitForSeconds(_fase3Pause);
        }
        else if (fase == 2 && _fase2EntersWithSubmerge && _submerge != null)
        {
            // su movimiento estrella abre la fase 2
            _submerge.Fire(TentacleCount);
            yield return new WaitUntil(() => !_submerge.IsAttacking);
        }
        else
        {
            yield return new WaitForSeconds(_fase2Pause);
        }
        _isBusy = false;
    }

    // queda medio hundido y escorado
    private IEnumerator SinkModel()
    {
        Vector3 p0 = _fase3SinkTarget.localPosition;
        Quaternion r0 = _fase3SinkTarget.localRotation;
        Vector3 p1 = p0 - Vector3.up * _fase3SinkDepth;
        Quaternion r1 = r0 * Quaternion.Euler(0f, 0f, _fase3Tilt);
        float t = 0f;
        while (t < 1.5f)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / 1.5f);
            _fase3SinkTarget.localPosition = Vector3.Lerp(p0, p1, k);
            _fase3SinkTarget.localRotation = Quaternion.Slerp(r0, r1, k);
            yield return null;
        }
    }

    // ---------- ataques ----------

    private int TentacleCount => _fase == 1 ? _tentaclesFase1 : _fase == 2 ? _tentaclesFase2 : _tentaclesFase3;

    private IEnumerator ExecuteAttack(BossAttack attack)
    {
        switch (attack)
        {
            case BossAttack.Orbit:
                _orbitAttack.DoOrbitAttack();
                yield return new WaitUntil(() => !_orbitAttack.IsOrbiting);
                break;

            case BossAttack.Dash:
                yield return DoDash();
                break;

            case BossAttack.PoisonCannons:
                if (_poisonCannons == null) break;
                _poisonCannons.Fire();
                yield return new WaitUntil(() => !_poisonCannons.IsFiring);
                break;

            case BossAttack.Harpoon:
                if (_harpoon == null) break;
                _harpoon.Fire();
                yield return new WaitUntil(() => !_harpoon.IsAttacking);
                break;

            case BossAttack.Tentacles:
                if (_tentacles == null) break;
                _tentacles.Fire(TentacleCount);
                yield return new WaitUntil(() => !_tentacles.IsAttacking);
                break;

            case BossAttack.TentacleSweep:
                if (_tentacleSweep == null) break;
                _tentacleSweep.Fire();
                yield return new WaitUntil(() => !_tentacleSweep.IsAttacking);
                break;

            case BossAttack.Whirlpool:
                if (_whirlpool == null) break;
                _whirlpool.Fire();
                yield return new WaitUntil(() => !_whirlpool.IsAttacking);
                break;

            case BossAttack.GhostBroadside:
                if (_ghostFleet == null) break;
                _ghostFleet.FireBroadside();
                yield return new WaitUntil(() => !_ghostFleet.IsAttacking);
                break;

            case BossAttack.Bombardment:
                if (_ghostFleet == null) break;
                _ghostFleet.FireBombardment();
                yield return new WaitUntil(() => !_ghostFleet.IsAttacking);
                break;

            case BossAttack.Cerco:
                _spawnPattern.ExecuteCercoProgresivo();
                yield return new WaitForSeconds(5f);
                break;

            case BossAttack.LineaFuego:
                _spawnPattern.ExecuteLineaFuegoGroups();
                yield return new WaitForSeconds(4f);
                break;

            case BossAttack.DashEnemies:
                _spawnPattern.ExecutePattern();
                yield return new WaitForSeconds(4f);
                break;

            case BossAttack.Spin:
                if (_spinAttack == null) break;
                _spinAttack.DoSpinAttack();
                yield return new WaitUntil(() => !_spinAttack.IsSpinning);
                break;

            case BossAttack.Curtain:
                if (_curtainAttack == null) break;
                _curtainAttack.DoSpinGapAttack();
                yield return new WaitUntil(() => !_curtainAttack.IsSpinning);
                break;

            case BossAttack.Submerge:
                if (_submerge == null) break;
                _submerge.Fire(TentacleCount);
                yield return new WaitUntil(() => !_submerge.IsAttacking);
                break;

            // ---------- combos ----------

            case BossAttack.TentaclesAndCerco:
                yield return Parallel(BossAttack.Tentacles, BossAttack.Cerco);
                break;

            case BossAttack.HarpoonThenDash:
                yield return ExecuteAttack(BossAttack.Harpoon);
                yield return DoDash(); // te acaba de arrastrar: embestida sin respiro
                break;

            case BossAttack.TentaclesAndCannons:
                yield return Parallel(BossAttack.Tentacles, BossAttack.PoisonCannons);
                break;

            case BossAttack.WhirlpoolAndBombardment:
                yield return Parallel(BossAttack.Whirlpool, BossAttack.Bombardment);
                break;

            case BossAttack.SweepAndTentacles:
                yield return Parallel(BossAttack.TentacleSweep, BossAttack.Tentacles);
                break;

            case BossAttack.GhostBroadsideAndCannons:
                yield return Parallel(BossAttack.GhostBroadside, BossAttack.PoisonCannons);
                break;
        }
    }

    private IEnumerator Parallel(BossAttack a, BossAttack b)
    {
        int running = 2;
        StartCoroutine(Track(a, () => running--));
        StartCoroutine(Track(b, () => running--));
        while (running > 0) yield return null;
    }

    private IEnumerator Track(BossAttack a, System.Action done)
    {
        yield return ExecuteAttack(a);
        done();
    }

    private IEnumerator DoDash()
    {
        _dash.DoDash();
        yield return new WaitUntil(() => !_dash.IsDashing);
        float stun = _fase == 3 ? _dashBreatherFase3 : _dashBreather;
        if (stun > 0f) yield return Stun(stun);
    }

    // Queda encallado: no se mueve ni ataca, se inclina un poco. Es la ventana para pegarle.
    private IEnumerator Stun(float duration)
    {
        if (_stunVfx != null) _stunVfx.SetActive(true);

        Quaternion baseRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        Quaternion tilted = baseRot * Quaternion.Euler(0f, 0f, _stunTilt);
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = t < 0.2f ? t / 0.2f : (t > duration - 0.3f ? (duration - t) / 0.3f : 1f);
            float wobble = Mathf.Sin(t * 6f) * 0.15f;
            transform.rotation = Quaternion.SlerpUnclamped(baseRot, tilted, Mathf.Clamp01(k) + wobble * k);
            yield return null;
        }
        transform.rotation = baseRot;

        if (_stunVfx != null) _stunVfx.SetActive(false);
    }

    private float GetCooldown()
    {
        float hp = _health.HealthPercent;
        float cd = Mathf.Lerp(_cooldownMin, _cooldownMax, hp);
        if (_fase == 3) return cd * _fase3CooldownMultiplier;
        if (_fase == 2) return cd * _fase2CooldownMultiplier;
        return cd;
    }

    private void StopAllAttacks()
    {
        if (_harpoon != null) _harpoon.ResetAttack();
        if (_tentacles != null) _tentacles.ResetAttack();
        if (_tentacleSweep != null) _tentacleSweep.ResetAttack();
        if (_whirlpool != null) _whirlpool.ResetAttack();
        if (_ghostFleet != null) _ghostFleet.ResetAttack();
        if (_submerge != null) _submerge.ResetAttack();
        if (_poisonCannons != null) _poisonCannons.DespawnAll();
        if (_poisonRing != null) _poisonRing.Deactivate();
        if (_stunVfx != null) _stunVfx.SetActive(false);
    }

    private void HandleDeath()
    {
        StopAllCoroutines();
        StopAllAttacks();
        Debug.Log("[FinalBoss] Muerto.");
    }

    // La llama MortarBossHealth cuando la vida llega a 0: cinemática de muerte y después el cartel final
    public void EndCanvas()
    {
        if (_dying) return;
        _dying = true;
        StopAllCoroutines();
        StopAllAttacks();
        StartCoroutine(DeathRoutine(true));
    }

    private IEnumerator DeathRoutine(bool showCanvas)
    {
        _isBusy = true;
        if (_cinematics != null) yield return _cinematics.Death();
        if (showCanvas)
        {
            finalcanvas.SetActive(true);
            Time.timeScale = 0f;
        }
    }

    // ---------- debug (lo usa FinalBossDebugger) ----------

    public void Debug_SetLoopPaused(bool paused) => LoopPaused = paused;

    public void Debug_Attack(BossAttack attack)
    {
        if (_dying) return;
        StartCoroutine(Debug_AttackRoutine(attack));
    }

    private IEnumerator Debug_AttackRoutine(BossAttack attack)
    {
        bool wasPaused = LoopPaused;
        LoopPaused = true;
        yield return RunAttack(attack);
        LoopPaused = wasPaused;
    }

    public void Debug_SetFase(int fase)
    {
        if (_dying) return;
        StartCoroutine(EnterFase(Mathf.Clamp(fase, 1, 3)));
    }

    public void Debug_Intro()
    {
        if (_cinematics == null || _cinematics.IsPlaying) return;
        StartCoroutine(Debug_IntroRoutine());
    }

    private IEnumerator Debug_IntroRoutine()
    {
        bool wasPaused = LoopPaused;
        LoopPaused = true;
        _isBusy = true;
        yield return _cinematics.Intro();
        _isBusy = false;
        LoopPaused = wasPaused;
    }

    // Muestra la muerte y después vuelve a dejar al boss como estaba (sin cartel final)
    public void Debug_DeathPreview()
    {
        if (_cinematics == null || _cinematics.IsPlaying || _dying) return;
        StartCoroutine(Debug_DeathPreviewRoutine());
    }

    private IEnumerator Debug_DeathPreviewRoutine()
    {
        bool wasPaused = LoopPaused;
        LoopPaused = true;
        StopAllAttacks();
        Vector3 pos = transform.position;
        Quaternion rot = transform.rotation;
        _isBusy = true;
        yield return _cinematics.Death();
        transform.SetPositionAndRotation(pos, rot);
        _isBusy = false;
        LoopPaused = wasPaused;
    }

    public void Debug_Kill()
    {
        if (_health != null && !_health.IsDead) _health.TakeDamage(999999f);
    }

    public void Debug_Damage(float percent)
    {
        if (_health == null || _health.IsDead) return;
        float max = _health.GetCurrenHealt() / Mathf.Max(0.0001f, _health.HealthPercent);
        _health.TakeDamage(max * percent);
    }
}
