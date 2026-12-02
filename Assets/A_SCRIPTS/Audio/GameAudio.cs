using System.Collections.Generic;
using FMODUnity;
using UnityEngine;

// Punto único para reproducir sonidos de FMOD desde cualquier script.
// Uso: GameAudio.Play(GameAudio.CannonFire, transform.position);
// Los paths tienen que coincidir con los eventos de FMOD Studio (los crea el script BoatGame_CreateEvents).
public static class GameAudio
{
    // ---------- eventos ----------
    public const string CannonFire = "event:/SFX/CannonFire";
    public const string ShipMove = "event:/SFX/ShipMove";
    public const string WaterSplash = "event:/SFX/WaterSplash";
    public const string WoodCrack = "event:/SFX/WoodCrack";
    public const string Wind = "event:/SFX/Wind";
    public const string SailFlutter = "event:/SFX/SailFlutter";
    public const string WavesBreaking = "event:/SFX/WavesBreaking";
    public const string CoinPickup = "event:/SFX/CoinPickup";
    public const string Music = "event:/Music/MusicTest";

    // mínimo de tiempo entre dos reproducciones del mismo evento (evita que 10 explosiones juntas saturen)
    private const float MinInterval = 0.04f;

    private static readonly Dictionary<string, float> _lastPlay = new();
    private static readonly HashSet<string> _missing = new();

    public static void Play(string path, Vector3 position)
    {
        if (string.IsNullOrEmpty(path) || _missing.Contains(path)) return;

        float now = Time.unscaledTime;
        if (_lastPlay.TryGetValue(path, out float last) && now - last < MinInterval) return;
        _lastPlay[path] = now;

        try
        {
            RuntimeManager.PlayOneShot(path, position);
        }
        catch (EventNotFoundException)
        {
            // avisa una sola vez por evento que falta (ej. todavía no se compilaron los bancos)
            _missing.Add(path);
            Debug.LogWarning($"[GameAudio] No existe el evento {path}. ¿Compilaste los bancos en FMOD Studio (F7)?");
        }
    }

    public static void Play(string path) => Play(path, Vector3.zero);

    // con volumen propio (0..1), para sonidos que dependen de algo (ej. la velocidad del barco)
    public static void Play(string path, Vector3 position, float volume) => Play(path, position, volume, 1f);

    // con volumen y pitch propios (pitch 1 = normal, 2 = una octava arriba)
    public static void Play(string path, Vector3 position, float volume, float pitch)
    {
        if (string.IsNullOrEmpty(path) || _missing.Contains(path) || volume <= 0.001f) return;
        try
        {
            var inst = RuntimeManager.CreateInstance(path);
            inst.set3DAttributes(RuntimeUtils.To3DAttributes(position));
            inst.setVolume(volume);
            if (!Mathf.Approximately(pitch, 1f)) inst.setPitch(pitch);
            inst.start();
            inst.release(); // se libera sola cuando termina de sonar
        }
        catch (EventNotFoundException)
        {
            _missing.Add(path);
            Debug.LogWarning($"[GameAudio] No existe el evento {path}. ¿Compilaste los bancos en FMOD Studio (F7)?");
        }
    }

    // por si se recompilan los bancos con el juego abierto
    public static void ClearMissing() => _missing.Clear();
}
