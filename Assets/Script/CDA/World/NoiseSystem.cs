using OfficeAI;
using UnityEngine;

namespace Cafard
{
    /// <summary>Le bruit attire les humains. Seul le serveur l'évalue, les appels des clients sont sans effet.</summary>
    public static class NoiseSystem
    {
        public static void Emit(Vector3 position, float radius)
        {
            GlobalEconomyManager director = GlobalEconomyManager._instance;
            if (director == null || !director.isServer || !director.NightRunning || radius <= 0f) return;

            foreach (OfficerNPC human in OfficerNPC.All)
                if (human != null && Vector3.Distance(human.transform.position, position) <= radius)
                    human.HearNoise(position);
        }
    }
}
