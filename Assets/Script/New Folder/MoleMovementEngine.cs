using System.Collections;
using System.Collections.Generic;
using Cafard;
using Cafard.Rules;
using PurrNet;
using UnityEngine;
using UnityEngine.InputSystem;
#if STEAMWORKS_NET
using Steamworks;
#endif

/// <summary>Ce que fait le corps du cafard, visible par tous et lu par les humains.</summary>
public enum Stance { Normal, Sneak, PlayDead, Hidden, Glued, Downed, Dead }

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(SphereCollider))]
public class RoachController1 : NetworkBehaviour
{
    public static readonly List<RoachController1> All = new List<RoachController1>();
    public static RoachController1 Local { get; private set; }

    public enum PlayerState { Grounded, Jumping, Falling, Gliding, WallClimbing, Carrying, InVehicle }
    public PlayerState _currentState = PlayerState.Grounded;

    [Header("Movement Settings")]
    public float walkingSpeed = 7.5f;
    public float jumpVelocity = 6.5f;
    public float snapDownDist = 1.0f;
    public float skinWidth = 0.03f;
    public int maxBounces = 6;
    public LayerMask collisionMask = ~0;

    private PlayerState _previousState;

    [Header("Audio")]
    [SerializeField] private float stepInterval = 0.4f;
    private float stepTimer;

    [Header("Sprint")]
    [SerializeField] private float _sprintMultiplier = 1.5f;

    [Header("Gravity / Glide")]
    [SerializeField] private float _gravityStrength = 25f;
    [SerializeField] private float _glideGravity = 6f;
    [SerializeField] private float _glideFallRate = -1.5f;
    [SerializeField] private float _fallGravityMultiplier = 1.35f;

    [Header("Jump Tuning")]
    [SerializeField] private float _jumpCooldown = 0.35f;
    [SerializeField] private float _coyoteTime = 0.15f;
    [SerializeField] private float _jumpBufferTime = 0.2f;
    [SerializeField] private float _jumpPowerMultiplier = 1.18f;
    [SerializeField] private float _jumpHorizontalBoost = 0.15f;
    [SerializeField] private float _jumpGraceVelocityClamp = -2f;
    [SerializeField] private float _jumpApexGravityMultiplier = 0.75f;
    [SerializeField] private float _jumpCutGravityMultiplier = 2.2f;

    [Header("Slope")]
    [SerializeField] private float _maxSlopeAngle = 80f;

    [Header("Camera & Input")]
    public Transform cameraRig;
    public InputActionReference moveAction;
    public InputActionReference jumpAction;
    public InputActionReference sprintAction;
    public InputActionReference pickUpAction;
    public InputActionReference dropAction;

    [Header("Visual Smoothing")]
    [Range(1f, 30f)] public float rotationSmoothing = 15f;
    [SerializeField] private float _strafeRotationSpeed = 8f;
    [SerializeField] private float _alignSpeed = 8f;

    [Header("Carrying")]
    [SerializeField] private float _maxCarryWeightSlowdown = 0.5f;
    [SerializeField] private Transform _pickupOrigin;
    [SerializeField] private Transform _transportPoint;
    [SerializeField] private float _pickupRange = 3f;
    [SerializeField] private LayerMask _itemLayer = ~0;

    [Header("Network Animation")]
    [SerializeField] private NetworkAnimator _networkAnimator;

    [Header("UI Feedback (remplacés par le HUD)")]
    [SerializeField] private GameObject pickupFeedbackPrefab;
    [SerializeField] private GameObject carryingFeedbackPrefab;

    [Header("Camera Prefab")]
    public GameObject cameraPrefab;

    [Header("Véhicule")]
    public InputActionReference enterVehicleAction;
    public InputActionReference exitVehicleAction;
    public InputActionReference brakeAction;
    public float enterVehicleDistance = 4f;
    public LayerMask vehicleLayer;

    [Header("Anti-Stuck")]
    [SerializeField] private float _stuckCheckInterval = 0.4f;
    [SerializeField] private float _stuckDistThreshold = 0.05f;
    [SerializeField] private float _stuckEjectForce = 6f;
    [SerializeField] private int _stuckMaxAttempts = 3;

    public SyncVar<string> steamId = new SyncVar<string>("0");
    private readonly SyncVar<int> _stance = new SyncVar<int>(0, 0f, true);

    // Réglages des nouvelles capacités
    private const float DashSpeed = 15f, DashTime = 0.2f, DashCooldown = 0.7f;
    private const float SprintDrain = 16f, GlideDrain = 6f, PlayDeadDrain = 9f, StaminaRegen = 24f, StaminaDelay = 0.7f;
    private const float BleedTime = 40f, ReviveTime = 2.2f, SelfFlipPresses = 20f;
    private const int GlueMashes = 9;

    private Rigidbody rb;
    private SphereCollider sc;
    private BackendCaller _backendCaller;
    private PlayerHealth _health;
    private InventoryManager _inventory;
    private Renderer[] _bodyRenderers;

    private Vector3 _pos;               // position simulée, appliquée une seule fois par pas
    private Vector3 groundNormal = Vector3.up;
    private Vector3 worldVelocity;
    private bool isGrounded;
    private bool wasGrounded;
    private float jumpCooldownTimer;
    private readonly RaycastHit[] hitCache = new RaycastHit[16];
    private readonly Collider[] _overlapCache = new Collider[24];

    private Vector2 _moveInput;
    private bool _jumpHeld;
    private bool _sprintHeld;
    private bool _sneakToggled;
    private float _lastGroundedTime;
    private float _jumpBufferTimer;
    private float _nextJumpTime;
    private Vector3 _lastMoveDirection = Vector3.forward;
    private float _fallSpeed;

    private float _dashTimer, _nextDashTime;
    private Vector3 _dashDirection;
    private float _staminaPause;
    private float _lookBlend;

    private readonly List<ItemPickUp> _carried = new List<ItemPickUp>();
    private bool _pickupPending;
    private float _pickupPendingUntil;
    private float _baseWalkSpeed;
    private float _throwCharge = -1f;

    private Vector3 _lastStuckCheckPos;
    private float _stuckCheckTimer;
    private int _stuckAttemptCount;

    private CarControl _currentVehicle;
    private int _currentSeat = -1;
    private bool _isDriver => _currentSeat == 0;
    private bool _isInVehicle => _currentVehicle != null;
    private float _nextDriverSend;
    private Vector3 _lastDriverInput = new Vector3(-9f, 0f, 0f);
    private Collider[] _playerColliders;

    private int _glueLeft, _glueId = -1;
    private float _bleed, _selfFlip;
    private int _selfFlipsLeft;
    private float _reviveProgress;
    private float _boostUntil;
    private float _moltUntil;
    private MapInteractable _hideout;
    private Vector3 _spawnPoint;
    private Quaternion _spawnRotation;
    private float _hiddenSeconds, _distanceMeters;

    // ---- État lu par le HUD et les humains ----
    public Stance Stance => (Stance)_stance.value;
    public float Stamina { get; private set; } = 100f;
    public float MaxStamina => Market.MaxStamina(GlobalEconomyManager.Level(Upgrade.Lungs));
    public bool IsCarrying => _carried.Count > 0;
    public IReadOnlyList<ItemPickUp> Carried => _carried;
    public int CarrySlots => Market.CarrySlots(GlobalEconomyManager.Level(Upgrade.Bag));
    public Transform CarryAnchor => _transportPoint != null ? _transportPoint : transform;
    public bool InVehicle => _isInVehicle;
    public bool IsDriving => _isInVehicle && _isDriver;
    public float ThrowCharge => Mathf.Max(0f, _throwCharge);
    public float Bleed01 => Mathf.Clamp01(_bleed / BleedTime);
    public float SelfFlip01 => Mathf.Clamp01(_selfFlip / SelfFlipPresses);
    public bool CanSelfFlip => _selfFlipsLeft > 0;
    public int GlueLeft => _glueLeft;
    public float DashReady01 => 1f - Mathf.Clamp01((_nextDashTime - Time.time) / DashCooldown);
    public bool Boosted => Time.time < _boostUntil;
    public Vector3 ExternalPull { get; set; }
    public RoachStats Stats { get; private set; } = new RoachStats();
    public GameObject carriedObject => _carried.Count > 0 && _carried[0] != null ? _carried[0].gameObject : null;
    public Focus CurrentFocus { get; private set; }
    public float FocusProgress => CurrentFocus.kind == FocusKind.Downed ? Mathf.Clamp01(_reviveProgress / ReviveTime) : 0f;
    public bool Alive => Stance != Stance.Dead;
    public bool Conscious => Stance != Stance.Dead && Stance != Stance.Downed;

    /// <summary>0 = invisible pour les humains, 1 = normal.</summary>
    public float Visibility
    {
        get
        {
            if (Molted) return 0f;
            switch (Stance)
            {
                case Stance.Hidden:
                case Stance.Downed:
                case Stance.Dead: return 0f;
                case Stance.PlayDead: return 0.08f;
                case Stance.Sneak: return 0.45f;
                default: return 1f;
            }
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        sc = GetComponent<SphereCollider>();
        _backendCaller = GetComponent<BackendCaller>();
        _health = GetComponent<PlayerHealth>();
        _inventory = GetComponent<InventoryManager>();

        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        _pos = transform.position;
        _playerColliders = GetComponentsInChildren<Collider>(true);
        _bodyRenderers = GetComponentsInChildren<Renderer>(true);
        _baseWalkSpeed = walkingSpeed;

        // PlayerInput partagerait (et couperait) les mêmes actions pour tous les cafards.
        if (TryGetComponent(out PlayerInput playerInput)) playerInput.enabled = false;
    }

    protected override void OnSpawned(bool asServer)
    {
        base.OnSpawned(asServer);
        if (!All.Contains(this)) All.Add(this);
        _stance.onChanged -= OnStanceChanged;
        _stance.onChanged += OnStanceChanged;

        if (asServer || !isOwner) return;

        Local = this;
        _pos = transform.position;
        _spawnPoint = transform.position;
        _spawnRotation = transform.rotation;
        _lastStuckCheckPos = _pos;
        Stamina = MaxStamina;
        CafardInput.Init();
        SendSteamIdServerRpc(GetLocalSteamId());

        if (cameraPrefab != null)
        {
            GameObject cam = Instantiate(cameraPrefab);
            if (cam.TryGetComponent(out CameraController controller)) controller.Setup(transform, this);
            cameraRig = cam.transform;
        }
    }

    protected override void OnDespawned()
    {
        base.OnDespawned();
        Forget();
    }

    private void OnDestroy()
    {
        Forget();
        if (cameraRig != null) Destroy(cameraRig.gameObject);
    }

    private void Forget()
    {
        _stance.onChanged -= OnStanceChanged;
        All.Remove(this);
        if (Local == this)
        {
            Local = null;
            if (AudioController.Instance != null) AudioController.Instance.StopSound(AudioType.Fly, this);
        }
    }

    private static string GetLocalSteamId()
    {
#if STEAMWORKS_NET
        try { return SteamUser.GetSteamID().m_SteamID.ToString(); }
        catch { /* partie sans Steam */ }
#endif
        return "0";
    }

    [ServerRpc]
    private void SendSteamIdServerRpc(string id) => steamId.value = id;

    // ------------------------------------------------------------------ Entrées

    private void EnsureInputEnabled()
    {
        // Un autre composant peut couper les actions partagées : on les rallume.
        Enable(moveAction); Enable(jumpAction); Enable(sprintAction); Enable(pickUpAction);
        Enable(dropAction); Enable(enterVehicleAction); Enable(exitVehicleAction); Enable(brakeAction);
    }

    private static void Enable(InputActionReference reference)
    {
        if (reference != null && reference.action != null && !reference.action.enabled) reference.action.Enable();
    }

    private static bool Pressed(InputActionReference reference)
        => !CafardInput.Blocked && reference != null && reference.action.WasPressedThisFrame();

    private static bool Held(InputActionReference reference)
        => !CafardInput.Blocked && reference != null && reference.action.IsPressed();

    private void Update()
    {
        if (!isOwner) return;
        EnsureInputEnabled();
        TrackStats();

        if (_isInVehicle)
        {
            CurrentFocus = default;
            if (Pressed(exitVehicleAction) || Pressed(pickUpAction)) HandleVehicleExit();
            else if (_isDriver) HandleDriverInput();
            return;
        }

        _moveInput = CafardInput.Blocked || moveAction == null ? Vector2.zero : moveAction.action.ReadValue<Vector2>();
        _sprintHeld = Held(sprintAction);
        _jumpHeld = Held(jumpAction);
        bool jumpPressed = Pressed(jumpAction);

        switch (Stance)
        {
            case Stance.Dead:
                CurrentFocus = default;
                return;
            case Stance.Downed:
                UpdateDowned(jumpPressed);
                return;
            case Stance.Glued:
                UpdateGlued(jumpPressed);
                return;
            case Stance.Hidden:
                CurrentFocus = new Focus { kind = FocusKind.LeaveHideout, anchor = transform };
                if (Pressed(pickUpAction) || jumpPressed) LeaveHideout();
                return;
            case Stance.PlayDead:
                CurrentFocus = default;
                SpendStamina(PlayDeadDrain * Time.deltaTime);
                if (CafardInput.Pressed(CafardInput.PlayDead) || jumpPressed || Stamina <= 0f) SetStance(Stance.Normal);
                return;
        }

        if (jumpPressed) _jumpBufferTimer = _jumpBufferTime;
        else _jumpBufferTimer -= Time.deltaTime;
        if (isGrounded) _lastGroundedTime = Time.time;

        UpdateSneak();
        UpdateStamina();
        UpdateFocus();
        UpdateHands();
        UpdateAbilities();
    }

    private void UpdateSneak()
    {
        if (GameSettings.ToggleSneak)
        {
            if (CafardInput.Pressed(CafardInput.Sneak)) _sneakToggled = !_sneakToggled;
        }
        else _sneakToggled = CafardInput.Held(CafardInput.Sneak);

        Stance wanted = _sneakToggled ? Stance.Sneak : Stance.Normal;
        if (Stance != wanted) SetStance(wanted);
    }

    private void UpdateStamina()
    {
        bool sprinting = IsSprinting();
        if (sprinting) SpendStamina(SprintDrain * Time.deltaTime);
        else if (_currentState == PlayerState.Gliding) SpendStamina(GlideDrain * Time.deltaTime);

        if (Time.time >= _staminaPause && !sprinting && _currentState != PlayerState.Gliding)
            Stamina = Mathf.Min(MaxStamina, Stamina + StaminaRegen * Time.deltaTime);
    }

    private bool IsSprinting()
        => _sprintHeld && isGrounded && Stamina > 0.5f && _moveInput.sqrMagnitude > 0.05f && Stance == Stance.Normal;

    private void SpendStamina(float amount)
    {
        if (Boosted) return;
        Stamina = Mathf.Max(0f, Stamina - amount);
        // À bout de souffle, il faut attendre plus longtemps avant de repartir.
        _staminaPause = Time.time + (Stamina <= 0f ? StaminaDelay * 2.2f : StaminaDelay);
    }

    private void UpdateAbilities()
    {
        GlobalEconomyManager director = GlobalEconomyManager._instance;

        float dashCost = Market.DashCost(GlobalEconomyManager.Level(Upgrade.Wings));
        if (CafardInput.Pressed(CafardInput.Dash) && Time.time >= _nextDashTime && (Stamina >= dashCost || Boosted))
        {
            Vector3 direction = ComputeSurfaceDirection(new Vector3(_moveInput.x, 0f, _moveInput.y));
            _dashDirection = direction.sqrMagnitude > 0.01f ? direction : Vector3.ProjectOnPlane(transform.forward, groundNormal).normalized;
            _dashTimer = DashTime;
            _nextDashTime = Time.time + DashCooldown;
            SpendStamina(dashCost);
            DashServerRpc(transform.position);
        }

        if (CafardInput.Pressed(CafardInput.PlayDead) && isGrounded && !IsCarrying && Stamina > 15f)
        {
            SetStance(Stance.PlayDead);
            return;
        }

        if (director == null || !director.NightRunning) return;

        if (CafardInput.Pressed(CafardInput.Ping)) SendPing();

        for (int i = 0; i < Market.GadgetCount; i++)
            if (CafardInput.Pressed(CafardInput.Gadgets[i]))
                TryUseGadget(director, (Gadget)i);
    }

    private void TryUseGadget(GlobalEconomyManager director, Gadget gadget)
    {
        if (director.Stock(gadget) <= 0)
        {
            Hud.Toast(Loc.T("toast.noGadget", Loc.T("gadget." + gadget)), Ink.Red);
            return;
        }
        Stats.gadgets++;
        director.UseGadgetServerRpc((int)gadget, transform.position);
        if (gadget == Gadget.Soda)
        {
            _boostUntil = Time.time + 10f;
            Stamina = MaxStamina;
        }
    }

    private void SendPing()
    {
        Vector3 point = transform.position;
        if (cameraRig != null && Physics.Raycast(cameraRig.position, cameraRig.forward, out RaycastHit hit, 60f, collisionMask, QueryTriggerInteraction.Ignore))
            point = hit.point;
        PingServerRpc(point);
    }

    [ServerRpc]
    private void PingServerRpc(Vector3 point) => PingObserversRpc(point);

    [ObserversRpc]
    private void PingObserversRpc(Vector3 point)
    {
        Hud.Ping(point, PlayerName);
        Fx.Ring(point, Ink.Blue, 1.4f, 0.8f);
    }

    public string PlayerName => TryGetComponent(out PseudoManager pseudo) ? pseudo.playerPseudo.value : name;

    // ------------------------------------------------------------------ Mains : prendre, lancer, interagir

    private void UpdateFocus()
    {
        CurrentFocus = InteractionFinder.Find(this, _overlapCache, _itemLayer, _pickupRange, enterVehicleDistance, vehicleLayer);
        if (CurrentFocus.kind != FocusKind.Downed) _reviveProgress = 0f;
    }

    private void UpdateHands()
    {
        if (_pickupPending && Time.time > _pickupPendingUntil) _pickupPending = false;

        if (CurrentFocus.kind == FocusKind.Downed)
        {
            if (Held(pickUpAction) && CurrentFocus.roach != null)
            {
                _reviveProgress += Time.deltaTime;
                if (_reviveProgress >= ReviveTime)
                {
                    _reviveProgress = 0f;
                    Stats.revives++;
                    SteamService.Unlock(SteamService.Nurse);
                    CurrentFocus.roach.ReviveServerRpc();
                }
            }
            else _reviveProgress = 0f;
        }
        else if (Pressed(pickUpAction)) Interact();

        UpdateThrow();
    }

    private void Interact()
    {
        GlobalEconomyManager director = GlobalEconomyManager._instance;
        switch (CurrentFocus.kind)
        {
            case FocusKind.Item when _carried.Count < CarrySlots && !_pickupPending:
                _pickupPending = true;
                _pickupPendingUntil = Time.time + 1f;
                PickUpItemServerRPC(CurrentFocus.item.gameObject);
                break;
            case FocusKind.Sell:
                SellCarriedServerRpc();
                break;
            case FocusKind.Leave when director != null:
                director.CallItANightServerRpc();
                break;
            case FocusKind.Interactable when director != null:
                MapInteractable target = CurrentFocus.interactable;
                if (target.type == InteractableType.Vent) TravelVent(target);
                else if (target.type == InteractableType.Hideout) EnterHideout(target);
                else director.UseInteractableServerRpc(target.id);
                break;
            case FocusKind.Vehicle:
                if (IsCarrying) DropItemServerRPC(Vector3.zero);
                CurrentFocus.car.Server_TrySit(this);
                break;
        }
    }

    private void UpdateThrow()
    {
        if (!IsCarrying)
        {
            _throwCharge = -1f;
            return;
        }

        if (Pressed(dropAction))
        {
            DropItemServerRPC(transform.forward * 0.8f + Vector3.up * 0.6f);
            _throwCharge = -1f;
            return;
        }

        if (CafardInput.Pressed(CafardInput.Throw)) _throwCharge = 0f;
        if (_throwCharge < 0f) return;

        if (CafardInput.Held(CafardInput.Throw))
        {
            _throwCharge = Mathf.Min(1f, _throwCharge + Time.deltaTime * 1.4f);
            return;
        }

        Vector3 aim = cameraRig != null ? Vector3.ProjectOnPlane(cameraRig.forward, Vector3.up).normalized : transform.forward;
        float weight = Mathf.Max(1f, _carried[_carried.Count - 1].weight);
        float speed = Mathf.Lerp(3f, 11f, _throwCharge) / Mathf.Lerp(1f, 1.8f, Mathf.Clamp01((weight - 1f) / 5f));
        DropItemServerRPC((aim + Vector3.up * 0.55f).normalized * speed);
        _throwCharge = -1f;
    }

    [ServerRpc]
    private void PickUpItemServerRPC(GameObject item)
    {
        // Le serveur tranche si deux cafards visent le même poisson.
        if (item == null || !item.TryGetComponent(out ItemPickUp pickUp)) return;
        if (pickUp.Holder != null || pickUp.Sold || !Conscious || _carried.Count >= CarrySlots) return;
        if (Vector3.Distance(item.transform.position, transform.position) > _pickupRange * 3f + 2f) return;
        PickUpItemObserverRPC(item);
    }

    [ObserversRpc]
    private void PickUpItemObserverRPC(GameObject item)
    {
        _pickupPending = false;
        if (item == null || !item.TryGetComponent(out ItemPickUp pickUp) || _carried.Contains(pickUp)) return;

        pickUp.Hold(this, _carried.Count);
        _carried.Add(pickUp);
        _currentState = PlayerState.Carrying;

        if (isOwner && _inventory != null)
        {
            _inventory.maxSlots = CarrySlots;
            pickUp.owner = _inventory;
            _inventory.AddItem(pickUp.itemData, 1, pickUp.price);
        }

        ApplyCarrySpeedModifier();
        Fx.Puff(item.transform.position, pickUp.Golden ? Ink.Gold : Ink.Cream, 5, 0.12f, 0.9f);
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.PickItem, AudioSourceType.Player, transform.position);
    }

    [ServerRpc]
    private void DropItemServerRPC(Vector3 velocity)
        => DropItemObserverRPC(Vector3.ClampMagnitude(velocity, 14f), false);

    [ServerRpc]
    private void SellCarriedServerRpc()
    {
        for (int i = _carried.Count - 1; i >= 0; i--)
            if (_carried[i] != null && ShopZone.Instance != null && ShopZone.Instance.IsNear(transform.position))
                ShopZone.Instance.Sell(_carried[i]);
    }

    [ObserversRpc]
    private void DropItemObserverRPC(Vector3 velocity, bool everything)
    {
        do
        {
            if (_carried.Count == 0) break;
            ItemPickUp item = _carried[_carried.Count - 1];
            _carried.RemoveAt(_carried.Count - 1);
            if (item == null) continue;
            if (isOwner && _inventory != null) _inventory.RemoveItem(item.itemData, 1);
            item.Release(velocity);
        } while (everything);

        ApplyCarrySpeedModifier();
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.DropItem, AudioSourceType.Player, transform.position);
    }

    /// <summary>L'objet a été vendu ou détruit pendant qu'il était porté.</summary>
    public void ForgetItem(ItemPickUp item)
    {
        if (!_carried.Remove(item)) return;
        if (isOwner && _inventory != null) _inventory.RemoveItem(item.itemData, 1);
        for (int i = 0; i < _carried.Count; i++)
            if (_carried[i] != null) _carried[i].SetSlot(i);
        ApplyCarrySpeedModifier();
    }

    public void IgnoreForAWhile(Collider[] itemColliders)
    {
        if (isActiveAndEnabled) StartCoroutine(IgnoreRoutine(itemColliders));
    }

    private IEnumerator IgnoreRoutine(Collider[] itemColliders)
    {
        SetIgnored(itemColliders, true);
        yield return new WaitForSeconds(0.5f);
        SetIgnored(itemColliders, false);
    }

    private void SetIgnored(Collider[] itemColliders, bool ignored)
    {
        foreach (Collider mine in _playerColliders)
            foreach (Collider other in itemColliders)
                if (mine != null && other != null) Physics.IgnoreCollision(mine, other, ignored);
    }

    private void ApplyCarrySpeedModifier()
    {
        float weight = 0f;
        foreach (ItemPickUp item in _carried)
            if (item != null) weight += item.weight;
        weight *= Market.WeightFactor(GlobalEconomyManager.Level(Upgrade.Jaws));
        walkingSpeed = _baseWalkSpeed * (1f - Mathf.Clamp01(weight / 8f) * _maxCarryWeightSlowdown);
    }

    // ------------------------------------------------------------------ Postures

    private void SetStance(Stance stance)
    {
        if (_stance.value != (int)stance) _stance.value = (int)stance;
    }

    private void OnStanceChanged(int value)
    {
        var stance = (Stance)value;
        bool visible = stance != Stance.Hidden && stance != Stance.Dead;
        foreach (Renderer body in _bodyRenderers)
            if (body != null) body.enabled = visible;
        foreach (Collider body in _playerColliders)
            if (body != null) body.enabled = visible && !_isInVehicle;

        if (stance == Stance.Downed)
        {
            Fx.Puff(transform.position, Ink.Cream, 12, 0.22f, 1.8f);
            if (AudioController.Instance != null)
                AudioController.Instance.PlaySound(AudioType.Die, AudioSourceType.Player, transform.position);
            if (!isOwner) Hud.Toast(Loc.T("toast.mateDown", PlayerName), Ink.Red);
        }
    }

    private void EnterHideout(MapInteractable hideout)
    {
        if (IsCarrying) DropItemServerRPC(Vector3.zero);
        _hideout = hideout;
        Teleport(hideout.transform.position + Vector3.up * 0.15f);
        SetStance(Stance.Hidden);
    }

    private void LeaveHideout()
    {
        if (_hideout != null) Teleport(_hideout.ExitPoint);
        _hideout = null;
        SetStance(Stance.Normal);
    }

    private void TravelVent(MapInteractable vent)
    {
        if (vent.partner == null) return;
        Hud.Blink();
        Teleport(vent.partner.ExitPoint);
        VentServerRpc(vent.transform.position, vent.partner.transform.position);
    }

    [ServerRpc]
    private void VentServerRpc(Vector3 from, Vector3 to)
    {
        NoiseSystem.Emit(to, 4f * NoiseFactor);
        VentObserversRpc(from, to);
    }

    [ObserversRpc]
    private void VentObserversRpc(Vector3 from, Vector3 to)
    {
        Fx.Puff(from, Ink.Muted, 7);
        Fx.Puff(to, Ink.Muted, 7);
    }

    public void Teleport(Vector3 position)
    {
        _pos = position;
        worldVelocity = Vector3.zero;
        groundNormal = Vector3.up;
        isGrounded = false;
        _dashTimer = 0f;
        rb.position = position;
        transform.position = position;
        if (TryGetComponent(out NetworkTransform networkTransform)) networkTransform.ClearInterpolation(position, null, null);
        _lastStuckCheckPos = position;
        if (cameraRig != null && cameraRig.TryGetComponent(out CameraController cam)) cam.Snap();
    }

    /// <summary>Appelé chez le joueur local quand il marche dans la colle.</summary>
    public void GetGlued(int trapId)
    {
        if (Stance != Stance.Normal && Stance != Stance.Sneak) return;
        _glueId = trapId;
        _glueLeft = GlueMashes;
        Stats.glued++;
        SetStance(Stance.Glued);
        CameraController.Shake(0.25f);
    }

    private void UpdateGlued(bool jumpPressed)
    {
        CurrentFocus = default;
        if (!jumpPressed) return;
        CameraController.Shake(0.08f);
        if (--_glueLeft > 0) return;
        SetStance(Stance.Normal);
        worldVelocity = Vector3.up * 2f;
        if (GlobalEconomyManager._instance != null) GlobalEconomyManager._instance.TrapSpentServerRpc(_glueId);
        _glueId = -1;
    }

    /// <summary>Plus de vie : le cafard bascule sur le dos.</summary>
    public void GoDown()
    {
        if (!isOwner || !Conscious) return;
        if (_isInVehicle) HandleVehicleExit();
        _bleed = BleedTime;
        _selfFlip = 0f;
        Stats.downs++;
        SetStance(Stance.Downed);
        CameraController.Shake(0.8f);
        DownedServerRpc();
    }

    [ServerRpc]
    private void DownedServerRpc()
    {
        DropItemObserverRPC(Vector3.up * 1.5f, true);
        if (GlobalEconomyManager._instance != null) GlobalEconomyManager._instance.OnRoachDowned();
    }

    private void UpdateDowned(bool jumpPressed)
    {
        CurrentFocus = default;
        // Plus personne pour aider : inutile de faire attendre.
        bool hope = _selfFlipsLeft > 0;
        foreach (RoachController1 mate in All)
            if (mate != null && mate != this && mate.Conscious) hope = true;
        _bleed -= Time.deltaTime * (hope ? 1f : 8f);
        if (_bleed <= 0f)
        {
            SetStance(Stance.Dead);
            var spectator = FindAnyObjectByType<SpectatorController>();
            if (spectator != null) spectator.ActivateSpectator(_health);
            return;
        }

        if (_selfFlipsLeft <= 0) return;
        _selfFlip = Mathf.Max(0f, _selfFlip - Time.deltaTime * 1.6f);
        if (!jumpPressed) return;
        _selfFlip += 1f;
        CameraController.Shake(0.06f);
        if (_selfFlip < SelfFlipPresses) return;
        _selfFlipsLeft--;
        SteamService.Unlock(SteamService.SelfFlip);
        GetUp(0.35f);
    }

    /// <summary>Un copain vous remet sur vos pattes.</summary>
    [ServerRpc(requireOwnership: false)]
    public void ReviveServerRpc()
    {
        if (Stance == Stance.Downed && owner.HasValue) ReviveTargetRpc(owner.Value);
    }

    [TargetRpc]
    private void ReviveTargetRpc(PlayerID target)
    {
        if (Stance == Stance.Downed) GetUp(0.5f);
    }

    private void GetUp(float health01)
    {
        if (_health != null) _health.Restore(health01);
        SetStance(Stance.Normal);
        worldVelocity = Vector3.up * 2.5f;
        Fx.Puff(transform.position, Ink.Green, 10);
    }

    /// <summary>Remet le cafard à neuf dans la cour au début d'une nuit.</summary>
    public void ResetForNight(int crewSize)
    {
        if (!isOwner) return;
        if (_isInVehicle) HandleVehicleExit();
        Stats = new RoachStats { name = PlayerName };
        _distanceMeters = _hiddenSeconds = 0f;
        _selfFlipsLeft = crewSize <= 1 ? 2 : 1;
        _hideout = null;
        _glueLeft = 0;
        _boostUntil = _moltUntil = 0f;
        ExternalPull = Vector3.zero;
        Stamina = MaxStamina;
        if (_health != null) _health.Restore(1f);
        SetStance(Stance.Normal);
        var spectator = FindAnyObjectByType<SpectatorController>();
        if (spectator != null) spectator.StopSpectating();
        Teleport(_spawnPoint);
        rb.rotation = _spawnRotation;
        transform.rotation = _spawnRotation;
    }

    private void TrackStats()
    {
        if (Stance == Stance.Hidden) _hiddenSeconds += Time.deltaTime;
        Stats.hidden = Mathf.RoundToInt(_hiddenSeconds);
        Stats.distance = Mathf.RoundToInt(_distanceMeters);
        if (string.IsNullOrEmpty(Stats.name) || Stats.name == "Cafard") Stats.name = PlayerName;
    }

    // ------------------------------------------------------------------ Simulation

    private void LateUpdate()
    {
        // Colle le passager à son siège à chaque image, sans changer de parent.
        if (!_isInVehicle) return;
        Transform seat = _currentVehicle.GetSeatTransform(_currentSeat);
        if (seat == null) return;
        _pos = seat.position;
        rb.position = seat.position;
        rb.rotation = seat.rotation;
        transform.SetPositionAndRotation(seat.position, seat.rotation);
    }

    private void FixedUpdate()
    {
        if (!isOwner || _isInVehicle) return;
        float dt = Time.fixedDeltaTime;

        if (Stance == Stance.Hidden || Stance == Stance.Dead) return;

        bool free = Stance == Stance.Normal || Stance == Stance.Sneak;
        Vector2 input = free ? _moveInput : Vector2.zero;
        Vector3 before = _pos;

        jumpCooldownTimer -= dt;
        CancelGroundPenetration();
        HandleGravityAndJump(free, input);

        float speed = walkingSpeed;
        if (Stance == Stance.Sneak) speed *= 0.5f;
        else if (IsSprinting()) speed *= IsCarrying ? Mathf.Lerp(1f, _sprintMultiplier, 0.5f) : _sprintMultiplier;
        if (Boosted) speed *= 1.25f;

        Vector3 surfaceDir = ComputeSurfaceDirection(new Vector3(input.x, 0f, input.y));
        if (surfaceDir.sqrMagnitude > 0.000001f) _lastMoveDirection = surfaceDir;

        // L'intensité du stick compte : on peut marcher doucement à la manette.
        Vector3 move = surfaceDir * (speed * Mathf.Clamp01(input.magnitude)) + worldVelocity;
        if (Stance != Stance.Glued) move += ExternalPull;
        if (_dashTimer > 0f)
        {
            _dashTimer -= dt;
            move += _dashDirection * DashSpeed;
        }

        if (move.sqrMagnitude > 0.0025f) MoveWithBounces(move * dt);

        wasGrounded = isGrounded;
        if (!wasGrounded) _fallSpeed = Mathf.Max(_fallSpeed, -worldVelocity.y);
        CheckGrounded();
        if (isGrounded && jumpCooldownTimer <= 0f) SnapToSurface();

        if (isGrounded)
        {
            CancelGroundPenetration();
            Vector3 horizontal = Vector3.ProjectOnPlane(worldVelocity, groundNormal);
            worldVelocity -= horizontal * Mathf.Min(1f, (wasGrounded ? 12f : 20f) * dt);
            if (!wasGrounded) OnLanded();
        }

        if (free) HandleAntiStuck(input);
        rb.MovePosition(_pos);

        _distanceMeters += Vector3.Distance(before, _pos);
        _previousState = _currentState;
        UpdateState();
        HandleGlideAudio();
        UpdateRotation(input);
        UpdateAnimations(input);
        HandleFootsteps(input);
        if (free && isGrounded && _dashTimer <= 0f) CheckTraps();
    }

    private void CancelGroundPenetration()
    {
        if (!isGrounded) return;
        float penetration = Vector3.Dot(worldVelocity, groundNormal);
        if (penetration < 0f) worldVelocity -= penetration * groundNormal;
    }

    private void OnLanded()
    {
        if (_fallSpeed > 3f)
        {
            CameraController.Shake(Mathf.Clamp01(_fallSpeed / 14f) * 0.3f);
            LandServerRpc(transform.position, Mathf.Clamp(_fallSpeed, 3f, 10f) * 0.6f);
        }
        _fallSpeed = 0f;
    }

    private void CheckTraps()
    {
        MapContent map = MapContent.Instance;
        if (map == null) return;
        int trap = map.TrapAt(_pos);
        if (trap < 0) return;
        GetGlued(trap);
        GlobalEconomyManager._instance.TrapTriggeredServerRpc(trap);
    }

    private float NoiseFactor => Market.NoiseFactor(GlobalEconomyManager.Level(Upgrade.Legs));

    [ServerRpc]
    private void LandServerRpc(Vector3 at, float radius)
    {
        NoiseSystem.Emit(at, Mathf.Min(radius, 8f) * NoiseFactor);
        LandObserversRpc(at);
    }

    [ObserversRpc]
    private void LandObserversRpc(Vector3 at) => Fx.Puff(at, Ink.Muted, 5, 0.12f, 0.8f);

    [ServerRpc]
    private void DashServerRpc(Vector3 at)
    {
        NoiseSystem.Emit(at, 5f * NoiseFactor);
        DashObserversRpc(at);
    }

    [ObserversRpc]
    private void DashObserversRpc(Vector3 at)
    {
        Fx.Puff(at, Ink.Muted, 7, 0.14f, 1.2f);
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.Step, AudioSourceType.Player, at, 1f);
    }

    private void HandleGlideAudio()
    {
        if (AudioController.Instance == null) return;
        bool wasGliding = _previousState == PlayerState.Gliding, isGliding = _currentState == PlayerState.Gliding;
        if (!wasGliding && isGliding) AudioController.Instance.PlayLoopedSound(AudioType.Fly, AudioSourceType.Player, this);
        if (wasGliding && !isGliding) AudioController.Instance.StopSound(AudioType.Fly, this);
    }

    private void HandleFootsteps(Vector2 input)
    {
        if (!isGrounded || input.sqrMagnitude < 0.1f) return;
        stepTimer -= Time.fixedDeltaTime;
        if (stepTimer > 0f) return;

        bool sprinting = IsSprinting();
        stepTimer = stepInterval * (sprinting ? 0.7f : Stance == Stance.Sneak ? 1.6f : 1f);
        PlayStepServerRpc(transform.position, Stance == Stance.Sneak ? 0 : sprinting ? 2 : 1);
    }

    [ServerRpc]
    private void PlayStepServerRpc(Vector3 pos, int loudness)
    {
        float radius = loudness >= 2 ? 6.5f : loudness == 1 ? 2.2f : 0f;
        NoiseSystem.Emit(pos, radius * NoiseFactor);
        PlayStepObserversRpc(pos, loudness);
    }

    [ObserversRpc]
    private void PlayStepObserversRpc(Vector3 pos, int loudness)
    {
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.Step, AudioSourceType.Player, pos, loudness == 0 ? 0.15f : loudness == 1 ? 0.6f : 1f);
        if (loudness >= 2 && isOwner) Fx.Ring(pos, new Color(1f, 1f, 1f, 0.16f), 1.2f, 0.4f);
    }

    // ------------------------------------------------------------------ Véhicule

    private void HandleVehicleExit()
    {
        if (_currentVehicle != null) _currentVehicle.Server_TryExit(this);
    }

    private void HandleDriverInput()
    {
        Vector2 move = CafardInput.Blocked || moveAction == null ? Vector2.zero : moveAction.action.ReadValue<Vector2>();
        var input = new Vector3(move.y, move.x, Held(brakeAction) ? 1f : 0f);
        if (CafardInput.Pressed(CafardInput.Horn)) _currentVehicle.HonkServerRpc();

        // Envoie les changements tout de suite, sinon un rappel dix fois par seconde.
        bool changed = (input - _lastDriverInput).sqrMagnitude > 0.0004f;
        if (!changed && Time.time < _nextDriverSend) return;
        _nextDriverSend = Time.time + 0.1f;
        _lastDriverInput = input;
        _currentVehicle.Server_SendDriverInput(input.x, input.y, input.z > 0.5f);
    }

    public void OnEnteredVehicle(CarControl vehicle, int seatIndex)
    {
        _currentVehicle = vehicle;
        _currentSeat = seatIndex;
        _currentState = PlayerState.InVehicle;
        ExternalPull = Vector3.zero;
        rb.detectCollisions = false;
        foreach (Collider body in _playerColliders)
            if (body != null) body.enabled = false;
        LateUpdate();
        if (_networkAnimator != null) _networkAnimator.enabled = false;
        var animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.enabled = false;
    }

    public void OnExitedVehicle(Vector3 exitPosition)
    {
        _currentVehicle = null;
        _currentSeat = -1;
        _currentState = PlayerState.Grounded;
        rb.detectCollisions = true;
        foreach (Collider body in _playerColliders)
            if (body != null) body.enabled = true;

        Quaternion upright = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        rb.rotation = upright;
        transform.rotation = upright;
        if (isOwner) Teleport(exitPosition);
        for (int i = 0; i < _sentBools.Length; i++) _sentBools[i] = -1;
        if (_networkAnimator != null) _networkAnimator.enabled = true;
        var animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.enabled = true;
    }

    // ------------------------------------------------------------------ Déplacement sur les surfaces

    private Vector3 CastOrigin => _pos + rb.rotation * sc.center;

    private void HandleAntiStuck(Vector2 input)
    {
        _stuckCheckTimer += Time.fixedDeltaTime;
        if (_stuckCheckTimer < _stuckCheckInterval) return;
        _stuckCheckTimer = 0f;

        float moved = Vector3.Distance(_pos, _lastStuckCheckPos);
        _lastStuckCheckPos = _pos;
        if (input.sqrMagnitude <= 0.01f || moved >= _stuckDistThreshold)
        {
            _stuckAttemptCount = 0;
            return;
        }

        if (++_stuckAttemptCount >= _stuckMaxAttempts)
        {
            _pos += Vector3.up * (sc.radius * 1.5f);
            worldVelocity = Vector3.up * 2f;
            groundNormal = Vector3.up;
            isGrounded = false;
            _stuckAttemptCount = 0;
            return;
        }

        Vector3 eject = ComputeEjectDirection();
        worldVelocity += (eject.sqrMagnitude < 0.01f ? Vector3.up : eject) * _stuckEjectForce;
    }

    private static readonly Vector3[] ProbeDirections =
        { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

    private Vector3 ComputeEjectDirection()
    {
        Vector3 sum = Vector3.zero;
        foreach (Vector3 dir in ProbeDirections)
        {
            int hits = Physics.SphereCastNonAlloc(CastOrigin, sc.radius, dir, hitCache, sc.radius * 2.2f, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (hitCache[i].collider != null && hitCache[i].collider.transform != transform)
                    sum += hitCache[i].normal;
        }
        return sum.normalized;
    }

    private void MoveWithBounces(Vector3 movement)
    {
        for (int i = 0; i < maxBounces && movement.sqrMagnitude > 0.00000001f; i++)
        {
            float distance = movement.magnitude;
            Vector3 dir = movement / distance;
            if (!SphereCast(dir, distance + skinWidth, out RaycastHit hit))
            {
                _pos += movement;
                return;
            }

            float travelled = Mathf.Max(0f, hit.distance - skinWidth);
            _pos += dir * travelled;
            Vector3 slide = Vector3.ProjectOnPlane(dir, hit.normal);
            groundNormal = hit.normal;
            if (slide.sqrMagnitude < 0.001f)
            {
                _pos += hit.normal * (skinWidth * 0.5f);
                return;
            }
            movement = slide.normalized * Mathf.Max(0f, distance - travelled);
        }
    }

    private Vector3 ComputeSurfaceDirection(Vector3 inputDir)
    {
        if (inputDir.sqrMagnitude < 0.001f) return Vector3.zero;

        if (cameraRig != null && Vector3.Angle(groundNormal, Vector3.up) <= 45f)
        {
            Vector3 camForward = Vector3.ProjectOnPlane(cameraRig.forward, groundNormal).normalized;
            Vector3 camRight = Vector3.ProjectOnPlane(cameraRig.right, groundNormal).normalized;
            if (camForward.sqrMagnitude > 0.01f)
                return (camForward * inputDir.z + camRight * inputDir.x).normalized;
        }

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, groundNormal).normalized;
        Vector3 right = Vector3.ProjectOnPlane(transform.right, groundNormal).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.Cross(groundNormal, transform.right).normalized;
        return (forward * inputDir.z + right * inputDir.x).normalized;
    }

    private void CheckGrounded()
    {
        isGrounded = Probe(-groundNormal, out RaycastHit best);
        if (Probe(Vector3.down, out RaycastHit below) && (!isGrounded || below.distance < best.distance))
        {
            best = below;
            isGrounded = true;
        }
        if (isGrounded) groundNormal = best.normal;
    }

    private bool Probe(Vector3 dir, out RaycastHit best)
    {
        best = default;
        float bestDistance = float.MaxValue;
        int count = Physics.SphereCastNonAlloc(CastOrigin, sc.radius, dir, hitCache, skinWidth * 6f, collisionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hitCache[i];
            if (hit.collider == null || hit.collider.transform == transform || hit.distance <= 0f || hit.distance >= bestDistance) continue;
            bestDistance = hit.distance;
            best = hit;
        }
        return bestDistance < float.MaxValue;
    }

    private void SnapToSurface()
    {
        if (TrySnap(-groundNormal, snapDownDist)) return;
        TrySnap(Vector3.down, snapDownDist * 0.5f);
    }

    private bool TrySnap(Vector3 dir, float distance)
    {
        if (!SphereCast(dir, distance, out RaycastHit hit)) return false;
        float gap = hit.distance - skinWidth;
        if (gap > 0.02f) _pos += dir * gap;
        groundNormal = hit.normal;
        isGrounded = true;
        return true;
    }

    private bool SphereCast(Vector3 dir, float distance, out RaycastHit closest)
    {
        closest = default;
        int hits = Physics.SphereCastNonAlloc(CastOrigin, sc.radius, dir, hitCache, distance, collisionMask, QueryTriggerInteraction.Ignore);
        float min = float.MaxValue;
        for (int i = 0; i < hits; i++)
        {
            RaycastHit hit = hitCache[i];
            if (hit.collider == null || hit.collider.transform == transform || hit.distance >= min) continue;
            min = hit.distance;
            closest = hit;
        }
        return min < float.MaxValue;
    }

    private void HandleGravityAndJump(bool free, Vector2 input)
    {
        float dt = Time.fixedDeltaTime;
        bool gliding = _currentState == PlayerState.Gliding;

        if (!isGrounded)
        {
            float gravity = gliding ? _glideGravity : _gravityStrength;
            if (worldVelocity.y > 0f) gravity *= _jumpHeld ? _jumpApexGravityMultiplier : _jumpCutGravityMultiplier;
            else if (worldVelocity.y < 0f) gravity *= _fallGravityMultiplier;

            worldVelocity += Vector3.down * (gravity * dt);
            // Toujours une légère descente, sinon on plane sans fin.
            float glideFall = Mathf.Min(_glideFallRate, -0.6f);
            if (gliding && worldVelocity.y < glideFall) worldVelocity.y = glideFall;
            groundNormal = Vector3.Slerp(groundNormal, Vector3.up, dt * 3f);
        }

        bool canJump = free && (isGrounded || Time.time - _lastGroundedTime <= _coyoteTime);
        if (_jumpBufferTimer > 0f && canJump && Time.time >= _nextJumpTime)
        {
            isGrounded = false;
            Vector3 jumpDir = groundNormal.normalized;
            if (Vector3.Dot(worldVelocity, jumpDir) > 0f)
                worldVelocity = Vector3.ProjectOnPlane(worldVelocity, jumpDir);

            // Chargé, on ne fait qu'un petit bond.
            worldVelocity += jumpDir * (jumpVelocity * _jumpPowerMultiplier * (IsCarrying ? 0.6f : 1f));
            worldVelocity += ComputeSurfaceDirection(new Vector3(input.x, 0f, input.y)) * _jumpHorizontalBoost;
            if (worldVelocity.y < _jumpGraceVelocityClamp) worldVelocity.y = _jumpGraceVelocityClamp;

            _jumpBufferTimer = 0f;
            _lastGroundedTime = -10f;
            _nextJumpTime = Time.time + _jumpCooldown;
            jumpCooldownTimer = _jumpCooldown;
        }

        if (!_jumpHeld && worldVelocity.y > 0f)
            worldVelocity.y = Mathf.MoveTowards(worldVelocity.y, 0f, _gravityStrength * 2.5f * dt);
    }

    private void UpdateState()
    {
        if (isGrounded) _currentState = IsCarrying ? PlayerState.Carrying : PlayerState.Grounded;
        else if (Vector3.Angle(groundNormal, Vector3.up) > _maxSlopeAngle) _currentState = PlayerState.WallClimbing;
        else if (_jumpHeld && !IsCarrying && worldVelocity.y <= 0.5f && (Stamina > 0f || Boosted)) _currentState = PlayerState.Gliding;
        else _currentState = PlayerState.Falling;
    }

    private void UpdateRotation(Vector2 input)
    {
        float dt = Time.fixedDeltaTime;
        Vector3 up = groundNormal;
        bool onBack = Stance == Stance.PlayDead || Stance == Stance.Downed;
        bool wallLike = Vector3.Angle(groundNormal, Vector3.up) > 45f;

        Vector3 forward;
        float speed;
        if (input.sqrMagnitude > 0.001f)
        {
            forward = Vector3.ProjectOnPlane(_lastMoveDirection, up);
            speed = wallLike ? rotationSmoothing : rotationSmoothing * 2f;
        }
        else
        {
            forward = Vector3.ProjectOnPlane(wallLike ? Vector3.up : transform.forward, up);
            speed = _alignSpeed;
        }
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.Cross(up, transform.right);
        if (forward.sqrMagnitude < 0.0001f) return;

        // Sur le dos : les pattes en l'air.
        Quaternion target = Quaternion.LookRotation(forward.normalized, onBack ? -up : up);
        rb.MoveRotation(Quaternion.Slerp(rb.rotation, target, (onBack ? 10f : speed) * dt));
    }

    private void UpdateAnimations(Vector2 input)
    {
        if (_networkAnimator == null) return;
        bool moving = input.sqrMagnitude > 0.01f || Stance == Stance.Downed || Stance == Stance.Glued;
        bool flying = !isGrounded && _currentState != PlayerState.WallClimbing && !IsCarrying;
        SetBool(0, "Item", IsCarrying);
        SetBool(1, "Run", isGrounded && moving && !IsCarrying);
        SetBool(2, "Fly", flying);
    }

    private readonly int[] _sentBools = { -1, -1, -1 };

    private void SetBool(int index, string parameter, bool value)
    {
        int encoded = value ? 1 : 0;
        if (_sentBools[index] == encoded) return;
        _sentBools[index] = encoded;
        _networkAnimator.SetBool(parameter, value);
    }

    // ------------------------------------------------------------------ Accès pour les autres scripts

    /// <summary>Tant que la vieille mue attire l'œil, les humains ne voient pas le vrai cafard.</summary>
    public bool Molted => Time.time < _moltUntil;
    public void StartMolt(float seconds) => _moltUntil = Time.time + seconds;

    public void ApplyExternalForce(Vector3 force) => worldVelocity += force;
    public void AddVelocity(Vector3 velocity)
    {
        worldVelocity += velocity;
        isGrounded = false;
        jumpCooldownTimer = 0.2f;
    }
    public Vector3 GetGroundNormal() => groundNormal;
    public bool IsGrounded => isGrounded;
    public Vector3 GroundNormal => groundNormal;
}
