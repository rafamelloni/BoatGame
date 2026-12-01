using UnityEngine;

public class PoisonZone : MonoBehaviour
{
    [SerializeField] float duration = 3f;
    [Tooltip("Tildado: envenena apenas la pisás. Destildado: hay que quedarse adentro (timeToPoison del PlayerPoison)")]
    [SerializeField] bool instantPoison = false;
    float age;

    // player que está adentro: si la zona se destruye con él adentro, OnTriggerExit no se llama,
    // así que le aviso a mano para que no le quede contada una zona que ya no existe
    PlayerPoison _inside;

    // para zonas creadas por código (ej. cañones de veneno del boss)
    public void SetDuration(float seconds) => duration = seconds;
    public void SetInstantPoison(bool instant) => instantPoison = instant;

    void Update()
    {
        age += Time.deltaTime;
        if (age >= duration)
            Destroy(gameObject);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent<PlayerPoison>(out var poison))
        {
            poison.EnterZone();
            if (instantPoison) poison.PoisonNow();
            _inside = poison;
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent<PlayerPoison>(out var poison))
        {
            poison.ExitZone();
            if (_inside == poison) _inside = null;
        }
    }

    void OnDisable()
    {
        if (_inside != null)
        {
            _inside.ExitZone();
            _inside = null;
        }
    }
}
