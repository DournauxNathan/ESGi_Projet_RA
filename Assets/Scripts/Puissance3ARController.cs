using UnityEngine;
using UnityEngine.SceneManagement;
using Vuforia;
using Projet.Common;

namespace Projet.Puissance3
{
    /// <summary>
    /// Orchestre le jeu AR Puissance 3 :
    /// - Détecte la colonne survolée par la boîte Vuforia (MarsBox) au-dessus du plateau (Astronaut)
    /// - Déclenche le "versement" d'un jeton lorsque la boîte est inclinée (inclinaison relative)
    /// - Pilote la sonification spatialisée (SteamAudio via Puissance3AudioManager)
    /// - Affiche le OnGUI de debug en Éditeur, et un HUD stylisé façon jeu mobile sur le Build
    /// </summary>
    public class Puissance3ARController : MonoBehaviour
    {
        [Header("Références de la scène AR")]
        [Tooltip("Objet contenant Puissance3BoardView (enfant de l'ImageTarget Astronaut)")]
        public Puissance3BoardView boardView;

        [Tooltip("Transform de la boîte Vuforia (MultiTarget MarsBox) ou d'un enfant 'PourPoint'")]
        public Transform marsBoxTransform;

        [Tooltip("Gestionnaire audio spatialisé (auto-créé sur cet objet si laissé vide)")]
        public Puissance3AudioManager audioManager;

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

        [Tooltip("Nom de la scène du menu principal (ex. MainMenu)")]
        public string mainMenuSceneName = "MainMenu";

        [Header("Affichage")]
        public bool showDebugGUI = true;
        [Tooltip("Cocher dans l'Éditeur pour prévisualiser l'interface mobile du Build")]
        public bool previewBuildUIInEditor = false;
        [Tooltip("Ajustement manuel de la taille du HUD mobile (1 = auto)")]
        [Range(0.75f, 1.5f)]
        public float mobileUIScaleMultiplier = 1.0f;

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
        private int _lastHoveredColumn = -1;
        private float _currentTiltAngle = 0f;
        private bool _isBoardTracked = false;
        private bool _isBoxTracked = false;

        // Ressources de style pour le HUD mobile du Build
        private bool _hudStylesInitialized = false;
        private Texture2D _hudPanelTex;
        private Texture2D _bannerRedTex;
        private Texture2D _bannerGoldTex;
        private Texture2D _bannerBotTex;
        private Texture2D _bannerWinTex;
        private Texture2D _btnGreenTex;
        private Texture2D _btnGreenHoverTex;
        private Texture2D _btnSlateTex;
        private Texture2D _btnSlateHoverTex;
        private Texture2D _barBgTex;
        private Texture2D _barFillTex;

        private GUIStyle _hudPanelStyle;
        private GUIStyle _bannerRedStyle;
        private GUIStyle _bannerGoldStyle;
        private GUIStyle _bannerBotStyle;
        private GUIStyle _bannerWinStyle;
        private GUIStyle _hudTitleStyle;
        private GUIStyle _hudTitleShadowStyle;
        private GUIStyle _hudSubtitleStyle;
        private GUIStyle _hudStatusStyle;
        private GUIStyle _btnGreenStyle;
        private GUIStyle _btnSlateStyle;

        private void Start()
        {
            _mainMenu = FindFirstObjectByType<MainMenuUI>();

            if (audioManager == null)
            {
                audioManager = GetComponent<Puissance3AudioManager>();
                if (audioManager == null)
                {
                    audioManager = FindFirstObjectByType<Puissance3AudioManager>();
                }
                if (audioManager == null)
                {
                    audioManager = gameObject.AddComponent<Puissance3AudioManager>();
                }
            }

            if (boardObserver == null && boardView != null)
            {
                boardObserver = boardView.GetComponentInParent<ObserverBehaviour>();
            }

            if (marsBoxObserver == null && marsBoxTransform != null)
            {
                marsBoxObserver = marsBoxTransform.GetComponentInParent<ObserverBehaviour>();
            }
        }

        private void OnDestroy()
        {
            DestroyTex(ref _hudPanelTex);
            DestroyTex(ref _bannerRedTex);
            DestroyTex(ref _bannerGoldTex);
            DestroyTex(ref _bannerBotTex);
            DestroyTex(ref _bannerWinTex);
            DestroyTex(ref _btnGreenTex);
            DestroyTex(ref _btnGreenHoverTex);
            DestroyTex(ref _btnSlateTex);
            DestroyTex(ref _btnSlateHoverTex);
            DestroyTex(ref _barBgTex);
            DestroyTex(ref _barFillTex);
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
                _lastHoveredColumn = -1;
                _pourTimer = 0f;
                return;
            }

            if (_game.IsGameOver)
            {
                boardView.HidePreview();
                _hoveredColumn = -1;
                _lastHoveredColumn = -1;
                _botTimer = 0f;
                return;
            }

            // Gestion du tour du Bot (future IA RL)
            if (GameSessionConfig.IsBotTurn(_game.CurrentPlayer))
            {
                boardView.HidePreview();
                _hoveredColumn = -1;
                _lastHoveredColumn = -1;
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
                _lastHoveredColumn = -1;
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

            bool inColumnZone = _hoveredColumn >= 0;
            bool validColumn = inColumnZone && _game.CanPlayColumn(_hoveredColumn);

            if (!inColumnZone)
            {
                boardView.HidePreview();
                _lastHoveredColumn = -1;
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

            // Son discret spatialisé lorsqu'on change de colonne survolée
            if (_hoveredColumn != _lastHoveredColumn)
            {
                _lastHoveredColumn = _hoveredColumn;
                if (validColumn && audioManager != null)
                {
                    audioManager.PlayColumnHover(boardView.GetDropStartWorldPosition(_hoveredColumn));
                }
            }

            if (validColumn)
            {
                boardView.ShowPreview(_hoveredColumn, _game.CurrentPlayer);
            }
            else
            {
                boardView.HidePreview();
            }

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
                    if (validColumn)
                    {
                        TryPlayColumn(_hoveredColumn);
                    }
                    else if (audioManager != null)
                    {
                        audioManager.PlayColumnFullError(boardView.GetDropStartWorldPosition(_hoveredColumn));
                    }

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
                Vector3 dropPos = boardView.GetDropStartWorldPosition(col);
                Vector3 landPos = boardView.GetCellWorldPosition(col, landedRow);

                if (audioManager != null)
                {
                    audioManager.PlayTokenDrop(dropPos);
                }

                int winnerAfterMove = _game.Winner;
                bool isDrawAfterMove = _game.IsDraw;

                boardView.SpawnToken(col, landedRow, playerWhoPlayed, () =>
                {
                    if (audioManager == null) return;

                    audioManager.PlayTokenLand(landPos);

                    if (winnerAfterMove != 0)
                    {
                        audioManager.PlayVictory(boardView.transform.position);
                    }
                    else if (isDrawAfterMove)
                    {
                        audioManager.PlayDraw(boardView.transform.position);
                    }
                    else
                    {
                        audioManager.PlayTurnChange(landPos);
                    }
                });

                return true;
            }

            if (col >= 0 && col < Puissance3Game.Columns && audioManager != null)
            {
                audioManager.PlayColumnFullError(boardView.GetDropStartWorldPosition(col));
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
            _lastHoveredColumn = -1;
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
            if (!_isGameActive)
                return;

#if UNITY_EDITOR
            if (previewBuildUIInEditor)
            {
                DrawBuildMobileHUD();
                return;
            }

            if (showDebugGUI)
            {
                DrawEditorDebugGUI();
            }
#else
            DrawBuildMobileHUD();
#endif
        }

        // =====================================================================
        // 1. INTERFACE EDITOR ONLY (OnGUI classique de diagnostic)
        // =====================================================================
        private void DrawEditorDebugGUI()
        {
            GUILayout.BeginArea(new Rect(15f, 15f, 300f, 365f), "Puissance 3 (4×4) — Debug Éditeur", GUI.skin.window);

            GUILayout.Label($"Mode : {GameSessionConfig.GetModeLabel()}");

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

            GUILayout.Space(6);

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

            GUILayout.Space(6);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Rejouer"))
            {
                audioManager?.PlayUIClick();
                ResetGame();
            }
            if (audioManager != null)
            {
                if (GUILayout.Button(audioManager.isMuted ? "Son : OFF" : "Son : ON"))
                {
                    audioManager.ToggleMute();
                    audioManager.PlayUIClick();
                }
            }
            if (_mainMenu != null || !string.IsNullOrWhiteSpace(mainMenuSceneName))
            {
                if (GUILayout.Button("Menu"))
                {
                    audioManager?.PlayUIClick();
                    ReturnToMainMenu();
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        // =====================================================================
        // 2. INTERFACE BUILD (HUD stylisé façon jeu mobile, adaptatif haute DPI)
        // =====================================================================
        private void DrawBuildMobileHUD()
        {
            EnsureBuildHUDStyles();

            // Mise à l'échelle automatique selon la largeur/hauteur (smartphones haute densité)
            float scale = Mathf.Min(Screen.width / 420f, Screen.height / 540f) * mobileUIScaleMultiplier;
            scale = Mathf.Max(0.85f, scale);

            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            // Zone utile (Safe Area convertie en coordonnées virtuelles pour éviter encoches/barres)
            Rect sa = Screen.safeArea;
            Rect safe = new Rect(
                sa.x / scale,
                (Screen.height - (sa.y + sa.height)) / scale,
                sa.width / scale,
                sa.height / scale
            );

            // --- A. BANDEAU SUPÉRIEUR (État du tour + suivi AR) ---
            float topWidth = Mathf.Min(400f, safe.width - 18f);
            float topHeight = _pourTimer > 0f ? 106f : 86f;
            Rect topRect = new Rect(safe.x + (safe.width - topWidth) * 0.5f, safe.y + 10f, topWidth, topHeight);

            GUIStyle bannerStyle = _bannerRedStyle;
            string turnText;

            if (_game.Winner != 0)
            {
                bannerStyle = _bannerWinStyle;
                turnText = $"★  VICTOIRE : {GetPlayerName(_game.Winner).ToUpper()} !  ★";
            }
            else if (_game.IsDraw)
            {
                bannerStyle = _hudPanelStyle;
                turnText = "★  MATCH NUL !  ★";
            }
            else if (GameSessionConfig.IsBotTurn(_game.CurrentPlayer))
            {
                bannerStyle = _bannerBotStyle;
                turnText = $"◆  {GetPlayerName(_game.CurrentPlayer).ToUpper()} RÉFLÉCHIT...  ◆";
            }
            else
            {
                bannerStyle = _game.CurrentPlayer == 1 ? _bannerRedStyle : _bannerGoldStyle;
                turnText = $"●  TOUR DU {GetPlayerName(_game.CurrentPlayer).ToUpper()}  ●";
            }

            GUI.Box(topRect, GUIContent.none, bannerStyle);

            Rect topInner = new Rect(topRect.x + 12f, topRect.y + 8f, topRect.width - 24f, topRect.height - 16f);
            GUILayout.BeginArea(topInner);

            GUILayout.Label($"PUISSANCE 3  ·  {GameSessionConfig.GetModeLabel().ToUpper()}", _hudSubtitleStyle);
            GUILayout.Label(turnText, _hudStatusStyle);

            string arHint = GetBuildARHint();
            GUILayout.Label(arHint, _hudSubtitleStyle);

            // Barre de progression animée lorsqu'on penche la boîte pour verser
            if (_pourTimer > 0f && !_game.IsGameOver)
            {
                GUILayout.Space(4f);
                float progress = Mathf.Clamp01(_pourTimer / Mathf.Max(0.01f, pourHoldDuration));
                Rect barRect = GUILayoutUtility.GetRect(topInner.width, 12f);
                GUI.DrawTexture(barRect, _barBgTex, ScaleMode.StretchToFill);
                GUI.DrawTexture(new Rect(barRect.x + 2f, barRect.y + 2f, (barRect.width - 4f) * progress, barRect.height - 4f), _barFillTex, ScaleMode.StretchToFill);
            }

            GUILayout.EndArea();

            // --- B. POPUP CENTRALE DE FIN DE PARTIE (Victoire / Match nul) ---
            if (_game.IsGameOver)
            {
                DrawBuildGameOverPopup(safe);
            }

            // --- C. BARRE INFÉRIEURE (Actions rapides : Rejouer / Son / Menu) ---
            float bottomWidth = Mathf.Min(400f, safe.width - 18f);
            float bottomHeight = 52f;
            Rect bottomRect = new Rect(
                safe.x + (safe.width - bottomWidth) * 0.5f,
                safe.y + safe.height - bottomHeight - 10f,
                bottomWidth,
                bottomHeight
            );

            GUILayout.BeginArea(bottomRect);
            GUILayout.BeginHorizontal();

            if (GUILayout.Button("↺  REJOUER", _btnGreenStyle, GUILayout.Height(48f)))
            {
                audioManager?.PlayUIClick();
                ResetGame();
            }

            GUILayout.Space(8f);

            if (audioManager != null)
            {
                string soundLabel = audioManager.isMuted ? "🔇  MUET" : "🔊  SON";
                if (GUILayout.Button(soundLabel, _btnSlateStyle, GUILayout.Height(48f), GUILayout.Width(105f)))
                {
                    audioManager.ToggleMute();
                    audioManager.PlayUIClick();
                }

                GUILayout.Space(8f);
            }

            if (_mainMenu != null || !string.IsNullOrWhiteSpace(mainMenuSceneName))
            {
                if (GUILayout.Button("◀  MENU", _btnSlateStyle, GUILayout.Height(48f), GUILayout.Width(105f)))
                {
                    audioManager?.PlayUIClick();
                    ReturnToMainMenu();
                }
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            GUI.matrix = prevMatrix;
        }

        private string GetBuildARHint()
        {
            if (_game.IsGameOver)
                return "Partie terminée — Appuyez sur Rejouer pour une revanche !";

            if (GameSessionConfig.IsBotTurn(_game.CurrentPlayer))
                return "Le Bot choisit sa colonne...";

            if (requireVuforiaTracking && !_isBoardTracked)
                return "Pointez la caméra sur la carte Astronaut";

            if (requireVuforiaTracking && !_isBoxTracked)
                return "Plateau prêt ✓ · Approchez la boîte MarsBox";

            if (_hoveredColumn < 0)
                return "Survolez une colonne avec la boîte";

            if (!_game.CanPlayColumn(_hoveredColumn))
                return $"Colonne {_hoveredColumn + 1} pleine ! Choisissez-en une autre";

            if (!_canPour)
                return "Redressez ou éloignez la boîte pour le prochain coup";

            if (_pourTimer > 0f)
                return $"Colonne {_hoveredColumn + 1} · Versement en cours...";

            return $"Colonne {_hoveredColumn + 1} visée · Inclinez la boîte pour verser !";
        }

        private void DrawBuildGameOverPopup(Rect safe)
        {
            float w = Mathf.Min(380f, safe.width - 24f);
            float h = Mathf.Min(210f, safe.height - 40f);
            Rect cardRect = new Rect(
                safe.x + (safe.width - w) * 0.5f,
                safe.y + (safe.height - h) * 0.5f,
                w,
                h
            );

            GUI.Box(cardRect, GUIContent.none, _hudPanelStyle);

            Rect inner = new Rect(cardRect.x + 20f, cardRect.y + 18f, cardRect.width - 40f, cardRect.height - 36f);
            GUILayout.BeginArea(inner);

            string bigTitle = _game.Winner != 0 ? "★  VICTOIRE !  ★" : "MATCH NUL !";
            Rect titleRect = GUILayoutUtility.GetRect(inner.width, 38f);
            GUI.Label(new Rect(titleRect.x, titleRect.y + 2f, titleRect.width, titleRect.height), bigTitle, _hudTitleShadowStyle);
            GUI.Label(titleRect, bigTitle, _hudTitleStyle);

            string subMsg = _game.Winner != 0
                ? $"{GetPlayerName(_game.Winner)} remporte la manche en 3 alignés !"
                : "Les 16 cases sont remplies sans vainqueur.";
            GUILayout.Label(subMsg, _hudSubtitleStyle);

            GUILayout.FlexibleSpace();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("▶  REJOUER !", _btnGreenStyle, GUILayout.Height(46f)))
            {
                audioManager?.PlayUIClick();
                ResetGame();
            }

            if (_mainMenu != null || !string.IsNullOrWhiteSpace(mainMenuSceneName))
            {
                GUILayout.Space(10f);
                if (GUILayout.Button("◀  MENU", _btnSlateStyle, GUILayout.Height(46f), GUILayout.Width(120f)))
                {
                    audioManager?.PlayUIClick();
                    ReturnToMainMenu();
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void EnsureBuildHUDStyles()
        {
            if (_hudStylesInitialized)
                return;

            _hudPanelTex = CreateCardTexture(
                new Color(0.11f, 0.14f, 0.26f, 0.94f),
                new Color(0.32f, 0.42f, 0.70f, 1f),
                new Color(0.06f, 0.08f, 0.16f, 1f)
            );
            _bannerRedTex = CreateCardTexture(
                new Color(0.76f, 0.16f, 0.20f, 0.92f),
                new Color(1f, 0.56f, 0.58f, 1f),
                new Color(0.48f, 0.08f, 0.11f, 1f)
            );
            _bannerGoldTex = CreateCardTexture(
                new Color(0.84f, 0.58f, 0.08f, 0.94f),
                new Color(1f, 0.90f, 0.48f, 1f),
                new Color(0.56f, 0.36f, 0.03f, 1f)
            );
            _bannerBotTex = CreateCardTexture(
                new Color(0.48f, 0.22f, 0.78f, 0.94f),
                new Color(0.82f, 0.64f, 1f, 1f),
                new Color(0.28f, 0.10f, 0.50f, 1f)
            );
            _bannerWinTex = CreateCardTexture(
                new Color(0.16f, 0.68f, 0.34f, 0.95f),
                new Color(0.62f, 1f, 0.72f, 1f),
                new Color(0.08f, 0.42f, 0.18f, 1f)
            );
            _btnGreenTex = CreateCardTexture(
                new Color(0.18f, 0.78f, 0.36f, 1f),
                new Color(0.62f, 1f, 0.72f, 1f),
                new Color(0.08f, 0.50f, 0.20f, 1f)
            );
            _btnGreenHoverTex = CreateCardTexture(
                new Color(0.24f, 0.86f, 0.42f, 1f),
                new Color(0.75f, 1f, 0.82f, 1f),
                new Color(0.10f, 0.58f, 0.24f, 1f)
            );
            _btnSlateTex = CreateCardTexture(
                new Color(0.18f, 0.22f, 0.36f, 0.95f),
                new Color(0.42f, 0.50f, 0.72f, 1f),
                new Color(0.10f, 0.13f, 0.22f, 1f)
            );
            _btnSlateHoverTex = CreateCardTexture(
                new Color(0.26f, 0.32f, 0.50f, 0.98f),
                new Color(0.56f, 0.66f, 0.88f, 1f),
                new Color(0.14f, 0.18f, 0.30f, 1f)
            );
            _barBgTex = CreateSolidTexture(new Color(0.05f, 0.06f, 0.12f, 0.85f));
            _barFillTex = CreateSolidTexture(new Color(1f, 0.88f, 0.28f, 1f));

            _hudPanelStyle = new GUIStyle { normal = { background = _hudPanelTex }, border = new RectOffset(4, 4, 4, 6) };
            _bannerRedStyle = new GUIStyle { normal = { background = _bannerRedTex }, border = new RectOffset(4, 4, 4, 6) };
            _bannerGoldStyle = new GUIStyle { normal = { background = _bannerGoldTex }, border = new RectOffset(4, 4, 4, 6) };
            _bannerBotStyle = new GUIStyle { normal = { background = _bannerBotTex }, border = new RectOffset(4, 4, 4, 6) };
            _bannerWinStyle = new GUIStyle { normal = { background = _bannerWinTex }, border = new RectOffset(4, 4, 4, 6) };

            _hudTitleStyle = CreateStaticLabelStyle(new Color(1f, 0.88f, 0.28f, 1f), 24, FontStyle.Bold);
            _hudTitleShadowStyle = CreateStaticLabelStyle(new Color(0.03f, 0.04f, 0.10f, 0.9f), 24, FontStyle.Bold);
            _hudStatusStyle = CreateStaticLabelStyle(Color.white, 15, FontStyle.Bold);
            _hudSubtitleStyle = CreateStaticLabelStyle(new Color(0.92f, 0.95f, 1f, 0.95f), 11, FontStyle.Bold);
            _hudSubtitleStyle.wordWrap = true;

            _btnGreenStyle = CreateButtonStyle(_btnGreenTex, _btnGreenHoverTex, Color.white, 14);
            _btnSlateStyle = CreateButtonStyle(_btnSlateTex, _btnSlateHoverTex, Color.white, 13);

            _hudStylesInitialized = true;
        }

        private GUIStyle CreateStaticLabelStyle(Color textColor, int fontSize, FontStyle fontStyle)
        {
            return new GUIStyle
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize,
                fontStyle = fontStyle,
                normal = { textColor = textColor },
                hover = { textColor = textColor },
                active = { textColor = textColor },
                focused = { textColor = textColor }
            };
        }

        private GUIStyle CreateButtonStyle(Texture2D normalTex, Texture2D hoverTex, Color textColor, int fontSize)
        {
            return new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = fontSize,
                fontStyle = FontStyle.Bold,
                border = new RectOffset(4, 4, 4, 6),
                padding = new RectOffset(8, 8, 4, 6),
                normal = { background = normalTex, textColor = textColor },
                hover = { background = hoverTex, textColor = Color.white },
                active = { background = normalTex, textColor = Color.white }
            };
        }

        private Texture2D CreateSolidTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private Texture2D CreateCardTexture(Color fill, Color border, Color bottomLip)
        {
            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = fill;
                    if (y < 3)
                        c = bottomLip;
                    else if (x == 0 || x == size - 1 || y == size - 1)
                        c = border;
                    else if (y == size - 2)
                        c = Color.Lerp(fill, Color.white, 0.18f);

                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return tex;
        }

        private void DestroyTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }
    }
}
