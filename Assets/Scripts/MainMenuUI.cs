using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vuforia;
using Projet.Puissance3;

namespace Projet.Common
{
    /// <summary>
    /// Menu principal stylisé façon jeu mobile permettant de choisir :
    /// 1. Le jeu : Puissance 3 (4x4) ou Marelle à 3 pions (3x3)
    /// 2. Le mode : Duel 2 Joueurs ou Contre Bot (future IA RL)
    ///
    /// Fonctionne dans la scène actuelle (active l'ARCamera au lancement)
    /// ou en chargeant des scènes séparées si leurs noms sont renseignés.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Header("Mode scène unique (auto-détecté si laissé vide)")]
        public Puissance3ARController puissance3Controller;

        [Tooltip("Caméra AR (Vuforia) à activer uniquement lorsqu'une partie est lancée")]
        public GameObject arCamera;

        [Tooltip("Optionnel : caméra de fond pour le menu (désactivée quand la partie démarre)")]
        public GameObject menuCamera;

        [Header("Mode multi-scènes (optionnel : laisser vide pour rester dans la scène actuelle)")]
        public string puissance3SceneName = "";
        public string marelleSceneName = "";

        [Header("Affichage")]
        public bool showMenuOnStart = true;
        [Tooltip("Ajustement manuel de la taille de l'interface mobile (1 = auto)")]
        [Range(0.75f, 1.5f)]
        public float uiScaleMultiplier = 1.0f;

        [Header("Audio du menu (optionnels : synthétisés si laissés vides)")]
        [Range(0f, 1f)]
        public float uiVolume = 0.7f;
        public AudioClip selectClip;
        public AudioClip playClip;
        public AudioClip backClip;

        private AudioSource _uiAudioSource;
        private bool _isLoadingScene = false;
        private const int SampleRate = 44100;

        private bool _isMenuOpen = true;
        private bool _showMarellePlaceholder = false;

        private GameType _selectedGame = GameType.Puissance3;
        private GameMode _selectedMode = GameMode.PlayerVsPlayer;
        private int _selectedBotPlayer = 2;

        // Ressources de style créées dynamiquement (aucun asset externe requis)
        private bool _stylesInitialized = false;
        private Texture2D _bgGradientTex;
        private Texture2D _panelTex;
        private Texture2D _cardIdleTex;
        private Texture2D _cardHoverTex;
        private Texture2D _cardBlueSelectedTex;
        private Texture2D _cardPurpleSelectedTex;
        private Texture2D _cardOrangeSelectedTex;
        private Texture2D _playBtnTex;
        private Texture2D _playBtnHoverTex;
        private Texture2D _secondaryBtnTex;

        private GUIStyle _panelStyle;
        private GUIStyle _titleShadowStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _sectionHeaderStyle;
        private GUIStyle _cardIdleStyle;
        private GUIStyle _cardBlueStyle;
        private GUIStyle _cardPurpleStyle;
        private GUIStyle _cardOrangeStyle;
        private GUIStyle _playBtnStyle;
        private GUIStyle _secondaryBtnStyle;
        private GUIStyle _bodyCenteredStyle;

        private void Awake()
        {
            SetupMenuAudio();

            if (puissance3Controller == null)
            {
                puissance3Controller = FindFirstObjectByType<Puissance3ARController>(FindObjectsInactive.Include);
            }

            if (arCamera == null)
            {
                VuforiaBehaviour vuforiaCam = FindFirstObjectByType<VuforiaBehaviour>(FindObjectsInactive.Include);
                if (vuforiaCam != null)
                {
                    arCamera = vuforiaCam.gameObject;
                }
            }
        }

        private void SetupMenuAudio()
        {
            _uiAudioSource = GetComponent<AudioSource>();
            if (_uiAudioSource == null)
            {
                _uiAudioSource = gameObject.AddComponent<AudioSource>();
            }

            _uiAudioSource.playOnAwake = false;
            _uiAudioSource.loop = false;
            _uiAudioSource.spatialBlend = 0f;

            if (selectClip == null) selectClip = GenerateMenuTone("Menu_Select", 680f, 880f, 0.055f, 0.35f);
            if (playClip == null) playClip = GenerateMenuChime("Menu_Play", new[] { 587.33f, 880f }, 0.075f, 0.45f);
            if (backClip == null) backClip = GenerateMenuTone("Menu_Back", 520f, 360f, 0.065f, 0.35f);
        }

        private void PlaySound(AudioClip clip)
        {
            if (_uiAudioSource != null && clip != null)
            {
                _uiAudioSource.PlayOneShot(clip, uiVolume);
            }
        }

        private IEnumerator LoadSceneAfterSound(string sceneName)
        {
            _isLoadingScene = true;
            yield return new WaitForSeconds(0.14f);
            SceneManager.LoadScene(sceneName);
        }

        private void Start()
        {
            _selectedGame = GameSessionConfig.SelectedGame;
            _selectedMode = GameSessionConfig.SelectedMode;
            _selectedBotPlayer = GameSessionConfig.BotPlayerIndex;

            if (showMenuOnStart)
            {
                OpenMenu();
            }
            else
            {
                _isMenuOpen = false;
            }
        }

        private void OnDestroy()
        {
            DestroyTex(ref _bgGradientTex);
            DestroyTex(ref _panelTex);
            DestroyTex(ref _cardIdleTex);
            DestroyTex(ref _cardHoverTex);
            DestroyTex(ref _cardBlueSelectedTex);
            DestroyTex(ref _cardPurpleSelectedTex);
            DestroyTex(ref _cardOrangeSelectedTex);
            DestroyTex(ref _playBtnTex);
            DestroyTex(ref _playBtnHoverTex);
            DestroyTex(ref _secondaryBtnTex);
        }

        public void OpenMenu()
        {
            _isMenuOpen = true;
            _showMarellePlaceholder = false;

            SetCamerasForGame(false);

            if (puissance3Controller != null)
            {
                puissance3Controller.SetGameActive(false);
            }
        }

        private void SetCamerasForGame(bool inGame)
        {
            if (arCamera != null)
            {
                arCamera.SetActive(inGame);
            }

            if (menuCamera != null)
            {
                menuCamera.SetActive(!inGame);
            }
        }

        private void LaunchSelectedGame()
        {
            if (_isLoadingScene)
                return;

            PlaySound(playClip);

            GameSessionConfig.SelectedGame = _selectedGame;
            GameSessionConfig.SelectedMode = _selectedMode;
            GameSessionConfig.BotPlayerIndex = _selectedBotPlayer;

            if (_selectedGame == GameType.Puissance3)
            {
                if (!string.IsNullOrWhiteSpace(puissance3SceneName) && Application.CanStreamedLevelBeLoaded(puissance3SceneName))
                {
                    StartCoroutine(LoadSceneAfterSound(puissance3SceneName));
                    return;
                }

                _isMenuOpen = false;
                _showMarellePlaceholder = false;

                SetCamerasForGame(true);

                if (puissance3Controller != null)
                {
                    puissance3Controller.SetGameActive(true);
                    puissance3Controller.ResetGame();
                }
            }
            else // Marelle à 3 pions
            {
                if (!string.IsNullOrWhiteSpace(marelleSceneName) && Application.CanStreamedLevelBeLoaded(marelleSceneName))
                {
                    StartCoroutine(LoadSceneAfterSound(marelleSceneName));
                    return;
                }

                _isMenuOpen = false;
                _showMarellePlaceholder = true;

                if (puissance3Controller != null)
                {
                    puissance3Controller.SetGameActive(false);
                }
            }
        }

        private void OnGUI()
        {
            if (!_isMenuOpen && !_showMarellePlaceholder)
                return;

            EnsureStyles();

            // Fond dégradé plein écran (en pixels physiques)
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _bgGradientTex, ScaleMode.StretchToFill);

            // Mise à l'échelle automatique pour les écrans haute densité (smartphones)
            float scale = Mathf.Min(Screen.width / 420f, Screen.height / 540f) * uiScaleMultiplier;
            scale = Mathf.Max(0.85f, scale);

            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            // Zone utile (Safe Area convertie en coordonnées virtuelles)
            Rect safe = GetVirtualSafeArea(scale);

            if (_showMarellePlaceholder)
            {
                DrawMarellePlaceholder(safe);
            }
            else
            {
                DrawMainMenu(safe);
            }

            GUI.matrix = prevMatrix;
        }

        private Rect GetVirtualSafeArea(float scale)
        {
            Rect sa = Screen.safeArea;
            // OnGUI a son origine Y en haut de l'écran, alors que Screen.safeArea a Y en bas
            float top = (Screen.height - (sa.y + sa.height)) / scale;
            float left = sa.x / scale;
            float w = sa.width / scale;
            float h = sa.height / scale;
            return new Rect(left, top, w, h);
        }

        private void DrawMainMenu(Rect safe)
        {
            float width = Mathf.Min(400f, safe.width - 20f);
            float height = _selectedMode == GameMode.PlayerVsBot ? 500f : 435f;
            height = Mathf.Min(height, safe.height - 20f);

            Rect panelRect = new Rect(
                safe.x + (safe.width - width) * 0.5f,
                safe.y + (safe.height - height) * 0.5f,
                width,
                height
            );

            GUI.Box(panelRect, GUIContent.none, _panelStyle);

            Rect inner = new Rect(panelRect.x + 18f, panelRect.y + 16f, panelRect.width - 36f, panelRect.height - 32f);
            GUILayout.BeginArea(inner);

            // --- EN-TÊTE STYLE JEU MOBILE ---
            Rect titleRect = GUILayoutUtility.GetRect(inner.width, 40f);
            GUI.Label(new Rect(titleRect.x, titleRect.y + 3f, titleRect.width, titleRect.height), "AR BOARD ARENA", _titleShadowStyle);
            GUI.Label(titleRect, "AR BOARD ARENA", _titleStyle);

            GUILayout.Label("★  JEUX DE PLATEAU EN RÉALITÉ AUGMENTÉE  ★", _subtitleStyle);
            GUILayout.Space(14f);

            // --- SECTION 1 : CHOIX DU JEU ---
            GUILayout.Label("CHOISIS TON JEU", _sectionHeaderStyle);
            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(
                "● ● ●\n<b>PUISSANCE 3</b>\n<size=11>Grille 4×4 · Aligne 3 jetons</size>",
                _selectedGame == GameType.Puissance3 ? _cardBlueStyle : _cardIdleStyle,
                GUILayout.Height(78f)))
            {
                _selectedGame = GameType.Puissance3;
                PlaySound(selectClip);
            }

            GUILayout.Space(8f);

            if (GUILayout.Button(
                "◆ ─ ◆\n<b>MARELLE 3 PIONS</b>\n<size=11>Plateau 3×3 · Pose & déplace</size>",
                _selectedGame == GameType.Marelle3Pions ? _cardPurpleStyle : _cardIdleStyle,
                GUILayout.Height(78f)))
            {
                _selectedGame = GameType.Marelle3Pions;
                PlaySound(selectClip);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(14f);

            // --- SECTION 2 : MODE DE JEU ---
            GUILayout.Label("MODE DE PARTIE", _sectionHeaderStyle);
            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(
                "<b>DUEL 2 JOUEURS</b>\n<size=11>Humain vs Humain</size>",
                _selectedMode == GameMode.PlayerVsPlayer ? _cardOrangeStyle : _cardIdleStyle,
                GUILayout.Height(60f)))
            {
                _selectedMode = GameMode.PlayerVsPlayer;
                PlaySound(selectClip);
            }

            GUILayout.Space(8f);

            if (GUILayout.Button(
                "<b>DÉFI BOT (IA)</b>\n<size=11>Humain vs Future IA RL</size>",
                _selectedMode == GameMode.PlayerVsBot ? _cardOrangeStyle : _cardIdleStyle,
                GUILayout.Height(60f)))
            {
                _selectedMode = GameMode.PlayerVsBot;
                PlaySound(selectClip);
            }
            GUILayout.EndHorizontal();

            // --- OPTION QUI COMMENCE (EN MODE BOT) ---
            if (_selectedMode == GameMode.PlayerVsBot)
            {
                GUILayout.Space(10f);
                GUILayout.Label("ORDRE DE JEU", _sectionHeaderStyle);
                GUILayout.Space(4f);

                GUILayout.BeginHorizontal();
                if (GUILayout.Button(
                    "<b>Tu commences (J1)</b>",
                    _selectedBotPlayer == 2 ? _cardBlueStyle : _cardIdleStyle,
                    GUILayout.Height(36f)))
                {
                    _selectedBotPlayer = 2;
                    PlaySound(selectClip);
                }

                GUILayout.Space(8f);

                if (GUILayout.Button(
                    "<b>Le Bot commence (J1)</b>",
                    _selectedBotPlayer == 1 ? _cardPurpleStyle : _cardIdleStyle,
                    GUILayout.Height(36f)))
                {
                    _selectedBotPlayer = 1;
                    PlaySound(selectClip);
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.FlexibleSpace();

            // --- GROS BOUTON JOUER ---
            string playLabel = _selectedGame == GameType.Puissance3
                ? "▶   JOUER À PUISSANCE 3 !"
                : "▶   JOUER À LA MARELLE !";

            if (GUILayout.Button(playLabel, _playBtnStyle, GUILayout.Height(54f)))
            {
                LaunchSelectedGame();
            }

            GUILayout.EndArea();
        }

        private void DrawMarellePlaceholder(Rect safe)
        {
            float width = Mathf.Min(390f, safe.width - 20f);
            float height = Mathf.Min(250f, safe.height - 20f);
            Rect panelRect = new Rect(
                safe.x + (safe.width - width) * 0.5f,
                safe.y + (safe.height - height) * 0.5f,
                width,
                height
            );

            GUI.Box(panelRect, GUIContent.none, _panelStyle);

            Rect inner = new Rect(panelRect.x + 22f, panelRect.y + 20f, panelRect.width - 44f, panelRect.height - 40f);
            GUILayout.BeginArea(inner);

            GUILayout.Label("◆  MARELLE À 3 PIONS  ◆", _titleStyle);
            GUILayout.Space(10f);
            GUILayout.Label($"Mode choisi : <b>{GameSessionConfig.GetModeLabel()}</b>", _bodyCenteredStyle);
            GUILayout.Space(10f);
            GUILayout.Label(
                "Le plateau AR de la Marelle arrive bientôt !\nRenseignez sa scène dans MainMenuUI dès qu'il sera prêt.",
                _bodyCenteredStyle
            );

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("◀  RETOUR AU MENU", _secondaryBtnStyle, GUILayout.Height(42f)))
            {
                PlaySound(backClip);
                OpenMenu();
            }

            GUILayout.EndArea();
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized)
                return;

            _bgGradientTex = CreateVerticalGradientTexture(
                new Color(0.08f, 0.11f, 0.24f, 1f),
                new Color(0.16f, 0.09f, 0.28f, 1f)
            );
            _panelTex = CreateCardTexture(
                new Color(0.11f, 0.14f, 0.26f, 0.96f),
                new Color(0.28f, 0.36f, 0.62f, 1f),
                new Color(0.06f, 0.08f, 0.16f, 1f)
            );
            _cardIdleTex = CreateCardTexture(
                new Color(0.18f, 0.22f, 0.36f, 1f),
                new Color(0.32f, 0.38f, 0.56f, 1f),
                new Color(0.11f, 0.14f, 0.24f, 1f)
            );
            _cardHoverTex = CreateCardTexture(
                new Color(0.24f, 0.29f, 0.46f, 1f),
                new Color(0.45f, 0.54f, 0.78f, 1f),
                new Color(0.14f, 0.18f, 0.30f, 1f)
            );
            _cardBlueSelectedTex = CreateCardTexture(
                new Color(0.16f, 0.54f, 0.92f, 1f),
                new Color(0.60f, 0.88f, 1f, 1f),
                new Color(0.08f, 0.32f, 0.64f, 1f)
            );
            _cardPurpleSelectedTex = CreateCardTexture(
                new Color(0.58f, 0.28f, 0.88f, 1f),
                new Color(0.86f, 0.68f, 1f, 1f),
                new Color(0.36f, 0.14f, 0.60f, 1f)
            );
            _cardOrangeSelectedTex = CreateCardTexture(
                new Color(0.95f, 0.56f, 0.12f, 1f),
                new Color(1f, 0.86f, 0.45f, 1f),
                new Color(0.68f, 0.34f, 0.04f, 1f)
            );
            _playBtnTex = CreateCardTexture(
                new Color(0.18f, 0.78f, 0.36f, 1f),
                new Color(0.62f, 1f, 0.72f, 1f),
                new Color(0.08f, 0.50f, 0.20f, 1f)
            );
            _playBtnHoverTex = CreateCardTexture(
                new Color(0.24f, 0.86f, 0.42f, 1f),
                new Color(0.75f, 1f, 0.82f, 1f),
                new Color(0.10f, 0.58f, 0.24f, 1f)
            );
            _secondaryBtnTex = CreateCardTexture(
                new Color(0.26f, 0.32f, 0.48f, 1f),
                new Color(0.48f, 0.56f, 0.75f, 1f),
                new Color(0.16f, 0.20f, 0.32f, 1f)
            );

            _panelStyle = new GUIStyle
            {
                normal = { background = _panelTex },
                border = new RectOffset(4, 4, 4, 6)
            };

            Color titleColor = new Color(1f, 0.88f, 0.28f, 1f);
            _titleStyle = CreateStaticLabelStyle(titleColor, 28, FontStyle.Bold);

            Color shadowColor = new Color(0.03f, 0.04f, 0.10f, 0.9f);
            _titleShadowStyle = CreateStaticLabelStyle(shadowColor, 28, FontStyle.Bold);

            _subtitleStyle = CreateStaticLabelStyle(new Color(0.72f, 0.82f, 1f, 1f), 11, FontStyle.Bold);
            _sectionHeaderStyle = CreateStaticLabelStyle(new Color(0.86f, 0.90f, 1f, 0.92f), 12, FontStyle.Bold);

            _cardIdleStyle = CreateButtonStyle(_cardIdleTex, _cardHoverTex, new Color(0.90f, 0.93f, 1f, 1f), 13);
            _cardBlueStyle = CreateButtonStyle(_cardBlueSelectedTex, _cardBlueSelectedTex, Color.white, 13);
            _cardPurpleStyle = CreateButtonStyle(_cardPurpleSelectedTex, _cardPurpleSelectedTex, Color.white, 13);
            _cardOrangeStyle = CreateButtonStyle(_cardOrangeSelectedTex, _cardOrangeSelectedTex, Color.white, 13);
            _playBtnStyle = CreateButtonStyle(_playBtnTex, _playBtnHoverTex, Color.white, 18);
            _secondaryBtnStyle = CreateButtonStyle(_secondaryBtnTex, _cardHoverTex, Color.white, 14);

            _bodyCenteredStyle = CreateStaticLabelStyle(new Color(0.90f, 0.94f, 1f, 1f), 13, FontStyle.Normal);
            _bodyCenteredStyle.wordWrap = true;
            _bodyCenteredStyle.richText = true;

            _stylesInitialized = true;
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
                richText = true,
                wordWrap = true,
                border = new RectOffset(4, 4, 4, 6),
                padding = new RectOffset(8, 8, 6, 8),
                normal = { background = normalTex, textColor = textColor },
                hover = { background = hoverTex, textColor = Color.white },
                active = { background = normalTex, textColor = Color.white }
            };
        }

        private Texture2D CreateVerticalGradientTexture(Color top, Color bottom)
        {
            const int h = 64;
            Texture2D tex = new Texture2D(1, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < h; y++)
            {
                float t = (float)y / (h - 1);
                tex.SetPixel(0, y, Color.Lerp(bottom, top, t));
            }
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Crée une texture de bouton/carte avec bordure lumineuse et rebord inférieur 3D façon jeu mobile.
        /// </summary>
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
                    {
                        c = bottomLip; // Rebord 3D en bas
                    }
                    else if (x == 0 || x == size - 1 || y == size - 1)
                    {
                        c = border; // Contour lumineux
                    }
                    else if (y == size - 2)
                    {
                        c = Color.Lerp(fill, Color.white, 0.18f); // Reflet subtil en haut
                    }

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

        private AudioClip GenerateMenuTone(string clipName, float startFreq, float endFreq, float duration, float amplitude)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                float env = Mathf.Sin(t * Mathf.PI);
                phase += 2f * Mathf.PI * freq / SampleRate;
                data[i] = Mathf.Sin(phase) * amplitude * env;
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateMenuChime(string clipName, float[] notes, float noteDuration, float amplitude)
        {
            int noteSamples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * noteDuration));
            int totalSamples = noteSamples * notes.Length;
            float[] data = new float[totalSamples];

            for (int n = 0; n < notes.Length; n++)
            {
                float freq = notes[n];
                float phase = 0f;
                for (int i = 0; i < noteSamples; i++)
                {
                    float t = (float)i / noteSamples;
                    float env = Mathf.Pow(1f - t, 1.3f) * Mathf.Clamp01(t * 25f);
                    phase += 2f * Mathf.PI * freq / SampleRate;
                    data[n * noteSamples + i] = Mathf.Sin(phase) * amplitude * env;
                }
            }

            AudioClip clip = AudioClip.Create(clipName, totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
