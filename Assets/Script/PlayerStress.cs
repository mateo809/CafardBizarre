using OfficeAI;
using PurrNet;
using UnityEngine;

/// <summary>Le stress du cafard : à quel point un humain est en train de le repérer.</summary>
public class PlayerStress : NetworkBehaviour
{
    [Header("Stress")]
    [Range(0, 100)]
    public float currentStress = 0f;

    [Header("UI")]
    public GameObject stressBarPrefab;

    [Header("Stress Logic")]
    public float increaseRate = 20f;
    public float decreaseRate = 10f;
    private bool _isDetected;

    private void Update()
    {
        if (!isOwner) return;
        bool worried = _isDetected || Danger(owner) > 0.05f;
        currentStress = Mathf.Clamp(currentStress + (worried ? increaseRate : -decreaseRate) * Time.deltaTime, 0f, 100f);
    }

    public void SetDetected(bool detected) => _isDetected = detected;

    /// <summary>De 0 à 1 : l'attention du plus méfiant des humains qui regardent ce joueur.</summary>
    public static float Danger(PlayerID? player)
    {
        if (!player.HasValue) return 0f;
        string key = player.Value.ToString();
        float danger = 0f;
        foreach (OfficerNPC human in OfficerNPC.All)
            if (human != null && human.WatchedKey == key) danger = Mathf.Max(danger, human.Awareness);
        return danger;
    }
}
