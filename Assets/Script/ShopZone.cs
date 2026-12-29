using System.Collections.Generic;
using Cafard;
using PurrNet;
using UnityEngine;

/// <summary>Le conteneur du recéleur : tout ce qui tombe dedans est vendu, une seule fois, par le serveur.</summary>
public class ShopZone : NetworkBehaviour
{
    public static ShopZone Instance { get; private set; }

    [Header("Shop Settings")]
    [SerializeField] private GlobalEconomyManager _globalEconomyManager;
    [SerializeField] private float _sellRange = 3.2f;

    private readonly HashSet<ItemPickUp> _sold = new HashSet<ItemPickUp>();

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public bool IsNear(Vector3 position)
    {
        Vector3 delta = position - transform.position;
        delta.y *= 0.5f;
        return delta.magnitude <= _sellRange;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isServer) return;
        ItemPickUp item = other.GetComponentInParent<ItemPickUp>();
        if (item != null && item.Holder == null) Sell(item);
    }

    /// <summary>Serveur seulement.</summary>
    public void Sell(ItemPickUp item)
    {
        GlobalEconomyManager director = _globalEconomyManager != null ? _globalEconomyManager : GlobalEconomyManager._instance;
        if (!isServer || item == null || item.Sold || director == null || !director.NightRunning) return;
        _sold.RemoveWhere(old => old == null);
        if (!_sold.Add(item)) return;

        item.Sold = true;
        director.OnItemSold(item);
        Destroy(item.gameObject);
    }
}
