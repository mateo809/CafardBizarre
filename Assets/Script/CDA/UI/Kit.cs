using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Cafard.UI
{
    /// <summary>Briques d'interface assemblées en code avec les dessins et la police du jeu.</summary>
    public static class Kit
    {
        static Sprite _panel;
        static readonly Dictionary<string, string> Folded = new Dictionary<string, string>();

        // ------------------------------------------------------------------ Texte

        /// <summary>
        /// La police dessinée n'a pas d'accents : elle écrit en capitales sans accents, comme sur une affiche.
        /// Les textes qu'elle ne sait pas écrire, et l'option « police lisible », passent sur l'autre police.
        /// </summary>
        public static TMP_FontAsset FontFor(ref string text)
        {
            CafardArt art = CafardArt.Instance;
            if (GameSettings.ReadableFont || art.handFont == null) return art.bodyFont;
            string folded = Fold(text);
            foreach (char c in folded)
                if (c > 126) return art.bodyFont;
            text = folded;
            return art.handFont;
        }

        public static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (Folded.TryGetValue(text, out string known)) return known;
            var result = new StringBuilder(text.Length);
            bool tag = false;
            foreach (char c in text.Normalize(NormalizationForm.FormD))
            {
                if (c == '<') tag = true;
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    switch (c)
                    {
                        case 'œ': case 'Œ': result.Append("OE"); break;
                        case '’': result.Append('\''); break;
                        case '«': case '»': result.Append('"'); break;
                        case '…': result.Append("..."); break;
                        case '\u00A0': case '\u202F': result.Append(' '); break;
                        case '—': case '–': result.Append('-'); break;
                        case '·': result.Append('-'); break;
                        // Les balises TextMeshPro (<color=…>) restent telles quelles.
                        default: result.Append(tag ? c : char.ToUpperInvariant(c)); break;
                    }
                if (c == '>') tag = false;
            }
            // Le HUD redemande les mêmes textes à chaque image : on les garde sous la main.
            if (Folded.Count > 600) Folded.Clear();
            return Folded[text] = result.ToString();
        }

        public static void Set(TMP_Text label, string text)
        {
            if (label == null) return;
            TMP_FontAsset font = FontFor(ref text);
            if (font != null && label.font != font) label.font = font;
            if (label.text != text) label.text = text;
        }

        /// <summary>Texte long : toujours dans la police lisible, avec ses accents.</summary>
        public static void SetBody(TMP_Text label, string text)
        {
            if (CafardArt.Instance.bodyFont != null) label.font = CafardArt.Instance.bodyFont;
            label.text = text;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool body = false)
        {
            var label = Node(parent, "Texte").gameObject.AddComponent<TextMeshProUGUI>();
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            if (body) SetBody(label, text);
            else Set(label, text);
            return label;
        }

        // ------------------------------------------------------------------ Boîtes

        public static Canvas Canvas(string name, int order)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Place un élément par rapport à un coin ou un bord (0 à 1), en pixels de référence.</summary>
        public static T At<T>(T item, float anchorX, float anchorY, float x, float y, float width, float height) where T : Component
        {
            var rect = (RectTransform)item.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(anchorX, anchorY);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return item;
        }

        public static T Stretch<T>(T item, float margin = 0f) where T : Component
        {
            var rect = (RectTransform)item.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * margin;
            rect.offsetMax = Vector2.one * -margin;
            return item;
        }

        public static Image Picture(Transform parent, Sprite sprite, Color color, bool keepAspect = true)
        {
            var image = Node(parent, "Image").gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.preserveAspect = keepAspect && sprite != null;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Le cadre dessiné du bouton, découpé pour s'étirer sans déformer ses coins.</summary>
        public static Sprite PanelSprite
        {
            get
            {
                if (_panel != null) return _panel;
                Sprite source = CafardArt.Instance.button;
                if (source == null) return null;
                float border = source.rect.height * 0.3f;
                return _panel = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f), source.pixelsPerUnit,
                    0, SpriteMeshType.FullRect, Vector4.one * border);
            }
        }

        public static Image Panel(Transform parent, Color? tint = null)
        {
            Image image = Picture(parent, PanelSprite, tint ?? Color.white, false);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 6f;
            image.raycastTarget = true;
            return image;
        }

        /// <summary>Barre de remplissage ; renvoie la partie colorée, à régler avec Fill.</summary>
        public static RectTransform Bar(Transform parent, Color color, out Image back)
        {
            back = Picture(parent, null, Ink.Dark, false);
            RectTransform fill = Picture(back.transform, null, color, false).rectTransform;
            Stretch(fill, 3f);
            return fill;
        }

        public static void Fill(RectTransform fill, float amount)
        {
            // Presque vide, la barre serait plus étroite que ses marges et s'afficherait à l'envers.
            bool visible = amount > 0.02f;
            if (fill.gameObject.activeSelf != visible) fill.gameObject.SetActive(visible);
            fill.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
        }

        public static VerticalLayoutGroup Column(Transform parent, float spacing, int padding = 0)
        {
            var column = Node(parent, "Colonne").gameObject.AddComponent<VerticalLayoutGroup>();
            Configure(column, spacing, padding);
            return column;
        }

        public static HorizontalLayoutGroup Row(Transform parent, float spacing, float height)
        {
            var row = Node(parent, "Ligne").gameObject.AddComponent<HorizontalLayoutGroup>();
            Configure(row, spacing, 0);
            Size(row, -1f, height);
            return row;
        }

        static void Configure(HorizontalOrVerticalLayoutGroup group, float spacing, int padding)
        {
            group.spacing = spacing;
            group.padding = new RectOffset(padding, padding, padding, padding);
            group.childAlignment = TextAnchor.UpperCenter;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
        }

        public static T Size<T>(T item, float width, float height, float flexible = -1f) where T : Component
        {
            if (!item.TryGetComponent(out LayoutElement element)) element = item.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = width;
            element.preferredHeight = height;
            element.minHeight = height;
            element.flexibleWidth = flexible;
            return item;
        }

        // ------------------------------------------------------------------ Commandes

        public static Button Button(Transform parent, string text, UnityAction action, float height = 62f, float fontSize = 30f)
        {
            Image frame = Panel(parent);
            frame.gameObject.name = "Bouton";
            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            Style(button);
            button.onClick.AddListener(action);
            button.onClick.AddListener(Click);
            Stretch(Label(frame.transform, text, fontSize, Ink.Cream), 6f);
            frame.gameObject.AddComponent<HoverWobble>();
            Size(frame, -1f, height);
            return button;
        }

        static void Style(Selectable control)
        {
            ColorBlock colors = control.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(1f, 0.86f, 0.5f);
            colors.pressedColor = new Color(0.8f, 0.6f, 0.3f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.45f);
            colors.colorMultiplier = 1f;
            control.colors = colors;
        }

        static void Click()
        {
            if (AudioController.Instance != null)
                AudioController.Instance.PlaySound(AudioType.PickItem, AudioSourceType.Game, Vector3.zero);
        }

        public static Slider Slider(Transform parent, string name, float min, float max, float value, UnityAction<float> changed)
        {
            HorizontalLayoutGroup row = Row(parent, 18f, 46f);
            Size(Label(row.transform, name, 24f, Ink.Cream, TextAlignmentOptions.MidlineLeft, true), 420f, 46f);

            Image track = Picture(row.transform, null, Ink.Dark, false);
            track.raycastTarget = true;
            Size(track, 380f, 26f, 1f);
            var slider = track.gameObject.AddComponent<Slider>();
            RectTransform area = Stretch(Node(track.transform, "Zone"), 4f);
            Image fill = Picture(area, null, Ink.Gold, false);
            Stretch(fill);
            Image handle = Picture(area, Fx.Dot, Ink.Cream);
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(34f, 14f);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            Style(slider);
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;
            slider.onValueChanged.AddListener(changed);
            return slider;
        }

        /// <summary>Ligne « nom : valeur » dont un clic passe à la valeur suivante.</summary>
        public static Button Choice(Transform parent, string name, Func<string> value, Action next)
        {
            HorizontalLayoutGroup row = Row(parent, 18f, 50f);
            Size(Label(row.transform, name, 24f, Ink.Cream, TextAlignmentOptions.MidlineLeft, true), 420f, 50f);
            Button button = null;
            button = Button(row.transform, value(), () =>
            {
                next();
                SetBody(button.GetComponentInChildren<TextMeshProUGUI>(), value());
            }, 50f, 22f);
            SetBody(button.GetComponentInChildren<TextMeshProUGUI>(), value());
            Size(button, 380f, 50f, 1f);
            return button;
        }

        /// <summary>Liste défilante, à la molette comme au stick (le bouton choisi reste visible).</summary>
        public static Transform Scroll(Transform parent, float spacing)
        {
            Image view = Picture(parent, null, new Color(0f, 0f, 0f, 0.01f), false);
            view.raycastTarget = true;
            Stretch(view);
            view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            VerticalLayoutGroup column = Column(view.transform, spacing, 6);
            var rect = (RectTransform)column.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = Vector2.zero;
            column.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = rect;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            view.gameObject.AddComponent<KeepSelectedVisible>();
            return column.transform;
        }

        /// <summary>Donne le premier bouton à la manette et au clavier.</summary>
        public static void Focus(Component root)
        {
            if (EventSystem.current == null || root == null) return;
            Selectable first = root.GetComponentInChildren<Selectable>();
            EventSystem.current.SetSelectedGameObject(first != null ? first.gameObject : null);
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                // Détaché tout de suite : la destruction n'a lieu qu'en fin d'image.
                child.transform.SetParent(null, false);
                UnityEngine.Object.Destroy(child);
            }
        }
    }

    /// <summary>Le bouton survolé grossit et penche un peu, comme les dessins du jeu.</summary>
    public class HoverWobble : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        bool _hot;
        float _amount;

        public void OnPointerEnter(PointerEventData data) => _hot = true;
        public void OnPointerExit(PointerEventData data) => _hot = false;
        public void OnSelect(BaseEventData data) => _hot = true;
        public void OnDeselect(BaseEventData data) => _hot = false;
        void OnDisable() { _hot = false; _amount = 0f; }

        void Update()
        {
            _amount = Mathf.MoveTowards(_amount, _hot ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            transform.localScale = Vector3.one * (1f + 0.03f * _amount);
            transform.localRotation = Quaternion.Euler(0f, 0f, _amount * Mathf.Sin(Time.unscaledTime * 5f) * 0.6f);
        }
    }

    public class KeepSelectedVisible : MonoBehaviour
    {
        ScrollRect _scroll;
        GameObject _last;

        void Awake() => _scroll = GetComponent<ScrollRect>();

        void LateUpdate()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == _last) return;
            _last = selected;
            if (selected == null || !selected.transform.IsChildOf(_scroll.content)) return;
            float hidden = _scroll.content.rect.height - ((RectTransform)transform).rect.height;
            if (hidden <= 0f) return;
            float y = -_scroll.content.InverseTransformPoint(selected.transform.position).y;
            _scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01((y - ((RectTransform)transform).rect.height * 0.5f) / hidden);
        }
    }
}
