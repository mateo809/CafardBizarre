using Cafard;
using UnityEngine;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
    [Header("Target")]
    public Transform target;
    public RoachController1 roachController;

    [Header("Camera Settings")]
    public float distance = 4f;
    public float height = 1.5f;
    public float mouseSensitivity = 2f;
    public float rotationSmoothSpeed = 12f;
    public float followSmoothSpeed = 10f;

    [Header("Pitch Limits")]
    public float minPitch = -20f;
    public float maxPitch = 60f;

    [Header("Dynamic Zoom (slope)")]
    public float minDistance = 2.5f;
    public float maxDistance = 7f;
    public float zoomSmoothSpeed = 3f;

    [Header("Wall Collision")]
    [SerializeField] private float _cameraRadius = 0.25f;
    [SerializeField] private float _wallZoomSpeed = 15f;
    [SerializeField] private LayerMask _collisionMask = ~0;
    [SerializeField] private float _minWallDistance = 0.8f;

    private static CameraController _active;

    private Camera _camera;
    private float yaw;
    private float pitch;
    private float currentDistance;
    private float _shake;
    private Vector3 _smoothPosition;
    private bool _snap = true;

    /// <summary>Secoue la caméra du joueur local (0 à 1), selon l'option « tremblements ».</summary>
    public static void Shake(float strength)
    {
        if (_active != null) _active._shake = Mathf.Clamp01(_active._shake + strength * GameSettings.Shake);
    }

    public void Setup(Transform newTarget, RoachController1 controller)
    {
        target = newTarget;
        roachController = controller;
        _active = this;
        _camera = GetComponentInChildren<Camera>();
        if (target == null) return;

        yaw = target.eulerAngles.y;
        pitch = 18f;
        currentDistance = distance;
        _snap = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    /// <summary>Après une téléportation : la caméra ne traverse pas toute la carte.</summary>
    public void Snap() => _snap = true;

    private void OnDestroy()
    {
        if (_active == this) _active = null;
    }

    private void ReadLook()
    {
        if (CafardInput.Blocked) return;
        float sensitivity = mouseSensitivity * GameSettings.Sensitivity;
        Vector2 look = Mouse.current != null ? Mouse.current.delta.ReadValue() * sensitivity : Vector2.zero;
        // Le stick donne une vitesse, la souris un déplacement.
        if (CafardInput.Look != null)
            look += CafardInput.Look.ReadValue<Vector2>() * (170f * GameSettings.Sensitivity * Time.deltaTime);

        yaw += look.x;
        pitch += GameSettings.InvertY ? look.y : -look.y;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    private void LateUpdate()
    {
        if (target == null) return;
        ReadLook();
        float dt = Time.deltaTime;

        float wanted = distance;
        if (roachController != null)
        {
            float flat = Mathf.Clamp01(Vector3.Dot(roachController.GetGroundNormal(), Vector3.up));
            wanted = Mathf.Lerp(maxDistance, minDistance, flat * flat);
            if (roachController.InVehicle) wanted = maxDistance * 1.6f;
        }

        Vector3 pivot = target.position + Vector3.up * height;
        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 back = -(rotation * Vector3.forward);

        float allowed = wanted;
        if (Physics.SphereCast(pivot, _cameraRadius, back, out RaycastHit hit, wanted, _collisionMask, QueryTriggerInteraction.Ignore))
            allowed = Mathf.Max(hit.distance - _cameraRadius * 0.5f, _minWallDistance);

        float zoomSpeed = allowed < currentDistance ? _wallZoomSpeed : zoomSmoothSpeed;
        currentDistance = _snap ? allowed : Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-zoomSpeed * dt));

        Vector3 goal = pivot + back * currentDistance;
        _smoothPosition = _snap ? goal : Vector3.Lerp(_smoothPosition, goal, 1f - Mathf.Exp(-followSmoothSpeed * dt));
        Quaternion smoothRotation = _snap ? rotation : Quaternion.Slerp(transform.rotation, rotation, 1f - Mathf.Exp(-rotationSmoothSpeed * dt));
        _snap = false;

        Vector3 offset = Vector3.zero;
        if (_shake > 0f)
        {
            _shake = Mathf.Max(0f, _shake - dt * 1.8f);
            float strength = _shake * _shake * 0.35f;
            float t = Time.unscaledTime * 32f;
            offset = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * strength;
        }
        transform.SetPositionAndRotation(_smoothPosition + smoothRotation * offset, smoothRotation);

        if (_camera != null)
        {
            bool fast = roachController != null && (roachController.Boosted || roachController.DashReady01 < 0.4f);
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, GameSettings.Fov + (fast ? 7f : 0f), 1f - Mathf.Exp(-7f * dt));
        }
    }
}
