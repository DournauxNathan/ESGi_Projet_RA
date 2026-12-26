using UnityEngine;
using SteamAudio;
using Vector3 = UnityEngine.Vector3;

namespace Projet.Puissance3
{
    /// <summary>
    /// Gère la sonification spatialisée (SteamAudio) du jeu Puissance 3 :
    /// - Survol de colonne, lâcher et impact de jeton, erreur colonne pleine,
    ///   changement de tour, victoire, match nul et clics d'interface.
    /// - Si aucun AudioClip n'est assigné dans l'Inspecteur, des sons synthétiques
    ///   propres sont générés automatiquement au démarrage.
    /// </summary>
    public class Puissance3AudioManager : MonoBehaviour
    {
        [Header("Volume & Options")]
        [Range(0f, 1f)]
        public float masterVolume = 0.85f;
        public bool isMuted = false;

        [Header("Clips audio personnalisés (optionnels : synthétisés si laissés vides)")]
        public AudioClip hoverClip;
        public AudioClip dropClip;
        public AudioClip landClip;
        public AudioClip errorClip;
        public AudioClip turnChangeClip;
        public AudioClip victoryClip;
        public AudioClip drawClip;
        public AudioClip uiClickClip;

        private Transform _spatialEmitterTransform;
        private AudioSource _spatialSource;
        private AudioSource _uiSource;

        private const int SampleRate = 44100;

        private void Awake()
        {
            SetupAudioSources();
            EnsureDefaultClips();
        }

        private void SetupAudioSources()
        {
            // 1. Émetteur 3D spatialisé via SteamAudio (déplacé sur la colonne / case concernée)
            GameObject emitterObj = new GameObject("Puissance3_SteamAudioEmitter");
            emitterObj.transform.SetParent(transform, false);
            _spatialEmitterTransform = emitterObj.transform;

            _spatialSource = emitterObj.AddComponent<AudioSource>();
            _spatialSource.playOnAwake = false;
            _spatialSource.loop = false;
            _spatialSource.spatialize = true;
            _spatialSource.spatialBlend = 1f;
            _spatialSource.dopplerLevel = 0.5f;
            _spatialSource.rolloffMode = AudioRolloffMode.Logarithmic;
            _spatialSource.minDistance = 0.05f;
            _spatialSource.maxDistance = 2.5f;

            SteamAudioSource steamSource = emitterObj.AddComponent<SteamAudioSource>();
            steamSource.directBinaural = true;
            steamSource.directMixLevel = 1f;

            // 2. Source 2D dédiée aux clics de l'interface
            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.playOnAwake = false;
            _uiSource.loop = false;
            _uiSource.spatialBlend = 0f;
        }

        private void EnsureDefaultClips()
        {
            if (hoverClip == null) hoverClip = GenerateToneClip("SFX_Hover", 660f, 760f, 0.055f, 0.25f);
            if (dropClip == null) dropClip = GenerateToneClip("SFX_Drop", 540f, 260f, 0.14f, 0.35f);
            if (landClip == null) landClip = GeneratePercussiveClip("SFX_Land", 190f, 0.11f, 0.55f);
            if (errorClip == null) errorClip = GenerateDoubleToneClip("SFX_Error", 175f, 140f, 0.22f, 0.40f);
            if (turnChangeClip == null) turnChangeClip = GenerateToneClip("SFX_Turn", 440f, 554f, 0.09f, 0.22f);
            if (victoryClip == null) victoryClip = GenerateArpeggioClip("SFX_Victory", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f, 0.45f);
            if (drawClip == null) drawClip = GenerateArpeggioClip("SFX_Draw", new[] { 392f, 349.23f, 329.63f }, 0.14f, 0.35f);
            if (uiClickClip == null) uiClickClip = GenerateToneClip("SFX_Click", 780f, 920f, 0.045f, 0.25f);
        }

        public void ToggleMute()
        {
            isMuted = !isMuted;
        }

        public void PlayColumnHover(Vector3 worldPos) => PlaySpatial(hoverClip, worldPos, 0.45f);
        public void PlayTokenDrop(Vector3 worldPos) => PlaySpatial(dropClip, worldPos, 0.75f);
        public void PlayTokenLand(Vector3 worldPos) => PlaySpatial(landClip, worldPos, 0.95f);
        public void PlayColumnFullError(Vector3 worldPos) => PlaySpatial(errorClip, worldPos, 0.80f);
        public void PlayTurnChange(Vector3 worldPos) => PlaySpatial(turnChangeClip, worldPos, 0.40f);
        public void PlayVictory(Vector3 worldPos) => PlaySpatial(victoryClip, worldPos, 1.0f);
        public void PlayDraw(Vector3 worldPos) => PlaySpatial(drawClip, worldPos, 0.90f);

        public void PlayUIClick()
        {
            if (isMuted || _uiSource == null || uiClickClip == null)
                return;

            _uiSource.PlayOneShot(uiClickClip, masterVolume * 0.6f);
        }

        private void PlaySpatial(AudioClip clip, Vector3 worldPos, float volumeScale)
        {
            if (isMuted || _spatialSource == null || clip == null)
                return;

            _spatialEmitterTransform.position = worldPos;
            _spatialSource.PlayOneShot(clip, masterVolume * volumeScale);
        }

        // --- Synthèse procédurale légère pour garantir un retour sonore immédiat ---

        private AudioClip GenerateToneClip(string clipName, float startFreq, float endFreq, float duration, float amplitude)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                float env = Mathf.Sin(t * Mathf.PI); // Attaque et relâchement doux
                phase += 2f * Mathf.PI * freq / SampleRate;
                data[i] = Mathf.Sin(phase) * amplitude * env;
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GeneratePercussiveClip(string clipName, float baseFreq, float duration, float amplitude)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float env = Mathf.Exp(-t * 14f);
                float freq = Mathf.Lerp(baseFreq * 1.8f, baseFreq * 0.7f, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float body = Mathf.Sin(phase);
                float click = Mathf.Sin(phase * 3.1f) * 0.35f * Mathf.Exp(-t * 35f);
                data[i] = (body + click) * amplitude * env;
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateDoubleToneClip(string clipName, float freq1, float freq2, float duration, float amplitude)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = t < 0.5f ? freq1 : freq2;
                float localT = (t % 0.5f) * 2f;
                float env = Mathf.Sin(localT * Mathf.PI);
                phase += 2f * Mathf.PI * freq / SampleRate;
                // Onde légèrement riche pour bien évoquer une erreur
                float wave = Mathf.Sin(phase) * 0.75f + Mathf.Sin(phase * 2f) * 0.25f;
                data[i] = wave * amplitude * env;
            }

            AudioClip clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateArpeggioClip(string clipName, float[] notes, float noteDuration, float amplitude)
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
                    float env = Mathf.Pow(1f - t, 1.4f) * Mathf.Clamp01(t * 20f);
                    phase += 2f * Mathf.PI * freq / SampleRate;
                    float wave = Mathf.Sin(phase) * 0.8f + Mathf.Sin(phase * 2f) * 0.2f;
                    data[n * noteSamples + i] = wave * amplitude * env;
                }
            }

            AudioClip clip = AudioClip.Create(clipName, totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
