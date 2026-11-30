using UnityEngine;

namespace Proyecto
{
    /// <summary>Música de fondo en bucle + grupo de fuentes para efectos de sonido.</summary>
    [DefaultExecutionOrder(-150)]
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        public AudioClip music;
        [Range(0f, 1f)] public float musicVolume = 0.35f;
        [Range(0f, 1f)] public float sfxVolume = 0.9f;
        public int poolSize = 16;

        AudioSource musicSource;
        AudioSource[] pool;
        int next;
        float musicFactor = 1f;

        void Awake()
        {
            Instance = this;

            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.clip = music;
            musicSource.loop = true;
            musicSource.playOnAwake = false;
            musicSource.spatialBlend = 0f;
            musicSource.volume = musicVolume;

            pool = new AudioSource[Mathf.Max(4, poolSize)];
            for (int i = 0; i < pool.Length; i++)
            {
                var go = new GameObject("SFX_" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 6f;
                s.maxDistance = 80f;
                s.dopplerLevel = 0f;
                pool[i] = s;
            }
        }

        void Start()
        {
            if (music != null) musicSource.Play();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            float target = musicVolume * musicFactor;
            musicSource.volume = Mathf.MoveTowards(musicSource.volume, target, Time.unscaledDeltaTime * 0.6f);
        }

        public void SetMusicFactor(float factor) => musicFactor = Mathf.Clamp01(factor);

        /// <summary>Reproduce un efecto en una posición del mundo.</summary>
        public static void Play(AudioClip clip, Vector3 position, float volume = 1f, float spatial = 0.6f)
        {
            if (clip == null || Instance == null) return;
            var s = Instance.pool[Instance.next];
            Instance.next = (Instance.next + 1) % Instance.pool.Length;
            s.transform.position = position;
            s.spatialBlend = spatial;
            s.pitch = Random.Range(0.94f, 1.06f);
            s.volume = volume * Instance.sfxVolume;
            s.clip = clip;
            s.Play();
        }

        /// <summary>Reproduce un efecto sin posición (interfaz, avisos).</summary>
        public static void Play2D(AudioClip clip, float volume = 1f)
        {
            if (Instance == null) return;
            Play(clip, Instance.transform.position, volume, 0f);
        }
    }
}
