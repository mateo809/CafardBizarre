using UnityEngine;

namespace Cafard
{
    /// <summary>
    /// Emplacements relevés sur le NavMesh de MainMap (x, z au sol). Si les murs du bureau bougent,
    /// il faut les revoir : un point tombé dans un mur est ramené au sol marchable le plus proche.
    /// </summary>
    public static class MapData
    {
        /// <summary>Conduits reliés deux par deux. Le quatrième donne dans le bureau du patron, fermé aux humains.</summary>
        public static readonly Vector2[] Vents =
        {
            new Vector2(7.5f, -8.6f), new Vector2(-12f, -57.3f), new Vector2(-18.5f, -5.4f), new Vector2(-19f, -44f),
            new Vector2(20.6f, 2.7f), new Vector2(18.3f, -39f), new Vector2(-17.9f, -17f), new Vector2(16.9f, -58f)
        };

        public static readonly Vector2[] Hideouts =
        {
            new Vector2(-8.2f, -4f), new Vector2(7f, -2f), new Vector2(15f, -10.1f), new Vector2(-17.8f, 9.5f), new Vector2(19.3f, 7f), new Vector2(-17.3f, -15.4f),
            new Vector2(-20.8f, -25f), new Vector2(-6.4f, -26f), new Vector2(-25f, -31f), new Vector2(-16f, -45.8f), new Vector2(-13.7f, -48.9f), new Vector2(5f, -48.8f),
            new Vector2(16f, -49f), new Vector2(17f, -41.7f), new Vector2(-9f, -33f)
        };

        /// <summary>Appareils qui sonnent ou grondent pour détourner les humains.</summary>
        public static readonly Vector2[] Distractions =
        {
            new Vector2(0.1f, 7.2f), new Vector2(-12f, -20f), new Vector2(-5f, -32.4f), new Vector2(12f, -41.2f), new Vector2(-13.3f, -56f), new Vector2(-25.2f, -38.7f)
        };

        public static readonly Vector2[] Switches =
        {
            new Vector2(-9.8f, -8.7f), new Vector2(-14.2f, -27.3f), new Vector2(17f, -58f)
        };

        /// <summary>x, z, et profondeur : distance de marche depuis l'entrée, de 0 à 1.</summary>
        public static readonly Vector3[] Loot =
        {
            new Vector3(0.4f, 7f, 0f), new Vector3(0.5f, 2.9f, 0f), new Vector3(-3f, 7.3f, 0.1f), new Vector3(3.9f, 7.3f, 0.1f), new Vector3(-2.6f, 2f, 0.1f),
            new Vector3(3f, 10.3f, 0.1f), new Vector3(5.3f, 1.3f, 0.1f), new Vector3(-7.9f, 4.1f, 0.1f), new Vector3(-3.6f, 10.8f, 0.1f), new Vector3(8.4f, 6.3f, 0.1f),
            new Vector3(-5.8f, -0.5f, 0.1f), new Vector3(-6.7f, 10f, 0.1f), new Vector3(8.7f, 0.8f, 0.1f), new Vector3(-9.1f, 0.5f, 0.1f), new Vector3(12.6f, 6.1f, 0.1f),
            new Vector3(-12.1f, 2.5f, 0.1f), new Vector3(12.1f, 1.8f, 0.1f), new Vector3(-3.5f, -3.6f, 0.1f), new Vector3(-8.2f, -3.9f, 0.1f), new Vector3(15.4f, 2.2f, 0.2f),
            new Vector3(15.4f, 7.7f, 0.2f), new Vector3(-16.8f, 5.7f, 0.2f), new Vector3(-16f, 2.3f, 0.2f), new Vector3(-3.4f, -7.6f, 0.2f), new Vector3(0.7f, -3.4f, 0.2f),
            new Vector3(-9.3f, -7.6f, 0.2f), new Vector3(-7f, -10.1f, 0.2f), new Vector3(0.5f, -7.4f, 0.2f), new Vector3(20.5f, 2.8f, 0.2f), new Vector3(5f, -4f, 0.2f),
            new Vector3(-17.4f, 9.9f, 0.2f), new Vector3(-13.2f, 9.7f, 0.2f), new Vector3(19.6f, 5.9f, 0.2f), new Vector3(-11.3f, -10f, 0.2f), new Vector3(-9.5f, -12.6f, 0.2f),
            new Vector3(3.6f, -8.6f, 0.2f), new Vector3(9f, -4.3f, 0.3f), new Vector3(19.8f, 9.2f, 0.3f), new Vector3(-15f, -11.4f, 0.3f), new Vector3(-9.9f, -17.3f, 0.3f),
            new Vector3(8.6f, -8.8f, 0.3f), new Vector3(-13.8f, -14.3f, 0.3f), new Vector3(-6.7f, -15.7f, 0.3f), new Vector3(-19.8f, -8.7f, 0.3f), new Vector3(-16.7f, -5.8f, 0.3f),
            new Vector3(12.3f, -5.8f, 0.3f), new Vector3(12.4f, -8.9f, 0.3f), new Vector3(-16.9f, -14.8f, 0.3f), new Vector3(-12.3f, -19.9f, 0.3f), new Vector3(-16.6f, -2.1f, 0.3f),
            new Vector3(15.9f, -8.4f, 0.4f), new Vector3(-16.7f, -18.7f, 0.4f), new Vector3(16.2f, -4.7f, 0.4f), new Vector3(13.7f, -2.5f, 0.4f), new Vector3(-11f, -24.6f, 0.4f),
            new Vector3(-15f, -23.2f, 0.4f), new Vector3(16.9f, -11.6f, 0.4f), new Vector3(-12.2f, -29.1f, 0.4f), new Vector3(-14.6f, -27.1f, 0.4f), new Vector3(-6.3f, -24.2f, 0.4f),
            new Vector3(-9.6f, -27.4f, 0.4f), new Vector3(-18.4f, -24.1f, 0.4f), new Vector3(-13.5f, -32f, 0.5f), new Vector3(-6.5f, -27.7f, 0.5f), new Vector3(-21.3f, -25.7f, 0.5f),
            new Vector3(-9.4f, -33.1f, 0.5f), new Vector3(-17.3f, -33.6f, 0.5f), new Vector3(-16.8f, -29.3f, 0.5f), new Vector3(-3.8f, -32.4f, 0.5f), new Vector3(-20.7f, -31.9f, 0.5f),
            new Vector3(-15.3f, -41.1f, 0.6f), new Vector3(-0.6f, -32.8f, 0.6f), new Vector3(-20.2f, -35.8f, 0.6f), new Vector3(-17.9f, -39.1f, 0.6f), new Vector3(-23.7f, -35.4f, 0.6f),
            new Vector3(-14.2f, -46.2f, 0.6f), new Vector3(-8.1f, -44f, 0.6f), new Vector3(-21.6f, -38.7f, 0.6f), new Vector3(4.6f, -32.8f, 0.6f), new Vector3(-2.9f, -40.1f, 0.6f),
            new Vector3(-5.2f, -42.7f, 0.6f), new Vector3(-0.8f, -37.5f, 0.6f), new Vector3(-8.8f, -48.2f, 0.6f), new Vector3(-14f, -49.5f, 0.6f), new Vector3(-25.9f, -38.5f, 0.6f),
            new Vector3(-12.3f, -52.3f, 0.6f), new Vector3(-24.9f, -30.4f, 0.6f), new Vector3(2.4f, -38.9f, 0.6f), new Vector3(7.1f, -35.6f, 0.7f), new Vector3(-14f, -55.5f, 0.7f),
            new Vector3(-7.4f, -52.2f, 0.7f), new Vector3(-10.8f, -56.9f, 0.7f), new Vector3(4.3f, -41.4f, 0.7f), new Vector3(10.3f, -37.2f, 0.7f), new Vector3(7.4f, -41.1f, 0.7f),
            new Vector3(11.1f, -34.2f, 0.7f), new Vector3(-7.7f, -57.9f, 0.7f), new Vector3(14.9f, -37f, 0.7f), new Vector3(-4.6f, -57.2f, 0.8f), new Vector3(10.1f, -42.7f, 0.8f),
            new Vector3(12.9f, -40.9f, 0.8f), new Vector3(18f, -36.4f, 0.8f), new Vector3(-2.2f, -53.1f, 0.8f), new Vector3(16.1f, -41f, 0.8f), new Vector3(-1.7f, -58.3f, 0.8f),
            new Vector3(2.6f, -54.6f, 0.8f), new Vector3(17.8f, -33.2f, 0.8f), new Vector3(0.8f, -51.5f, 0.8f), new Vector3(1.3f, -57.5f, 0.8f), new Vector3(5.8f, -58.2f, 0.8f),
            new Vector3(5.5f, -51.4f, 0.8f), new Vector3(3.2f, -48.8f, 0.8f), new Vector3(9.3f, -59f, 0.9f), new Vector3(9.9f, -53.9f, 0.9f), new Vector3(16.8f, -56.2f, 0.9f),
            new Vector3(10.4f, -50.1f, 0.9f), new Vector3(14.7f, -59.3f, 0.9f), new Vector3(13.4f, -49f, 0.9f), new Vector3(17.2f, -52.5f, 1f), new Vector3(17.9f, -49.2f, 1f),
            new Vector3(-20f, -42f, 1f), new Vector3(-26f, -46f, 1f), new Vector3(-20f, -46.5f, 1f), new Vector3(-23f, -46f, 1f)
        };

        public static readonly Vector2[] Traps =
        {
            new Vector2(3.1f, 4.5f), new Vector2(-3.6f, 7.9f), new Vector2(-8.2f, 3.3f), new Vector2(11.8f, 5.8f), new Vector2(-6.5f, -4.1f), new Vector2(-15.1f, 3.5f),
            new Vector2(0.8f, -4.5f), new Vector2(18.8f, 1.8f), new Vector2(-13.3f, 10.9f), new Vector2(6.9f, -7.3f), new Vector2(20.6f, 8.5f), new Vector2(-10.9f, -15.1f),
            new Vector2(-17.6f, -8.6f), new Vector2(14.2f, -8.4f), new Vector2(-17.4f, -16f), new Vector2(-14.1f, -22.2f), new Vector2(-8.1f, -26.2f), new Vector2(-10.9f, -32.2f),
            new Vector2(-20.3f, -24.6f), new Vector2(-15.6f, -36.9f), new Vector2(-3f, -32.6f), new Vector2(-14f, -44.3f), new Vector2(-7f, -42.2f), new Vector2(-24.9f, -35.4f),
            new Vector2(-9.5f, -50.3f), new Vector2(6.8f, -33.8f), new Vector2(3f, -39.1f), new Vector2(-12.5f, -56.2f), new Vector2(-5.7f, -57.2f), new Vector2(10f, -41.7f),
            new Vector2(15.8f, -38.2f), new Vector2(0.6f, -52.6f), new Vector2(4.8f, -58f), new Vector2(10.4f, -54.5f), new Vector2(16.2f, -57.6f), new Vector2(16.9f, -51.1f)
        };
    }
}
