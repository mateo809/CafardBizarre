using System.Collections.Generic;
using Cafard;
using Cafard.Rules;
using PurrNet;
using UnityEngine;

/// <summary>
/// Un objet à voler. Porté, il suit le cafard sur chaque machine sans changer de parent :
/// il survit donc à la mort ou à la déconnexion de son porteur.
/// </summary>
public class ItemPickUp : MonoBehaviour
{
    public static readonly List<ItemPickUp> All = new List<ItemPickUp>();

    public Item itemData;
    public int amount = 1;
    public float weight = 1f;
    public int price = 10;
    public LootKind kind = LootKind.Apple;

    public InventoryManager owner;

    public bool Golden { get; private set; }
    public bool Sold { get; set; }
    public RoachController1 Holder { get; private set; }
    public RoachController1 LastHolder { get; private set; }

    private Rigidbody _rb;
    private Collider[] _colliders;
    private int _slot;
    private bool _following;
    private GameObject _glow;
    private float _nextImpactTime;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _colliders = GetComponentsInChildren<Collider>();
        // Petits objets rapides : évite qu'un poisson lancé traverse les murs.
        if (_rb != null) _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    private void OnEnable() => All.Add(this);

    private void OnDisable()
    {
        All.Remove(this);
        StopFollowing();
        if (Holder != null) Holder.ForgetItem(this);
    }

    public string DisplayName => Loc.T("loot." + kind.ToString().ToLowerInvariant());
    public int DisplayPrice => Mathf.RoundToInt(price * (Golden ? Loot.GoldenMultiplier : 1f));

    public void SetGolden(bool golden)
    {
        Golden = golden;
        if (!golden || _glow != null) return;
        _glow = Fx.AttachGlow(transform, Ink.Gold, 2.4f, 1.6f);
    }

    public void Hold(RoachController1 holder, int slot)
    {
        Holder = holder;
        LastHolder = holder;
        _slot = slot;
        SetPhysics(false);
        if (_following) return;
        _following = true;
        // Abonné après le NetworkTransform de l'objet : notre position passe en dernier.
        UnityLatestUpdate.onLatestUpdate += Follow;
        Follow();
    }

    public void SetSlot(int slot) => _slot = slot;

    /// <param name="velocity">Vitesse de lancer, la même sur toutes les machines.</param>
    public void Release(Vector3 velocity)
    {
        RoachController1 previous = Holder;
        Holder = null;
        owner = null;
        StopFollowing();
        SetPhysics(true);
        if (_rb == null) return;
        _rb.linearVelocity = velocity;
        _rb.angularVelocity = new Vector3(velocity.z, 1.5f, -velocity.x);
        _rb.WakeUp();
        if (previous != null) previous.IgnoreForAWhile(_colliders);
    }

    private void StopFollowing()
    {
        if (!_following) return;
        _following = false;
        UnityLatestUpdate.onLatestUpdate -= Follow;
    }

    private void Follow()
    {
        if (Holder == null)
        {
            // Le porteur a quitté la partie : l'objet retombe sur place.
            if (this != null) Release(Vector3.zero);
            return;
        }

        Transform anchor = Holder.CarryAnchor;
        transform.SetPositionAndRotation(anchor.position + Holder.transform.up * (0.28f * _slot), anchor.rotation);
    }

    private void SetPhysics(bool active)
    {
        if (_rb == null) return;
        if (!active && !_rb.isKinematic)
        {
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }
        _rb.isKinematic = !active;
        _rb.detectCollisions = active;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (Time.time < _nextImpactTime || collision.relativeVelocity.sqrMagnitude < 6f) return;
        _nextImpactTime = Time.time + 0.4f;
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.DropItem, AudioSourceType.Player, transform.position, 0.6f);
        // Un objet qui tombe fait du bruit : ça attire les humains… ou ça les détourne.
        NoiseSystem.Emit(transform.position, 5f + weight);
    }
}
