using UnityEngine;

// Sonido de juntar monedas. Se engancha solo al evento Coin.OnCoinCollected.
// No hace falta ponerlo en la escena: si no hay uno, se crea solo al cargar la escena.
// Si lo ponés en la escena (en cualquier objeto) podés ajustar los valores desde el Inspector.
//
// Los audios son tintineos metálicos muy agudos y cortos (~0,3 s), así que:
//  - arrancan un poco más graves que el original para que tengan más cuerpo,
//  - cada moneda seguida sube un escalón de una escala pentatónica (suena "musical", nunca desafina),
//  - si pasás un rato sin juntar, la escalera vuelve a empezar,
//  - cuando llegan muchas juntas (cofres) se escalonan para que suenen como un arpegio y no como ruido.
public class CoinPickupAudio : MonoBehaviour
{
    [SerializeField] private string _event = GameAudio.CoinPickup;
    [Range(0f, 1.5f)]
    [SerializeField] private float _volume = 0.8f;

    [Header("Escalera de pitch")]
    [Tooltip("Semitonos de la primera moneda respecto al original (negativo = más grave)")]
    [SerializeField] private float _baseSemitones = -4f;
    [Tooltip("Escalones (en semitonos sobre la base) que va subiendo con cada moneda seguida")]
    [SerializeField] private float[] _ladder = { 0f, 2f, 4f, 7f, 9f, 12f };
    [Tooltip("Segundos sin juntar monedas para que la escalera vuelva a empezar")]
    [SerializeField] private float _comboWindow = 0.7f;
    [Tooltip("Variación al azar en semitonos para que no suenen todas iguales")]
    [SerializeField] private float _randomSemitones = 0.15f;

    [Header("Muchas monedas juntas")]
    [Tooltip("Tiempo mínimo entre dos monedas: si llegan más rápido se encolan")]
    [SerializeField] private float _minGap = 0.055f;
    [Tooltip("Máximo de monedas encoladas (el resto no suena, pero igual cuentan)")]
    [SerializeField] private int _maxQueued = 6;
    [Tooltip("En la cima de la escalera baja un poco el volumen para que no canse")]
    [Range(0f, 1f)]
    [SerializeField] private float _topVolume = 0.8f;

    private static CoinPickupAudio _instance;
    private int _step;
    private float _lastCoin = -99f, _lastPlay = -99f;
    private int _queued;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (_instance != null || FindFirstObjectByType<CoinPickupAudio>() != null) return;
        new GameObject("CoinPickupAudio").AddComponent<CoinPickupAudio>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(this); return; }
        _instance = this;
    }

    private void OnEnable() => Coin.OnCoinCollected += OnCoin;
    private void OnDisable() => Coin.OnCoinCollected -= OnCoin;
    private void OnDestroy() { if (_instance == this) _instance = null; }

    private void OnCoin()
    {
        if (_queued < _maxQueued) _queued++;
    }

    private void Update()
    {
        if (_queued <= 0) return;
        float now = Time.unscaledTime;
        if (now - _lastPlay < _minGap) return;

        _queued--;
        if (now - _lastCoin > _comboWindow) _step = 0;
        _lastCoin = now;
        _lastPlay = now;

        int last = Mathf.Max(0, _ladder.Length - 1);
        int idx = Mathf.Min(_step, last);
        float semis = _baseSemitones + (_ladder.Length > 0 ? _ladder[idx] : 0f)
                      + Random.Range(-_randomSemitones, _randomSemitones);
        float pitch = Mathf.Pow(2f, semis / 12f);
        float vol = _volume * Mathf.Lerp(1f, _topVolume, last > 0 ? (float)idx / last : 0f);

        Vector3 pos = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
        GameAudio.Play(_event, pos, vol, pitch);
        _step++;
    }
}
