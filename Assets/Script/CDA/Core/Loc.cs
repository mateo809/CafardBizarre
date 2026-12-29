using Cafard.Rules;

namespace Cafard
{
    /// <summary>Raccourci vers les textes du jeu dans la langue du joueur.</summary>
    public static class Loc
    {
        public static string T(string key) => Strings.Get(key, GameSettings.French);

        public static string T(string key, params object[] args)
        {
            try { return string.Format(T(key), args); }
            catch (System.FormatException) { return T(key); }
        }
    }
}
