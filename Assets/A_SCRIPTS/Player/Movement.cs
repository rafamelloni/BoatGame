using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class Movement : MonoBehaviour
{
    private RT_PlayerStats _stats;
    private Rigidbody _rb;
    private DashMovement _dashMovement;
    private bool _sprintEnabled = true;

    public ParticleSystem trail;
    public ParticleSystem trailSprint;
    public ParticleSystem trailSprint1;
    public PlayerWaveMovement playerWave;

    [Header("Sprint")]
    public float sprintSpeedMultiplier = 1.5f;
    public float sprintMaxDuration = 5f;
    public float sprintRechargeRate = 1f;
    public float sprintDrainRate = 1f;
    public Image sprintBarImage;

    [Header("Bank/Tilt")]
    public float bankAngle = 15f;
    public float bankSpeed = 5f;
    private float _currentBankZ = 0f;

    private bool _isKnockedBack = false;
    // empujes externos que se suman al movimiento (ej. el remolino del Final Boss). Se consumen en cada FixedUpdate
    private Vector3 _externalVelocity;
    private Vector3 _knockbackVelocity;

    private float _sprintStamina;
    private bool _isSprinting = false;
    private float _currentSpeed = 0f;
    private float _smoothTurn = 0f;

    // Si está seteado reemplaza al teclado (lo usa el barco del menú). x = giro (-1..1), y = avance (0..1).
    public System.Func<Vector2> InputOverride;

    public float GetCurrentBankZ() => _currentBankZ;
    public bool IsSprinting => _isSprinting && _sprintEnabled;

    /// <summary>
    /// Qué tan rápido vas en relación a tu velocidad máxima (0 = parado, 1 = sprint a full).
    /// </summary>
    public float SpeedRatio
    {
        get
        {
            float maxSpeed = _stats != null ? _stats.moveSpeed * Mathf.Max(sprintSpeedMultiplier, 1f) : 1f;
            return maxSpeed > 0f ? Mathf.Clamp01(Mathf.Abs(_currentSpeed) / maxSpeed) : 0f;
        }
    }

    private void Awake()
    {
        _stats = GetComponent<RT_PlayerStats>();
        _rb = GetComponent<Rigidbody>();
        _sprintStamina = sprintMaxDuration;
        _dashMovement = GetComponent<DashMovement>();
    }

    private void Start()
    {
        SetMovementEnabled(false);
    }

    void Update()
    {
        if (!enabled) return;
        HandleSprint();

        Vector2 input = InputOverride != null
            ? InputOverride()
            : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        float vertical = Mathf.Clamp01(input.y);
        float horizontal = Mathf.Clamp(input.x, -1f, 1f);

        float targetTurn = horizontal * _stats.turnSpeed;
        _smoothTurn = Mathf.Lerp(_smoothTurn, targetTurn, Time.deltaTime * 5f);

        float dashMult = (_dashMovement != null && _dashMovement.IsDashing)
            ? _dashMovement.DashSpeedMultiplier
            : 1f;
        float sprintMult = (_isSprinting && _sprintEnabled) ? sprintSpeedMultiplier : 1f;
        float targetSpeed = _stats.moveSpeed * Mathf.Max(dashMult, sprintMult);

        if (vertical != 0)
        {
            trail.Play();
            _currentSpeed = Mathf.Lerp(_currentSpeed, vertical * targetSpeed, Time.deltaTime * _stats.acceleration);
        }
        else
        {
            trail.Stop();
            _currentSpeed = Mathf.Lerp(_currentSpeed, 0f, Time.deltaTime * _stats.deceleration);
        }

        if (sprintBarImage != null)
            sprintBarImage.fillAmount = _sprintStamina / sprintMaxDuration;
    }

    void FixedUpdate()
    {
        if (!enabled) return;
        _rb.angularVelocity = Vector3.zero; // siempre, sin condición
        _rb.linearVelocity = Vector3.zero;

        float newYaw = _rb.rotation.eulerAngles.y + _smoothTurn * Time.fixedDeltaTime;

        float targetBankZ = -(_smoothTurn / _stats.turnSpeed) * bankAngle;
        _currentBankZ = Mathf.Lerp(_currentBankZ, targetBankZ, Time.fixedDeltaTime * bankSpeed);

        Quaternion waveTilt = playerWave.GetWaveTilt(newYaw);
        Quaternion bankRot = Quaternion.Euler(0f, 0f, _currentBankZ);
        _rb.MoveRotation(waveTilt * bankRot);

        Vector3 move = _isKnockedBack
            ? _knockbackVelocity * Time.fixedDeltaTime
            : transform.forward * _currentSpeed * Time.fixedDeltaTime;

        move += _externalVelocity * Time.fixedDeltaTime;
        _externalVelocity = Vector3.zero;

        Vector3 newPos = _rb.position + move;
        newPos.y = playerWave.GetWaveY();
        _rb.MovePosition(newPos);
    }

    void HandleSprint()
    {
        if (!_sprintEnabled) return;

        bool shiftHeld = Input.GetKey(KeyCode.LeftShift);
        float vertical = Input.GetAxisRaw("Vertical");
        bool canSprint = _sprintStamina > 0f && vertical > 0f;

        if (shiftHeld && canSprint)
        {
            if (!_isSprinting)
            {
                _isSprinting = true;
                trailSprint.Play();
                trailSprint1.Play();
            }

            playerWave.ApplyForwardTilt(0.2f);

            _sprintStamina -= sprintDrainRate * Time.deltaTime;
            _sprintStamina = Mathf.Max(_sprintStamina, 0f);

            if (_sprintStamina <= 0f)
                StopSprint();
        }
        else
        {
            if (_isSprinting)
                StopSprint();

            if (!shiftHeld)
            {
                _sprintStamina += sprintRechargeRate * Time.deltaTime;
                _sprintStamina = Mathf.Min(_sprintStamina, sprintMaxDuration);
            }
        }
    }

    // Suma una velocidad externa solo para el próximo paso de física (llamar en cada FixedUpdate mientras dure)
    public void AddExternalVelocity(Vector3 velocity)
    {
        velocity.y = 0f;
        _externalVelocity += velocity;
    }

    public void ApplyKnockback(Vector3 direction, float force, float duration)
    {
        StartCoroutine(KnockbackRoutine(direction * force, duration));
    }

    private IEnumerator KnockbackRoutine(Vector3 velocity, float duration)
    {
        _isKnockedBack = true;
        _knockbackVelocity = velocity;
        _currentSpeed = 0f;
        if (_isSprinting) StopSprint();

        yield return new WaitForSeconds(duration);
        _knockbackVelocity = Vector3.zero;
        yield return new WaitForSeconds(0.2f);
        _isKnockedBack = false;
    }

    void StopSprint()
    {
        _isSprinting = false;
        trailSprint.Stop();
        trailSprint1.Stop();
    }

    public void SetSprintEnabled(bool value) => _sprintEnabled = value;

    public void SetMovementEnabled(bool enabled)
    {
        this.enabled = enabled;
        float targetY = 7.49f;
        Vector3 pos = _rb.position;
        pos.y = targetY;
        _rb.position = pos;
        playerWave.SetBaseHeight(targetY);
    }

    public void UpgradeSprintDuration()
    {
        sprintMaxDuration *= 2f;
        _sprintStamina = Mathf.Min(_sprintStamina * 2f, sprintMaxDuration);
    }
}