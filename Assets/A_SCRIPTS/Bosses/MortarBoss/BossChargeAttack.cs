using System;
using System.Collections;
using UnityEngine;

// Carga del MortarBoss: se te acerca rápido hasta _stopDistance mientras la torreta (hijo) gira en Y.
//  - SpinAndFire: va disparando los cañones mientras se acerca (espiral de balas).
//  - SpinThenFire: gira sin disparar y cuando llega te descarga varias ráfagas seguidas.
// Los cañones disparan hacia su +X local (point.right), así que la dirección la da el giro.
public class BossChargeAttack : MonoBehaviour
{
    public enum ChargeMode { SpinAndFire, SpinThenFire }

    [Header("Modo por defecto (DoCharge sin parámetro, lo usa el MiniMortarBoss)")]
    [SerializeField] private ChargeMode _defaultMode = ChargeMode.SpinThenFire;

    [Header("Acercamiento")]
    [SerializeField] private float _moveSpeed = 10f;
    [Tooltip("Se frena a esta distancia del player")]
    [SerializeField] private float _stopDistance = 6f;
    [Tooltip("Si no llega en este tiempo corta igual (por si te escapás)")]
    [SerializeField] private float _maxApproachTime = 3.5f;
    [SerializeField] private float _rotationOffset = 0f;

    [Header("Torreta")]
    [Tooltip("El hijo con los cañones que gira en Y. Los Shoot Points tienen que ser hijos de este")]
    [SerializeField] private Transform _turret;
    [Tooltip("Grados por segundo")]
    [SerializeField] private float _spinSpeed = 300f;
    [Tooltip("Segundos que tarda en llegar a la velocidad máxima de giro (y en frenar)")]
    [SerializeField, Min(0.01f)] private float _spinUpTime = 0.4f;

    [Header("Disparo")]
    [SerializeField] private BulletFactory _factory;
    [SerializeField] private SO_CannonData _cannonData;
    [SerializeField] private Transform[] _shootPoints;

    [Header("SpinAndFire (dispara mientras se acerca: más tranquilo)")]
    [Tooltip("Velocidad de acercamiento en este modo (más lento que la carga normal)")]
    [SerializeField] private float _spinFireMoveSpeed = 6f;
    [Tooltip("Grados por segundo de la torreta en este modo (más lento = espiral más abierta y fácil de leer)")]
    [SerializeField] private float _spinFireSpinSpeed = 120f;
    [Tooltip("Cada cuánto disparan todos los cañones mientras se acerca")]
    [SerializeField, Min(0.05f)] private float _spinFireInterval = 0.6f;
    [Tooltip("Cuánto sigue girando al llegar antes de frenar")]
    [SerializeField, Min(0f)] private float _recoverTime = 0.4f;

    [Header("SpinThenFire")]
    [Tooltip("Ráfagas que tira al llegar (sigue girando entre una y otra)")]
    [SerializeField, Min(1)] private int _arrivalBursts = 5;
    [SerializeField, Min(0f)] private float _timeBetweenArrivalBursts = 0.15f;
    [Tooltip("Cuánto sigue girando al llegar antes de la primera ráfaga (telegraph)")]
    [SerializeField, Min(0f)] private float _arrivalWindup = 0.25f;
    [Tooltip("Pausa con la torreta frenada después de cada ráfaga, antes de volver a girar")]
    [SerializeField, Min(0f)] private float _pauseAfterBurst = 0.2f;

    [Header("Referencias")]
    [SerializeField] private Transform _player;

    public bool IsCharging { get; private set; } = false;
    public event Action OnChargeComplete;

    private RT_CannonData _rtCannonData;
    private BossMovement _movement;
    private FakeWaveMovement _wave;
    private float _currentSpin;

    // giro de la torreta en espacio local (así no se rompe cuando el barco se inclina con las olas)
    private float _turretYaw;
    private Quaternion _turretBaseRot;
    private Transform[] _looseSP;          // shoot points que NO son hijos de la torreta
    private Vector3[] _looseBasePos;
    private Quaternion[] _looseBaseRot;

    private void Awake()
    {
        _rtCannonData = new RT_CannonData(_cannonData);
        _movement = GetComponent<BossMovement>();
        _wave = GetComponent<FakeWaveMovement>();
        CacheTurret();
    }

    private void CacheTurret()
    {
        if (_turret == null) return;
        _turretYaw = 0f;
        _turretBaseRot = _turret.localRotation;

        var sp = new System.Collections.Generic.List<Transform>();
        if (_shootPoints != null)
            foreach (var p in _shootPoints)
                if (p != null && !p.IsChildOf(_turret)) sp.Add(p);

        _looseSP = sp.ToArray();
        _looseBasePos = new Vector3[_looseSP.Length];
        _looseBaseRot = new Quaternion[_looseSP.Length];
        for (int i = 0; i < _looseSP.Length; i++)
        {
            // los paso al espacio del padre de la torreta para girarlos igual que ella
            Transform frame = _turret.parent;
            Vector3 worldPos = _looseSP[i].position;
            Quaternion worldRot = _looseSP[i].rotation;
            _looseBasePos[i] = frame != null ? frame.InverseTransformPoint(worldPos) : worldPos;
            _looseBaseRot[i] = frame != null ? Quaternion.Inverse(frame.rotation) * worldRot : worldRot;
        }
    }

    private void OnDisable()
    {
        // si se apaga a mitad de carga, que el controller no quede esperando para siempre
        IsCharging = false;
        _currentSpin = 0f;
    }

    public void DoCharge() => DoCharge(_defaultMode);

    public void DoCharge(ChargeMode mode)
    {
        if (IsCharging || _player == null) return;
        StartCoroutine(ChargeRoutine(mode));
    }

    private IEnumerator ChargeRoutine(ChargeMode mode)
    {
        IsCharging = true;
        _currentSpin = 0f;
        if (_movement != null) _movement.Paused = true;

        bool firing = mode == ChargeMode.SpinAndFire;
        float moveSpeed = firing ? _spinFireMoveSpeed : _moveSpeed;
        float spinSpeed = firing ? _spinFireSpinSpeed : _spinSpeed;

        // ── 1. Acercarse girando ────────────────────────────────────────────
        float elapsed = 0f;
        float fireTimer = 0f;
        while (elapsed < _maxApproachTime)
        {
            Vector3 dir = _player.position - transform.position;
            dir.y = 0f;
            if (dir.magnitude <= _stopDistance) break;

            transform.position += dir.normalized * moveSpeed * Time.deltaTime;
            float yaw = Quaternion.LookRotation(dir.normalized).eulerAngles.y + _rotationOffset;
            BossMovement.SetYaw(transform, _wave, yaw);
            Spin(spinSpeed);

            if (firing)
            {
                fireTimer += Time.deltaTime;
                if (fireTimer >= _spinFireInterval)
                {
                    fireTimer -= _spinFireInterval;
                    ShootAllCannons();
                }
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        // ── 2. Al llegar ────────────────────────────────────────────────────
        if (mode == ChargeMode.SpinThenFire)
        {
            // sigue girando y frena en seco justo cuando un cañón queda mirándote, ahí dispara
            yield return SpinFor(_arrivalWindup, spinSpeed);
            for (int i = 0; i < _arrivalBursts; i++)
            {
                yield return SpinUntilAligned(spinSpeed);
                ShootAllCannons();
                if (_pauseAfterBurst > 0f) yield return new WaitForSeconds(_pauseAfterBurst);
                if (_timeBetweenArrivalBursts > 0f) yield return SpinFor(_timeBetweenArrivalBursts, spinSpeed);
            }
        }
        else
        {
            ShootAllCannons(); // remate al llegar (y por si ya estaba cerca y no disparó nunca)
            yield return SpinFor(_recoverTime, spinSpeed);
        }

        // ── 3. Frenar el giro y volver al movimiento normal ────────────────
        while (_currentSpin > 0.01f)
        {
            Spin(0f);
            yield return null;
        }
        _currentSpin = 0f;

        if (_movement != null) _movement.Paused = false;
        IsCharging = false;
        OnChargeComplete?.Invoke();
    }

    private IEnumerator SpinFor(float duration, float speed)
    {
        float t = 0f;
        while (t < duration)
        {
            Spin(speed);
            t += Time.deltaTime;
            yield return null;
        }
    }

    // Sigue girando para el mismo lado (sin volver para atrás) y frena en seco
    // en el momento en que algún cañón queda apuntando al player.
    private IEnumerator SpinUntilAligned(float speed)
    {
        float safety = 3f; // por si algo raro, que no quede girando para siempre
        while (safety > 0f)
        {
            float accel = _spinSpeed / _spinUpTime;
            _currentSpin = Mathf.MoveTowards(_currentSpin, speed, accel * Time.deltaTime);
            float step = Mathf.Max(_currentSpin, speed * 0.25f) * Time.deltaTime;

            float ahead = GetAimAhead();
            if (step >= ahead)
            {
                RotateTurret(ahead);
                RotateTurret(GetAimDelta()); // corrección mínima porque el SP también se mueve al girar
                _currentSpin = 0f;           // frenado en seco
                yield break;
            }

            RotateTurret(step);
            safety -= Time.deltaTime;
            yield return null;
        }
        _currentSpin = 0f;
    }

    // Cuántos grados le faltan (girando hacia adelante) al primer cañón que va a quedar mirando al player
    private float GetAimAhead()
    {
        if (_player == null || _shootPoints == null) return 0f;

        float best = float.MaxValue;
        foreach (var point in _shootPoints)
        {
            if (point == null) continue;

            Vector3 shootDir = point.right;
            shootDir.y = 0f;
            Vector3 toPlayer = _player.position - point.position;
            toPlayer.y = 0f;
            if (shootDir.sqrMagnitude < 0.0001f || toPlayer.sqrMagnitude < 0.0001f) continue;

            float a = Vector3.SignedAngle(shootDir, toPlayer, Vector3.up);
            if (a < 0f) a += 360f;
            if (a < best) best = a;
        }
        return best == float.MaxValue ? 0f : best;
    }

    // Ángulo (en Y, mundo) que le falta a la torreta para que el cañón más alineado apunte al player
    private float GetAimDelta()
    {
        if (_turret == null || _player == null || _shootPoints == null) return 0f;

        float best = 0f;
        bool found = false;
        foreach (var point in _shootPoints)
        {
            if (point == null) continue;

            Vector3 shootDir = point.right;
            shootDir.y = 0f;
            Vector3 toPlayer = _player.position - point.position;
            toPlayer.y = 0f;
            if (shootDir.sqrMagnitude < 0.0001f || toPlayer.sqrMagnitude < 0.0001f) continue;

            float a = Vector3.SignedAngle(shootDir, toPlayer, Vector3.up);
            if (!found || Mathf.Abs(a) < Mathf.Abs(best)) { best = a; found = true; }
        }
        return best;
    }

    // acelera/frena hacia targetSpeed y rota la torreta
    private void Spin(float targetSpeed)
    {
        float accel = _spinSpeed / _spinUpTime;
        _currentSpin = Mathf.MoveTowards(_currentSpin, targetSpeed, accel * Time.deltaTime);
        RotateTurret(_currentSpin * Time.deltaTime);
    }

    // Gira la torreta en su Y local (el "piso" del barco) y arrastra con ella los Shoot Points que no
    // sean hijos suyos. Todo se calcula en espacio local, así el FakeWaveMovement puede inclinar el barco
    // sin que se acumulen errores ni se tuerza la torreta.
    private void RotateTurret(float angle)
    {
        if (_turret == null || Mathf.Approximately(angle, 0f)) return;
        _turretYaw = Mathf.Repeat(_turretYaw + angle, 360f);
        ApplyTurret();
    }

    private void ApplyTurret()
    {
        if (_turret == null) return;

        Quaternion q = Quaternion.AngleAxis(_turretYaw, Vector3.up);
        _turret.localRotation = q * _turretBaseRot;

        if (_looseSP == null) return;
        Transform frame = _turret.parent;
        Vector3 pivot = _turret.localPosition;
        for (int i = 0; i < _looseSP.Length; i++)
        {
            var p = _looseSP[i];
            if (p == null) continue;
            Vector3 localPos = pivot + q * (_looseBasePos[i] - pivot);
            Quaternion localRot = q * _looseBaseRot[i];
            if (frame != null)
            {
                p.position = frame.TransformPoint(localPos);
                p.rotation = frame.rotation * localRot;
            }
            else
            {
                p.position = localPos;
                p.rotation = localRot;
            }
        }
    }

    private void LateUpdate()
    {
        // los SP sueltos no siguen solos a la torreta: los reacomodo después de que la ola movió el barco
        if (_looseSP != null && _looseSP.Length > 0) ApplyTurret();
    }

    private void ShootAllCannons()
    {
        if (_shootPoints == null) return;

        foreach (var point in _shootPoints)
        {
            if (point == null) continue;

            var bullet = _factory.Create() as CannonBulletBoss;
            if (bullet == null) continue;

            bullet.Setup(point, _rtCannonData, point.right); // dirección actual del cañón (gira con la torreta)
        }
    }

    public void ResetBoss()
    {
        StopAllCoroutines();
        IsCharging = false;
        _currentSpin = 0f;
        if (_movement != null) _movement.Paused = false;
    }
}
