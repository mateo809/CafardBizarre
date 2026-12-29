using System;
using System.Collections.Generic;
using Cafard.Rules;
using PurrLobby;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Cafard.UI
{
    /// <summary>Fenêtre centrée, empilable : options et aide s'ouvrent par-dessus la pause ou l'accueil.</summary>
    public class Window : MonoBehaviour
    {
        static readonly List<Window> Stack = new List<Window>();
        public static bool AnyOpen => Stack.Count > 0;

        public Transform Content { get; private set; }
        public Action Closed;
        /// <summary>Échap y ouvre la pause au lieu de fermer (marché noir).</summary>
        public bool Pinned;
        /// <summary>Vrai pendant l'attente d'une touche : Échap annule la réassignation, pas la fenêtre.</summary>
        public static float IgnoreEscapeUntil;

        public static Window Open(string title, float width, float height, bool closable = true, bool scroll = false)
        {
            Canvas canvas = Kit.Canvas("Fenêtre " + title, 50 + Stack.Count);
            var window = canvas.gameObject.AddComponent<Window>();
            Image shade = Kit.Stretch(Kit.Picture(canvas.transform, null, new Color(0f, 0f, 0f, 0.62f), false));
            shade.raycastTarget = true;

            CafardArt art = CafardArt.Instance;
            Image paper = Kit.At(Kit.Picture(canvas.transform, art.patternGreen, Color.white, false), 0.5f, 0.5f, 0f, 0f, width - 14f, height - 14f);
            paper.raycastTarget = true;
            Image frame = Kit.At(Kit.Panel(canvas.transform, new Color(1f, 1f, 1f, 0.9f)), 0.5f, 0.5f, 0f, 0f, width, height);
            Kit.At(Kit.Label(frame.transform, title, 46f, Ink.Gold), 0.5f, 1f, 0f, -24f, width - 80f, 60f);

            RectTransform body = Kit.Stretch(Kit.Node(frame.transform, "Contenu"));
            body.offsetMin = new Vector2(48f, closable ? 104f : 36f);
            body.offsetMax = new Vector2(-48f, -96f);
            window.Content = scroll ? Kit.Scroll(body, 10f) : Kit.Stretch(Kit.Column(body, 12f)).transform;
            if (closable)
                Kit.At(Kit.Button(frame.transform, Loc.T("menu.back"), window.Close, 58f, 26f), 0.5f, 0f, 0f, 28f, 300f, 58f);

            Stack.Add(window);
            Refresh();
            return window;
        }

        void Start() => Kit.Focus(this);

        public void Close()
        {
            if (!Stack.Remove(this)) return;
            Destroy(gameObject);
            Refresh();
            if (Stack.Count > 0) Kit.Focus(Stack[Stack.Count - 1]);
            Closed?.Invoke();
        }

        void OnDestroy()
        {
            if (Stack.Remove(this)) Refresh();
        }

        /// <summary>Échap ferme la fenêtre du dessus. Renvoie faux s'il n'y avait rien à fermer.</summary>
        public static bool CloseTop()
        {
            if (Time.unscaledTime < IgnoreEscapeUntil) return true;
            if (Stack.Count == 0 || Stack[Stack.Count - 1].Pinned) return false;
            Stack[Stack.Count - 1].Close();
            return true;
        }

        static void Refresh()
        {
            CafardInput.Blocked = Stack.Count > 0;
            if (OfflineMode.InMatch) Hud.RestoreCursor();
        }
    }

    public static class Menus
    {
        // ------------------------------------------------------------------ Pause

        public static void Pause()
        {
            Window window = Window.Open(Loc.T("menu.pause"), 720f, 640f, false);
            // En solo on peut vraiment arrêter le temps ; à plusieurs, la nuit continue.
            if (OfflineMode.Active)
            {
                Time.timeScale = 0f;
                window.Closed += () => Time.timeScale = 1f;
            }
            else Kit.Size(Kit.Label(window.Content, Loc.T("menu.pauseOnline"), 22f, Ink.Muted, TextAlignmentOptions.Center, true), -1f, 34f);
            Kit.Button(window.Content, Loc.T("menu.resume"), window.Close);
            Kit.Button(window.Content, Loc.T("menu.howto"), HowTo);
            Kit.Button(window.Content, Loc.T("menu.options"), Options);
            Kit.Button(window.Content, Loc.T("menu.leave"), () =>
                Confirm(Loc.T("menu.leaveTitle"), Loc.T(OfflineMode.Active ? "menu.leaveSolo" : "menu.leaveOnline"), () => Session.GoTo(Session.MenuScene)));
            Kit.Button(window.Content, Loc.T("menu.quit"), () =>
                Confirm(Loc.T("menu.quitTitle"), Loc.T("menu.quitText"), Quit));
        }

        public static void Confirm(string title, string text, Action yes)
        {
            Window window = Window.Open(title, 820f, 430f, false);
            Kit.Size(Kit.Label(window.Content, text, 25f, Ink.Cream, TextAlignmentOptions.Center, true), -1f, 120f);
            HorizontalLayoutGroup row = Kit.Row(window.Content, 24f, 64f);
            Kit.Button(row.transform, Loc.T("menu.no"), window.Close);
            Kit.Button(row.transform, Loc.T("menu.yes"), () => { window.Close(); yes(); });
        }

        public static void Notice(string title, string text)
        {
            Window window = Window.Open(title, 820f, 420f);
            Kit.Size(Kit.Label(window.Content, text, 26f, Ink.Cream, TextAlignmentOptions.Center, true), -1f, 190f);
        }

        public static void Quit()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        // ------------------------------------------------------------------ Options

        public static void Options()
        {
            Window window = Window.Open(Loc.T("menu.options"), 1080f, 900f, true, true);
            Transform list = window.Content;
            Heading(list, "opt.sound");
            Kit.Slider(list, Loc.T("opt.master"), 0f, 1f, GameSettings.Master, v => GameSettings.Master = v);
            Kit.Slider(list, Loc.T("opt.sfx"), 0f, 1f, GameSettings.Sfx, v => GameSettings.Sfx = v);
            Kit.Slider(list, Loc.T("opt.music"), 0f, 1f, GameSettings.Music, v => GameSettings.Music = v);

            Heading(list, "opt.view");
            Kit.Slider(list, Loc.T("opt.sensitivity"), 0.2f, 3f, GameSettings.Sensitivity, v => GameSettings.Sensitivity = v);
            Kit.Slider(list, Loc.T("opt.fov"), 50f, 95f, GameSettings.Fov, v => GameSettings.Fov = v);
            Kit.Slider(list, Loc.T("opt.shake"), 0f, 1f, GameSettings.Shake, v => GameSettings.Shake = v);
            Toggle(list, "opt.invertY", () => GameSettings.InvertY, v => GameSettings.InvertY = v);
            Toggle(list, "opt.toggleSneak", () => GameSettings.ToggleSneak, v => GameSettings.ToggleSneak = v);

            Heading(list, "opt.display");
            Toggle(list, "opt.fullscreen", () => GameSettings.Fullscreen, v => GameSettings.Fullscreen = v);
            Toggle(list, "opt.vsync", () => GameSettings.VSync, v => GameSettings.VSync = v);
            string[] levels = QualitySettings.names;
            if (levels.Length > 1)
                Kit.Choice(list, Loc.T("opt.quality"), () => levels[GameSettings.Quality], () => GameSettings.Quality = (GameSettings.Quality + 1) % levels.Length);

            Heading(list, "opt.access");
            Toggle(list, "opt.readable", () => GameSettings.ReadableFont, v => GameSettings.ReadableFont = v);
            Toggle(list, "opt.tutorial", () => GameSettings.Tutorial, v => GameSettings.Tutorial = v);
            Kit.Choice(list, Loc.T("opt.language"), () => GameSettings.French ? "Français" : "English", () =>
            {
                GameSettings.French = !GameSettings.French;
                Reopen(window);
            });

            Heading(list, "opt.keys");
            foreach (InputAction action in CafardInput.Rebindable) RebindRow(list, action);
            Kit.Button(list, Loc.T("opt.resetKeys"), () => { CafardInput.ResetBindings(); Reopen(window); }, 54f, 24f);
        }

        static void Reopen(Window window)
        {
            Action closed = window.Closed;
            window.Closed = null;
            window.Close();
            Options();
            closed?.Invoke();
        }

        static void Heading(Transform list, string key) => Kit.Size(Kit.Label(list, Loc.T(key), 30f, Ink.Gold), -1f, 48f);

        static void Toggle(Transform list, string key, Func<bool> get, Action<bool> set)
            => Kit.Choice(list, Loc.T(key), () => Loc.T(get() ? "opt.on" : "opt.off"), () => set(!get()));

        static void RebindRow(Transform list, InputAction action)
        {
            HorizontalLayoutGroup row = Kit.Row(list, 18f, 48f);
            Kit.Size(Kit.Label(row.transform, Loc.T("action." + action.name), 24f, Ink.Cream, TextAlignmentOptions.MidlineLeft, true), 420f, 48f);
            Button button = null;
            button = Kit.Button(row.transform, CafardInput.Key(action), () =>
            {
                var label = button.GetComponentInChildren<TextMeshProUGUI>();
                Kit.SetBody(label, Loc.T("opt.press"));
                Window.IgnoreEscapeUntil = float.MaxValue;
                // Une action active refuse d'être réassignée.
                action.Disable();
                action.PerformInteractiveRebinding(0)
                    .WithControlsExcluding("<Gamepad>")
                    .WithControlsExcluding("<Mouse>/position")
                    .WithControlsExcluding("<Mouse>/delta")
                    .WithCancelingThrough("<Keyboard>/escape")
                    .OnMatchWaitForAnother(0.1f)
                    .OnCancel(operation => Finish(operation, false))
                    .OnComplete(operation => Finish(operation, true))
                    .Start();

                void Finish(InputActionRebindingExtensions.RebindingOperation operation, bool changed)
                {
                    operation.Dispose();
                    Window.IgnoreEscapeUntil = Time.unscaledTime + 0.3f;
                    action.Enable();
                    if (changed) CafardInput.SaveBinding(action);
                    if (label != null) Kit.SetBody(label, CafardInput.Key(action));
                }
            }, 48f, 22f);
            Kit.Size(button, 380f, 48f, 1f);
        }

        // ------------------------------------------------------------------ Aide et crédits

        public static void HowTo()
        {
            Window window = Window.Open(Loc.T("menu.howto"), 1200f, 920f, true, true);
            string Key(InputAction action) => CafardInput.Key(action);
            Section(window.Content, "how.goal", Loc.T("how.goalText"));
            Section(window.Content, "how.move", Loc.T("how.moveText", Key(CafardInput.Dash), Key(CafardInput.Sneak)));
            Section(window.Content, "how.steal", Loc.T("how.stealText", Key(CafardInput.Throw)));
            Section(window.Content, "how.humans", Loc.T("how.humansText", Key(CafardInput.PlayDead)));
            Section(window.Content, "how.team", Loc.T("how.teamText", Key(CafardInput.Ping)));
            Section(window.Content, "how.gadgets", Loc.T("how.gadgetsText", Key(CafardInput.Gadgets[0]), Key(CafardInput.Gadgets[1]), Key(CafardInput.Gadgets[2]), Key(CafardInput.Gadgets[3])));
            Section(window.Content, "how.market", Loc.T("how.marketText"));
        }

        static void Section(Transform list, string title, string text)
        {
            Kit.Size(Kit.Label(list, Loc.T(title), 30f, Ink.Gold, TextAlignmentOptions.MidlineLeft), -1f, 44f);
            // La hauteur suit le texte : pas de LayoutElement ici.
            Kit.Label(list, text, 24f, Ink.Cream, TextAlignmentOptions.TopLeft, true);
        }

        public static void Credits()
        {
            Window window = Window.Open(Loc.T("menu.credits"), 1000f, 760f, true, true);
            Kit.Label(window.Content, Loc.T("credits.text"), 24f, Ink.Cream, TextAlignmentOptions.Top, true);
        }
    }

    /// <summary>Le marché noir, entre deux nuits.</summary>
    public class MarketPanel : MonoBehaviour
    {
        class Offer { public Button button; public TextMeshProUGUI label; public Func<string> text; public Func<bool> available; }

        readonly List<Offer> _offers = new List<Offer>();
        Window _window;
        TextMeshProUGUI _header, _readyLabel;
        Button _ready;
        bool _isReady;
        float _next;
        string _shownReport;
        Transform _reportColumn;

        void Update()
        {
            GlobalEconomyManager director = GlobalEconomyManager._instance;
            bool open = director != null && director.Phase == MatchPhase.Market;
            if (open && _window == null) Show(director);
            else if (!open && _window != null)
            {
                _window.Close();
                _window = null;
            }
            if (_window == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.15f;
            Refresh(director);
        }

        void Show(GlobalEconomyManager director)
        {
            _offers.Clear();
            _isReady = false;
            _shownReport = null;
            _window = Window.Open(Loc.T("market.title"), 1560f, 960f, false);
            _window.Pinned = true;
            _header = Kit.Size(Kit.Label(_window.Content, "", 28f, Ink.Gold), -1f, 40f);

            HorizontalLayoutGroup columns = Kit.Row(_window.Content, 26f, 650f);
            Transform left = Kit.Size(Kit.Column(columns.transform, 7f), 520f, 650f, 1f).transform;
            Transform middle = Kit.Size(Kit.Column(columns.transform, 7f), 480f, 650f, 1f).transform;
            _reportColumn = Kit.Size(Kit.Column(columns.transform, 7f), 380f, 650f, 1f).transform;

            Kit.Size(Kit.Label(left, Loc.T("market.upgrades"), 28f, Ink.Cream), -1f, 36f);
            for (int i = 0; i < Market.UpgradeCount; i++)
            {
                int index = i;
                var upgrade = (Upgrade)i;
                Add(left, 69f, () =>
                {
                    int level = GlobalEconomyManager.Level(upgrade), cost = Market.Cost(upgrade, level);
                    string price = cost < 0 ? Loc.T("market.max") : cost.ToString();
                    return $"<b>{Loc.T("upgrade." + upgrade)}</b>  {level}/{Market.MaxLevel(upgrade)}   <color=#FFCC45>{price}</color>\n<size=80%>{Loc.T("upgradeText." + upgrade)}</size>";
                }, () =>
                {
                    int cost = Market.Cost(upgrade, GlobalEconomyManager.Level(upgrade));
                    return cost >= 0 && cost <= director.Wallet;
                }, () => director.BuyUpgradeServerRpc(index));
            }

            Kit.Size(Kit.Label(middle, Loc.T("market.gadgets"), 28f, Ink.Cream), -1f, 36f);
            for (int i = 0; i < Market.GadgetCount; i++)
            {
                int index = i;
                var gadget = (Gadget)i;
                Add(middle, 92f, () => $"<b>{Loc.T("gadget." + gadget)}</b>  x{director.Stock(gadget)}   <color=#FFCC45>{Market.Cost(gadget)}</color>\n<size=80%>{Loc.T("gadgetText." + gadget)}</size>",
                    () => director.Stock(gadget) < Market.MaxStock && Market.Cost(gadget) <= director.Wallet,
                    () => director.BuyGadgetServerRpc(index));
            }
            Kit.Size(Kit.Label(middle, Loc.T("market.shared"), 20f, Ink.Muted, TextAlignmentOptions.Center, true), -1f, 60f);

            _ready = Kit.Button(_window.Content, Loc.T("market.ready"), () =>
            {
                _isReady = true;
                director.ReadyServerRpc();
            }, 66f, 32f);
            _readyLabel = _ready.GetComponentInChildren<TextMeshProUGUI>();
            Refresh(director);
        }

        void Add(Transform parent, float height, Func<string> text, Func<bool> available, UnityEngine.Events.UnityAction buy)
        {
            var offer = new Offer { text = text, available = available };
            offer.button = Kit.Button(parent, "", buy, height, 21f);
            offer.label = offer.button.GetComponentInChildren<TextMeshProUGUI>();
            _offers.Add(offer);
        }

        void Refresh(GlobalEconomyManager director)
        {
            int seconds = Mathf.CeilToInt(director.GetRemainingTime());
            Kit.Set(_header, Loc.T("market.header", director.Wallet, director.Night + 1, seconds));
            foreach (Offer offer in _offers)
            {
                Kit.SetBody(offer.label, offer.text());
                offer.button.interactable = offer.available();
            }
            _ready.interactable = !_isReady;
            Kit.Set(_readyLabel, Loc.T(_isReady ? "market.waiting" : "market.ready") + $"  {director.ReadyCount}/{director.CrewSize}");

            if (_shownReport == director.Report) return;
            _shownReport = director.Report;
            Kit.Clear(_reportColumn);
            Kit.Size(Kit.Label(_reportColumn, Loc.T("market.report"), 28f, Ink.Cream), -1f, 36f);
            if (director.LastBonus > 0)
                Kit.Size(Kit.Label(_reportColumn, Loc.T("market.bonus", director.LastBonus), 22f, Ink.Green), -1f, 30f);
            ReportCards.Build(_reportColumn, ReportCards.Parse(director.Report));
        }
    }

    /// <summary>Bilan par cafard : titre comique et chiffres.</summary>
    public static class ReportCards
    {
        public static List<RoachStats> Parse(string report)
        {
            var crew = new List<RoachStats>();
            foreach (string line in (report ?? "").Split(';'))
                if (line.Length > 0) crew.Add(RoachStats.Decode(line));
            return crew;
        }

        public static void Build(Transform parent, List<RoachStats> crew)
        {
            string[] titles = Titles.Assign(crew);
            for (int i = 0; i < crew.Count; i++)
            {
                RoachStats s = crew[i];
                Image card = Kit.Size(Kit.Panel(parent), -1f, 128f);
                TextMeshProUGUI text = Kit.Label(card.transform,
                    $"<b>{s.name}</b> - <color=#FFCC45>{Loc.T(titles[i])}</color>\n<size=85%>{Loc.T("report.line1", s.sold, s.items, s.distance)}\n{Loc.T("report.line2", s.downs, s.revives, s.glued)}</size>",
                    21f, Ink.Cream, TextAlignmentOptions.Center, true);
                Kit.Stretch(text, 10f);
            }
        }
    }
}
