using System;
using System.Collections;
using System.Collections.Generic;
using Cafard;
using UnityEngine;

/// <summary>
/// Chapeaux débloqués. La progression locale suffit pour jouer ; le backend, s'il répond, s'y ajoute.
/// </summary>
public class SkinUnlockManager : MonoBehaviour
{
    private static SkinUnlockManager _instance;
    public static SkinUnlockManager Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("SkinUnlockManager");
                _instance = go.AddComponent<SkinUnlockManager>();
                DontDestroyOnLoad(go);
            }
            return _instance;
        }
    }

    private readonly HashSet<string> _unlockedIds = new HashSet<string>();
    private BackendCaller _backendCaller;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        _backendCaller = GetComponent<BackendCaller>();
        foreach (string id in LocalStore.Profile.hats) _unlockedIds.Add(id);
    }

    /// <summary>
    /// Appelle toujours <paramref name="onDone"/> : tout de suite avec les déblocages locaux, puis une
    /// seconde fois si le backend en connaît d'autres.
    /// </summary>
    public void LoadUnlockedFromBackend(BackendCaller caller, Action onDone = null)
    {
        onDone?.Invoke();
        if (caller == null) return;
        StartCoroutine(caller.GetUnlockedCosmetics(cosmetics =>
        {
            bool changed = false;
            foreach (CosmeticData cosmetic in cosmetics) changed |= _unlockedIds.Add(cosmetic.id.ToString());
            if (changed) onDone?.Invoke();
        }));
    }

    public void UnlockSkin(string unlockId)
    {
        if (string.IsNullOrEmpty(unlockId) || !_unlockedIds.Add(unlockId)) return;
        LocalStore.Profile.hats.Add(unlockId);
        LocalStore.SaveProfile();
        if (_backendCaller != null && int.TryParse(unlockId, out int id))
            StartCoroutine(_backendCaller.UnlockCosmetic(id));
    }

    /// <summary>Récompense de victoire. Renvoie le nom du chapeau gagné, ou une chaîne vide si tout est débloqué.</summary>
    public string UnlockRandom()
    {
        SkinDatabase database = CafardArt.Instance.hats;
        if (database == null) return "";
        var locked = new List<SkinData>();
        foreach (SkinData skin in database.GetAllSkins())
            if (skin != null && !IsSkinUnlocked(skin)) locked.Add(skin);
        if (locked.Count == 0) return "";
        SkinData won = locked[UnityEngine.Random.Range(0, locked.Count)];
        UnlockSkin(won.unlockId);
        return won.skinName;
    }

    public bool IsSkinUnlocked(SkinData skin)
        => skin != null && (skin.isUnlockedByDefault || _unlockedIds.Contains(skin.unlockId));

    [ContextMenu("Reset All Unlocks")]
    public void ResetAllUnlocks()
    {
        _unlockedIds.Clear();
        LocalStore.Profile.hats.Clear();
        LocalStore.SaveProfile();
    }
}
