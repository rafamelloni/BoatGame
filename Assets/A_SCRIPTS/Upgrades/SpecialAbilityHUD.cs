using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections.Generic;

public class SpecialAbilityHUD : MonoBehaviour
{
    [SerializeField] private Image[] abilitySlots;
    [SerializeField] private GameObject[] cooldownContainers;
    [SerializeField] private Image[] cooldownBars;

    [Tooltip("Mostrar en la UI el ícono de cada habilidad especial al maxear un camino. Apagado = no aparece nada")]
    [SerializeField] private bool _showUnlockedAbilities = false;

    private void Awake()
    {
        if (!_showUnlockedAbilities) HideAll();
    }

    private int _unlockedCount = 0;
    private List<Func<float>> _progressGetters = new();

    public void UnlockNext(Sprite sprite, Func<float> progressGetter = null)
    {
        if (!_showUnlockedAbilities) return;
        if (_unlockedCount >= abilitySlots.Length) return;
        if (sprite == null) return;

        abilitySlots[_unlockedCount].sprite = sprite;
        abilitySlots[_unlockedCount].gameObject.SetActive(true);

        if (_unlockedCount < cooldownContainers.Length && cooldownContainers[_unlockedCount] != null)
            cooldownContainers[_unlockedCount].SetActive(progressGetter != null);

        _progressGetters.Add(progressGetter);
        _unlockedCount++;
    }

    public int GetLastUnlockedIndex() => _unlockedCount - 1;

    public void AddProgressToIndex(int index, Func<float> progressGetter)
    {
        if (index < 0 || index >= _progressGetters.Count) return;

        _progressGetters[index] = progressGetter;

        if (index < cooldownContainers.Length && cooldownContainers[index] != null)
        {
            cooldownContainers[index].SetActive(true);
           // Debug.Log($"[HUD] AddProgressToIndex {index} | container: {cooldownContainers[index].name} | active: {cooldownContainers[index].activeSelf}");

        }
        
    }

    public void ResetAll()
    {
        _unlockedCount = 0;
        _progressGetters.Clear();
        HideAll();
    }

    private void HideAll()
    {
        foreach (var slot in abilitySlots)
            if (slot != null) slot.gameObject.SetActive(false);

        foreach (var container in cooldownContainers)
            if (container != null) container.SetActive(false);

        foreach (var bar in cooldownBars)
            if (bar != null) bar.fillAmount = 0f;
    }

    private void Update()
    {
        for (int i = 0; i < _progressGetters.Count; i++)
        {
            if (_progressGetters[i] == null) continue;
            if (i >= cooldownBars.Length || cooldownBars[i] == null) continue;
            float val = _progressGetters[i].Invoke();
            cooldownBars[i].fillAmount = val;
        }
    }
}