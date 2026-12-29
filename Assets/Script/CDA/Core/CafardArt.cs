using Cafard.Rules;
using TMPro;
using UnityEngine;

namespace Cafard
{
    /// <summary>
    /// Toutes les ressources d'art utilisées par l'interface et la carte générées en code.
    /// L'unique exemplaire se trouve dans Assets/Resources/CafardArt.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Cafard/Art", fileName = "CafardArt")]
    public class CafardArt : ScriptableObject
    {
        [Header("Interface")]
        public Sprite button;
        public Sprite keycap;
        public Sprite logo;
        public Sprite patternBlue;
        public Sprite patternRed;
        public Sprite patternGreen;
        public Sprite dirtyScreen;
        public Sprite gaugeBack;
        public Sprite gaugeFace;
        public Sprite gaugeNeedle;
        public Sprite roachGreen;
        public Sprite roachYellow;
        public Sprite roachRed;
        public Sprite shrimp;
        public Sprite fishHead;
        public Sprite octopus;
        public Sprite puffer;
        public Sprite shell;

        [Header("Polices")]
        public TMP_FontAsset handFont;
        public TMP_FontAsset bodyFont;

        [Header("Musique")]
        public AudioClip ambiance;
        public AudioClip chase;
        public AudioClip menu;

        [Header("Carte")]
        public GameObject vent;
        public GameObject trashBin;
        public GameObject cardboardBox;
        public GameObject cabinet;
        public GameObject phone;
        public GameObject lamp;
        public GameObject radio;

        [Header("Butin (dans l'ordre de LootKind)")]
        public GameObject[] loot = new GameObject[8];

        [Header("Chapeaux")]
        public SkinDatabase hats;

        [Header("Humains en renfort")]
        public GameObject[] humans = new GameObject[0];

        static CafardArt _instance;
        public static CafardArt Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<CafardArt>("CafardArt");
                if (_instance == null)
                {
                    Debug.LogError("[Cafard] Assets/Resources/CafardArt.asset est introuvable.");
                    _instance = CreateInstance<CafardArt>();
                }
                return _instance;
            }
        }

        public Sprite IconFor(LootKind kind) => kind switch
        {
            LootKind.Shrimp => shrimp,
            LootKind.Fish => fishHead,
            LootKind.Shark => fishHead,
            LootKind.Puffer => puffer,
            LootKind.Octopus => octopus,
            _ => null
        };
    }

    /// <summary>Palette tirée des dessins du jeu.</summary>
    public static class Ink
    {
        public static readonly Color Dark = new Color(0.13f, 0.11f, 0.08f, 0.93f);
        public static readonly Color Panel = new Color(0.20f, 0.17f, 0.11f, 0.95f);
        public static readonly Color Olive = new Color(0.36f, 0.33f, 0.18f);
        public static readonly Color Brown = new Color(0.45f, 0.27f, 0.14f);
        public static readonly Color Cream = new Color(0.98f, 0.95f, 0.86f);
        public static readonly Color Gold = new Color(1f, 0.80f, 0.27f);
        public static readonly Color Green = new Color(0.55f, 0.78f, 0.34f);
        public static readonly Color Red = new Color(0.86f, 0.27f, 0.20f);
        public static readonly Color Blue = new Color(0.45f, 0.68f, 0.86f);
        public static readonly Color Muted = new Color(0.98f, 0.95f, 0.86f, 0.62f);
    }
}
