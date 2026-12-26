using UnityEngine;
using UnityEngine.SceneManagement;
using Vuforia;
using Projet.Common;

namespace Projet.Puissance3
{
    /// <summary>
    /// Orchestre le prototype AR Puissance 3 :
    /// - Détecte la colonne survolée par la boîte Vuforia (MarsBox) au-dessus du plateau (Astronaut)
    /// - Déclenche le "versement" d'un jeton lorsque la boîte est inclinée au-delà d'un angle seuil
    /// - Affiche une interface OnGUI légère pour le diagnostic webcam et le test manuel des colonnes
    /// </summary>
    public class Puissance3ARController : MonoBehaviour
    {
        [Header("Références de la scène AR")]
        [Tooltip("Objet contenant Puissance3BoardView (enfant de l'ImageTarget Astronaut)")]
        public Puissance3BoardView boardView;

        [Tooltip("Transform de la boîte Vuforia (MultiTarget MarsBox) ou d'un enfant 'PourPoint'")]
        public Transform marsBoxTransform;

        [Header("Suivi Vuforia (auto-détecté si laissé vide)")]
        public ObserverBehaviour boardObserver;
        public ObserverBehaviour marsBoxObserver;
        [Tooltip("Décocher uniquement pour tester en déplaçant les objets à la main dans la vue Scene")]
        public bool requireVuforiaTracking = true;

        [Header("Paramètres du geste 'Verser' (inclinaison relative)")]
        [Tooltip("Angle d'inclinaison (en degrés) à faire par rapport à votre position de prise en main pour verser")]
        [Range(15f, 80f)]
        public float tiltAngleToPour = 40f;

        [Tooltip("Angle relatif sous lequel revenir pour réarmer le jeton suivant")]
        [Range(5f, 40f)]
        public float tiltAngleToReset = 20f;

        [Tooltip("Durée minimale de maintien de l'inclinaison (évite les faux positifs webcam)")]
        public float pourHoldDuration = 0.25f;

        [Tooltip("Réarme et recalibre la position neutre si la boîte quitte le plateau pendant cette durée")]
        public float leaveBoardRearmDuration = 0.35f;

        [Tooltip("Distance maximale en profondeur (axe Z local du plateau, en mètres) pour cibler une colonne")]
        public float maxDepthDistance = 0.15f;

        [Tooltip("Délai de sécurité après un Reset avant d'autoriser un nouveau versement")]
        public float resetCooldown = 1.0f;

        [Header("Bot & Menu")]
        [Tooltip("Délai de réflexion simulé du bot (en secondes) avant de lâcher son jeton")]
        public float botThinkDelay = 0.7f;

        [Tooltip("Optionnel : nom de la scène du menu principal si vous utilisez plusieurs scènes")]
        public string mainMenuSceneName = "";

        [Header("Affichage")]
        public bool showDebugGUI = true;

        private readonly Puissance3Game _game = new Puissance3Game();
        private IPuissance3Bot _bot = new RandomPuissance3Bot();
        private MainMenuUI _mainMenu;

        private bool _isGameActive = true;
        private bool _canPour = true;
        private bool _hasNeutralPose = false;
        private Quaternion _neutralLocalRotation = Quaternion.identity;
        private float _pourTimer = 0f;
        private float _leaveBoardTimer = 0f;
        private float _resetCooldownTimer = 0f;
        private float _botTimer = 0f;
        private int _hoveredColumn = -1;
        private float _currentTiltAngle = 0f;
        private bool _isBoardTracked = false;
        private bool _isBoxTracked = false;

        private void Start()
        {
            _mainMenu = FindFirstObjectByType<MainMenuUI>();

            if (boardObserver == null && boardView != null)
            {
                boardObserver = boardView.GetComponentInParent<ObserverBehaviour>();
            }

            if (marsBoxObserver == null && marsBoxTransform != null)
            {
                marsBoxObserver = marsBoxTransform.GetComponentInParent<ObserverBehaviour>();
            }
        }

        public void SetGameActive(bool active)
        {
            _isGameActive = active;
            if (!active && boardView != null)
            {
                boardView.HidePreview();
            }
        }

        /// <summary>
        /// Permettra de brancher l'IA RL entraînée (ex. wrapper Rust rl_ffi) sans modifier ce contrôleur.
        /// </summary>
        public void SetBot(IPuissance3Bot customBot)
        {
            _bot = customBot ?? new RandomPuissance3Bot();
        }

        private void Update()
        {
            if (!_isGameActive || boardView == null)
                return;

            _isBoardTracked = IsObserverTracked(boardObserver);
            _isBoxTracked = IsObserverTracked(marsBoxObserver);

            if (_resetCooldownTimer > 0f)
            {
                _resetCooldownTimer -= Time.deltaTime;
                boardView.HidePreview();
                _hoveredColumn = -1;
                _pourTimer = 0f;
                return;
            }

            if (_game.IsGameOver)
            {
                boardView.HidePreview();
                _hoveredColumn = -1;
                _botTimer = 0f;
                return;
            }

            // Gestion du tour du Bot (future IA RL)
            if (GameSessionConfig.IsBotTurn(_game.CurrentPlayer))
            {
                boardView.HidePreview();
                _hoveredColumn = -1;
                _pourTimer = 0f;

                _botTimer += Time.deltaTime;
                if (_botTimer >= botThinkDelay)
                {
                    _botTimer = 0f;
                    int botCol = _bot != null ? _bot.ChooseColumn(_game) : -1;
                    if (botCol >= 0)
                    {
                        TryPlayColumn(botCol);
                    }
                }
                return;
            }

            _botTimer = 0f;

            if (marsBoxTransform == null || (requireVuforiaTracking && (!_isBoardTracked || !_isBoxTracked)))
            {
                boardView.HidePreview();
                _hoveredColumn = -1;
                _pourTimer = 0f;
                _currentTiltAngle = 0f;

                // Si la boîte sort du champ de la caméra, on réarme et on recalibrera la position neutre au retour
                _leaveBoardTimer += Time.deltaTime;
                if (_leaveBoardTimer >= leaveBoardRearmDuration)
                {
                    _canPour = true;
                    _hasNeutralPose = false;
                    _leaveBoardTimer = 0f;
                }
                return;
            }

            // 1. Détermine la colonne visée
            _hoveredColumn = boardView.GetColumnFromWorldPosition(
                marsBoxTransform.position,
                maxDepthDistance,
                out _
            );

            bool validColumn = _hoveredColumn >= 0 && _game.CanPlayColumn(_hoveredColumn);

            if (!validColumn)
            {
                boardView.HidePreview();
                _pourTimer = 0f;
                _currentTiltAngle = 0f;

                // Si la boîte s'éloigne du plateau, on réarme et on recalibrera la position neutre à son retour
                _leaveBoardTimer += Time.deltaTime;
                if (_leaveBoardTimer >= leaveBoardRearmDuration)
                {
                    _canPour = true;
                    _hasNeutralPose = false;
                    _leaveBoardTimer = 0f;
                }
                return;
            }

            _leaveBoardTimer = 0f;
            boardView.ShowPreview(_hoveredColumn, _game.CurrentPlayer);

            // 2. Orientation de la boîte dans le repère du plateau
            Quaternion currentLocalRot = Quaternion.Inverse(boardView.transform.rotation) * marsBoxTransform.rotation;

            // La toute première orientation en arrivant au-dessus du plateau devient la position neutre (0°)
            if (!_hasNeutralPose)
            {
                _neutralLocalRotation = currentLocalRot;
                _hasNeutralPose = true;
                _currentTiltAngle = 0f;
                return;
            }

            // Angle d'inclinaison RELATIF par rapport à votre prise en main initiale
            _currentTiltAngle = Quaternion.Angle(_neutralLocalRotation, currentLocalRot);

            // Réarmement une fois revenu proche de la position neutre
            if (!_canPour && _currentTiltAngle <= tiltAngleToReset)
            {
                _canPour = true;
            }

            // 3. Détecte le geste de versement (inclinaison franche maintenue)
            if (_canPour && _currentTiltAngle >= tiltAngleToPour)
            {
                _pourTimer += Time.deltaTime;
                if (_pourTimer >= pourHoldDuration)
                {
                    TryPlayColumn(_hoveredColumn);
                    _canPour = false;
                    _pourTimer = 0f;
                }
            }
            else
            {
                _pourTimer = 0f;
            }
        }

        public bool TryPlayColumn(int col)
        {
            if (_game.IsGameOver || boardView == null)
                return false;

            int playerWhoPlayed = _game.CurrentPlayer;
            if (_game.PlayColumn(col, out int landedRow))
            {
                boardView.SpawnToken(col, landedRow, playerWhoPlayed);
                return true;
            }

            return false;
        }

        public void ResetGame()
        {
            _game.Reset();
            // Empêche un versement immédiat et recalibre la position neutre au prochain survol
            _canPour = true;
            _hasNeutralPose = false;
            _pourTimer = 0f;
            _leaveBoardTimer = 0f;
            _resetCooldownTimer = resetCooldown;
            _botTimer = 0f;
            _hoveredColumn = -1;
            _currentTiltAngle = 0f;

            if (boardView != null)
            {
                boardView.ClearTokens();
            }
        }

        private void ReturnToMainMenu()
        {
            if (_mainMenu != null)
            {
                _mainMenu.OpenMenu();
            }
            else if (!string.IsNullOrWhiteSpace(mainMenuSceneName) && Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                SceneManager.LoadScene(mainMenuSceneName);
            }
        }

        private string GetPlayerName(int player)
        {
            string color = player == 1 ? "Rouge" : "Jaune";
            if (GameSessionConfig.IsBotTurn(player))
                return $"Bot J{player} ({color})";
            return $"Joueur {player} ({color})";
        }

        private bool IsObserverTracked(ObserverBehaviour observer)
        {
            if (observer == null)
                return !requireVuforiaTracking;

            Status status = observer.TargetStatus.Status;
            return status == Status.TRACKED || status == Status.EXTENDED_TRACKED;
        }

        private void OnGUI()
        {
            if (!_isGameActive || !showDebugGUI)
                return;

            GUILayout.BeginArea(new Rect(15f, 15f, 300f, 345f), "Puissance 3 (4×4) — AR", GUI.skin.window);

            GUILayout.Label($"Mode : {GameSessionConfig.GetModeLabel()}");

            // État de la partie
            if (_game.Winner != 0)
            {
                GUILayout.Label($"VICTOIRE : {GetPlayerName(_game.Winner)} !");
            }
            else if (_game.IsDraw)
            {
                GUILayout.Label("MATCH NUL (grille pleine)");
            }
            else if (GameSessionConfig.IsBotTurn(_game.CurrentPlayer))
            {
                GUILayout.Label($"Au trait : {GetPlayerName(_game.CurrentPlayer)} (réfléchit...)");
            }
            else
            {
                GUILayout.Label($"Au trait : {GetPlayerName(_game.CurrentPlayer)}");
            }

            GUILayout.Space(6);

            // Diagnostic Vuforia & Boîte
            GUILayout.Label($"Plateau (Astronaut) : {(_isBoardTracked ? "Détecté" : "Non détecté")}");
            GUILayout.Label($"Boîte (MarsBox) : {(_isBoxTracked ? "Détectée" : "Non détectée")}");
            GUILayout.Label($"Colonne visée : {(_hoveredColumn >= 0 ? $"Colonne {_hoveredColumn + 1}" : "Aucune")}");
            GUILayout.Label($"Inclinaison relative : {_currentTiltAngle:F0}° (seuil : {tiltAngleToPour:F0}°)");
            if (_canPour)
            {
                if (_pourTimer > 0f)
                {
                    int pct = Mathf.RoundToInt(Mathf.Clamp01(_pourTimer / Mathf.Max(0.01f, pourHoldDuration)) * 100f);
                    GUILayout.Label($"État : Versement... {pct}%");
                }
                else
                {
                    GUILayout.Label("État : Prêt — inclinez pour verser");
                }
            }
            else
            {
                GUILayout.Label($"État : Revenez au neutre (< {tiltAngleToReset:F0}°) ou éloignez");
            }

            GUILayout.Space(8);

            // Boutons de secours pour tester sans la boîte
            bool humanCanPlay = !_game.IsGameOver && !GameSessionConfig.IsBotTurn(_game.CurrentPlayer);
            GUILayout.Label("Test rapide (sans boîte) :");
            GUILayout.BeginHorizontal();
            for (int c = 0; c < Puissance3Game.Columns; c++)
            {
                GUI.enabled = humanCanPlay && _game.CanPlayColumn(c);
                if (GUILayout.Button($"Col {c + 1}"))
                {
                    TryPlayColumn(c);
                }
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Space(8);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Rejouer"))
            {
                ResetGame();
            }
            if (_mainMenu != null || !string.IsNullOrWhiteSpace(mainMenuSceneName))
            {
                if (GUILayout.Button("Menu Principal"))
                {
                    ReturnToMainMenu();
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }
    }
}
