using System.Collections.Generic;
using Cafard;
using UnityEngine;

public enum AudioType
{
    Step,
    Hit,
    PickItem,
    DropItem,
    mobStep,
    Die,
    HeartBeat,
    SellItem,
    Vacuum,
    Fly,
    Car,
}

public enum AudioSourceType
{
    Game,
    Player,
    Mob,
}

public class AudioController : MonoBehaviour
{
    public static AudioController Instance;

    [Tooltip("Volume général des sons du jeu (1 = volume d'origine des fichiers).")]
    [Range(0f, 50f)]
    public float volume = 1f;

    public AudioSource gameSource;
    public AudioSource playerSource;
    public AudioSource mobSource;

    [System.Serializable]
    public struct AudioData
    {
        public AudioClip clip;
        public AudioType type;
    }

    public AudioData[] audioDatas;

    private const int PoolSize = 16;

    private readonly Dictionary<(AudioType, Object), AudioSource> _loops = new Dictionary<(AudioType, Object), AudioSource>();
    private readonly List<(AudioType, Object)> _deadLoops = new List<(AudioType, Object)>();
    private readonly HashSet<AudioType> _missing = new HashSet<AudioType>();
    private AudioSource[] _pool;
    private int _nextPooled;

    private float SfxVolume => Mathf.Clamp01(volume) * GameSettings.Master * GameSettings.Sfx;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        _pool = new AudioSource[PoolSize];
        for (int i = 0; i < PoolSize; i++)
            _pool[i] = CreateSource("Pooled " + i, true);
    }

    private void OnEnable() => GameSettings.Changed += ApplyVolume;
    private void OnDisable() => GameSettings.Changed -= ApplyVolume;
    private void Start() => ApplyVolume();

    private AudioSource CreateSource(string sourceName, bool spatial)
    {
        var go = new GameObject("Audio " + sourceName);
        go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatial ? 1f : 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = 26f;
        source.dopplerLevel = 0f;
        return source;
    }

    public void ApplyVolume()
    {
        if (gameSource != null) gameSource.volume = SfxVolume;
        if (playerSource != null) playerSource.volume = SfxVolume;
        if (mobSource != null) mobSource.volume = SfxVolume;
        foreach (AudioSource source in _loops.Values)
            if (source != null) source.volume = SfxVolume;
    }

    /// <summary>Joue un son ponctuel. Avec une position, le son vient de cet endroit de la carte.</summary>
    public void PlaySound(AudioType type, AudioSourceType sourceType, Vector3 pos = default, float gain = 1f)
    {
        AudioClip clip = GetClip(type);
        if (clip == null) return;

        if (pos != default && sourceType != AudioSourceType.Game)
        {
            AudioSource pooled = _pool[_nextPooled];
            _nextPooled = (_nextPooled + 1) % PoolSize;
            pooled.Stop();
            pooled.transform.position = pos;
            pooled.clip = clip;
            pooled.volume = SfxVolume * gain;
            pooled.pitch = Random.Range(0.93f, 1.07f);
            pooled.Play();
            return;
        }

        AudioSource source = sourceType switch
        {
            AudioSourceType.Player => playerSource,
            AudioSourceType.Mob => mobSource,
            _ => gameSource
        };
        if (source != null) source.PlayOneShot(clip, gain);
    }

    /// <summary>
    /// Lance une boucle. <paramref name="emitter"/> permet à plusieurs objets d'avoir chacun leur boucle ;
    /// si c'est un Component, le son suit l'objet.
    /// </summary>
    public void PlayLoopedSound(AudioType type, AudioSourceType sourceType, Component emitter = null)
    {
        var key = (type, (Object)emitter);
        if (_loops.TryGetValue(key, out AudioSource running) && running != null) return;

        AudioClip clip = GetClip(type);
        if (clip == null) return;

        AudioSource source = CreateSource("Loop " + type, emitter != null);
        source.clip = clip;
        source.loop = true;
        source.volume = SfxVolume;
        if (emitter != null) source.transform.position = emitter.transform.position;
        source.Play();
        _loops[key] = source;
    }

    public void StopSound(AudioType type, Component emitter = null)
    {
        var key = (type, (Object)emitter);
        if (!_loops.TryGetValue(key, out AudioSource source)) return;
        _loops.Remove(key);
        if (source != null) Destroy(source.gameObject);
    }

    /// <summary>Coupe toutes les boucles, en quittant une partie.</summary>
    public void StopAllLoops()
    {
        foreach (AudioSource source in _loops.Values)
            if (source != null) Destroy(source.gameObject);
        _loops.Clear();
    }

    private void LateUpdate()
    {
        foreach (var pair in _loops)
        {
            // Une boucle dont l'objet a été détruit est coupée.
            if (ReferenceEquals(pair.Key.Item2, null)) continue;
            if (pair.Key.Item2 == null) _deadLoops.Add(pair.Key);
            else if (pair.Value != null) pair.Value.transform.position = ((Component)pair.Key.Item2).transform.position;
        }

        foreach (var key in _deadLoops)
        {
            if (_loops[key] != null) Destroy(_loops[key].gameObject);
            _loops.Remove(key);
        }
        _deadLoops.Clear();
    }

    private AudioClip GetClip(AudioType type)
    {
        if (audioDatas != null)
            foreach (AudioData data in audioDatas)
                if (data.type == type && data.clip != null)
                    return data.clip;

        if (_missing.Add(type))
            Debug.LogWarning($"[Audio] Aucun clip pour {type} dans l'AudioController.");
        return null;
    }
}
