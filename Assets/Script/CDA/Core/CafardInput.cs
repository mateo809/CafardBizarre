using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cafard
{
    /// <summary>
    /// Commandes ajoutées au jeu (clavier et manette), réassignables dans les options.
    /// Les commandes d'origine (bouger, sauter, courir, prendre, lâcher) restent dans InputSystem_Actions.
    /// </summary>
    public static class CafardInput
    {
        public static InputAction Dash, Sneak, PlayDead, Throw, Ping, Horn, Pause, Look;
        public static readonly InputAction[] Gadgets = new InputAction[4];
        public static readonly List<InputAction> Rebindable = new List<InputAction>();

        /// <summary>Vrai quand un menu capture les commandes du joueur.</summary>
        public static bool Blocked { get; set; }

        static bool _ready;

        /// <summary>Jette les actions d'un essai précédent (l'éditeur ne recharge pas le domaine).</summary>
        public static void Reset()
        {
            foreach (InputAction action in Rebindable) action.Dispose();
            Pause?.Dispose();
            Look?.Dispose();
            Rebindable.Clear();
            Blocked = false;
            _ready = false;
        }

        public static void Init()
        {
            if (_ready) return;
            _ready = true;

            Dash = Make("dash", "<Keyboard>/leftCtrl", "<Gamepad>/rightShoulder");
            Sneak = Make("sneak", "<Keyboard>/c", "<Gamepad>/buttonEast");
            PlayDead = Make("playDead", "<Keyboard>/x", "<Gamepad>/dpad/down");
            Throw = Make("throw", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            Ping = Make("ping", "<Keyboard>/t", "<Gamepad>/leftShoulder");
            Horn = Make("horn", "<Keyboard>/h", "<Gamepad>/buttonWest");
            Gadgets[0] = Make("gadget1", "<Keyboard>/1", "<Gamepad>/dpad/left");
            Gadgets[1] = Make("gadget2", "<Keyboard>/2", "<Gamepad>/dpad/right");
            Gadgets[2] = Make("gadget3", "<Keyboard>/3", "<Gamepad>/dpad/up");
            Gadgets[3] = Make("gadget4", "<Keyboard>/4", "<Gamepad>/rightStickPress");

            Pause = new InputAction("pause", InputActionType.Button);
            Pause.AddBinding("<Keyboard>/escape");
            Pause.AddBinding("<Gamepad>/start");
            Pause.Enable();

            Look = new InputAction("look", InputActionType.Value);
            Look.AddBinding("<Gamepad>/rightStick");
            Look.Enable();
        }

        static InputAction Make(string name, string keyboard, string gamepad)
        {
            var action = new InputAction(name, InputActionType.Button);
            action.AddBinding(keyboard);
            action.AddBinding(gamepad);
            string saved = PlayerPrefs.GetString("cafard.bind." + name, "");
            if (!string.IsNullOrEmpty(saved)) action.ApplyBindingOverride(0, saved);
            action.Enable();
            Rebindable.Add(action);
            return action;
        }

        public static bool Pressed(InputAction action) => !Blocked && action != null && action.WasPressedThisFrame();
        public static bool Held(InputAction action) => !Blocked && action != null && action.IsPressed();

        /// <summary>Nom de la touche tel qu'affiché sur le clavier du joueur (AZERTY compris).</summary>
        public static string Key(InputAction action)
        {
            if (action == null) return "?";
            string text = action.GetBindingDisplayString(0);
            return string.IsNullOrEmpty(text) ? "?" : text.ToUpperInvariant();
        }

        /// <summary>Garde la touche choisie pour les prochaines parties.</summary>
        public static void SaveBinding(InputAction action)
        {
            PlayerPrefs.SetString("cafard.bind." + action.name, action.bindings[0].effectivePath);
            PlayerPrefs.Save();
        }

        public static void ResetBindings()
        {
            foreach (InputAction action in Rebindable)
            {
                action.RemoveAllBindingOverrides();
                PlayerPrefs.DeleteKey("cafard.bind." + action.name);
            }
        }
    }
}
