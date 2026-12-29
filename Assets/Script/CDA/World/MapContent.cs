using System.Collections.Generic;
using Cafard.Rules;
using UnityEngine;
using UnityEngine.AI;

namespace Cafard
{
    /// <summary>
    /// Habille MainMap au chargement : conduits, cachettes, diversions, interrupteurs, pièges à colle.
    /// Chaque machine construit la même carte à partir de MapData ; seuls les états passent par le réseau.
    /// </summary>
    public class MapContent : MonoBehaviour
    {
        public static MapContent Instance { get; private set; }

        public const float SwitchRadius = 16f;
        const float TrapRadius = 0.45f;

        class LightState { public Light light; public float intensity; }

        readonly List<MapInteractable> _interactables = new List<MapInteractable>();
        readonly List<LightState> _lights = new List<LightState>();
        readonly Dictionary<int, GameObject> _traps = new Dictionary<int, GameObject>();
        readonly float[] _darkUntil = new float[MapData.Switches.Length];
        readonly MapInteractable[] _switches = new MapInteractable[MapData.Switches.Length];
        bool _powerCut, _lightsDirty = true;

        public IReadOnlyList<MapInteractable> Interactables => _interactables;

        void Awake()
        {
            Instance = this;
            foreach (Light source in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                _lights.Add(new LightState { light = source, intensity = source.intensity });
            Build();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ Construction

        void Build()
        {
            CafardArt art = CafardArt.Instance;

            var vents = new MapInteractable[MapData.Vents.Length];
            for (int i = 0; i < vents.Length; i++)
            {
                vents[i] = Place(InteractableType.Vent, art.vent, MapData.Vents[i], 0.8f, Ink.Green);
                if (i % 2 == 0) continue;
                vents[i].partner = vents[i - 1];
                vents[i - 1].partner = vents[i];
            }

            GameObject[] covers = { art.trashBin, art.cardboardBox, art.cabinet };
            for (int i = 0; i < MapData.Hideouts.Length; i++)
                Place(InteractableType.Hideout, covers[i % covers.Length], MapData.Hideouts[i], 1.3f, null);

            GameObject[] devices = { art.phone, art.radio };
            for (int i = 0; i < MapData.Distractions.Length; i++)
                Place(InteractableType.Distraction, devices[i % devices.Length], MapData.Distractions[i], 0.8f, Ink.Gold);

            for (int i = 0; i < MapData.Switches.Length; i++)
                _switches[i] = Place(InteractableType.Switch, art.lamp, MapData.Switches[i], 1.6f, Ink.Cream);
        }

        MapInteractable Place(InteractableType type, GameObject prefab, Vector2 spot, float size, Color? glow)
        {
            Vector3 ground = Ground(spot);
            FindWall(ground, out Vector3 at, out Vector3 normal);

            var go = new GameObject(type + " " + _interactables.Count);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(normal, Vector3.up));

            var interactable = go.AddComponent<MapInteractable>();
            interactable.id = _interactables.Count;
            interactable.type = type;
            interactable.ExitPoint = ground + Vector3.up * 0.25f;
            _interactables.Add(interactable);

            if (prefab != null) AddModel(go.transform, prefab, size, type != InteractableType.Hideout);
            if (glow.HasValue)
                Fx.AttachGlow(go.transform, glow.Value, 1.8f, 1.1f).transform.localPosition = new Vector3(0f, 0.5f, 0.4f);
            return interactable;
        }

        public static Vector3 Ground(Vector2 spot)
        {
            var probe = new Vector3(spot.x, 0.1f, spot.y);
            return NavMesh.SamplePosition(probe, out NavMeshHit hit, 2.5f, NavMesh.AllAreas) ? hit.position : probe;
        }

        /// <summary>Colle l'objet au mur le plus proche, tourné vers la pièce.</summary>
        static void FindWall(Vector3 ground, out Vector3 at, out Vector3 normal)
        {
            at = ground;
            normal = Vector3.forward;
            float best = 1.8f;
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                if (!Physics.Raycast(ground + Vector3.up * 0.35f, dir, out RaycastHit hit, best, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(hit.normal.y) > 0.3f || hit.rigidbody != null) continue;
                best = hit.distance;
                normal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                at = new Vector3(hit.point.x, ground.y, hit.point.z) + normal * 0.35f;
            }
        }

        /// <summary>Met n'importe quel prefab à la taille voulue et le pose par terre.</summary>
        static void AddModel(Transform parent, GameObject prefab, float size, bool solid)
        {
            GameObject model = Instantiate(prefab, parent.position, parent.rotation, parent);
            foreach (Light own in model.GetComponentsInChildren<Light>()) own.enabled = false;
            if (!solid)
                foreach (Collider body in model.GetComponentsInChildren<Collider>()) body.enabled = false;

            if (!TryBounds(model, out Bounds bounds)) return;
            float largest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (largest > 0.001f) model.transform.localScale *= size / largest;
            if (!TryBounds(model, out bounds)) return;
            model.transform.position += new Vector3(
                parent.position.x - bounds.center.x, parent.position.y - bounds.min.y, parent.position.z - bounds.center.z);
        }

        static bool TryBounds(GameObject model, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
            {
                if (!any) bounds = part.bounds;
                else bounds.Encapsulate(part.bounds);
                any = true;
            }
            return any;
        }

        // ------------------------------------------------------------------ Pièges

        /// <summary>Pose et retire les pièges pour coller à la liste du serveur.</summary>
        public void ShowTraps(string encoded)
        {
            var wanted = new HashSet<int>();
            if (!string.IsNullOrEmpty(encoded))
                foreach (string part in encoded.Split(','))
                    if (int.TryParse(part, out int id) && id >= 0 && id < MapData.Traps.Length) wanted.Add(id);

            var gone = new List<int>();
            foreach (int id in _traps.Keys)
                if (!wanted.Contains(id)) gone.Add(id);
            foreach (int id in gone)
            {
                if (_traps[id] != null) Destroy(_traps[id]);
                _traps.Remove(id);
            }
            foreach (int id in wanted)
                if (!_traps.ContainsKey(id)) _traps[id] = MakeTrap(Ground(MapData.Traps[id]));
        }

        GameObject MakeTrap(Vector3 at)
        {
            var trap = new GameObject("Piège à colle");
            trap.transform.SetParent(transform, false);
            trap.transform.SetPositionAndRotation(at + Vector3.up * 0.03f, Quaternion.Euler(90f, 0f, 0f));
            AddSprite(trap.transform, Fx.Dot, new Color(0.93f, 0.80f, 0.35f, 0.9f), TrapRadius * 2.2f, 0f);
            AddSprite(trap.transform, Fx.RingSprite, new Color(0.55f, 0.38f, 0.12f, 0.95f), TrapRadius * 2.3f, -0.005f);
            // Un appât, évidemment.
            Sprite bait = CafardArt.Instance.shrimp;
            if (bait != null) AddSprite(trap.transform, bait, Color.white, 0.4f, -0.01f);
            return trap;
        }

        static void AddSprite(Transform parent, Sprite sprite, Color color, float size, float depth)
        {
            var go = new GameObject("Dessin");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, depth);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            Vector3 natural = sprite.bounds.size;
            go.transform.localScale = Vector3.one * (size / Mathf.Max(0.001f, Mathf.Max(natural.x, natural.y)));
        }

        /// <summary>Numéro du piège sous ce point, ou -1.</summary>
        public int TrapAt(Vector3 position)
        {
            foreach (KeyValuePair<int, GameObject> trap in _traps)
            {
                if (trap.Value == null) continue;
                Vector3 delta = position - trap.Value.transform.position;
                if (Mathf.Abs(delta.y) > 0.5f) continue;
                delta.y = 0f;
                if (delta.sqrMagnitude < TrapRadius * TrapRadius) return trap.Key;
            }
            return -1;
        }

        // ------------------------------------------------------------------ Lumières

        public void SetPowerCut(bool cut)
        {
            _powerCut = cut;
            _lightsDirty = true;
        }

        public void SwitchOff(int interactableId, float seconds)
        {
            for (int i = 0; i < _switches.Length; i++)
                if (_switches[i] != null && _switches[i].id == interactableId) _darkUntil[i] = Time.time + seconds;
            _lightsDirty = true;
        }

        public bool IsDark(Vector3 position)
        {
            for (int i = 0; i < _switches.Length; i++)
                if (_switches[i] != null && Time.time < _darkUntil[i] &&
                    Vector3.Distance(position, _switches[i].transform.position) < SwitchRadius) return true;
            return false;
        }

        void Update()
        {
            for (int i = 0; i < _darkUntil.Length; i++)
                if (_darkUntil[i] > 0f && Time.time >= _darkUntil[i])
                {
                    _darkUntil[i] = 0f;
                    _lightsDirty = true;
                }
            if (!_lightsDirty) return;
            _lightsDirty = false;

            foreach (LightState state in _lights)
            {
                if (state.light == null) continue;
                bool sun = state.light.type == LightType.Directional;
                float factor = _powerCut ? (sun ? 0.35f : 0.12f) : 1f;
                if (!sun && IsDark(state.light.transform.position)) factor = 0f;
                state.light.intensity = state.intensity * factor;
            }
        }
    }
}
