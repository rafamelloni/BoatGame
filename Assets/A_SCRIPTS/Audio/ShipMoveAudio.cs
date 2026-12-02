using FMOD.Studio;
using FMODUnity;
using UnityEngine;

// Todo el sonido del barco navegando. Va en el player (el mismo objeto que tiene Movement).
// Capas, todas siguen la velocidad del barco (0 = quieto, 1 = sprint a full):
//  - Navegar (Movew): loop que suena al moverse, más fuerte y agudo con sprint.
//  - Viento: loop que está siempre, bajito quieto y se intensifica al moverse.
//  - Salpicadas: cortas (0,5 s), suenan seguido mientras navegás; más seguido cuanto más rápido.
//  - Crujidos de madera: largos y fuertes, suenan de vez en cuando y más bajos.
//  - Olas rompiendo: contra el casco, más seguido navegando y alguna suelta con el barco quieto.
//  - Vela: flamea fuerte al arrancar a navegar, al girar de golpe y cada tanto a velocidad (feedback).
// Con el juego congelado (pausa, mejoras, intro de boss) todo baja.
public class ShipMoveAudio : MonoBehaviour
{
    [Tooltip("Vacío = lo busca en este objeto o sus padres")]
    [SerializeField] private Movement _movement;

    [Header("Navegar (loop)")]
    [SerializeField] private string _moveEvent = GameAudio.ShipMove;
    [Range(0f, 1f)]
    [SerializeField] private float _moveMaxVolume = 0.7f;
    [Tooltip("Volumen según la velocidad (0 = quieto, 1 = sprint)")]
    [SerializeField] private AnimationCurve _moveVolumeBySpeed = new AnimationCurve(
        new Keyframe(0f, 0f), new Keyframe(0.15f, 0.35f), new Keyframe(0.65f, 0.8f), new Keyframe(1f, 1f));
    [SerializeField] private float _movePitchStopped = 0.9f;
    [SerializeField] private float _movePitchMax = 1.12f;

    [Header("Viento (loop, siempre)")]
    [SerializeField] private string _windEvent = GameAudio.Wind;
    [Tooltip("Volumen del viento con el barco quieto")]
    [Range(0f, 1f)]
    [SerializeField] private float _windIdleVolume = 0.18f;
    [Tooltip("Volumen del viento a toda velocidad")]
    [Range(0f, 1f)]
    [SerializeField] private float _windMaxVolume = 0.6f;
    [SerializeField] private float _windPitchStopped = 0.95f;
    [SerializeField] private float _windPitchMax = 1.08f;

    [Header("Salpicadas (cortas, seguido)")]
    [SerializeField] private string _splashEvent = GameAudio.WaterSplash;
    [Range(0f, 1f)]
    [SerializeField] private float _splashVolume = 0.55f;
    [Tooltip("Debajo de esta velocidad no salpica")]
    [Range(0f, 1f)]
    [SerializeField] private float _splashMinSpeed = 0.15f;
    [Tooltip("Segundos entre salpicadas yendo despacio (min, max)")]
    [SerializeField] private Vector2 _splashIntervalSlow = new Vector2(1.4f, 2.2f);
    [Tooltip("Segundos entre salpicadas a toda velocidad (min, max)")]
    [SerializeField] private Vector2 _splashIntervalFast = new Vector2(0.45f, 0.9f);

    [Header("Crujidos de madera (largos, de vez en cuando)")]
    [SerializeField] private string _woodEvent = GameAudio.WoodCrack;
    [Tooltip("Más bajo que el resto: son sonidos fuertes")]
    [Range(0f, 1f)]
    [SerializeField] private float _woodVolume = 0.3f;
    [Tooltip("Debajo de esta velocidad no cruje")]
    [Range(0f, 1f)]
    [SerializeField] private float _woodMinSpeed = 0.3f;
    [Tooltip("Segundos entre crujidos (min, max). A más velocidad, más cerca del mínimo")]
    [SerializeField] private Vector2 _woodInterval = new Vector2(7f, 14f);

    [Header("Olas rompiendo")]
    [SerializeField] private string _wavesEvent = GameAudio.WavesBreaking;
    [Tooltip("Volumen a toda velocidad")]
    [Range(0f, 1.5f)]
    [SerializeField] private float _wavesVolume = 0.65f;
    [Tooltip("Volumen con el barco quieto (olitas sueltas)")]
    [Range(0f, 1f)]
    [SerializeField] private float _wavesIdleVolume = 0.3f;
    [Tooltip("Segundos entre olas con el barco quieto (min, max)")]
    [SerializeField] private Vector2 _wavesIntervalIdle = new Vector2(5f, 9f);
    [Tooltip("Segundos entre olas a toda velocidad (min, max)")]
    [SerializeField] private Vector2 _wavesIntervalFast = new Vector2(1.3f, 2.5f);

    [Header("Vela (fuerte, feedback)")]
    [SerializeField] private string _sailEvent = GameAudio.SailFlutter;
    [Tooltip("Por encima de 1 suena más fuerte que el archivo original")]
    [Range(0f, 2f)]
    [SerializeField] private float _sailVolume = 1.2f;
    [Tooltip("Suena cuando la velocidad pasa este valor desde quieto (arrancar a navegar)")]
    [Range(0f, 1f)]
    [SerializeField] private float _sailStartSpeed = 0.35f;
    [Tooltip("Suena al girar más rápido que esto (grados por segundo)")]
    [SerializeField] private float _sailTurnSpeed = 90f;
    [Tooltip("Debajo de esta velocidad no suena al girar ni sola")]
    [Range(0f, 1f)]
    [SerializeField] private float _sailMinSpeed = 0.25f;
    [Tooltip("Segundos entre flameos sueltos navegando (min, max)")]
    [SerializeField] private Vector2 _sailInterval = new Vector2(6f, 11f);
    [Tooltip("Tiempo mínimo entre dos flameos (los archivos duran 5 s)")]
    [SerializeField] private float _sailMinGap = 2.5f;

    [Header("Suavizado")]
    [SerializeField, Min(0.01f)] private float _riseTime = 0.35f;
    [SerializeField, Min(0.01f)] private float _fallTime = 0.8f;

    private EventInstance _move, _wind;
    private bool _moveOk, _windOk;
    private float _speed;          // velocidad suavizada 0..1
    private float _pausedFactor = 1f;
    private float _movePitch = 1f, _windPitch = 1f;
    private float _nextSplash, _nextWood;
    private float _nextWaves;
    private float _nextSail, _lastSail = -99f, _lastYaw;
    private bool _wasSailing;

    private void Awake()
    {
        if (_movement == null) _movement = GetComponentInParent<Movement>();
    }

    private void OnEnable()
    {
        _moveOk = StartLoop(_moveEvent, out _move);
        _windOk = StartLoop(_windEvent, out _wind);
        _nextSplash = Time.time + 1f;
        _nextWood = Time.time + Random.Range(_woodInterval.x, _woodInterval.y);
        _nextSail = Time.time + Random.Range(_sailInterval.x, _sailInterval.y);
        _nextWaves = Time.time + Random.Range(1f, 3f);
        _lastYaw = YawOf(transform);
        _wasSailing = false;
    }

    private static float YawOf(Transform t)
    {
        Vector3 f = t.forward; f.y = 0f;
        return f.sqrMagnitude > 0.0001f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : 0f;
    }

    private bool StartLoop(string path, out EventInstance inst)
    {
        inst = default;
        if (string.IsNullOrEmpty(path)) return false;
        try
        {
            inst = RuntimeManager.CreateInstance(path);
            inst.setVolume(0f);
            inst.start();
            return true;
        }
        catch (EventNotFoundException)
        {
            Debug.LogWarning($"[ShipMoveAudio] No existe el evento {path}. ¿Compilaste los bancos en FMOD Studio (F7)?");
            return false;
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bool paused = Time.timeScale <= 0.0001f;

        // velocidad suavizada (sube rápido, baja más lento)
        float rawSpeed = _movement != null && _movement.enabled && !paused ? _movement.SpeedRatio : 0f;
        float t = rawSpeed > _speed ? _riseTime : _fallTime;
        _speed = Mathf.MoveTowards(_speed, rawSpeed, dt / t);

        // con el juego congelado baja todo (el viento queda bajito)
        _pausedFactor = Mathf.MoveTowards(_pausedFactor, paused ? 0.3f : 1f, dt / 0.4f);

        // navegar
        if (_moveOk)
        {
            _movePitch = Mathf.Lerp(_movePitch, Mathf.Lerp(_movePitchStopped, _movePitchMax, _speed), dt * 3f);
            _move.setVolume(_moveVolumeBySpeed.Evaluate(_speed) * _moveMaxVolume * _pausedFactor);
            _move.setPitch(_movePitch);
            KeepLooping(_move);
        }

        // viento: siempre, se intensifica con la velocidad
        if (_windOk)
        {
            _windPitch = Mathf.Lerp(_windPitch, Mathf.Lerp(_windPitchStopped, _windPitchMax, _speed), dt * 2f);
            _wind.setVolume(Mathf.Lerp(_windIdleVolume, _windMaxVolume, _speed) * _pausedFactor);
            _wind.setPitch(_windPitch);
            KeepLooping(_wind);
        }

        if (paused) return;

        UpdateSail();

        // olas rompiendo: siempre algo, más seguido y fuerte cuanto más rápido
        if (Time.time >= _nextWaves)
        {
            GameAudio.Play(_wavesEvent, transform.position, Mathf.Lerp(_wavesIdleVolume, _wavesVolume, _speed));
            Vector2 range = Vector2.Lerp(_wavesIntervalIdle, _wavesIntervalFast, _speed);
            _nextWaves = Time.time + Random.Range(range.x, range.y);
        }

        // salpicadas: más seguido cuanto más rápido
        if (_speed >= _splashMinSpeed && Time.time >= _nextSplash)
        {
            float k = Mathf.InverseLerp(_splashMinSpeed, 1f, _speed);
            GameAudio.Play(_splashEvent, transform.position, _splashVolume * Mathf.Lerp(0.5f, 1f, k));
            Vector2 range = Vector2.Lerp(_splashIntervalSlow, _splashIntervalFast, k);
            _nextSplash = Time.time + Random.Range(range.x, range.y);
        }

        // crujidos: de vez en cuando, un poco más seguido a toda velocidad
        if (Time.time >= _nextWood)
        {
            if (_speed >= _woodMinSpeed)
                GameAudio.Play(_woodEvent, transform.position, _woodVolume * Mathf.Lerp(0.7f, 1f, _speed));
            float k = Mathf.InverseLerp(_woodMinSpeed, 1f, _speed);
            _nextWood = Time.time + Mathf.Lerp(_woodInterval.y, _woodInterval.x, k) * Random.Range(0.8f, 1.2f);
        }
    }

    // vela: al arrancar a navegar, al girar de golpe y cada tanto a velocidad
    private void UpdateSail()
    {
        float yaw = YawOf(transform);
        float turnRate = Time.deltaTime > 0f ? Mathf.Abs(Mathf.DeltaAngle(_lastYaw, yaw)) / Time.deltaTime : 0f;
        _lastYaw = yaw;

        bool canPlay = Time.time - _lastSail >= _sailMinGap;

        // arrancar: pasa el umbral desde (casi) quieto
        bool sailing = _speed >= _sailStartSpeed;
        if (sailing && !_wasSailing && canPlay) { PlaySail(1f); canPlay = false; }
        if (_speed < _sailStartSpeed * 0.5f) _wasSailing = false;
        else if (sailing) _wasSailing = true;

        // giro brusco
        if (canPlay && _speed >= _sailMinSpeed && turnRate >= _sailTurnSpeed) { PlaySail(1f); canPlay = false; }

        // suelto, navegando
        if (Time.time >= _nextSail)
        {
            if (canPlay && _speed >= _sailMinSpeed) PlaySail(Mathf.Lerp(0.7f, 1f, _speed));
            _nextSail = Time.time + Random.Range(_sailInterval.x, _sailInterval.y);
        }
    }

    private void PlaySail(float k)
    {
        GameAudio.Play(_sailEvent, transform.position, _sailVolume * k);
        _lastSail = Time.time;
        _nextSail = Time.time + Random.Range(_sailInterval.x, _sailInterval.y);
    }

    // si el evento no tiene loop armado y terminó, lo vuelvo a arrancar
    private static void KeepLooping(EventInstance inst)
    {
        inst.getPlaybackState(out PLAYBACK_STATE state);
        if (state == PLAYBACK_STATE.STOPPED) inst.start();
    }

    private void OnDisable()
    {
        if (_moveOk) { _move.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT); _move.release(); _moveOk = false; }
        if (_windOk) { _wind.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT); _wind.release(); _windOk = false; }
        _speed = 0f;
    }
}
