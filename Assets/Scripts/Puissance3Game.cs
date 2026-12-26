namespace Projet.Puissance3
{
    /// <summary>
    /// Logique pure du jeu Puissance 3 (grille 4x4 avec gravité, alignement de 3).
    /// Indépendante de Vuforia et du rendu 3D pour faciliter le branchement RL ultérieur.
    /// </summary>
    public class Puissance3Game
    {
        public const int Columns = 4;
        public const int Rows = 4;
        public const int ConnectCount = 3;

        // 0 = vide, 1 = Joueur 1, 2 = Joueur 2
        private readonly int[,] _grid = new int[Columns, Rows];
        private int _movesPlayed;

        public int CurrentPlayer { get; private set; } = 1;
        public int Winner { get; private set; } = 0;
        public bool IsDraw { get; private set; } = false;
        public bool IsGameOver => Winner != 0 || IsDraw;

        public int GetCell(int col, int row)
        {
            if (col < 0 || col >= Columns || row < 0 || row >= Rows)
                return 0;
            return _grid[col, row];
        }

        public bool CanPlayColumn(int col)
        {
            if (IsGameOver || col < 0 || col >= Columns)
                return false;

            return _grid[col, Rows - 1] == 0;
        }

        /// <summary>
        /// Lâche un jeton dans la colonne demandée. Retourne true si le coup est légal
        /// et indique la ligne (0 = bas, 3 = haut) où le jeton s'est posé.
        /// </summary>
        public bool PlayColumn(int col, out int landedRow)
        {
            landedRow = -1;
            if (!CanPlayColumn(col))
                return false;

            for (int row = 0; row < Rows; row++)
            {
                if (_grid[col, row] == 0)
                {
                    _grid[col, row] = CurrentPlayer;
                    landedRow = row;
                    _movesPlayed++;
                    break;
                }
            }

            if (CheckWin(col, landedRow, CurrentPlayer))
            {
                Winner = CurrentPlayer;
            }
            else if (_movesPlayed >= Columns * Rows)
            {
                IsDraw = true;
            }
            else
            {
                CurrentPlayer = (CurrentPlayer == 1) ? 2 : 1;
            }

            return true;
        }

        public void Reset()
        {
            for (int c = 0; c < Columns; c++)
            {
                for (int r = 0; r < Rows; r++)
                {
                    _grid[c, r] = 0;
                }
            }

            _movesPlayed = 0;
            CurrentPlayer = 1;
            Winner = 0;
            IsDraw = false;
        }

        private bool CheckWin(int col, int row, int player)
        {
            return CountLine(col, row, 1, 0, player) >= ConnectCount  // Horizontal
                || CountLine(col, row, 0, 1, player) >= ConnectCount  // Vertical
                || CountLine(col, row, 1, 1, player) >= ConnectCount  // Diagonale /
                || CountLine(col, row, 1, -1, player) >= ConnectCount; // Diagonale \
        }

        private int CountLine(int startCol, int startRow, int dCol, int dRow, int player)
        {
            int count = 1;
            count += CountDirection(startCol, startRow, dCol, dRow, player);
            count += CountDirection(startCol, startRow, -dCol, -dRow, player);
            return count;
        }

        private int CountDirection(int startCol, int startRow, int dCol, int dRow, int player)
        {
            int count = 0;
            int c = startCol + dCol;
            int r = startRow + dRow;

            while (c >= 0 && c < Columns && r >= 0 && r < Rows && _grid[c, r] == player)
            {
                count++;
                c += dCol;
                r += dRow;
            }

            return count;
        }
    }
}
