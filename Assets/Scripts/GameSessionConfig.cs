namespace Projet.Common
{
    public enum GameType
    {
        Puissance3,
        Marelle3Pions
    }

    public enum GameMode
    {
        PlayerVsPlayer,
        PlayerVsBot
    }

    /// <summary>
    /// Stocke la configuration choisie dans le menu principal (jeu, mode et camp du bot).
    /// Conservée même lors d'un changement de scène.
    /// </summary>
    public static class GameSessionConfig
    {
        public static GameType SelectedGame = GameType.Puissance3;
        public static GameMode SelectedMode = GameMode.PlayerVsPlayer;

        // Par défaut : Joueur 1 = Humain, Joueur 2 = Bot
        public static int BotPlayerIndex = 2;

        public static bool IsBotTurn(int currentPlayer)
        {
            return SelectedMode == GameMode.PlayerVsBot && currentPlayer == BotPlayerIndex;
        }

        public static string GetModeLabel()
        {
            if (SelectedMode == GameMode.PlayerVsPlayer)
                return "Joueur vs Joueur";

            return BotPlayerIndex == 2
                ? "Joueur (J1) vs Bot (J2)"
                : "Bot (J1) vs Joueur (J2)";
        }
    }
}
