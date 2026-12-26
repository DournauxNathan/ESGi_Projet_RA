using System.Collections.Generic;
using UnityEngine;

namespace Projet.Puissance3
{
    /// <summary>
    /// Interface commune pour un agent Puissance 3.
    /// Permettra de remplacer facilement le bot aléatoire par l'IA entraînée en Rust (rl_ffi).
    /// </summary>
    public interface IPuissance3Bot
    {
        int ChooseColumn(Puissance3Game game);
    }

    /// <summary>
    /// Bot temporaire (aléatoire parmi les colonnes légales) pour tester le mode Joueur vs Bot en AR.
    /// </summary>
    public class RandomPuissance3Bot : IPuissance3Bot
    {
        private readonly List<int> _legalColumns = new List<int>(Puissance3Game.Columns);

        public int ChooseColumn(Puissance3Game game)
        {
            _legalColumns.Clear();
            for (int c = 0; c < Puissance3Game.Columns; c++)
            {
                if (game.CanPlayColumn(c))
                {
                    _legalColumns.Add(c);
                }
            }

            if (_legalColumns.Count == 0)
                return -1;

            return _legalColumns[Random.Range(0, _legalColumns.Count)];
        }
    }
}
