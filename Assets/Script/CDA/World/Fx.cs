using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Cafard
{
    /// <summary>
    /// Petits effets dessinés (bouffées, ondes, textes flottants) faits de sprites :
    /// aucun shader particulier n'est requis dans le build.
    /// </summary>
    public class Fx : MonoBehaviour
    {
        class Bit
        {
            public Transform transform;
            public SpriteRenderer sprite;
            public TextMeshPro text;
            public Vector3 velocity;
            public Color color;
            public float age, life, startSize, endSize, gravity;
            public bool flat;
        }

        static Fx _runner;
        static Sprite _dot, _ring;
        readonly List<Bit> _bits = new List<Bit>();

        static Fx Runner
        {
            get
            {
                if (_runner == null) _runner = new GameObject("Effets").AddComponent<Fx>();
                return _runner;
            }
        }

        public static Sprite Dot => _dot != null ? _dot : _dot = Disc(0f);
        public static Sprite RingSprite => _ring != null ? _ring : _ring = Disc(0.78f);

        static Sprite Disc(float hole)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f;
                    float a = Mathf.Clamp01((1f - r) * 12f);
                    if (hole > 0f) a *= Mathf.Clamp01((r - hole) * 12f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        public static GameObject AttachGlow(Transform parent, Color color, float range, float intensity)
        {
            var go = new GameObject("Lueur");
            go.transform.SetParent(parent, false);
            var glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = color;
            glow.range = range;
            glow.intensity = intensity;
            glow.shadows = LightShadows.None;
            return go;
        }

        public static void Puff(Vector3 position, Color color, int count = 8, float size = 0.18f, float speed = 1.4f)
        {
            for (int i = 0; i < count; i++)
            {
                Bit bit = Runner.SpriteBit(Dot, position, color, Random.Range(0.35f, 0.7f), size * Random.Range(0.6f, 1.2f), 0f);
                bit.velocity = (Random.insideUnitSphere + Vector3.up * 0.7f) * speed;
                bit.gravity = -0.6f;
            }
        }

        /// <summary>Onde plate au sol : bruit, sprint, bombe puante.</summary>
        public static void Ring(Vector3 position, Color color, float radius, float life = 0.55f)
        {
            Bit bit = Runner.SpriteBit(RingSprite, position + Vector3.up * 0.06f, color, life, 0.1f, radius * 2f);
            bit.flat = true;
            bit.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        public static void Popup(Vector3 position, string message, Color color, float size = 2.4f)
        {
            var go = new GameObject("Texte flottant");
            go.transform.SetParent(Runner.transform, false);
            go.transform.position = position;
            var text = go.AddComponent<TextMeshPro>();
            text.font = UI.Kit.FontFor(ref message);
            text.text = message;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            Runner._bits.Add(new Bit
            {
                transform = go.transform, text = text, color = color, life = 1.4f,
                startSize = 1f, endSize = 1.15f, velocity = Vector3.up * 0.7f
            });
        }

        Bit SpriteBit(Sprite sprite, Vector3 position, Color color, float life, float start, float end)
        {
            var go = new GameObject("Bouffée");
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            var bit = new Bit { transform = go.transform, sprite = renderer, color = color, life = life, startSize = start, endSize = end };
            _bits.Add(bit);
            return bit;
        }

        void LateUpdate()
        {
            Camera view = Camera.main;
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                Bit bit = _bits[i];
                bit.age += Time.deltaTime;
                float t = bit.age / bit.life;
                if (t >= 1f || bit.transform == null)
                {
                    if (bit.transform != null) Destroy(bit.transform.gameObject);
                    _bits.RemoveAt(i);
                    continue;
                }

                bit.velocity += Vector3.down * bit.gravity * Time.deltaTime;
                bit.transform.position += bit.velocity * Time.deltaTime;
                bit.transform.localScale = Vector3.one * Mathf.Lerp(bit.startSize, bit.endSize, 1f - (1f - t) * (1f - t));
                if (!bit.flat && view != null) bit.transform.rotation = view.transform.rotation;

                Color color = bit.color;
                color.a *= 1f - t * t;
                if (bit.sprite != null) bit.sprite.color = color;
                if (bit.text != null) bit.text.color = color;
            }
        }

        void OnDestroy()
        {
            if (_runner == this) _runner = null;
        }
    }
}
