using System;
using UnityEngine;

namespace Cafard
{
    /// <summary>Options du joueur, enregistrées dans PlayerPrefs.</summary>
    public static class GameSettings
    {
        public static event Action Changed;

        public static float Master { get => F("master", 0.8f); set => Set("master", value); }
        public static float Sfx { get => F("sfx", 1f); set => Set("sfx", value); }
        public static float Music { get => F("music", 0.6f); set => Set("music", value); }
        public static float Sensitivity { get => F("sensitivity", 1f); set => Set("sensitivity", value); }
        public static float Fov { get => F("fov", 65f); set => Set("fov", value); }
        public static float Shake { get => F("shake", 1f); set => Set("shake", value); }
        public static bool InvertY { get => B("invertY", false); set => Set("invertY", value); }
        public static bool ToggleSneak { get => B("toggleSneak", false); set => Set("toggleSneak", value); }
        public static bool ReadableFont { get => B("readableFont", false); set => Set("readableFont", value); }
        public static bool Tutorial { get => B("tutorial", true); set => Set("tutorial", value); }

        public static bool French
        {
            get => PlayerPrefs.GetInt("cafard.french", Application.systemLanguage == SystemLanguage.French ? 1 : 0) == 1;
            set => Set("french", value);
        }

        public static int Quality
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("cafard.quality", QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            set
            {
                PlayerPrefs.SetInt("cafard.quality", value);
                QualitySettings.SetQualityLevel(value, true);
                Notify();
            }
        }

        public static bool VSync
        {
            get => B("vsync", true);
            set
            {
                QualitySettings.vSyncCount = value ? 1 : 0;
                Set("vsync", value);
            }
        }

        public static bool Fullscreen
        {
            get => Screen.fullScreen;
            set
            {
                Resolution native = Screen.currentResolution;
                if (value) Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
                else Screen.SetResolution(Mathf.Min(1280, native.width), Mathf.Min(720, native.height), FullScreenMode.Windowed);
                Notify();
            }
        }

        /// <summary>Applique les options graphiques au lancement.</summary>
        public static void ApplyAtBoot()
        {
            if (PlayerPrefs.HasKey("cafard.quality")) QualitySettings.SetQualityLevel(Quality, true);
            QualitySettings.vSyncCount = VSync ? 1 : 0;
        }

        static float F(string key, float fallback) => PlayerPrefs.GetFloat("cafard." + key, fallback);
        static bool B(string key, bool fallback) => PlayerPrefs.GetInt("cafard." + key, fallback ? 1 : 0) == 1;
        static void Set(string key, float value) { PlayerPrefs.SetFloat("cafard." + key, value); Notify(); }
        static void Set(string key, bool value) { PlayerPrefs.SetInt("cafard." + key, value ? 1 : 0); Notify(); }

        static void Notify() => Changed?.Invoke();
    }
}
