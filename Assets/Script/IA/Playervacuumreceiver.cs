using Cafard;
using PurrNet;
using UnityEngine;

namespace OfficeAI
{
    /// <summary>Subit l'aspirateur d'un humain : aspiration, dégâts et retour visuel chez le joueur visé.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerVacuumReceiver : NetworkBehaviour
    {
        [Header("Résistance")]
        [SerializeField] private float maxAttractionSpeed = 10f;
        [SerializeField] private float resistanceForce = 5f;

        [Header("Dégâts")]
        [SerializeField] private float damagePerSecond = 10f;
        [SerializeField] private float nearDistance = 1.5f;
        [SerializeField] private float farDistance = 8f;

        [Header("Feedback Prefabs")]
        [SerializeField] private GameObject vacuumIndicatorUIPrefab;

        // Le serveur envoie dix fois par seconde ; au-delà, l'aspirateur s'est arrêté.
        private const float Timeout = 0.35f;

        private GameObject _indicator;
        private PlayerHealth _health;
        private RoachController1 _roach;
        private Transform _source;
        private float _pullSpeed;
        private float _timer;
        private float _damageTick;

        private bool BeingVacuumed => _timer > 0f;

        private void Awake()
        {
            _health = GetComponent<PlayerHealth>();
            _roach = GetComponent<RoachController1>();
        }

        protected override void OnSpawned()
        {
            base.OnSpawned();
            if (!isOwner || vacuumIndicatorUIPrefab == null || UIManager.Instance == null) return;
            StartCoroutine(UIManager.Instance.WaitUntilReady(() =>
            {
                _indicator = UIManager.Instance.InstantiateInCanvas(vacuumIndicatorUIPrefab);
                if (_indicator != null) _indicator.SetActive(false);
            }));
        }

        private void OnDestroy()
        {
            if (_indicator != null) Destroy(_indicator);
        }

        /// <summary>Appelé sur le serveur par l'humain qui tient l'aspirateur.</summary>
        public void ServerPull(Transform source, float force)
        {
            if (isOwner) ReceivePull(source, force);
            else if (owner.HasValue && source != null) PullTargetRpc(owner.Value, source.gameObject, force);
        }

        [TargetRpc]
        private void PullTargetRpc(PlayerID target, GameObject source, float force)
        {
            if (source != null) ReceivePull(source.transform, force);
        }

        private void ReceivePull(Transform source, float force)
        {
            bool starting = !BeingVacuumed;
            _source = source;
            // 10 d'intensité ≈ 3 m/s : on s'en sort en courant ou en fonçant, pas en marchant chargé.
            _pullSpeed = Mathf.Min(force * 0.3f, maxAttractionSpeed);
            _timer = Timeout;
            if (!starting) return;

            _damageTick = 0f;
            if (_indicator != null) _indicator.SetActive(true);
            if (AudioController.Instance != null) AudioController.Instance.PlayLoopedSound(AudioType.Vacuum, AudioSourceType.Mob);
        }

        private void FixedUpdate()
        {
            if (!isOwner || !BeingVacuumed) return;
            _timer -= Time.fixedDeltaTime;
            if (!BeingVacuumed || _source == null || _roach == null || !_roach.Conscious || _roach.Stance == Stance.Hidden)
            {
                Stop();
                return;
            }

            Vector3 to = _source.position - transform.position;
            to.y = 0f;
            float near = Mathf.InverseLerp(farDistance, nearDistance, to.magnitude);
            // Le poids de ce qu'on porte aide à résister… un peu.
            float grip = _roach.IsGrounded ? resistanceForce * 0.06f : 0f;
            _roach.ExternalPull = to.normalized * Mathf.Max(0f, _pullSpeed * Mathf.Lerp(0.6f, 1.3f, near) - grip);
            CameraController.Shake(0.02f + near * 0.03f);

            _damageTick += Time.fixedDeltaTime;
            if (_damageTick < 0.1f) return;
            _damageTick -= 0.1f;
            if (_health != null) _health.TakeDamage(damagePerSecond * near * 0.1f);
        }

        private void Stop()
        {
            _timer = 0f;
            _source = null;
            if (_roach != null) _roach.ExternalPull = Vector3.zero;
            if (_indicator != null) _indicator.SetActive(false);
            if (AudioController.Instance != null) AudioController.Instance.StopSound(AudioType.Vacuum);
        }
    }
}
