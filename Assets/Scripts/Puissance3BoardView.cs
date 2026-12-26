using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Projet.Puissance3
{
    /// <summary>
    /// Génère et anime le plateau 3D (4x4) ancré sur le marqueur Vuforia (ex. Astronaut).
    /// L'échelle par défaut (cellSize = 0.018 m) correspond à la largeur réelle de la carte Astronaut (~7 cm).
    /// </summary>
    public class Puissance3BoardView : MonoBehaviour
    {
        [Header("Dimensions du plateau (en mètres, coordonnées locales)")]
        [Tooltip("Taille d'une case en mètres (0.018 m => plateau de ~7,2 cm adapté à la carte Astronaut)")]
        public float cellSize = 0.018f;

        [Tooltip("Épaisseur du plateau en profondeur (axe Z)")]
        public float boardThickness = 0.006f;

        [Tooltip("Hauteur du bas de la grille au-dessus du marqueur")]
        public float baseHeightOffset = 0.004f;

        [Header("Couleurs")]
        public Color boardColor = new Color(0.12f, 0.28f, 0.65f, 1f);
        public Color player1Color = new Color(0.90f, 0.18f, 0.18f, 1f);
        public Color player2Color = new Color(0.98f, 0.80f, 0.12f, 1f);

        [Header("Animation de chute")]
        public float dropSpeed = 0.35f;

        private readonly List<GameObject> _spawnedTokens = new List<GameObject>();
        private Transform _boardVisualRoot;
        private Transform _tokensRoot;
        private GameObject _previewToken;
        private Renderer _previewRenderer;

        private Material _boardMat;
        private Material _player1Mat;
        private Material _player2Mat;

        private void Awake()
        {
            CreateMaterials();
            BuildBoardGeometry();
            CreatePreviewToken();
        }

        private void CreateMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
                litShader = Shader.Find("Standard");

            _boardMat = new Material(litShader) { color = boardColor };
            _player1Mat = new Material(litShader) { color = player1Color };
            _player2Mat = new Material(litShader) { color = player2Color };
        }

        private void BuildBoardGeometry()
        {
            _boardVisualRoot = new GameObject("Board_3D_Visual").transform;
            _boardVisualRoot.SetParent(transform, false);

            _tokensRoot = new GameObject("Tokens_Root").transform;
            _tokensRoot.SetParent(transform, false);

            float totalWidth = Puissance3Game.Columns * cellSize;
            float totalHeight = Puissance3Game.Rows * cellSize;
            float barThickness = cellSize * 0.14f;

            // Socle posé sur la carte
            CreateBar(
                "Socle",
                new Vector3(0f, baseHeightOffset * 0.5f, 0f),
                new Vector3(totalWidth + barThickness * 2f, baseHeightOffset, boardThickness * 3f)
            );

            // Montants verticaux (5 séparateurs pour 4 colonnes)
            for (int c = 0; c <= Puissance3Game.Columns; c++)
            {
                float x = (c - Puissance3Game.Columns * 0.5f) * cellSize;
                CreateBar(
                    $"Pillar_{c}",
                    new Vector3(x, baseHeightOffset + totalHeight * 0.5f, 0f),
                    new Vector3(barThickness, totalHeight, boardThickness)
                );
            }

            // Traverses horizontales (séparateurs de lignes, fins pour laisser voir les jetons)
            for (int r = 0; r <= Puissance3Game.Rows; r++)
            {
                float y = baseHeightOffset + r * cellSize;
                CreateBar(
                    $"RowBar_{r}",
                    new Vector3(0f, y, 0f),
                    new Vector3(totalWidth + barThickness, barThickness * 0.65f, boardThickness)
                );
            }
        }

        private void CreateBar(string barName, Vector3 localPos, Vector3 localScale)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = barName;
            bar.transform.SetParent(_boardVisualRoot, false);
            bar.transform.localPosition = localPos;
            bar.transform.localScale = localScale;

            // Pas besoin de collider sur la géométrie purement visuelle
            Destroy(bar.GetComponent<Collider>());
            bar.GetComponent<Renderer>().sharedMaterial = _boardMat;
        }

        private void CreatePreviewToken()
        {
            _previewToken = CreateTokenPrimitive("Preview_Token", 1);
            _previewToken.transform.SetParent(transform, false);
            _previewRenderer = _previewToken.GetComponent<Renderer>();
            _previewToken.SetActive(false);
        }

        private GameObject CreateTokenPrimitive(string tokenName, int player)
        {
            GameObject token = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            token.name = tokenName;
            Destroy(token.GetComponent<Collider>());

            // Un cylindre Unity est orienté sur Y (hauteur = 2, rayon = 0.5).
            // On le pivote à 90° sur X pour qu'il soit face à la grille verticale.
            float diameter = cellSize * 0.78f;
            float thickness = boardThickness * 0.45f;
            token.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            token.transform.localScale = new Vector3(diameter, thickness, diameter);

            Renderer rend = token.GetComponent<Renderer>();
            rend.sharedMaterial = (player == 1) ? _player1Mat : _player2Mat;

            return token;
        }

        public Vector3 GetCellLocalPosition(int col, int row)
        {
            float x = (col - (Puissance3Game.Columns - 1) * 0.5f) * cellSize;
            float y = baseHeightOffset + (row + 0.5f) * cellSize;
            return new Vector3(x, y, 0f);
        }

        public Vector3 GetDropStartLocalPosition(int col)
        {
            float x = (col - (Puissance3Game.Columns - 1) * 0.5f) * cellSize;
            float y = baseHeightOffset + (Puissance3Game.Rows + 0.65f) * cellSize;
            return new Vector3(x, y, 0f);
        }

        public Vector3 GetCellWorldPosition(int col, int row)
        {
            return transform.TransformPoint(GetCellLocalPosition(col, row));
        }

        public Vector3 GetDropStartWorldPosition(int col)
        {
            return transform.TransformPoint(GetDropStartLocalPosition(col));
        }

        public void ShowPreview(int col, int player)
        {
            if (_previewToken == null || col < 0 || col >= Puissance3Game.Columns)
            {
                HidePreview();
                return;
            }

            _previewToken.SetActive(true);
            _previewToken.transform.localPosition = GetDropStartLocalPosition(col);
            if (_previewRenderer != null)
            {
                _previewRenderer.sharedMaterial = (player == 1) ? _player1Mat : _player2Mat;
            }
        }

        public void HidePreview()
        {
            if (_previewToken != null && _previewToken.activeSelf)
            {
                _previewToken.SetActive(false);
            }
        }

        public void SpawnToken(int col, int row, int player, System.Action onLanded = null)
        {
            GameObject token = CreateTokenPrimitive($"Token_P{player}_C{col}_R{row}", player);
            token.transform.SetParent(_tokensRoot, false);

            Vector3 startPos = GetDropStartLocalPosition(col);
            Vector3 targetPos = GetCellLocalPosition(col, row);
            token.transform.localPosition = startPos;

            _spawnedTokens.Add(token);
            StartCoroutine(AnimateTokenDrop(token.transform, startPos, targetPos, onLanded));
        }

        private IEnumerator AnimateTokenDrop(Transform tokenTransform, Vector3 startPos, Vector3 targetPos, System.Action onLanded)
        {
            float distance = Vector3.Distance(startPos, targetPos);
            float duration = Mathf.Max(0.08f, distance / Mathf.Max(0.05f, dropSpeed));
            float elapsed = 0f;

            while (elapsed < duration && tokenTransform != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // Courbe d'accélération simple façon gravité (t^2)
                float easedT = t * t;
                tokenTransform.localPosition = Vector3.Lerp(startPos, targetPos, easedT);
                yield return null;
            }

            if (tokenTransform != null)
            {
                tokenTransform.localPosition = targetPos;
                onLanded?.Invoke();
            }
        }

        public void ClearTokens()
        {
            StopAllCoroutines();

            if (_tokensRoot != null)
            {
                for (int i = _tokensRoot.childCount - 1; i >= 0; i--)
                {
                    GameObject child = _tokensRoot.GetChild(i).gameObject;
                    child.SetActive(false);
                    Destroy(child);
                }
            }

            for (int i = 0; i < _spawnedTokens.Count; i++)
            {
                if (_spawnedTokens[i] != null)
                {
                    _spawnedTokens[i].SetActive(false);
                    Destroy(_spawnedTokens[i]);
                }
            }

            _spawnedTokens.Clear();
            HidePreview();
        }

        /// <summary>
        /// Projette une position monde (ex. la boîte MarsBox) dans le repère local du plateau
        /// pour déterminer la colonne visée (0..3), ou -1 si hors zone.
        /// </summary>
        public int GetColumnFromWorldPosition(Vector3 worldPosition, float maxDepthDistance, out Vector3 localPos)
        {
            localPos = transform.InverseTransformPoint(worldPosition);

            // Vérifie que la boîte est raisonnablement proche du plan de la grille (axe Z)
            if (Mathf.Abs(localPos.z) > maxDepthDistance)
                return -1;

            float halfWidth = Puissance3Game.Columns * cellSize * 0.5f;
            float margin = cellSize * 0.5f;
            if (localPos.x < -halfWidth - margin || localPos.x > halfWidth + margin)
                return -1;

            float normalizedX = (localPos.x + halfWidth) / cellSize;
            int col = Mathf.Clamp(Mathf.FloorToInt(normalizedX), 0, Puissance3Game.Columns - 1);
            return col;
        }
    }
}
