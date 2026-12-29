using System;
using System.Collections;
using System.Collections.Generic;
using Cafard;
using Cafard.Rules;
using OfficeAI;
using PurrLobby;
using PurrNet;
using UnityEngine;
using Random = UnityEngine.Random;

public enum MatchPhase { Waiting, Night, Closing, Market, Over }

/// <summary>
/// Le directeur de partie. Le serveur enchaîne les nuits, la dette et le marché noir ;
/// les autres machines ne font que lire les valeurs synchronisées.
/// </summary>
public class GlobalEconomyManager : NetworkBehaviour
{
    public static GlobalEconomyManager _instance;

    [Header("Timer Settings")]
    public SyncVar<float> TimeDuration = new SyncVar<float>(300);
    public SyncVar<int> totalMoney = new SyncVar<int>(0);

    [Header("Player Spawn Settings")]
    [Tooltip("Taille maximale de l'équipe. La partie n'attend que les joueurs réellement présents dans le salon.")]
    [SerializeField] private int expectedPlayerCount = 4;
    [SerializeField] private float _maxWait = 25f;

    // ---- État partagé ----
    private readonly SyncVar<int> _phase = new SyncVar<int>(0);
    private readonly SyncVar<int> _night = new SyncVar<int>(1);
    private readonly SyncVar<int> _event = new SyncVar<int>(0);
    private readonly SyncVar<int> _quota = new SyncVar<int>(300);
    private readonly SyncVar<int> _wallet = new SyncVar<int>(0);
    private readonly SyncVar<int> _combo = new SyncVar<int>(0);
    private readonly SyncVar<int> _ready = new SyncVar<int>(0);
    private readonly SyncVar<int> _lastBonus = new SyncVar<int>(0);
    private readonly SyncVar<float> _remainingShared = new SyncVar<float>(300f);
    private readonly SyncVar<float> _alert = new SyncVar<float>(0f, 0.2f);
    private readonly SyncVar<bool> _leaving = new SyncVar<bool>(false);
    private readonly SyncVar<bool> _endless = new SyncVar<bool>(false);
    private readonly SyncVar<string> _upgrades = new SyncVar<string>("");
    private readonly SyncVar<string> _gadgets = new SyncVar<string>("");
    private readonly SyncVar<string> _contracts = new SyncVar<string>("");
    private readonly SyncVar<string> _traps = new SyncVar<string>("");
    private readonly SyncVar<string> _report = new SyncVar<string>("");

    public MatchPhase Phase => (MatchPhase)_phase.value;
    public bool NightRunning => Phase == MatchPhase.Night;
    public int Night => _night.value;
    public NightEvent Event => (NightEvent)_event.value;
    public int Quota => _quota.value;
    public int Wallet => _wallet.value;
    public int ComboSteps => _combo.value;
    public int ReadyCount => _ready.value;
    public int LastBonus => _lastBonus.value;
    public bool Endless => _endless.value;
    public bool Leaving => _leaving.value;
    public bool QuotaReached => totalMoney.value >= _quota.value;
    public float AlertLevel => _alert.value;
    public string Report => _report.value;
    public int CrewSize => Mathf.Max(1, RoachController1.All.Count);
    public float HumanSpeed => Campaign.HumanSpeed(Night, Event) * Alert.Boost(AlertLevel);
    public List<Contract> CurrentContracts => Contracts.Decode(_contracts.value);

    /// <summary>Prévient l'interface : vente (texte, montant, série), phase changée.</summary>
    public event Action<string, int, int, bool> Sold;
    public event Action<MatchPhase> PhaseChanged;

    // ---- Serveur seulement ----
    private readonly Dictionary<PlayerID, RoachStats> _stats = new Dictionary<PlayerID, RoachStats>();
    private readonly Dictionary<PlayerID, RoachStats> _matchStats = new Dictionary<PlayerID, RoachStats>();
    private readonly HashSet<PlayerID> _readyPlayers = new HashSet<PlayerID>();
    private readonly List<OfficerNPC> _reinforcements = new List<OfficerNPC>();
    private readonly System.Random _dice = new System.Random();
    private float _remaining, _nextTimeSync, _alertExact, _lastSale = -100f, _waited, _allDownFor;
    private int _totalEarned;
    private bool _busy, _everSpotted;

    // Copie locale du compte à rebours, recalée à chaque message du serveur.
    private float _localRemaining = 300f;

    public static int Level(Upgrade upgrade)
        => _instance == null ? 0 : Market.Decode(_instance._upgrades.value, Market.UpgradeCount)[(int)upgrade];

    public int Stock(Gadget gadget) => Market.Decode(_gadgets.value, Market.GadgetCount)[(int)gadget];

    public float SightAt(Vector3 position)
    {
        float sight = Campaign.HumanSight(Event) * Alert.Boost(AlertLevel);
        return MapContent.Instance != null && MapContent.Instance.IsDark(position) ? sight * 0.5f : sight;
    }

    private void Awake() => _instance = this;

    protected override void OnSpawned()
    {
        base.OnSpawned();
        _instance = this;
        _remainingShared.onChanged += OnRemainingSync;
        _phase.onChanged += OnPhaseSync;
        _traps.onChanged += OnTrapsSync;
        _event.onChanged += OnEventSync;
        OnTrapsSync(_traps.value);
    }

    private void OnDestroy()
    {
        _remainingShared.onChanged -= OnRemainingSync;
        _phase.onChanged -= OnPhaseSync;
        _traps.onChanged -= OnTrapsSync;
        _event.onChanged -= OnEventSync;
        if (_instance == this) _instance = null;
    }

    private void OnRemainingSync(float value) => _localRemaining = value;

    private void OnTrapsSync(string value)
    {
        if (MapContent.Instance != null) MapContent.Instance.ShowTraps(value);
    }

    private void OnEventSync(int value)
    {
        if (MapContent.Instance != null) MapContent.Instance.SetPowerCut((NightEvent)value == NightEvent.PowerCut);
    }

    private void OnPhaseSync(int value)
    {
        var phase = (MatchPhase)value;
        RoachController1 roach = RoachController1.Local;
        if (phase == MatchPhase.Night && roach != null) roach.ResetForNight(CrewSize);
        if (phase == MatchPhase.Closing && roach != null) SubmitStatsServerRpc(roach.Stats.Encode());
        PhaseChanged?.Invoke(phase);
    }

    // ------------------------------------------------------------------ Temps

    public float GetRemainingTime() => Mathf.Max(0f, isServer ? _remaining : _localRemaining);
    public int GetTotalMoney() => totalMoney.value;
    public bool IsTimerRunning() => NightRunning;

    private void Update()
    {
        _localRemaining -= Time.deltaTime;
        if (!isServer || _busy) return;

        switch (Phase)
        {
            case MatchPhase.Waiting: UpdateWaiting(); break;
            case MatchPhase.Night: UpdateNight(); break;
            case MatchPhase.Market: UpdateMarket(); break;
        }
    }

    private void Tick()
    {
        _remaining -= Time.deltaTime;
        if (Time.time < _nextTimeSync) return;
        _nextTimeSync = Time.time + 0.5f;
        _remainingShared.value = Mathf.Max(0f, _remaining);
    }

    private void SetRemaining(float seconds)
    {
        _remaining = seconds;
        _localRemaining = seconds;
        _remainingShared.value = seconds;
    }

    /// <summary>Attend tous les membres du salon, mais jamais indéfiniment.</summary>
    private void UpdateWaiting()
    {
        if (RoachController1.All.Count == 0) return;
        _waited += Time.deltaTime;
        if (_waited < 1.5f) return;
        if (RoachController1.All.Count < ExpectedCrew() && _waited < _maxWait) return;

        CampaignSave save = Launch.Resume ? LocalStore.LoadCampaign() : null;
        Launch.Resume = false;
        _endless.value = save != null ? save.endless : Launch.Endless;
        if (save != null)
        {
            _night.value = save.nextNight;
            _wallet.value = save.wallet;
            _upgrades.value = save.upgrades;
            _gadgets.value = save.gadgets;
            _totalEarned = save.totalEarned;
        }
        else
        {
            _night.value = 1;
            _upgrades.value = Market.Encode(new int[Market.UpgradeCount]);
            // De quoi essayer les gadgets dès la première nuit.
            _gadgets.value = Market.Encode(new[] { 1, 1, 0, 1 });
        }
        StartCoroutine(BeginNight());
    }

    private int ExpectedCrew()
    {
        int connected = networkManager != null ? networkManager.playerCount : 1;
        LobbyDataHolder holder = FindFirstObjectByType<LobbyDataHolder>();
        int inLobby = holder != null && !OfflineMode.Active && holder.CurrentLobby.IsValid && holder.CurrentLobby.Members != null
            ? holder.CurrentLobby.Members.Count : 1;
        return Mathf.Clamp(Mathf.Max(connected, inLobby), 1, expectedPlayerCount);
    }

    // ------------------------------------------------------------------ Nuit

    private IEnumerator BeginNight()
    {
        _busy = true;
        int crew = CrewSize;
        NightEvent evt = Campaign.PickEvent(Night, Event, _dice);
        _event.value = (int)evt;
        _quota.value = Campaign.Quota(Night, crew);
        totalMoney.value = 0;
        _combo.value = 0;
        _lastSale = -100f;
        _alertExact = 0f;
        _alert.value = 0f;
        _leaving.value = false;
        _allDownFor = 0f;
        _everSpotted = false;
        _stats.Clear();
        _contracts.value = Contracts.Encode(Contracts.Pick(Night, crew, _dice));
        _traps.value = PickTraps(Campaign.TrapCount(Night, evt));
        SetRemaining(Campaign.NightSeconds);

        SetupHumans(Campaign.ExtraHumans(Night, evt));
        List<GameObject> golden = SpawnLoot(crew, evt);
        _phase.value = (int)MatchPhase.Night;

        // Les objets doivent exister partout avant qu'on parle d'eux.
        yield return new WaitForSeconds(1f);
        foreach (GameObject item in golden)
            if (item != null) MarkGoldenObserversRpc(item);
        _busy = false;
    }

    private string PickTraps(int count)
    {
        var spots = new List<int>();
        // Les trois premiers emplacements sont à l'entrée : on les laisse libres.
        for (int i = 3; i < MapData.Traps.Length; i++) spots.Add(i);
        var chosen = new List<string>();
        for (int i = 0; i < count && spots.Count > 0; i++)
        {
            int k = _dice.Next(spots.Count);
            chosen.Add(spots[k].ToString());
            spots.RemoveAt(k);
        }
        return string.Join(",", chosen);
    }

    private List<GameObject> SpawnLoot(int crew, NightEvent evt)
    {
        foreach (ItemPickUp old in ItemPickUp.All.ToArray())
            if (old != null) Destroy(old.gameObject);

        var golden = new List<GameObject>();
        GameObject[] prefabs = CafardArt.Instance.loot;
        var spots = new List<Vector3>(MapData.Loot);
        int count = Campaign.LootCount(Night, crew, evt);
        for (int i = 0; i < count && spots.Count > 0; i++)
        {
            int k = _dice.Next(spots.Count);
            Vector3 spot = spots[k];
            spots.RemoveAt(k);

            LootKind kind = Loot.Pick(spot.z, _dice.NextDouble());
            // Marée fraîche : un fruit sur deux devient un poisson.
            if (evt == NightEvent.FreshTide && !Loot.IsSeafood(kind) && _dice.Next(2) == 0) kind = LootKind.Fish;
            if (evt == NightEvent.SharkDelivery && i == 0) kind = LootKind.Shark;

            GameObject prefab = (int)kind < prefabs.Length ? prefabs[(int)kind] : null;
            if (prefab == null) continue;
            Vector3 at = MapContent.Ground(new Vector2(spot.x, spot.y)) + Vector3.up * 0.6f;
            GameObject item = Instantiate(prefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (_dice.NextDouble() < Loot.GoldenChance(Night) && kind != LootKind.Shark) golden.Add(item);
        }
        return golden;
    }

    [ObserversRpc]
    private void MarkGoldenObserversRpc(GameObject item)
    {
        if (item != null && item.TryGetComponent(out ItemPickUp loot)) loot.SetGolden(true);
    }

    private void SetupHumans(int extra)
    {
        _reinforcements.RemoveAll(human => human == null);
        while (_reinforcements.Count > extra)
        {
            Destroy(_reinforcements[_reinforcements.Count - 1].gameObject);
            _reinforcements.RemoveAt(_reinforcements.Count - 1);
        }

        OfficerNPC model = null;
        foreach (OfficerNPC human in OfficerNPC.All)
            if (human != null && !_reinforcements.Contains(human))
            {
                model = human;
                human.ResetForNight();
            }

        GameObject[] prefabs = CafardArt.Instance.humans;
        if (model == null || prefabs.Length == 0) return;
        foreach (OfficerNPC human in _reinforcements) human.ResetForNight();
        while (_reinforcements.Count < extra)
        {
            // Des rondes au fond du bureau, différentes pour chacun.
            var rounds = new Transform[4];
            for (int i = 0; i < rounds.Length; i++)
            {
                rounds[i] = new GameObject("Ronde").transform;
                rounds[i].SetParent(transform, false);
                rounds[i].position = MapContent.Ground(MapData.Traps[_dice.Next(MapData.Traps.Length / 3, MapData.Traps.Length)]);
            }

            GameObject prefab = prefabs[_reinforcements.Count % prefabs.Length];
            GameObject go = Instantiate(prefab, rounds[0].position, Quaternion.identity);
            go.transform.localScale = model.transform.localScale;
            if (!go.TryGetComponent(out OfficerNPC recruit)) { Destroy(go); return; }
            recruit.CopyRounds(model, rounds);
            _reinforcements.Add(recruit);
        }
    }

    private void UpdateNight()
    {
        Tick();
        _alertExact = Mathf.Max(0f, _alertExact - Alert.DecayPerSecond * Time.deltaTime);
        if (Mathf.Abs(_alertExact - _alert.value) > 0.5f || (_alertExact <= 0f && _alert.value > 0f)) _alert.value = _alertExact;
        if (_combo.value > 0 && Time.time - _lastSale > Combo.Window) _combo.value = 0;

        bool anyoneLeft = false;
        foreach (RoachController1 roach in RoachController1.All)
            if (roach != null && roach.Alive) anyoneLeft = true;
        _allDownFor = anyoneLeft ? 0f : _allDownFor + Time.deltaTime;

        if (_remaining <= 0f || _allDownFor > 2f) StartCoroutine(EndNight());
    }

    public void RaiseAlert(float amount)
    {
        if (amount > 0f) _everSpotted = true;
        if (isServer && NightRunning) _alertExact = Mathf.Clamp(_alertExact + amount, 0f, 100f);
    }

    /// <summary>Le quota est atteint : l'équipe peut rentrer sans attendre l'aube.</summary>
    [ServerRpc(requireOwnership: false)]
    public void CallItANightServerRpc()
    {
        if (!NightRunning || !QuotaReached || _leaving.value) return;
        _leaving.value = true;
        if (_remaining > Campaign.LeaveCountdown) SetRemaining(Campaign.LeaveCountdown);
    }

    // ------------------------------------------------------------------ Ventes et contrats

    /// <summary>Serveur : appelé par le conteneur.</summary>
    public void OnItemSold(ItemPickUp item)
    {
        RoachController1 seller = item.LastHolder;
        int steps = Combo.Next(_combo.value, Time.time - _lastSale);
        _combo.value = steps;
        _lastSale = Time.time;

        int price = Loot.SalePrice(item.price, item.Golden, Loot.IsSeafood(item.kind), Event, steps,
            Market.HaggleBonus(Level(Upgrade.Haggle)));
        totalMoney.value += price;

        List<Contract> contracts = CurrentContracts;
        for (int i = 0; i < contracts.Count; i++)
            contracts[i] = Contracts.OnSale(contracts[i], item.kind, item.Golden, steps);
        _contracts.value = Contracts.Encode(contracts);

        if (seller != null && seller.owner.HasValue)
        {
            RoachStats stats = StatsOf(_stats, seller.owner.Value);
            stats.sold += price;
            stats.items++;
        }
        SoldObserversRpc((int)item.kind, item.Golden, price, steps, item.transform.position);
    }

    private static RoachStats StatsOf(Dictionary<PlayerID, RoachStats> table, PlayerID player)
    {
        if (!table.TryGetValue(player, out RoachStats stats)) table[player] = stats = new RoachStats();
        return stats;
    }

    [ObserversRpc]
    private void SoldObserversRpc(int kindIndex, bool golden, int price, int steps, Vector3 at)
    {
        var kind = (LootKind)kindIndex;
        Fx.Popup(at + Vector3.up * 0.8f, "+" + price, golden ? Ink.Gold : Ink.Green, 4f);
        Fx.Puff(at, golden ? Ink.Gold : Ink.Green, golden ? 20 : 10);
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.SellItem, AudioSourceType.Game, at);

        SteamService.Unlock(SteamService.FirstSale);
        if (kind == LootKind.Shark) SteamService.Unlock(SteamService.Shark);
        if (golden) SteamService.Unlock(SteamService.Golden);
        if (steps >= Combo.MaxSteps) SteamService.Unlock(SteamService.MaxCombo);
        Sold?.Invoke(Loc.T("loot." + kind.ToString().ToLowerInvariant()), price, steps, golden);
    }

    /// <summary>Serveur : un cafard est tombé sur le dos.</summary>
    public void OnRoachDowned()
    {
        List<Contract> contracts = CurrentContracts;
        for (int i = 0; i < contracts.Count; i++) contracts[i] = Contracts.OnDowned(contracts[i]);
        _contracts.value = Contracts.Encode(contracts);
        RaiseAlert(-Alert.Caught);
    }

    // ------------------------------------------------------------------ Carte et gadgets

    private RoachController1 RoachOf(PlayerID player)
    {
        foreach (RoachController1 roach in RoachController1.All)
            if (roach != null && roach.owner.HasValue && roach.owner.Value == player) return roach;
        return null;
    }

    [ServerRpc(requireOwnership: false)]
    public void TrapTriggeredServerRpc(int trap, RPCInfo info = default)
    {
        RoachController1 roach = RoachOf(info.sender);
        if (roach == null || !NightRunning) return;
        RaiseAlert(Alert.TrapTriggered);
        NoiseSystem.Emit(roach.transform.position, 9f);
        SplatObserversRpc(roach.transform.position);
    }

    [ObserversRpc]
    private void SplatObserversRpc(Vector3 at)
    {
        Fx.Puff(at, Ink.Gold, 9, 0.16f, 1f);
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.DropItem, AudioSourceType.Player, at);
    }

    [ServerRpc(requireOwnership: false)]
    public void TrapSpentServerRpc(int trap)
    {
        var left = new List<string>(_traps.value.Split(','));
        if (left.Remove(trap.ToString())) _traps.value = string.Join(",", left);
    }

    [ServerRpc(requireOwnership: false)]
    public void UseInteractableServerRpc(int id, RPCInfo info = default)
    {
        MapContent map = MapContent.Instance;
        if (!NightRunning || map == null || id < 0 || id >= map.Interactables.Count) return;
        MapInteractable target = map.Interactables[id];
        RoachController1 roach = RoachOf(info.sender);
        if (roach == null || !target.Ready || Vector3.Distance(roach.transform.position, target.UsePoint) > 4f) return;

        StatsOf(_stats, info.sender).gadgets++;
        if (target.type == InteractableType.Distraction) StartCoroutine(MakeNoise(target.transform.position, 24f, 3, 2.5f));
        InteractableUsedObserversRpc(id);
    }

    [ObserversRpc]
    private void InteractableUsedObserversRpc(int id)
    {
        MapContent map = MapContent.Instance;
        if (map == null || id >= map.Interactables.Count) return;
        MapInteractable target = map.Interactables[id];
        if (target.type == InteractableType.Switch)
        {
            target.ReadyAt = Time.time + 45f;
            map.SwitchOff(id, 20f);
            Fx.Popup(target.transform.position + Vector3.up * 1.8f, Loc.T("fx.click"), Ink.Cream, 4f);
            return;
        }
        target.ReadyAt = Time.time + 25f;
        target.Rattle(7f);
        Fx.Popup(target.transform.position + Vector3.up * 1.2f, Loc.T("fx.ring"), Ink.Gold, 5f);
    }

    /// <summary>Serveur : un bruit répété au même endroit.</summary>
    private IEnumerator MakeNoise(Vector3 at, float radius, int pulses, float interval)
    {
        for (int i = 0; i < pulses && NightRunning; i++)
        {
            NoiseSystem.Emit(at, radius);
            NoiseObserversRpc(at);
            yield return new WaitForSeconds(interval);
        }
    }

    [ObserversRpc]
    private void NoiseObserversRpc(Vector3 at)
    {
        Fx.Ring(at, Ink.Gold, 4f, 0.8f);
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.SellItem, AudioSourceType.Mob, at, 0.7f);
    }

    [ServerRpc(requireOwnership: false)]
    public void UseGadgetServerRpc(int index, Vector3 at, RPCInfo info = default)
    {
        int[] stock = Market.Decode(_gadgets.value, Market.GadgetCount);
        RoachController1 roach = RoachOf(info.sender);
        if (!NightRunning || roach == null || index < 0 || index >= stock.Length || stock[index] <= 0) return;
        stock[index]--;
        _gadgets.value = Market.Encode(stock);

        var gadget = (Gadget)index;
        if (gadget == Gadget.StinkBomb)
        {
            foreach (OfficerNPC human in OfficerNPC.All)
                if (human != null && Vector3.Distance(human.transform.position, at) < 7f) human.Stun(6f);
        }
        else if (gadget == Gadget.Buzzer) StartCoroutine(MakeNoise(at, 20f, 7, 2f));
        else if (gadget == Gadget.Molt) NoiseSystem.Emit(at, 8f);
        GadgetObserversRpc(index, at, roach.gameObject);
    }

    [ObserversRpc]
    private void GadgetObserversRpc(int index, Vector3 at, GameObject user)
    {
        var gadget = (Gadget)index;
        Color color = gadget == Gadget.StinkBomb ? Ink.Green : gadget == Gadget.Soda ? Ink.Blue : Ink.Gold;
        Fx.Ring(at, color, gadget == Gadget.StinkBomb ? 7f : 1.6f, 0.9f);
        Fx.Puff(at, color, gadget == Gadget.StinkBomb ? 34 : 10, gadget == Gadget.StinkBomb ? 0.5f : 0.2f, 2.4f);
        Fx.Popup(at + Vector3.up * 1f, Loc.T("gadget." + gadget), color, 3f);
        if (gadget == Gadget.Molt && user != null && user.TryGetComponent(out RoachController1 roach)) roach.StartMolt(6f);
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.PickItem, AudioSourceType.Player, at);
    }

    // ------------------------------------------------------------------ Fin de nuit, marché, fin de partie

    [ServerRpc(requireOwnership: false)]
    private void SubmitStatsServerRpc(string encoded, RPCInfo info = default)
    {
        RoachStats sent = RoachStats.Decode(encoded);
        RoachStats mine = StatsOf(_stats, info.sender);
        // L'argent est compté par le serveur, le reste vient du joueur.
        sent.sold = mine.sold;
        sent.items = mine.items;
        sent.gadgets += mine.gadgets;
        _stats[info.sender] = sent;
    }

    private IEnumerator EndNight()
    {
        _busy = true;
        bool success = QuotaReached;
        int surplus = Mathf.Max(0, totalMoney.value - _quota.value);
        int bonus = 0;
        if (success)
            foreach (Contract contract in CurrentContracts)
                if (Contracts.Paid(contract)) bonus += contract.reward;

        _phase.value = (int)MatchPhase.Closing;
        yield return new WaitForSeconds(1.5f);

        var lines = new List<string>();
        foreach (KeyValuePair<PlayerID, RoachStats> entry in _stats)
        {
            if (RoachOf(entry.Key) == null) continue;
            lines.Add(entry.Value.Encode());
            RoachStats total = StatsOf(_matchStats, entry.Key);
            total.name = entry.Value.name;
            total.Add(entry.Value);
        }
        _report.value = string.Join(";", lines);
        _totalEarned += totalMoney.value;
        yield return new WaitForSeconds(3f);

        if (!success)
        {
            Finish(false, _allDownFor > 2f ? "end.allDown" : "end.quota");
            yield break;
        }

        // La Cafaïa prend sa part ; le reste, les contrats et un petit pourboire vont à l'équipe.
        int tip = Mathf.RoundToInt(_quota.value * 0.15f);
        _lastBonus.value = bonus;
        _wallet.value += surplus + bonus + tip;

        if (!_endless.value && Night >= Campaign.Nights)
        {
            Finish(true, "end.win");
            yield break;
        }

        NightClearedObserversRpc(Night, !_everSpotted);
        _readyPlayers.Clear();
        _ready.value = 0;
        SetRemaining(Campaign.MarketSeconds);
        SaveProgress();
        _phase.value = (int)MatchPhase.Market;
        _busy = false;
    }

    [ObserversRpc]
    private void NightClearedObserversRpc(int night, bool unseen)
    {
        SteamService.Unlock(SteamService.FirstNight);
        if (night >= 10) SteamService.Unlock(SteamService.Endless);
        if (unseen) SteamService.Unlock(SteamService.Ghost);
        // Un chapeau la première fois qu'on passe la troisième nuit ; les autres se gagnent en payant la dette.
        if (night >= 3 && LocalStore.Profile.bestNight < 3)
        {
            string hat = SkinUnlockManager.Instance.UnlockRandom();
            if (hat.Length > 0) Hud.Toast(Loc.T("toast.hat", hat), Ink.Gold);
        }
        LocalStore.Profile.bestNight = Mathf.Max(LocalStore.Profile.bestNight, night);
        LocalStore.Profile.bestNightMoney = Mathf.Max(LocalStore.Profile.bestNightMoney, totalMoney.value);
        LocalStore.SaveProfile();
    }

    private void SaveProgress() => LocalStore.SaveCampaign(new CampaignSave
    {
        nextNight = Night + 1,
        wallet = _wallet.value,
        upgrades = _upgrades.value,
        gadgets = _gadgets.value,
        endless = _endless.value,
        totalEarned = _totalEarned
    });

    private void UpdateMarket()
    {
        Tick();
        _readyPlayers.RemoveWhere(player => RoachOf(player) == null);
        if (_ready.value != _readyPlayers.Count) _ready.value = _readyPlayers.Count;
        if (_remaining > 0f && _readyPlayers.Count < CrewSize) return;

        SaveProgress();
        _night.value++;
        StartCoroutine(BeginNight());
    }

    [ServerRpc(requireOwnership: false)]
    public void ReadyServerRpc(RPCInfo info = default)
    {
        if (Phase == MatchPhase.Market) _readyPlayers.Add(info.sender);
    }

    [ServerRpc(requireOwnership: false)]
    public void BuyUpgradeServerRpc(int index)
    {
        int[] levels = Market.Decode(_upgrades.value, Market.UpgradeCount);
        if (Phase != MatchPhase.Market || index < 0 || index >= levels.Length) return;
        int cost = Market.Cost((Upgrade)index, levels[index]);
        if (cost < 0 || cost > _wallet.value) return;
        _wallet.value -= cost;
        levels[index]++;
        _upgrades.value = Market.Encode(levels);

        bool complete = true;
        for (int i = 0; i < levels.Length; i++) complete &= levels[i] >= Market.MaxLevel((Upgrade)i);
        BoughtObserversRpc("upgrade." + (Upgrade)index, complete);
    }

    [ServerRpc(requireOwnership: false)]
    public void BuyGadgetServerRpc(int index)
    {
        int[] stock = Market.Decode(_gadgets.value, Market.GadgetCount);
        if (Phase != MatchPhase.Market || index < 0 || index >= stock.Length || stock[index] >= Market.MaxStock) return;
        int cost = Market.Cost((Gadget)index);
        if (cost > _wallet.value) return;
        _wallet.value -= cost;
        stock[index]++;
        _gadgets.value = Market.Encode(stock);
        BoughtObserversRpc("gadget." + (Gadget)index, false);
    }

    [ObserversRpc]
    private void BoughtObserversRpc(string key, bool complete)
    {
        Hud.Toast(Loc.T("toast.bought", Loc.T(key)), Ink.Green);
        if (complete) SteamService.Unlock(SteamService.Collector);
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.SellItem, AudioSourceType.Game, transform.position);
    }

    private void Finish(bool won, string reason)
    {
        // Perdre une campagne n'efface pas la sauvegarde : on peut retenter la nuit. Le mode sans fin, si (sauf la première nuit : la sauvegarde présente est alors celle d'une autre partie).
        if (won || (_endless.value && Night > 1)) LocalStore.ClearCampaign();
        var lines = new List<string>();
        foreach (RoachStats stats in _matchStats.Values) lines.Add(stats.Encode());
        _phase.value = (int)MatchPhase.Over;
        GameOverObserversRpc(won, reason, Night, _totalEarned, _quota.value, string.Join(";", lines), CrewSize);
    }

    [ObserversRpc]
    private void GameOverObserversRpc(bool won, string reason, int night, int earned, int quota, string crew, int crewSize)
    {
        MatchResult.Clear();
        MatchResult.Valid = true;
        MatchResult.Won = won;
        MatchResult.Reason = reason;
        MatchResult.Night = night;
        MatchResult.Earned = earned;
        MatchResult.Quota = quota;
        foreach (string line in crew.Split(';'))
            if (line.Length > 0) MatchResult.Crew.Add(RoachStats.Decode(line));

        Profile profile = LocalStore.Profile;
        profile.gamesPlayed++;
        profile.totalEarned += earned;
        if (won)
        {
            profile.wins++;
            SteamService.Unlock(SteamService.DebtPaid);
            if (crewSize == 1) SteamService.Unlock(SteamService.Solo);
            MatchResult.NewHat = SkinUnlockManager.Instance.UnlockRandom();
        }
        LocalStore.SaveProfile();
        StartCoroutine(LeaveSoon(won));
    }

    /// <summary>L'hôte part en dernier, sinon les autres croiraient à une coupure.</summary>
    private IEnumerator LeaveSoon(bool won)
    {
        yield return new WaitForSeconds(isServer ? 3f : 1.5f);
        Session.GoTo(won ? Session.WinScene : Session.LoseScene);
    }
}
