using OfficeAI;
using TMPro;
using UnityEngine;

namespace Cafard
{
    /// <summary>Icône au-dessus d'un humain : ? il doute, ! il vous a vu, ~ il suffoque.</summary>
    public class HumanBark : MonoBehaviour
    {
        OfficerNPC _human;
        TextMeshPro _text;
        HumanMood _shown = HumanMood.Calm;
        float _pop;

        public static void Attach(OfficerNPC human)
        {
            var go = new GameObject("Humeur");
            var bark = go.AddComponent<HumanBark>();
            bark._human = human;
            bark._text = go.AddComponent<TextMeshPro>();
            bark._text.font = CafardArt.Instance.handFont;
            bark._text.fontSize = 11f;
            bark._text.alignment = TextAlignmentOptions.Center;
            bark._text.text = "";
        }

        void LateUpdate()
        {
            if (_human == null)
            {
                Destroy(gameObject);
                return;
            }

            if (_human.Mood != _shown)
            {
                _shown = _human.Mood;
                _pop = 1f;
                _text.text = _shown switch
                {
                    HumanMood.Curious => "?",
                    HumanMood.Alarmed => "!",
                    HumanMood.Stunned => "~",
                    _ => ""
                };
                _text.color = _shown switch
                {
                    HumanMood.Alarmed => Ink.Red,
                    HumanMood.Stunned => Ink.Green,
                    _ => Ink.Gold
                };
            }

            _pop = Mathf.MoveTowards(_pop, 0f, Time.deltaTime * 4f);
            Camera view = Camera.main;
            if (view == null) return;
            // Hauteur prise sur le NavMeshAgent mis à l'échelle : valable pour toutes les tailles de personnages.
            transform.position = _human.transform.position + Vector3.up * (_human.HeadHeight + 0.35f);
            transform.rotation = view.transform.rotation;
            transform.localScale = Vector3.one * (1f + _pop * 0.8f + (_shown == HumanMood.Alarmed ? Mathf.Sin(Time.time * 14f) * 0.08f : 0f));
        }
    }
}
