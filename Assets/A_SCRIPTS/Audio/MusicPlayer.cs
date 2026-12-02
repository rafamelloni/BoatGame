using System.Collections.Generic;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

// Música del juego (FMOD).
//  - Arranca con fade in y se corta con fade out (nada de cortes secos).
//  - Loopea (el loop lo arma el evento en FMOD Studio; acá además se reinicia si por algo termina).
//  - Baja el volumen cuando el juego está en pausa / pergamino de mejoras / intro de boss (Time.timeScale = 0)
//    y lo vuelve a subir suave al seguir.
//  - Crossfade: si se pide otra música mientras suena una, una baja mientras la otra sube.
// Agregalo a un objeto de la escena (ej. "Audio"). Desde código: MusicPlayer.Instance.Play("event:/Music/...").
public class MusicPlayer : MonoBehaviour
{
    public static MusicPlayer Instance { get; private set; }

    [Header("Música")]
    [Tooltip("Evento de música que arranca solo al empezar la escena")]
    [SerializeField] private string _eventPath = GameAudio.Music;
    [SerializeField] private bool _playOnStart = true;

    [Header("Volumen")]
    [Range(0f, 1f)]
    [SerializeField] private float _volume = 0.6f;

    [Header("Fades (segundos)")]
    [SerializeField, Min(0f)] private float _fadeIn = 2.5f;
    [SerializeField, Min(0f)] private float _fadeOut = 1.5f;

    [Header("Pausa")]
    [Tooltip("Baja la música cuando el juego está congelado (pausa, mejoras, intro de boss)")]
    [SerializeField] private bool _duckWhenPaused = true;
    [Tooltip("Volumen relativo en pausa (0.4 = 40% del volumen normal)")]
    [Range(0f, 1f)]
    [SerializeField] private float _pausedVolume = 0.4f;
    [Tooltip("Segundos que tarda en bajar/subir al pausar")]
    [SerializeField, Min(0.01f)] private float _duckTime = 0.4f;

    // una "voz" por cada música sonando (más de una solo durante un crossfade)
    private class Voice
    {
        public string path;
        public EventInstance instance;
        public float fade;        // 0..1
        public float fadeSpeed;   // por segundo (positivo sube, negativo baja)
        public bool stopping;
    }

    private readonly List<Voice> _voices = new();
    private float _duck = 1f;

    public string CurrentPath => _voices.Count > 0 && !_voices[_voices.Count - 1].stopping ? _voices[_voices.Count - 1].path : null;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void Start()
    {
        if (_playOnStart && !string.IsNullOrEmpty(_eventPath)) Play(_eventPath);
    }

    // Arranca una música con fade in. Si ya había otra, hace crossfade.
    public void Play(string path) => Play(path, _fadeIn);

    public void Play(string path, float fadeIn)
    {
        if (string.IsNullOrEmpty(path) || path == CurrentPath) return;

        // la que suena se va con fade out
        foreach (var v in _voices) if (!v.stopping) BeginStop(v, _fadeOut);

        EventInstance inst;
        try { inst = RuntimeManager.CreateInstance(path); }
        catch (EventNotFoundException)
        {
            Debug.LogWarning($"[MusicPlayer] No existe el evento {path}. ¿Compilaste los bancos en FMOD Studio (F7)?");
            return;
        }

        var voice = new Voice
        {
            path = path,
            instance = inst,
            fade = fadeIn > 0f ? 0f : 1f,
            fadeSpeed = fadeIn > 0f ? 1f / fadeIn : 0f
        };
        ApplyVolume(voice);
        inst.start();
        _voices.Add(voice);
    }

    // Corta la música con fade out
    public void Stop() => Stop(_fadeOut);

    public void Stop(float fadeOut)
    {
        foreach (var v in _voices) if (!v.stopping) BeginStop(v, fadeOut);
    }

    public void SetVolume(float volume) => _volume = Mathf.Clamp01(volume);

    private void BeginStop(Voice v, float fadeOut)
    {
        v.stopping = true;
        v.fadeSpeed = fadeOut > 0f ? -1f / fadeOut : -1000f;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime; // sigue funcionando con el juego congelado

        // pausa: baja suave
        float duckTarget = _duckWhenPaused && Time.timeScale <= 0.0001f ? _pausedVolume : 1f;
        _duck = Mathf.MoveTowards(_duck, duckTarget, dt / _duckTime);

        for (int i = _voices.Count - 1; i >= 0; i--)
        {
            var v = _voices[i];
            v.fade = Mathf.Clamp01(v.fade + v.fadeSpeed * dt);

            if (v.stopping && v.fade <= 0f)
            {
                v.instance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
                v.instance.release();
                _voices.RemoveAt(i);
                continue;
            }

            ApplyVolume(v);

            // si el evento terminó (ej. no tiene loop armado), lo vuelvo a arrancar
            if (!v.stopping)
            {
                v.instance.getPlaybackState(out PLAYBACK_STATE state);
                if (state == PLAYBACK_STATE.STOPPED) v.instance.start();
            }
        }
    }

    private void ApplyVolume(Voice v)
    {
        // curva suave para que el fade suene natural (el oído es logarítmico)
        float f = v.fade * v.fade;
        v.instance.setVolume(_volume * _duck * f);
    }

    private void OnDestroy()
    {
        foreach (var v in _voices)
        {
            v.instance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            v.instance.release();
        }
        _voices.Clear();
        if (Instance == this) Instance = null;
    }
}
