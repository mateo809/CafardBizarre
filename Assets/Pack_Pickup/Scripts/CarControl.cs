using Cafard;
using UnityEngine;
using PurrNet;

public class CarControl : NetworkBehaviour
{
    [Header("Physique")]
    public float enginePower = 2000f;
    public float turnSpeed = 25f;
    public float turnSmoothness = 5f;
    public Transform centerOfMass;

    [Header("Roues")]
    public Transform[] wheels;
    public Transform[] wheelMeshes;

    [Header("Volant")]
    public GameObject steeringWheel;

    [Header("Sièges")]
    public Transform[] seatPoints = new Transform[4];

    [Header("Audio")]
    [SerializeField] private AudioType carAudioType = AudioType.Car;
    [SerializeField] private AudioSourceType carAudioSourceType = AudioSourceType.Game;

    private readonly SyncVar<string> seat0 = new SyncVar<string>("");
    private readonly SyncVar<string> seat1 = new SyncVar<string>("");
    private readonly SyncVar<string> seat2 = new SyncVar<string>("");
    private readonly SyncVar<string> seat3 = new SyncVar<string>("");

    private readonly SyncVar<float> syncedMotor = new SyncVar<float>(0f);
    private readonly SyncVar<float> syncedSteer = new SyncVar<float>(0f);
    private readonly SyncVar<bool> syncedBrake = new SyncVar<bool>(false);

    private Rigidbody _rb;
    private float _currentTurnAngle = 0f;
    private bool _engineOn;
    private float _nextNoise;
    private float _nextHonk;
    private float _nextSeatCheck;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        if (_rb != null)
        {
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.maxAngularVelocity = 20f;
        }

        if (centerOfMass != null && _rb != null)
            _rb.centerOfMass = centerOfMass.localPosition;
    }

    private void FixedUpdate()
    {
        if (!isServer) return;
        FreeAbandonedSeats();
        ApplyDrive(syncedMotor.value, syncedSteer.value, syncedBrake.value);

        // Un moteur qui tourne s'entend de loin.
        if (Mathf.Abs(syncedMotor.value) > 0.1f && Time.time >= _nextNoise)
        {
            _nextNoise = Time.time + 1f;
            NoiseSystem.Emit(transform.position, 9f);
        }
    }

    private void Update()
    {
        // Chaque machine entend le moteur tant que quelqu'un est au volant.
        bool running = !string.IsNullOrEmpty(seat0.value);
        if (running == _engineOn || AudioController.Instance == null) return;
        _engineOn = running;
        if (running) AudioController.Instance.PlayLoopedSound(carAudioType, carAudioSourceType, this);
        else AudioController.Instance.StopSound(carAudioType, this);
    }

    private void LateUpdate()
    {
        UpdateWheelMeshes();
        UpdateSteeringWheelVisual();
    }

    public int GetFreeSeat()
    {
        for (int i = 0; i < 4; i++)
            if (string.IsNullOrEmpty(GetSeatOccupant(i))) return i;
        return -1;
    }

    public Transform GetSeatTransform(int seatIndex)
    {
        if (seatIndex < 0 || seatIndex >= seatPoints.Length) return null;
        return seatPoints[seatIndex];
    }

    /// <summary>L'identifiant réseau marche aussi hors ligne, contrairement au SteamID.</summary>
    private static string SeatKey(RoachController1 player) => player.owner.HasValue ? player.owner.Value.ToString() : "";

    private int SeatOf(string key)
    {
        if (string.IsNullOrEmpty(key)) return -1;
        for (int i = 0; i < 4; i++)
            if (GetSeatOccupant(i) == key) return i;
        return -1;
    }

    /// <summary>Un joueur déconnecté en route ne bloque pas son siège.</summary>
    private void FreeAbandonedSeats()
    {
        if (Time.time < _nextSeatCheck) return;
        _nextSeatCheck = Time.time + 2f;
        for (int i = 0; i < 4; i++)
        {
            string key = GetSeatOccupant(i);
            if (string.IsNullOrEmpty(key)) continue;
            bool present = false;
            foreach (RoachController1 roach in RoachController1.All)
                if (roach != null && SeatKey(roach) == key) present = true;
            if (!present) ReleaseSeat(i);
        }
    }

    private void ReleaseSeat(int seatIndex)
    {
        SetSeatOccupant(seatIndex, "");
        if (seatIndex != 0) return;
        syncedMotor.value = 0f;
        syncedSteer.value = 0f;
        syncedBrake.value = true;
    }

    [ServerRpc(requireOwnership: false)]
    public void Server_TrySit(RoachController1 player)
    {
        if (player == null) return;
        string key = SeatKey(player);
        if (string.IsNullOrEmpty(key) || SeatOf(key) >= 0) return;

        int freeSeat = GetFreeSeat();
        if (freeSeat == -1) return;

        SetSeatOccupant(freeSeat, key);
        // La voiture reste simulée par le serveur : donner la propriété au conducteur
        // la figeait dès que ce n'était pas l'hôte qui conduisait.
        if (freeSeat == 0) syncedBrake.value = false;
        Observers_OnEntered(player.gameObject, freeSeat);
    }

    [ServerRpc(requireOwnership: false)]
    public void Server_TryExit(RoachController1 player)
    {
        if (player == null) return;
        int seatIndex = SeatOf(SeatKey(player));
        if (seatIndex == -1) return;

        ReleaseSeat(seatIndex);
        Observers_OnExited(player.gameObject, GetExitPosition(seatIndex));
    }

    [ServerRpc(requireOwnership: false)]
    public void Server_SendDriverInput(float motor, float steer, bool brake, RPCInfo info = default)
    {
        if (seat0.value != info.sender.ToString()) return;

        syncedMotor.value = Mathf.Clamp(motor, -1f, 1f);
        syncedSteer.value = Mathf.Clamp(steer, -1f, 1f);
        syncedBrake.value = brake;
    }

    /// <summary>Klaxon : attire tous les humains vers la voiture. Une diversion comme une autre.</summary>
    [ServerRpc(requireOwnership: false)]
    public void HonkServerRpc()
    {
        if (Time.time < _nextHonk) return;
        _nextHonk = Time.time + 1.5f;
        NoiseSystem.Emit(transform.position, 30f);
        HonkObserversRpc();
    }

    [ObserversRpc]
    private void HonkObserversRpc()
    {
        Fx.Ring(transform.position, Ink.Gold, 6f, 0.7f);
        Fx.Popup(transform.position + Vector3.up * 2.2f, Loc.T("fx.honk"), Ink.Gold, 5f);
        if (AudioController.Instance != null)
            AudioController.Instance.PlaySound(AudioType.SellItem, AudioSourceType.Mob, transform.position);
    }

    [ObserversRpc]
    private void Observers_OnEntered(GameObject playerGo, int seatIndex)
    {
        if (playerGo != null && playerGo.TryGetComponent(out RoachController1 player))
            player.OnEnteredVehicle(this, seatIndex);
    }

    [ObserversRpc]
    private void Observers_OnExited(GameObject playerGo, Vector3 exitPos)
    {
        if (playerGo != null && playerGo.TryGetComponent(out RoachController1 player))
            player.OnExitedVehicle(exitPos);
    }

    private void ApplyDrive(float motor, float steer, bool brake)
    {
        float targetTurnAngle = steer * turnSpeed;
        _currentTurnAngle = Mathf.Lerp(_currentTurnAngle, targetTurnAngle, Time.fixedDeltaTime * turnSmoothness);

        float motorTorque = brake ? 0f : motor * enginePower;
        float brakeTorque = brake ? enginePower * 2f : 0f;

        for (int i = 0; i < wheels.Length; i++)
        {
            WheelCollider wc = wheels[i].GetComponent<WheelCollider>();
            if (wc == null) continue;

            wc.steerAngle = (i < 2) ? _currentTurnAngle : 0f;
            wc.motorTorque = motorTorque;
            wc.brakeTorque = brakeTorque;
        }
    }

    private void UpdateWheelMeshes()
    {
        for (int i = 0; i < wheels.Length && i < wheelMeshes.Length; i++)
        {
            WheelCollider wc = wheels[i].GetComponent<WheelCollider>();
            if (wc == null || wheelMeshes[i] == null) continue;

            wc.GetWorldPose(out Vector3 pos, out Quaternion rot);
            wheelMeshes[i].SetPositionAndRotation(pos, rot);
        }
    }

    private void UpdateSteeringWheelVisual()
    {
        if (steeringWheel != null)
            steeringWheel.transform.localEulerAngles = new Vector3(-64f, 0f, _currentTurnAngle * 3f);
    }

    private string GetSeatOccupant(int i) => i switch
    {
        0 => seat0.value,
        1 => seat1.value,
        2 => seat2.value,
        3 => seat3.value,
        _ => ""
    };

    private void SetSeatOccupant(int i, string id)
    {
        switch (i)
        {
            case 0: seat0.value = id; break;
            case 1: seat1.value = id; break;
            case 2: seat2.value = id; break;
            case 3: seat3.value = id; break;
        }
    }

    private Vector3 GetExitPosition(int seatIndex)
    {
        if (seatIndex < 0 || seatIndex >= seatPoints.Length || seatPoints[seatIndex] == null)
            return transform.position + transform.right * 2f;

        // Chacun descend de son côté de la voiture.
        float side = transform.InverseTransformPoint(seatPoints[seatIndex].position).x < 0f ? -1f : 1f;
        return seatPoints[seatIndex].position + transform.right * (2f * side) + Vector3.up * 0.3f;
    }
}
