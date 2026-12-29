using System.Collections.Generic;
using Cafard.Rules;
using OfficeAI;
using PurrLobby;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Cafard.UI
{
    /// <summary>
    /// Toujours présent : prépare chaque scène (HUD, carte, menus, musique) et gère Échap.
    /// Rien à placer dans les scènes, tout part d'ici.
    /// </summary>
    public class App : MonoBehaviour
    {
        MusicPlayer _music;
        GameObject _skipHint;
        string _scene;
        int _handled = -1;
        static App _app;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            ResetStatics();
            var app = _app = new GameObject("Cafard").AddComponent<App>();
            DontDestroyOnLoad(app.gameObject);
            GameSettings.ApplyAtBoot();
            CafardInput.Init();
            SceneManager.sceneLoaded += app.OnSceneLoaded;
            OfflineMode.ConnectionLost += app.OnConnectionLost;
            GameSettings.Changed += app.OnSettingsChanged;
        }

        /// <summary>
        /// Le projet entre en mode Play sans recharger ni le domaine ni la scène (réglage « Enter Play Mode »).
        /// L'événement sceneLoaded peut alors manquer pour la première scène : on la prépare ici.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void FirstScene()
        {
            if (_app != null) _app.OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        /// <summary>Sans rechargement du domaine, les statiques gardent les valeurs de l'essai précédent.</summary>
        static void ResetStatics()
        {
            CafardInput.Reset();
            OfflineMode.Active = OfflineMode.InMatch = false;
            Session.Arrived();
            Session.PendingNotice = "";
            Launch.Resume = Launch.Endless = false;
            MatchResult.Clear();
            Window.IgnoreEscapeUntil = 0f;
            RoachController1.All.Clear();
            PlayerHealth.AllPlayers.Clear();
            OfficerNPC.All.Clear();
            ItemPickUp.All.Clear();
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            OfflineMode.ConnectionLost -= OnConnectionLost;
            GameSettings.Changed -= OnSettingsChanged;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive || scene.handle == _handled) return;
            _handled = scene.handle;
            _scene = scene.name;
            Session.Arrived();
            Time.timeScale = 1f;
            CafardInput.Blocked = false;
            EnsureEventSystem();
            SceneText.Localize();
            CafardArt art = CafardArt.Instance;

            switch (_scene)
            {
                case Session.MenuScene:
                    OfflineMode.Active = false;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    _music = MusicPlayer.Create(art.menu, null);
                    new GameObject("Accueil").AddComponent<HomeOverlay>();
                    SteamService.SetPresence(Loc.T("presence.menu"));
                    if (Session.PendingNotice.Length > 0) Menus.Notice(Loc.T("notice.title"), Loc.T(Session.PendingNotice));
                    Session.PendingNotice = "";
                    break;
                case Session.GameScene:
                    _music = MusicPlayer.Create(art.ambiance, art.chase);
                    new GameObject("Carte Cafard").AddComponent<MapContent>();
                    Hud.Create();
                    var extras = new GameObject("Marché noir");
                    extras.AddComponent<MarketPanel>();
                    extras.AddComponent<Tutorial>();
                    ShowSkipHint();
                    break;
                case Session.WinScene:
                case Session.LoseScene:
                    _music = MusicPlayer.Create(art.menu, null);
                    new GameObject("Bilan").AddComponent<EndOverlay>();
                    break;
            }
        }

        void OnSettingsChanged() => SceneText.Localize();

        void OnConnectionLost(bool wasConnected)
        {
            if (Session.Leaving || MatchEnding) return;
            Session.PendingNotice = wasConnected ? "notice.lost" : "notice.unreachable";
            Session.GoTo(Session.MenuScene);
        }

        static bool MatchEnding => GlobalEconomyManager._instance != null && GlobalEconomyManager._instance.Phase == MatchPhase.Over;

        static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        void ShowSkipHint()
        {
            Canvas canvas = Kit.Canvas("Passer l'intro", 100);
            Kit.At(Kit.Label(canvas.transform, Loc.T("intro.skip"), 24f, Ink.Muted), 1f, 0f, -40f, 30f, 520f, 40f);
            _skipHint = canvas.gameObject;
        }

        void Update()
        {
            if (CafardInput.Pause.WasPressedThisFrame() && !Window.CloseTop() && _scene == Session.GameScene && IntroManager.IntroFinished && !MatchEnding)
                Menus.Pause();

            if (_scene != Session.GameScene) return;
            if (!IntroManager.IntroFinished)
            {
                bool pressed = Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame);
                pressed |= Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame;
                // L'hôte a déjà commencé : inutile de faire attendre l'équipe.
                if (pressed || RoachController1.Local != null) IntroManager.Skip = true;
            }
            else if (_skipHint != null) Destroy(_skipHint);

            if (_music == null) return;
            GlobalEconomyManager director = GlobalEconomyManager._instance;
            RoachController1 me = RoachController1.Local;
            float tension = 0f;
            if (director != null && director.NightRunning && me != null)
            {
                tension = PlayerStress.Danger(me.owner) > 0.6f ? 1f : 0f;
                foreach (OfficerNPC human in OfficerNPC.All)
                    if (human != null && human.Mood == HumanMood.Alarmed && Vector3.Distance(human.transform.position, me.transform.position) < 18f)
                        tension = 1f;
                if (director.GetRemainingTime() < 30f) tension = Mathf.Max(tension, 0.6f);
            }
            _music.SetTension(tension);
        }
    }

    /// <summary>Traduit les textes déjà posés dans les scènes, sans toucher aux scènes.</summary>
    public static class SceneText
    {
        static readonly Dictionary<string, string> Keys = new Dictionary<string, string>
        {
            { "Create Lobby", "scene.create" }, { "Join code", "scene.code" }, { "Join", "scene.join" }, { "Browse", "scene.browse" }, { "QUit", "scene.quit" },
            { "Leave", "scene.leave" }, { "Ready", "scene.ready" }, { "Friends", "scene.friends" }, { "Lobby", "scene.lobby" },
            { "Creating room...", "scene.creating" }, { "Loading Room...", "scene.loading" }, { "Home", "scene.home" }, { "Retry", "scene.home" },
            { "HI drop item inside the bin", "scene.bin" }
        };
        static readonly Dictionary<string, string> KeysByName = new Dictionary<string, string>
        {
            { "Objectif (1)", "intro.goal" }, { "Objectif (2)", "intro.controls" }, { "Objectif (3)", "intro.luck" }
        };
        static readonly Dictionary<TMP_Text, string> Known = new Dictionary<TMP_Text, string>();

        public static void Localize()
        {
            var gone = new List<TMP_Text>();
            foreach (TMP_Text label in Known.Keys) if (label == null) gone.Add(label);
            foreach (TMP_Text label in gone) Known.Remove(label);

            foreach (TextMeshProUGUI label in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!Known.TryGetValue(label, out string key) && !KeysByName.TryGetValue(label.name, out key) && !Keys.TryGetValue(label.text.Trim(), out key)) continue;
                Known[label] = key;
                Kit.Set(label, Loc.T(key));
            }
        }
    }

    /// <summary>Boutons ajoutés à l'écran d'accueil et choix du type de partie dans le salon.</summary>
    public class HomeOverlay : MonoBehaviour
    {
        CanvasGroup _home, _lobby;
        MainMenuView _mainView;
        LobbyView _lobbyView;
        TextMeshProUGUI _record;

        void Start()
        {
            _mainView = FindFirstObjectByType<MainMenuView>(FindObjectsInactive.Include);
            _lobbyView = FindFirstObjectByType<LobbyView>(FindObjectsInactive.Include);
            MakeRoom();
            Build();
            GameSettings.Changed += Rebuild;
        }

        /// <summary>Le cafard écrasé glisse dans le coin pour laisser la place aux nouveaux boutons.</summary>
        void MakeRoom()
        {
            Transform splat = _mainView != null ? _mainView.transform.Find("Image (1)") : null;
            if (splat == null) return;
            ((RectTransform)splat).anchoredPosition = new Vector2(-1790f, 130f);
            splat.localScale = Vector3.one * 0.7f;
        }

        void OnDestroy() => GameSettings.Changed -= Rebuild;

        bool _french, _readable;

        void Rebuild()
        {
            // Seuls la langue et la police changent ces textes.
            if (_french == GameSettings.French && _readable == GameSettings.ReadableFont) return;
            Destroy(_home.gameObject);
            Destroy(_lobby.gameObject);
            Build();
        }

        void Build()
        {
            _french = GameSettings.French;
            _readable = GameSettings.ReadableFont;
            CampaignSave save = LocalStore.LoadCampaign();
            Profile profile = LocalStore.Profile;

            Canvas canvas = Kit.Canvas("Accueil Cafard", 10);
            canvas.transform.SetParent(transform, false);
            _home = canvas.gameObject.AddComponent<CanvasGroup>();
            VerticalLayoutGroup column = Kit.At(Kit.Column(canvas.transform, 14f), 0f, 1f, 200f, -415f, 440f, 580f);
            Kit.Button(column.transform, Loc.T("home.solo"), () => StartSolo(false, false));
            if (save != null) Kit.Button(column.transform, Loc.T("home.resume", save.nextNight), () => StartSolo(true, false));
            if (profile.wins > 0) Kit.Button(column.transform, Loc.T("home.endless"), () => StartSolo(false, true));
            Kit.Button(column.transform, Loc.T("menu.howto"), Menus.HowTo);
            Kit.Button(column.transform, Loc.T("menu.options"), Menus.Options);
            Kit.Button(column.transform, Loc.T("menu.credits"), Menus.Credits);
            _record = Kit.Size(Kit.Label(column.transform, profile.gamesPlayed > 0 ? Loc.T("home.record", profile.bestNight, profile.totalEarned) : Loc.T("home.lore"), 20f, Ink.Muted), -1f, 64f);

            Canvas lobby = Kit.Canvas("Salon Cafard", 10);
            lobby.transform.SetParent(transform, false);
            _lobby = lobby.gameObject.AddComponent<CanvasGroup>();
            VerticalLayoutGroup mode = Kit.At(Kit.Column(lobby.transform, 6f), 0.5f, 1f, 0f, -240f, 620f, 60f);
            Launch.Resume = Launch.Endless = false;
            Kit.Choice(mode.transform, Loc.T("lobby.mode"), () => Loc.T(Launch.Resume ? "lobby.resume" : Launch.Endless ? "lobby.endless" : "lobby.new"), () =>
            {
                // Nouvelle → reprise (si sauvegarde) → sans fin (si déjà gagné) → nouvelle
                bool canResume = LocalStore.LoadCampaign() != null, canEndless = profile.wins > 0;
                if (!Launch.Resume && !Launch.Endless) { Launch.Resume = canResume; Launch.Endless = !canResume && canEndless; }
                else if (Launch.Resume) { Launch.Resume = false; Launch.Endless = canEndless; }
                else Launch.Endless = false;
            });
            Update();
        }

        void StartSolo(bool resume, bool endless)
        {
            if (!resume && LocalStore.LoadCampaign() != null)
            {
                Menus.Confirm(Loc.T("home.solo"), Loc.T("home.overwrite"), () => Go(false, endless));
                return;
            }
            Go(resume, endless);
        }

        static void Go(bool resume, bool endless)
        {
            Launch.Resume = resume;
            Launch.Endless = endless;
            OfflineMode.Active = true;
            SceneManager.LoadScene(Session.GameScene);
        }

        void Update()
        {
            Show(_home, IsShown(_mainView));
            LobbyManager manager = FindLobby();
            Show(_lobby, IsShown(_lobbyView) && manager != null && manager.CurrentLobby.IsValid && manager.CurrentLobby.IsOwner);
        }

        LobbyManager _manager;
        LobbyManager FindLobby() => _manager != null ? _manager : _manager = FindFirstObjectByType<LobbyManager>();

        static bool IsShown(View view) => view != null && view.canvasGroup != null && view.canvasGroup.alpha > 0.5f;

        static void Show(CanvasGroup group, bool visible)
        {
            group.alpha = visible ? 1f : 0f;
            group.interactable = group.blocksRaycasts = visible;
        }
    }

    /// <summary>Bilan de la partie, posé sur les écrans de victoire et de défaite.</summary>
    public class EndOverlay : MonoBehaviour
    {
        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (!MatchResult.Valid) return;

            Canvas canvas = Kit.Canvas("Bilan Cafard", 10);
            canvas.transform.SetParent(transform, false);
            Kit.At(Kit.Label(canvas.transform, Loc.T(MatchResult.Reason), 34f, Ink.Cream), 0.5f, 1f, 0f, -40f, 1500f, 90f);
            Kit.At(Kit.Label(canvas.transform, Loc.T("end.summary", MatchResult.Night, MatchResult.Earned), 28f, Ink.Gold), 0.5f, 1f, 0f, -130f, 1300f, 44f);
            if (MatchResult.NewHat.Length > 0)
                Kit.At(Kit.Label(canvas.transform, Loc.T("toast.hat", MatchResult.NewHat), 30f, Ink.Green), 0.5f, 1f, 0f, -180f, 1300f, 44f);

            VerticalLayoutGroup cards = Kit.At(Kit.Column(canvas.transform, 10f), 0f, 0.5f, 36f, -60f, 460f, 600f);
            ReportCards.Build(cards.transform, MatchResult.Crew);
            if (!MatchResult.Won && LocalStore.LoadCampaign() is CampaignSave save)
                Kit.At(Kit.Label(canvas.transform, Loc.T("end.retry", save.nextNight), 24f, Ink.Muted), 0.5f, 0f, 0f, 190f, 1000f, 40f);
            MatchResult.Valid = false;
        }
    }

    /// <summary>Premiers pas, une consigne à la fois, validée en la faisant.</summary>
    public class Tutorial : MonoBehaviour
    {
        Image _panel;
        TextMeshProUGUI _text;
        int _step;
        float _done;

        void Update()
        {
            GlobalEconomyManager director = GlobalEconomyManager._instance;
            RoachController1 me = RoachController1.Local;
            bool show = GameSettings.Tutorial && director != null && director.NightRunning && me != null && me.Conscious;
            if (_panel == null)
            {
                if (!show) return;
                Canvas canvas = Kit.Canvas("Premiers pas", 6);
                canvas.transform.SetParent(transform, false);
                _panel = Kit.At(Kit.Panel(canvas.transform), 0f, 0.5f, 30f, -20f, 430f, 130f);
                _panel.raycastTarget = false;
                _text = Kit.Stretch(Kit.Label(_panel.transform, "", 23f, Ink.Cream, TextAlignmentOptions.Center, true), 14f);
            }
            _panel.gameObject.SetActive(show);
            if (!show) return;

            if (_done > 0f)
            {
                _done -= Time.deltaTime;
                if (_done <= 0f) _step++;
                return;
            }
            Kit.SetBody(_text, TextFor(_step));
            _text.color = Ink.Cream;
            if (!Completed(_step, me, director)) return;
            _text.color = Ink.Green;
            _done = 0.9f;
            if (_step >= 5) GameSettings.Tutorial = false;
        }

        static string TextFor(int step) => step switch
        {
            0 => Loc.T("tuto.move"),
            1 => Loc.T("tuto.take"),
            2 => Loc.T("tuto.sell"),
            3 => Loc.T("tuto.sneak", CafardInput.Key(CafardInput.Sneak)),
            4 => Loc.T("tuto.dash", CafardInput.Key(CafardInput.Dash)),
            _ => Loc.T("tuto.quota")
        };

        static bool Completed(int step, RoachController1 me, GlobalEconomyManager director) => step switch
        {
            0 => me.Stats.distance > 6,
            1 => me.IsCarrying || director.GetTotalMoney() > 0,
            2 => director.GetTotalMoney() > 0,
            3 => me.Stance == Stance.Sneak || me.Stance == Stance.Hidden,
            4 => me.DashReady01 < 0.9f,
            _ => director.QuotaReached
        };
    }
}
