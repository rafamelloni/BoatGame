using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyFactory : MonoBehaviour
{
    [Serializable]
    private struct GroupPoolConfig
    {
        public GameObject prefab;
        public int initialStock;
    }

    [Header("Group")]
    [SerializeField] private GroupPoolConfig[] _groupConfigs;

    [Header("Zombie Group")]
    [SerializeField] private GroupPoolConfig[] _zombieGroupConfigs;

    [Header("Ship")]
    [SerializeField] private GameObject _shipPrefab;
    [SerializeField] private int _initialShipStock = 3;

    [Header("Rafa")]
    [SerializeField] private GameObject _rafaPrefab;
    [SerializeField] private int _initialRafaStock = 3;

    [Header("Spike")]
    [SerializeField] private GameObject _spikePrefab;
    [SerializeField] private int _initialSpikeStock = 3;

    [Header("Heavy Ranged")]
    [SerializeField] private GameObject _heavyPrefab;
    [SerializeField] private int _initialHeavyStock = 2;

    [Header("Mortar")]
    [SerializeField] private GameObject _mortarPrefab;
    [SerializeField] private int _initialMortarStock = 2;

    [Header("References")]
    [SerializeField] private Transform _player;
    [SerializeField] private Transform _playerAimPo;
    [SerializeField] private BulletFactory _enemyBullet;

    private readonly Dictionary<Type, object> _pools = new();
    private ObjectPool<EnemyGroup>[] _groupPools;
    private GameObject[] _groupPrefabs;
    private ObjectPool<ZombieGroup>[] _zombieGroupPools;
    private GameObject[] _zombieGroupPrefabs;
    private SpawnPhase _currentPhase;

    private void Awake()
    {
        InitGroupPools();
        InitZombieGroupPools();
        InitPool<ShipEnemy>(_shipPrefab, _initialShipStock);
        InitPool<RafaEnemy>(_rafaPrefab, _initialRafaStock);
        if (_spikePrefab != null) InitPool<SpikeBallEnemy>(_spikePrefab, _initialSpikeStock);
        if (_heavyPrefab != null) InitPool<HeavyRangedEnemy>(_heavyPrefab, _initialHeavyStock);
        if (_mortarPrefab != null) InitPool<MortarEnemy>(_mortarPrefab, _initialMortarStock);
    }

    public bool HasPool<T>() where T : MonoBehaviour => _pools.ContainsKey(typeof(T));

    public void ApplyPhase(SpawnPhase phase)
    {
        _currentPhase = phase;
    }

    public T Get<T>(Vector3 position, float yOffset) where T : MonoBehaviour
    {
        var pool = GetPool<T>();
        var instance = pool.Get();
        instance.transform.position = position + new Vector3(0f, yOffset, 0f);
        instance.gameObject.SetActive(true);
        ApplySetup(instance);
        ApplyPhaseHealth(instance);
        instance.GetComponent<EnemyEmerge>()?.Emerge(_player);
        return instance;
    }

    public EnemyGroup GetGroup(Vector3 position, float yOffset, int prefabIndex = -1)
    {
        int idx = prefabIndex >= 0 && prefabIndex < _groupPools.Length
            ? prefabIndex
            : UnityEngine.Random.Range(0, _groupPools.Length);

        var group = _groupPools[idx].Get();
        group.transform.position = position + new Vector3(0f, yOffset, 0f);
        group.gameObject.SetActive(true);

        // Init -> Revive -> Reset() vuelve la vida al valor base del SO, así que la vida
        // de la fase se aplica DESPUÉS de Init (antes se aplicaba antes y se pisaba).
        group.Init(_player, _enemyBullet);

        if (_currentPhase.groupHealth > 0)
        {
            foreach (var health in group.GetComponentsInChildren<EnemyHealth>(true))
                health.SetMaxHealth(_currentPhase.groupHealth);
        }
        group.GetComponent<EnemyEmerge>()?.Emerge(_player);
        return group;
    }

    public ZombieGroup GetZombieGroup(Vector3 position, float yOffset, int prefabIndex = -1)
    {
        int idx = prefabIndex >= 0 && prefabIndex < _zombieGroupPools.Length
            ? prefabIndex
            : UnityEngine.Random.Range(0, _zombieGroupPools.Length);

        var group = _zombieGroupPools[idx].Get();
        group.transform.position = position + new Vector3(0f, yOffset, 0f);
        group.gameObject.SetActive(true);

        // Init -> Revive -> Reset() vuelve la vida al valor base del SO, así que la vida
        // de la fase se aplica DESPUÉS de Init (antes se aplicaba antes y se pisaba).
        group.Init(_player, _enemyBullet);

        if (_currentPhase.zombieHealth > 0)
        {
            foreach (var health in group.GetComponentsInChildren<EnemyHealth>(true))
                health.SetMaxHealth(_currentPhase.zombieHealth);
        }
        group.GetComponent<EnemyEmerge>()?.Emerge(_player);
        return group;
    }

    public void Return<T>(T instance) where T : MonoBehaviour
    {
        RemoveSetup(instance);
        var pool = GetPool<T>();
        pool.Return(instance);
    }

    public void ReturnGroup(EnemyGroup group)
    {
        group.GetComponent<EnemyEmerge>()?.Reset();
        group.Cleanup();
        for (int i = 0; i < _groupPrefabs.Length; i++)
        {
            if (group.gameObject.name.Contains(_groupPrefabs[i].name))
            {
                _groupPools[i].Return(group);
                return;
            }
        }
        Debug.LogWarning($"[EnemyFactory] No se encontró pool para grupo '{group.name}'");
    }

    public void ReturnZombieGroup(ZombieGroup group)
    {
        group.GetComponent<EnemyEmerge>()?.Reset();
        group.Cleanup();
        for (int i = 0; i < _zombieGroupPrefabs.Length; i++)
        {
            if (group.gameObject.name.Contains(_zombieGroupPrefabs[i].name))
            {
                _zombieGroupPools[i].Return(group);
                return;
            }
        }
        Debug.LogWarning($"[EnemyFactory] No se encontró pool para zombie group '{group.name}'");
    }

    public void DespawnAll<T>() where T : MonoBehaviour
    {
        var active = FindObjectsByType<T>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var instance in active)
            Return(instance);
    }

    public void DespawnAllGroups()
    {
        var active = FindObjectsByType<EnemyGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var group in active)
            ReturnGroup(group);
    }

    public void DespawnAllZombieGroups()
    {
        var active = FindObjectsByType<ZombieGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var group in active)
            ReturnZombieGroup(group);
    }

    private void ApplySetup<T>(T instance) where T : MonoBehaviour
    {
        switch (instance)
        {
            case ShipEnemy ship:
                ship.SetPlayer(_player, _playerAimPo);
                ship.OnDead += OnShipDead;
                break;
            case RafaEnemy rafa:
                rafa.SetPlayer(_player);
                rafa.OnDead += OnRafaDead;
                break;
            case SpikeBallEnemy spike:
                spike.SetPlayer(_player);
                spike.OnDead += OnSpikeDead;
                break;
            case HeavyRangedEnemy heavy:
                heavy.SetPlayer(_player);
                heavy.OnDead += OnHeavyDead;
                break;
            case MortarEnemy mortar:
                mortar.SetPlayer(_player);
                mortar.OnDead += OnMortarDead;
                break;
        }
    }

    private void RemoveSetup<T>(T instance) where T : MonoBehaviour
    {
        instance.GetComponent<EnemyEmerge>()?.Reset();
        switch (instance)
        {
            case ShipEnemy ship:
                ship.OnDead -= OnShipDead;
                break;
            case RafaEnemy rafa:
                rafa.OnDead -= OnRafaDead;
                break;
            case SpikeBallEnemy spike:
                spike.OnDead -= OnSpikeDead;
                break;
            case HeavyRangedEnemy heavy:
                heavy.OnDead -= OnHeavyDead;
                break;
            case MortarEnemy mortar:
                mortar.OnDead -= OnMortarDead;
                break;
        }
        instance.gameObject.SetActive(false);
    }

    private void ApplyPhaseHealth<T>(T instance) where T : MonoBehaviour
    {
        var health = instance.GetComponent<EnemyHealth>();
        if (health == null) return;

        float phaseHealth = instance switch
        {
            ShipEnemy => _currentPhase.shipHealth,
            RafaEnemy => _currentPhase.rafaHealth,
            SpikeBallEnemy => _currentPhase.spikeHealth,
            HeavyRangedEnemy => _currentPhase.heavyHealth,
            // si la fase no define vida propia para el mortero, usa la de los enemigos grandes (Ship)
            MortarEnemy => _currentPhase.mortarHealth > 0 ? _currentPhase.mortarHealth : _currentPhase.shipHealth,
            _ => 0f
        };

        if (phaseHealth > 0)
            health.SetMaxHealth(phaseHealth);
    }

    private void OnShipDead(ShipEnemy ship) => Return(ship);
    private void OnRafaDead(RafaEnemy rafa) => Return(rafa);
    private void OnSpikeDead(SpikeBallEnemy spike) => Return(spike);
    private void OnHeavyDead(HeavyRangedEnemy heavy) => Return(heavy);
    private void OnMortarDead(MortarEnemy mortar) => Return(mortar);

    private void InitGroupPools()
    {
        _groupPools = new ObjectPool<EnemyGroup>[_groupConfigs.Length];
        _groupPrefabs = new GameObject[_groupConfigs.Length];
        for (int i = 0; i < _groupConfigs.Length; i++)
        {
            var config = _groupConfigs[i];
            _groupPrefabs[i] = config.prefab;
            _groupPools[i] = new ObjectPool<EnemyGroup>(
                () => { var go = Instantiate(config.prefab); go.SetActive(false); return go.GetComponent<EnemyGroup>(); },
                g => g.gameObject.SetActive(true),
                g => { g.gameObject.SetActive(false); },
                config.initialStock
            );
        }
    }

    private void InitZombieGroupPools()
    {
        _zombieGroupPools = new ObjectPool<ZombieGroup>[_zombieGroupConfigs.Length];
        _zombieGroupPrefabs = new GameObject[_zombieGroupConfigs.Length];
        for (int i = 0; i < _zombieGroupConfigs.Length; i++)
        {
            var config = _zombieGroupConfigs[i];
            _zombieGroupPrefabs[i] = config.prefab;
            _zombieGroupPools[i] = new ObjectPool<ZombieGroup>(
                () =>
                {
                    var go = Instantiate(config.prefab);
                    go.SetActive(true);
                    go.SetActive(false);
                    return go.GetComponent<ZombieGroup>();
                },
                g => g.gameObject.SetActive(true),
                g => g.gameObject.SetActive(false),
                config.initialStock
            );
        }
    }

    private void InitPool<T>(GameObject prefab, int stock) where T : MonoBehaviour
    {
        var pool = new ObjectPool<T>(
            () => { var go = Instantiate(prefab); go.SetActive(false); return go.GetComponent<T>(); },
            _ => { },
            t => t.gameObject.SetActive(false),
            stock
        );
        _pools[typeof(T)] = pool;
    }

    private ObjectPool<T> GetPool<T>() where T : MonoBehaviour
    {
        if (_pools.TryGetValue(typeof(T), out var raw))
            return (ObjectPool<T>)raw;
        throw new InvalidOperationException($"[EnemyFactory] No hay pool registrado para {typeof(T).Name}");
    }
}