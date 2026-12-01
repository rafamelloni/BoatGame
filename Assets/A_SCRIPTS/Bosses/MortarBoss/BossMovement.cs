using UnityEngine;

public class BossMovement : MonoBehaviour
{
    [SerializeField] private float _speed = 3f;
    [SerializeField] private Transform _player;
    [SerializeField] private float _rotationOffset = 0f;
    public bool Paused { get; set; } = false;

    private FakeWaveMovement _wave;

    private void Awake()
    {
        _wave = GetComponent<FakeWaveMovement>();
    }

    private void Update()
    {
        if (Paused || _player == null) return;

        Vector3 dir = (_player.position - transform.position);
        dir.y = 0f;

        if (dir.sqrMagnitude < 0.01f) return;

        transform.position += dir.normalized * _speed * Time.deltaTime;

        // rota para que -X mire al player
        float yaw = Quaternion.LookRotation(dir.normalized).eulerAngles.y + _rotationOffset;
        SetYaw(transform, _wave, yaw);
    }

    // Si el boss tiene FakeWaveMovement, la rotación la maneja él (le pasamos solo el yaw);
    // si no, se rota directo como antes.
    public static void SetYaw(Transform t, FakeWaveMovement wave, float yaw)
    {
        if (wave != null && wave.enabled) wave.SetYaw(yaw);
        else t.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public void ResetBoss()
    {
        Paused = true;
    }
}
