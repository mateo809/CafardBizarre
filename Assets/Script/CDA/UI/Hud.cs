using System.Collections.Generic;
using Cafard.Rules;
using Cafard.UI;
using OfficeAI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Cafard
{
    /// <summary>Affichage en jeu. Construit en code au chargement de MainMap.</summary>
    public class Hud : MonoBehaviour
    {
        static Hud _instance;

        class ToastLine { public TextMeshProUGUI label; public float until; }
        class Marker { public RectTransform root; public TextMeshProUGUI label; public Image icon; }
        class PingMark { public Vector3 point; public string who; public float until; }
        class ContractLine { public TextMeshProUGUI label; public bool celebrated; }
        class MateLine { public GameObject root; public Image icon; public TextMeshProUGUI name; public RectTransform fill; }

        RectTransform _root;
        CanvasGroup _group;
        TextMeshProUGUI _timer, _night, _quota, _combo, _promptText, _promptKey, _message, _messageSub, _market;
        RectTransform _quotaFill, _staminaFill, _needle, _promptFill, _messageFill, _chargeFill;
        Image _staminaImage, _alertImage, _prompt, _messageBar, _chargeBar, _hurt, _veil, _blink, _keycap;
        TextMeshProUGUI _alertText;
        Transform _toastColumn, _contractColumn, _mateColumn;
        TextMeshProUGUI[] _gadgets;
        readonly List<ToastLine> _toasts = new List<ToastLine>();
        readonly List<ContractLine> _contracts = new List<ContractLine>();
        readonly List<MateLine> _mates = new List<MateLine>();
        readonly List<Marker> _markers = new List<Marker>();
        readonly List<PingMark> _pings = new List<PingMark>();
        int _usedMarkers;
        float _hurtAmount, _blinkAmount, _shownStress, _messageUntil, _comboPulse, _money, _nextSlow;
        string _bigText = "", _bigSub = "";
        GlobalEconomyManager _director;
        string _contractsText;
        bool _quotaAnnounced;

        public static Hud Create()
        {
            var hud = new GameObject("HUD Cafard").AddComponent<Hud>();
            _instance = hud;
            hud.Build();
            return hud;
        }

        void OnDestroy()
        {
            if (_director != null)
            {
                _director.Sold -= OnSold;
                _director.PhaseChanged -= OnPhase;
            }
            GameSettings.Changed -= RefreshStatic;
            if (_instance == this) _instance = null;
        }

        // ------------------------------------------------------------------ Appels des autres scripts

        public static void Toast(string text, Color color)
        {
            if (_instance == null) return;
            foreach (ToastLine line in _instance._toasts)
                if (line.label.text == text || line.label.text == Kit.Fold(text)) { line.until = Time.time + 3f; return; }
            TextMeshProUGUI label = Kit.Label(_instance._toastColumn, text, 26f, color, TextAlignmentOptions.MidlineRight);
            Kit.Size(label, 560f, 36f);
            _instance._toasts.Add(new ToastLine { label = label, until = Time.time + 3.5f });
            if (_instance._toasts.Count <= 5) return;
            Destroy(_instance._toasts[0].label.gameObject);
            _instance._toasts.RemoveAt(0);
        }

        public static void Ping(Vector3 point, string who)
        {
            if (_instance == null) return;
            _instance._pings.RemoveAll(ping => ping.who == who);
            _instance._pings.Add(new PingMark { point = point, who = who, until = Time.time + 6f });
        }

        public static void Hurt(float amount)
        {
            if (_instance != null) _instance._hurtAmount = Mathf.Clamp01(_instance._hurtAmount + 0.15f + amount * 1.5f);
        }

        /// <summary>Noir d'un instant : on traverse un conduit.</summary>
        public static void Blink()
        {
            if (_instance != null) _instance._blinkAmount = 1f;
        }

        public static void Big(string text, string sub, float seconds)
        {
            if (_instance == null) return;
            _instance._bigText = text;
            _instance._bigSub = sub;
            _instance._messageUntil = Time.time + seconds;
        }

        /// <summary>Remet le curseur dans l'état voulu par le jeu (caché) ou par un menu ouvert.</summary>
        public static void RestoreCursor()
        {
            bool menu = CafardInput.Blocked;
            Cursor.lockState = menu ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = menu;
        }

        // ------------------------------------------------------------------ Construction

        void Build()
        {
            CafardArt art = CafardArt.Instance;
            Canvas canvas = Kit.Canvas("HUD", 5);
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            _root = (RectTransform)canvas.transform;
            _group = canvas.gameObject.AddComponent<CanvasGroup>();

            _veil = Kit.Stretch(Kit.Picture(_root, art.dirtyScreen, new Color(0f, 0f, 0f, 0f), false));
            _hurt = Kit.Stretch(Kit.Picture(_root, art.dirtyScreen, new Color(0.8f, 0.1f, 0.05f, 0f), false));

            // Haut, au centre : nuit, temps, dette.
            Image top = Kit.At(Kit.Panel(_root), 0.5f, 1f, 0f, -14f, 470f, 140f);
            _night = Kit.At(Kit.Label(top.transform, "", 21f, Ink.Muted), 0.5f, 1f, 0f, -12f, 440f, 26f);
            _timer = Kit.At(Kit.Label(top.transform, "05:00", 46f, Ink.Cream), 0.5f, 1f, 0f, -36f, 300f, 50f);
            _quotaFill = Kit.Bar(top.transform, Ink.Gold, out Image quotaBack);
            Kit.At(quotaBack, 0.5f, 0f, 0f, 16f, 410f, 30f);
            _quota = Kit.Stretch(Kit.Label(quotaBack.transform, "", 21f, Color.white));

            _combo = Kit.At(Kit.Label(_root, "", 38f, Ink.Gold), 0.5f, 1f, 0f, -164f, 500f, 48f);

            // Endurance, sous la barre de vie d'origine.
            _staminaFill = Kit.Bar(_root, Ink.Green, out Image staminaBack);
            _staminaImage = _staminaFill.GetComponent<Image>();
            Kit.At(staminaBack, 0f, 1f, 92f, -118f, 340f, 18f);

            VerticalLayoutGroup mates = Kit.At(Kit.Column(_root, 8f), 0f, 1f, 30f, -160f, 330f, 300f);
            _mateColumn = mates.transform;

            // Contrats en haut à droite, messages dessous.
            VerticalLayoutGroup contracts = Kit.At(Kit.Column(_root, 4f), 1f, 1f, -28f, -24f, 480f, 120f);
            _contractColumn = contracts.transform;
            VerticalLayoutGroup toasts = Kit.At(Kit.Column(_root, 4f), 1f, 1f, -28f, -170f, 560f, 260f);
            _toastColumn = toasts.transform;

            BuildStress(art);
            BuildGadgets();

            // Action possible maintenant.
            _prompt = Kit.At(Kit.Panel(_root), 0.5f, 0f, 0f, 150f, 520f, 66f);
            _keycap = Kit.At(Kit.Picture(_prompt.transform, art.keycap, Color.white), 0f, 0.5f, 14f, 0f, 46f, 46f);
            _promptKey = Kit.Stretch(Kit.Label(_keycap.transform, "E", 24f, Ink.Brown), 4f);
            _promptText = Kit.Label(_prompt.transform, "", 25f, Ink.Cream, TextAlignmentOptions.MidlineLeft);
            RectTransform text = Kit.Stretch(_promptText).rectTransform;
            text.offsetMin = new Vector2(76f, 4f);
            _promptFill = Kit.Bar(_prompt.transform, Ink.Green, out Image promptBack);
            Kit.At(promptBack, 0.5f, 0f, 0f, 2f, 480f, 8f);

            _chargeFill = Kit.Bar(_root, Ink.Gold, out _chargeBar);
            Kit.At(_chargeBar, 0.5f, 0.5f, 0f, -90f, 220f, 14f);

            // Grands messages : début de nuit, sur le dos, collé.
            _message = Kit.At(Kit.Label(_root, "", 62f, Ink.Cream), 0.5f, 0.5f, 0f, 190f, 1500f, 80f);
            _messageSub = Kit.At(Kit.Label(_root, "", 28f, Ink.Gold), 0.5f, 0.5f, 0f, 128f, 1300f, 50f);
            _messageFill = Kit.Bar(_root, Ink.Gold, out _messageBar);
            Kit.At(_messageBar, 0.5f, 0.5f, 0f, 84f, 420f, 20f);

            _blink = Kit.Stretch(Kit.Picture(_root, null, Color.clear, false));
            GameSettings.Changed += RefreshStatic;
        }

        void BuildStress(CafardArt art)
        {
            RectTransform gauge = Kit.At(Kit.Node(_root, "Stress"), 0f, 0f, 30f, 26f, 230f, 145f);
            Kit.Stretch(Kit.Picture(gauge, art.gaugeBack, Color.white));
            Image face = Kit.At(Kit.Picture(gauge, art.gaugeFace, Color.white), 0.5f, 0f, 0f, 4f, 212f, 112f);
            Image needle = Kit.Picture(face.transform, art.gaugeNeedle, Color.white);
            _needle = needle.rectTransform;
            _needle.anchorMin = _needle.anchorMax = new Vector2(0.5f, 0f);
            // L'aiguille tourne autour de son disque.
            _needle.pivot = new Vector2(0.5f, 0.12f);
            _needle.sizeDelta = new Vector2(28f, 92f);
            _needle.anchoredPosition = new Vector2(0f, 8f);

            _alertImage = Kit.At(Kit.Panel(_root), 0f, 0f, 274f, 30f, 250f, 52f);
            _alertText = Kit.Stretch(Kit.Label(_alertImage.transform, "", 22f, Ink.Cream), 6f);
        }

        void BuildGadgets()
        {
            HorizontalLayoutGroup row = Kit.At(Kit.Row(_root, 10f, 74f), 1f, 0f, -140f, 24f, 560f, 74f);
            _gadgets = new TextMeshProUGUI[Market.GadgetCount];
            for (int i = 0; i < _gadgets.Length; i++)
            {
                Image slot = Kit.Panel(row.transform);
                Kit.Size(slot, 130f, 74f);
                _gadgets[i] = Kit.Stretch(Kit.Label(slot.transform, "", 18f, Ink.Cream), 6f);
            }
        }

        void RefreshStatic()
        {
            _contractsText = null;
            _nextSlow = 0f;
        }

        // ------------------------------------------------------------------ Mise à jour

        void Bind()
        {
            if (_director != null || GlobalEconomyManager._instance == null) return;
            _director = GlobalEconomyManager._instance;
            _director.Sold += OnSold;
            _director.PhaseChanged += OnPhase;
            if (_director.NightRunning) OnPhase(MatchPhase.Night);
        }

        void OnSold(string item, int price, int steps, bool golden)
        {
            Toast(Loc.T(golden ? "toast.soldGolden" : "toast.sold", item, price), golden ? Ink.Gold : Ink.Green);
            if (steps > 0) _comboPulse = 1f;
        }

        void OnPhase(MatchPhase phase)
        {
            if (phase == MatchPhase.Night)
            {
                _money = 0f;
                _quotaAnnounced = false;
                string title = _director.Endless ? Loc.T("hud.nightEndless", _director.Night) : Loc.T("hud.night", _director.Night, Campaign.Nights);
                string sub = _director.Event == NightEvent.None ? Loc.T("hud.debt", _director.Quota) : Loc.T("event." + _director.Event);
                Big(title, sub, 6f);
                SteamService.SetPresence(title);
            }
            else if (phase == MatchPhase.Closing)
                Big(Loc.T(_director.QuotaReached ? "hud.paid" : "hud.unpaid"), Loc.T("hud.result", _director.GetTotalMoney(), _director.Quota), 4.5f);
        }

        void Update()
        {
            Bind();
            RoachController1 me = RoachController1.Local;
            bool visible = _director != null && me != null && _director.Phase != MatchPhase.Market;
            _group.alpha = Mathf.MoveTowards(_group.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            UpdateToasts();
            if (!visible) return;

            UpdateTop();
            UpdateBody(me);
            UpdatePrompt(me);
            UpdateMessage(me);
            UpdateMarkers(me);
            if (Time.time < _nextSlow) return;
            _nextSlow = Time.time + 0.2f;
            UpdateContracts();
            UpdateMates(me);
            UpdateGadgets();
        }

        void UpdateTop()
        {
            float remaining = _director.Phase == MatchPhase.Waiting ? Campaign.NightSeconds : _director.GetRemainingTime();
            int seconds = Mathf.CeilToInt(remaining);
            Kit.Set(_timer, $"{seconds / 60:00}:{seconds % 60:00}");
            bool urgent = _director.NightRunning && remaining < 30f;
            _timer.color = urgent ? Color.Lerp(Ink.Red, Ink.Cream, Mathf.PingPong(Time.time * 2f, 1f)) : Ink.Cream;

            string night = _director.Phase == MatchPhase.Waiting ? Loc.T("hud.waiting")
                : _director.Endless ? Loc.T("hud.nightEndless", _director.Night) : Loc.T("hud.night", _director.Night, Campaign.Nights);
            if (_director.Event != NightEvent.None) night += " - " + Loc.T("eventName." + _director.Event);
            if (_director.Leaving) night = Loc.T("hud.leaving");
            Kit.Set(_night, night);

            // L'argent défile jusqu'à sa vraie valeur.
            _money = Mathf.MoveTowards(_money, _director.GetTotalMoney(), Time.deltaTime * Mathf.Max(60f, Mathf.Abs(_director.GetTotalMoney() - _money) * 4f));
            Kit.Set(_quota, Loc.T("hud.quota", Mathf.RoundToInt(_money), _director.Quota));
            Kit.Fill(_quotaFill, _money / Mathf.Max(1, _director.Quota));
            _quotaFill.GetComponent<Image>().color = _director.QuotaReached ? Ink.Green : Ink.Gold;
            if (_director.NightRunning && _director.QuotaReached && !_quotaAnnounced && _money > 0f)
            {
                _quotaAnnounced = true;
                Big(Loc.T("hud.quotaDone"), Loc.T("hud.quotaDoneSub"), 5f);
            }

            int steps = _director.ComboSteps;
            _comboPulse = Mathf.MoveTowards(_comboPulse, 0f, Time.deltaTime * 3f);
            Kit.Set(_combo, steps > 0 ? Loc.T("hud.combo", steps + 1, Combo.Multiplier(steps).ToString("0.0")) : "");
            _combo.transform.localScale = Vector3.one * (1f + _comboPulse * 0.4f);
        }

        void UpdateBody(RoachController1 me)
        {
            float stamina = me.Stamina / Mathf.Max(1f, me.MaxStamina);
            Kit.Fill(_staminaFill, stamina);
            _staminaImage.color = me.Boosted ? Ink.Blue : stamina < 0.25f ? Ink.Red : Ink.Green;

            float stress = PlayerStress.Danger(me.owner);
            _shownStress = Mathf.Lerp(_shownStress, stress, 1f - Mathf.Exp(-6f * Time.deltaTime));
            float shiver = _shownStress > 0.7f ? Mathf.Sin(Time.time * 40f) * 3f : 0f;
            // Le vert est à droite de la jauge, le rouge à gauche.
            _needle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-80f, 80f, _shownStress) + shiver);

            int tier = Alert.Tier(_director.AlertLevel);
            Kit.Set(_alertText, Loc.T("alert." + tier));
            _alertText.color = tier == 0 ? Ink.Muted : tier == 1 ? Ink.Gold : Ink.Red;

            _hurtAmount = Mathf.MoveTowards(_hurtAmount, 0f, Time.deltaTime * 0.9f);
            _hurt.color = new Color(0.8f, 0.1f, 0.05f, Mathf.Min(0.85f, _hurtAmount));
            float veil = me.Stance == Stance.Hidden ? 0.95f : me.Stance == Stance.Downed ? 0.8f
                : me.Stance == Stance.Sneak ? 0.35f : _director.Event == NightEvent.PowerCut ? 0.3f : 0f;
            Color color = _veil.color;
            color.a = Mathf.MoveTowards(color.a, veil, Time.deltaTime * 2.5f);
            _veil.color = color;
            _blinkAmount = Mathf.MoveTowards(_blinkAmount, 0f, Time.unscaledDeltaTime * 2.6f);
            _blink.color = new Color(0f, 0f, 0f, _blinkAmount);

            _chargeBar.gameObject.SetActive(me.ThrowCharge > 0.05f);
            Kit.Fill(_chargeFill, me.ThrowCharge);
        }

        void UpdatePrompt(RoachController1 me)
        {
            Focus focus = me.CurrentFocus;
            string text = PromptFor(me, focus, out string key);
            _prompt.gameObject.SetActive(text.Length > 0);
            if (text.Length == 0) return;
            Kit.Set(_promptText, text);
            Kit.Set(_promptKey, key);
            _promptText.color = focus.blocked ? Ink.Muted : Ink.Cream;
            _promptFill.parent.gameObject.SetActive(me.FocusProgress > 0f);
            Kit.Fill(_promptFill, me.FocusProgress);
        }

        string PromptFor(RoachController1 me, Focus focus, out string key)
        {
            key = Loc.T("key.interact");
            if (me.InVehicle)
            {
                if (!me.IsDriving) return Loc.T("prompt.exitCar");
                key = CafardInput.Key(CafardInput.Horn);
                return Loc.T("prompt.horn", Loc.T("key.interact"));
            }
            switch (focus.kind)
            {
                case FocusKind.Item:
                    if (focus.blocked) return Loc.T("prompt.handsFull");
                    return Loc.T(focus.item.Golden ? "prompt.takeGolden" : "prompt.take", focus.item.DisplayName, focus.item.DisplayPrice);
                case FocusKind.Sell: return Loc.T("prompt.sell");
                case FocusKind.Leave: return Loc.T("prompt.leave");
                case FocusKind.Downed: return Loc.T("prompt.revive", focus.roach.PlayerName);
                case FocusKind.Vehicle: return Loc.T("prompt.car");
                case FocusKind.LeaveHideout: return Loc.T("prompt.leaveHide");
                case FocusKind.Interactable:
                    if (!focus.interactable.Ready) return Loc.T("prompt.wait");
                    if (focus.blocked) return Loc.T("prompt.tooBig");
                    return Loc.T(focus.interactable.PromptKey);
            }
            if (!me.IsCarrying || me.Stance == Stance.Downed) return "";
            key = CafardInput.Key(CafardInput.Throw);
            return Loc.T("prompt.throw");
        }

        void UpdateMessage(RoachController1 me)
        {
            string text = "", sub = "";
            float bar = -1f;
            if (me.Stance == Stance.Downed)
            {
                text = Loc.T("hud.downed");
                sub = me.CanSelfFlip ? Loc.T("hud.flip") : Loc.T("hud.waitMate");
                bar = me.CanSelfFlip && me.SelfFlip01 > 0f ? me.SelfFlip01 : me.Bleed01;
            }
            else if (me.Stance == Stance.Glued)
            {
                text = Loc.T("hud.glued");
                sub = Loc.T("hud.gluedSub");
                bar = 1f - me.GlueLeft / 9f;
            }
            else if (me.Stance == Stance.Dead)
            {
                text = Loc.T("hud.dead");
                sub = Loc.T("hud.deadSub");
            }
            else if (Time.time < _messageUntil)
            {
                text = _bigText;
                sub = _bigSub;
            }
            else if (me.Stance == Stance.Hidden) sub = Loc.T("hud.hidden");
            else if (me.Stance == Stance.PlayDead) sub = Loc.T("hud.playDead", CafardInput.Key(CafardInput.PlayDead));

            Kit.Set(_message, text);
            Kit.Set(_messageSub, sub);
            _messageBar.gameObject.SetActive(bar >= 0f);
            if (bar >= 0f) Kit.Fill(_messageFill, bar);
        }

        void UpdateContracts()
        {
            string encoded = "";
            List<Contract> list = _director.CurrentContracts;
            foreach (Contract contract in list) encoded += (int)contract.kind + ":" + contract.progress + "/" + contract.target + ";";
            if (encoded == _contractsText) return;
            _contractsText = encoded;

            while (_contracts.Count < list.Count)
            {
                TextMeshProUGUI label = Kit.Label(_contractColumn, "", 22f, Ink.Cream, TextAlignmentOptions.MidlineRight);
                Kit.Size(label, 480f, 32f);
                _contracts.Add(new ContractLine { label = label });
            }
            for (int i = 0; i < _contracts.Count; i++)
            {
                bool used = i < list.Count;
                _contracts[i].label.gameObject.SetActive(used);
                if (!used) continue;
                Contract contract = list[i];
                Kit.Set(_contracts[i].label, Loc.T("contract." + contract.kind, contract.target, Mathf.Min(contract.progress, contract.target)) + "  +" + contract.reward);
                _contracts[i].label.color = contract.Failed ? Ink.Red : contract.Done ? Ink.Green : Ink.Cream;
                if (contract.Done && !_contracts[i].celebrated) Toast(Loc.T("toast.contract", contract.reward), Ink.Gold);
                _contracts[i].celebrated = contract.Done;
            }
        }

        void UpdateMates(RoachController1 me)
        {
            CafardArt art = CafardArt.Instance;
            int used = 0;
            foreach (PlayerHealth health in PlayerHealth.AllPlayers)
            {
                if (health == null || health.Roach == null || health.Roach == me) continue;
                if (used == _mates.Count) _mates.Add(MakeMate());
                MateLine line = _mates[used++];
                RoachController1 roach = health.Roach;
                line.root.SetActive(true);
                Kit.Set(line.name, roach.PlayerName + (roach.Stance == Stance.Downed ? " - " + Loc.T("mate.down") : roach.Stance == Stance.Dead ? " - " + Loc.T("mate.dead") : ""));
                line.name.color = roach.Conscious ? Ink.Cream : Ink.Red;
                float life = roach.Conscious ? health.Health01 : 0f;
                line.icon.sprite = life > 0.5f ? art.roachGreen : life > 0f ? art.roachYellow : art.roachRed;
                Kit.Fill(line.fill, life);
            }
            for (int i = used; i < _mates.Count; i++) _mates[i].root.SetActive(false);
        }

        MateLine MakeMate()
        {
            RectTransform root = Kit.Size(Kit.Node(_mateColumn, "Copain"), 330f, 52f);
            var line = new MateLine { root = root.gameObject };
            line.icon = Kit.At(Kit.Picture(root, CafardArt.Instance.roachGreen, Color.white), 0f, 0.5f, 0f, 0f, 48f, 48f);
            line.icon.preserveAspect = true;
            line.name = Kit.At(Kit.Label(root, "", 20f, Ink.Cream, TextAlignmentOptions.MidlineLeft), 0f, 1f, 58f, 0f, 270f, 28f);
            line.fill = Kit.Bar(root, Ink.Green, out Image back);
            Kit.At(back, 0f, 0f, 58f, 6f, 200f, 12f);
            return line;
        }

        void UpdateGadgets()
        {
            for (int i = 0; i < _gadgets.Length; i++)
            {
                var gadget = (Gadget)i;
                int stock = _director.Stock(gadget);
                Kit.Set(_gadgets[i], $"[{CafardInput.Key(CafardInput.Gadgets[i])}] x{stock}\n{Loc.T("gadget." + gadget)}");
                _gadgets[i].color = stock > 0 ? Ink.Cream : new Color(1f, 1f, 1f, 0.3f);
            }
        }

        void UpdateToasts()
        {
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                float left = _toasts[i].until - Time.time;
                _toasts[i].label.alpha = Mathf.Clamp01(left * 2f);
                if (left > 0f) continue;
                Destroy(_toasts[i].label.gameObject);
                _toasts.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------------ Repères à l'écran

        void UpdateMarkers(RoachController1 me)
        {
            _usedMarkers = 0;
            Camera view = Camera.main;
            if (view != null && _director.NightRunning)
            {
                foreach (RoachController1 mate in RoachController1.All)
                    if (mate != null && mate != me && mate.Stance == Stance.Downed)
                        Mark(view, mate.transform.position + Vector3.up * 0.8f, Loc.T("marker.help"), Ink.Red, null);

                _pings.RemoveAll(ping => Time.time > ping.until);
                foreach (PingMark ping in _pings) Mark(view, ping.point + Vector3.up * 0.4f, ping.who, Ink.Blue, null);

                if ((me.IsCarrying || _director.QuotaReached) && ShopZone.Instance != null)
                    Mark(view, ShopZone.Instance.transform.position + Vector3.up * 1.6f, Loc.T(me.IsCarrying ? "marker.sell" : "marker.exit"), Ink.Gold, null);

                // Antennes : le butin proche, et l'or à travers tout l'étage.
                if (GlobalEconomyManager.Level(Upgrade.Antennae) > 0)
                    foreach (ItemPickUp item in ItemPickUp.All)
                    {
                        if (item == null || item.Holder != null || item.Sold) continue;
                        float distance = Vector3.Distance(item.transform.position, me.transform.position);
                        if (item.Golden || distance < 12f)
                            Mark(view, item.transform.position + Vector3.up * 0.3f, item.Golden ? "+" + item.DisplayPrice : "", item.Golden ? Ink.Gold : Ink.Cream, CafardArt.Instance.IconFor(item.kind));
                    }
            }
            for (int i = _usedMarkers; i < _markers.Count; i++) _markers[i].root.gameObject.SetActive(false);
        }

        void Mark(Camera view, Vector3 world, string text, Color color, Sprite icon)
        {
            Vector3 screen = view.WorldToViewportPoint(world);
            bool behind = screen.z < 0f;
            if (behind) screen = new Vector3(1f - screen.x, 0.06f, 1f);
            var point = new Vector2(Mathf.Clamp(screen.x, 0.05f, 0.95f), Mathf.Clamp(screen.y, 0.08f, 0.86f));

            if (_usedMarkers == _markers.Count)
            {
                RectTransform root = Kit.Node(_root, "Repère");
                root.sizeDelta = new Vector2(240f, 60f);
                root.SetSiblingIndex(2);
                var made = new Marker { root = root, icon = Kit.At(Kit.Picture(root, Fx.Dot, Color.white), 0.5f, 0f, 0f, 0f, 24f, 24f) };
                made.icon.preserveAspect = true;
                made.label = Kit.At(Kit.Label(root, "", 20f, color), 0.5f, 1f, 0f, 0f, 240f, 28f);
                _markers.Add(made);
            }
            Marker marker = _markers[_usedMarkers++];
            marker.root.gameObject.SetActive(true);
            marker.root.anchorMin = marker.root.anchorMax = point;
            marker.root.anchoredPosition = Vector2.zero;
            marker.icon.sprite = icon != null ? icon : Fx.Dot;
            marker.icon.color = icon != null ? Color.white : color;
            int meters = Mathf.RoundToInt(Vector3.Distance(view.transform.position, world));
            Kit.Set(marker.label, text.Length > 0 ? $"{text} {meters}M" : "");
            marker.label.color = color;
        }
    }
}
