using UnityEngine;

namespace Cafard
{
    public enum InteractableType { Vent, Hideout, Distraction, Switch }

    /// <summary>Un élément de la carte utilisable par un cafard. Son id est le même sur toutes les machines.</summary>
    public class MapInteractable : MonoBehaviour
    {
        public int id;
        public InteractableType type;
        public MapInteractable partner;

        /// <summary>Là où l'on ressort, au sol et à l'écart du mur.</summary>
        public Vector3 ExitPoint { get; set; }
        public Vector3 UsePoint => ExitPoint;
        public float ReadyAt { get; set; }
        public bool Ready => Time.time >= ReadyAt;

        public string PromptKey => type switch
        {
            InteractableType.Vent => "prompt.vent",
            InteractableType.Hideout => "prompt.hide",
            InteractableType.Distraction => "prompt.distract",
            _ => "prompt.switch"
        };

        float _shakeUntil;
        Vector3 _rest;

        void Start() => _rest = transform.position;

        /// <summary>L'appareil tremble tant qu'il fait du bruit.</summary>
        public void Rattle(float seconds) => _shakeUntil = Time.time + seconds;

        void Update()
        {
            if (_shakeUntil <= 0f) return;
            bool shaking = Time.time < _shakeUntil;
            transform.position = shaking ? _rest + Random.insideUnitSphere * 0.03f : _rest;
            if (!shaking) _shakeUntil = 0f;
        }
    }
}
