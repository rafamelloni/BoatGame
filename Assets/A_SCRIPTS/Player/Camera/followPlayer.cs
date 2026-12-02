using System.Collections;
using UnityEngine;

public class followPlayer : MonoBehaviour
{
    public Transform target;

    [Header("Follow Settings")]
    public Vector3 offset = new Vector3(0f, 15f, -15f);
    [SerializeField] private float smoothTime = 0.12f;
    [SerializeField] private float forwardCompensation = 3f;

    [Header("World Bounds")]
    public Vector2 minBounds = new Vector2(-50f, -50f);
    public Vector2 maxBounds = new Vector2(50f, 50f);

    [Header("Cannon Impact")]
    public float zoomPunchAmount = 2f;
    public float zoomPunchDuration = 0.4f;
    public float shakeStrength = 0.3f;
    public float shakeDuration = 0.3f;

    [HideInInspector] public float extraZoom = 0f; // lo setea SprintScreenFX: aleja la cámara (metros)

    private Quaternion fixedRotation;
    private Rigidbody _targetRb;

    // zoom punch
    private float _zoomOffset = 0f;
    private float _zoomVelocity = 0f;
    private float _zoomTimer = 0f;

    // shake
    private float _shakeTimer = 0f;
    private Vector3 _shakeOffset = Vector3.zero;
    private float _activeShakeStrength;
    private float _activeShakeDuration = 1f;

    // smooth follow
    private Vector3 _currentVelocity = Vector3.zero;

    // foco en un boss (intro): mientras está activo, el seguimiento normal se pausa
    private bool _focusActive;
    public bool IsFocusing => _focusActive;

    void Start()
    {
        fixedRotation = transform.rotation;
        if (target != null)
        {
            _targetRb = target.GetComponent<Rigidbody>();
            transform.position = target.position + offset;
        }
    }

    public void ApplyCannonImpact()
    {
        _zoomOffset = zoomPunchAmount;
        _zoomTimer = zoomPunchDuration;
        ApplyShake(shakeStrength, shakeDuration);
    }

    // Temblor con fuerza propia. Un temblor débil no corta a uno más fuerte que sigue activo.
    public void ApplyShake(float strength, float duration)
    {
        float current = _shakeTimer > 0f ? (_shakeTimer / _activeShakeDuration) * _activeShakeStrength : 0f;
        if (strength < current) return;

        _activeShakeStrength = strength;
        _activeShakeDuration = Mathf.Max(duration, 0.01f);
        _shakeTimer = _activeShakeDuration;
    }

    // ---------- FOCO EN BOSS ----------
    // Movimiento rápido de cámara hacia un punto (ej. el boss que acaba de llegar), zoom, y vuelta al player.
    // Usa tiempo real: si freezeGame es true pone Time.timeScale en 0 mientras dura (nada se mueve) y lo devuelve al final.
    public void PlayFocus(Transform focusTarget, float duration = 1.3f, float zoom = 0.45f, bool freezeGame = true)
    {
        if (focusTarget == null || _focusActive) return;
        StartCoroutine(FocusRoutine(focusTarget, duration, zoom, freezeGame));
    }

    private IEnumerator FocusRoutine(Transform focusTarget, float duration, float zoom, bool freezeGame)
    {
        _focusActive = true;
        float prevScale = Time.timeScale;
        if (freezeGame) Time.timeScale = 0f;

        float goTime = Mathf.Min(0.22f, duration * 0.2f);   // ida rapidísima
        float backTime = Mathf.Min(0.3f, duration * 0.25f); // vuelta
        float holdTime = Mathf.Max(0f, duration - goTime - backTime);

        Vector3 start = transform.position;
        // posición de zoom: mismo ángulo de cámara, pero mucho más cerca del boss
        Vector3 focusPos = focusTarget.position + offset * Mathf.Clamp(zoom, 0.1f, 1f);

        // ida (arranca de golpe y frena al llegar)
        float t = 0f;
        while (t < goTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / goTime);
            k = 1f - Mathf.Pow(1f - k, 3f);
            transform.position = Vector3.LerpUnclamped(start, focusPos, k);
            transform.rotation = fixedRotation;
            yield return null;
        }

        // quieto en el boss con un mini empuje de zoom
        t = 0f;
        while (t < holdTime)
        {
            t += Time.unscaledDeltaTime;
            float push = Mathf.Sin(Mathf.Clamp01(t / holdTime) * Mathf.PI) * 0.6f;
            transform.position = focusPos - offset.normalized * push;
            yield return null;
        }

        // vuelta a donde tendría que estar siguiendo al player
        Vector3 from = transform.position;
        t = 0f;
        while (t < backTime)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / backTime);
            k = k * k * (3f - 2f * k);
            transform.position = Vector3.Lerp(from, GetDesiredFollowPosition(), k);
            transform.rotation = fixedRotation;
            yield return null;
        }

        _currentVelocity = Vector3.zero;
        if (freezeGame && Mathf.Approximately(Time.timeScale, 0f)) Time.timeScale = prevScale > 0f ? prevScale : 1f;
        _focusActive = false;
    }

    private Vector3 GetDesiredFollowPosition()
    {
        if (target == null) return transform.position;
        Vector3 basePos = _targetRb != null ? _targetRb.position : target.position;
        Vector3 desiredPos = basePos + offset;
        desiredPos += Vector3.forward * (forwardCompensation * Mathf.Min(target.forward.z, 0f));
        desiredPos += offset.normalized * extraZoom;
        desiredPos.x = Mathf.Clamp(desiredPos.x, minBounds.x, maxBounds.x);
        desiredPos.z = Mathf.Clamp(desiredPos.z, minBounds.y, maxBounds.y);
        return desiredPos;
    }

    void FixedUpdate()
    {
        if (target == null || _focusActive) return;

        // --- ZOOM PUNCH ---
        if (_zoomTimer > 0f)
        {
            _zoomTimer -= Time.deltaTime;
            _zoomOffset = Mathf.SmoothDamp(_zoomOffset, 0f, ref _zoomVelocity, zoomPunchDuration);
        }
        else
        {
            _zoomOffset = 0f;
            _zoomVelocity = 0f;
        }

        // --- SHAKE ---
        if (_shakeTimer > 0f)
        {
            _shakeTimer -= Time.deltaTime;
            float strength = (_shakeTimer / _activeShakeDuration) * _activeShakeStrength;
            _shakeOffset = new Vector3(
                Random.Range(-strength, strength),
                0f,
                Random.Range(-strength, strength)
            );
        }
        else
        {
            _shakeOffset = Vector3.zero;
        }

        // --- DESIRED ---
        Vector3 basePos = _targetRb != null ? _targetRb.position : target.position;
        Vector3 desiredPos = basePos + offset;
        float compensation = forwardCompensation * Mathf.Min(target.forward.z, 0f);
        desiredPos += Vector3.forward * compensation;
        desiredPos.y += _zoomOffset;
        desiredPos += offset.normalized * extraZoom;
        desiredPos.x = Mathf.Clamp(desiredPos.x, minBounds.x, maxBounds.x);
        desiredPos.z = Mathf.Clamp(desiredPos.z, minBounds.y, maxBounds.y);

        // --- SMOOTH FOLLOW ---
        Vector3 smoothedPos = Vector3.SmoothDamp(transform.position, desiredPos, ref _currentVelocity, smoothTime);
        transform.position = smoothedPos + _shakeOffset;
        transform.rotation = fixedRotation;
    }
}