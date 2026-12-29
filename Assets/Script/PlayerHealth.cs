using System.Collections.Generic;
using Cafard;
using Cafard.Rules;
using PurrNet;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : NetworkBehaviour
{
    public static readonly List<PlayerHealth> AllPlayers = new List<PlayerHealth>();

    [Header("Stats")]
    public float currentHealth;
    public float maxHealth = 100f;
    public bool invincible = false;

    [Header("Regeneration")]
    [SerializeField] private float regenDelay = 5f;
    [SerializeField] private float regenPerSecond = 10f;

    [Header("UI")]
    public GameObject healthBarPrefab;

    // Le propriétaire calcule sa vie et la montre aux autres (panneau d'équipe).
    private readonly SyncVar<float> _shared = new SyncVar<float>(1f, 0.15f, true);

    private Slider _healthSlider;
    private GameObject _healthBarInstance;
    private HealthBarUI _healthBarUI;
    private RoachController1 _roach;
    private float _timeSinceLastDamage;

    public RoachController1 Roach => _roach;
    public float Health01 => isOwner ? Mathf.Clamp01(currentHealth / Mathf.Max(1f, maxHealth)) : _shared.value;

    private void Awake()
    {
        _roach = GetComponent<RoachController1>();
        currentHealth = maxHealth;
    }

    protected override void OnSpawned()
    {
        base.OnSpawned();
        if (!AllPlayers.Contains(this)) AllPlayers.Add(this);

        if (isOwner && healthBarPrefab != null && UIManager.Instance != null)
            StartCoroutine(UIManager.Instance.WaitUntilReady(SetupHealthUI));
    }

    private void OnDestroy()
    {
        AllPlayers.Remove(this);
        if (_healthBarInstance != null) Destroy(_healthBarInstance);
    }

    private void Update()
    {
        if (!isOwner) return;

        bool conscious = _roach == null || _roach.Conscious;
        if (conscious && currentHealth < maxHealth)
        {
            _timeSinceLastDamage += Time.deltaTime;
            if (_timeSinceLastDamage >= regenDelay)
            {
                currentHealth = Mathf.MoveTowards(currentHealth, maxHealth, regenPerSecond * Time.deltaTime);
                Refresh();
            }
        }

        if (Mathf.Abs(_shared.value - Health01) > 0.01f) _shared.value = Health01;
    }

    private void SetupHealthUI()
    {
        _healthBarInstance = UIManager.Instance.InstantiateInCanvas(healthBarPrefab);
        if (_healthBarInstance == null) return;
        _healthSlider = _healthBarInstance.GetComponentInChildren<Slider>();
        _healthBarUI = _healthBarInstance.GetComponent<HealthBarUI>();
        Refresh();
    }

    /// <summary>Peut être appelé chez le propriétaire ou sur le serveur, qui transmet au propriétaire.</summary>
    public void TakeDamage(float amount)
    {
        if (amount <= 0f) return;
        if (isOwner) ApplyDamage(amount);
        else if (isServer && owner.HasValue) DamageTargetRpc(owner.Value, amount);
    }

    [TargetRpc]
    private void DamageTargetRpc(PlayerID target, float amount) => ApplyDamage(amount);

    private void ApplyDamage(float amount)
    {
        if (invincible || (_roach != null && !_roach.Conscious)) return;
        GlobalEconomyManager director = GlobalEconomyManager._instance;
        if (director != null && !director.NightRunning) return;

        currentHealth = Mathf.Clamp(currentHealth - amount, 0f, maxHealth);
        _timeSinceLastDamage = 0f;
        Refresh();
        Hud.Hurt(amount / maxHealth);
        if (amount >= 5f)
        {
            CameraController.Shake(Mathf.Clamp01(amount / 40f));
            if (AudioController.Instance != null)
                AudioController.Instance.PlaySound(AudioType.Hit, AudioSourceType.Player, transform.position);
        }

        if (currentHealth <= 0f && _roach != null) _roach.GoDown();
    }

    /// <summary>Remet la vie à une fraction du maximum (amélioration « Carapace » comprise).</summary>
    public void Restore(float fraction)
    {
        maxHealth = Market.MaxHealth(GlobalEconomyManager.Level(Upgrade.Shell));
        currentHealth = maxHealth * Mathf.Clamp01(fraction);
        _timeSinceLastDamage = 0f;
        Refresh();
    }

    private void Refresh()
    {
        if (_healthSlider != null)
        {
            _healthSlider.maxValue = maxHealth;
            _healthSlider.value = currentHealth;
        }
        if (_healthBarUI != null) _healthBarUI.SetHealth(currentHealth, maxHealth);
    }
}
