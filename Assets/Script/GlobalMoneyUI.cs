using PurrNet;
using TMPro;
using UnityEngine;

/// <summary>
/// Ancien affichage argent / temps, un exemplaire par joueur. Le HUD (Cafard.Hud) l'a remplacé et la fin
/// de partie est décidée une seule fois par GlobalEconomyManager. Le composant reste pour les prefabs existants.
/// </summary>
public class GlobalMoneyUI : NetworkBehaviour
{
    [Header("UI Settings")]
    [SerializeField] private TextMeshProUGUI moneyTextPrefab;
    [SerializeField] private TextMeshProUGUI timerTextPrefab;

    [Header("Scenes")]
    [PurrScene, SerializeField] private string _winScene;
    [PurrScene, SerializeField] private string _looseScene;

    [Header("Settings")]
    [SerializeField] private int _moneyTarget = 300;

    [Header("Backend")]
    [SerializeField] private BackendCaller backendCaller;
}
