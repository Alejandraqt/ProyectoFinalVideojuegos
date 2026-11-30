using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Proyecto
{
    public enum GameState { Playing, GameOver, LevelComplete, Victory }

    [DefaultExecutionOrder(-200)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Nivel")]
        public string levelDisplayName = "Nivel 1";
        [Tooltip("Escena que se carga al destruir a todos los enemigos. Vacío = último nivel (victoria).")]
        public string nextSceneName = "Nivel2";
        public string firstSceneName = "Nivel1";

        [Header("Reglas")]
        [Tooltip("Puntos por obstáculo. Los enemigos dan el doble.")]
        public int obstaclePoints = 50;
        [Tooltip("Si el jugador baja de esta altura se considera que cayó al vacío.")]
        public float killY = -15f;
        public float restartDelay = 10f;
        public float nextLevelDelay = 5f;
        [Tooltip("Si está activo, al perder se vuelve al Nivel 1 con puntaje 0. Si no, se reinicia el nivel actual.")]
        public bool restartFromFirstLevel = false;

        [Header("Referencias")]
        public Transform player;
        public PlayerHealth playerHealth;
        public PlayerController playerController;
        public ThirdPersonCamera playerCamera;

        [Header("Sonidos")]
        public AudioClip gameOverClip;
        public AudioClip levelCompleteClip;

        public GameState State { get; private set; } = GameState.Playing;
        public bool IsPlaying => State == GameState.Playing;
        public int EnemyPoints => obstaclePoints * 2;
        public int EnemiesTotal { get; private set; }
        public int EnemiesAlive { get; private set; }
        public int ObstaclesTotal { get; private set; }
        public int ObstaclesRemaining { get; private set; }

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            GameSession.ScoreAtLevelStart = GameSession.Score;

            if (player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null) player = p.transform;
            }
            if (player != null)
            {
                if (playerHealth == null) playerHealth = player.GetComponent<PlayerHealth>();
                if (playerController == null) playerController = player.GetComponent<PlayerController>();
            }
            if (playerCamera == null) playerCamera = FindFirstObjectByType<ThirdPersonCamera>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (IsPlaying && player != null && player.position.y < killY)
                PlayerFell();

            if (State == GameState.Victory)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.rKey.wasPressedThisFrame) RestartFromBeginning();
            }
        }

        // ---------- Registro de enemigos y obstáculos ----------

        public void RegisterEnemy()
        {
            EnemiesTotal++;
            EnemiesAlive++;
        }

        public void EnemyKilled()
        {
            EnemiesAlive = Mathf.Max(0, EnemiesAlive - 1);
            AddScore(EnemyPoints);
            if (EnemiesAlive == 0 && IsPlaying) StartCoroutine(LevelCompleteRoutine());
        }

        public void RegisterObstacle()
        {
            ObstaclesTotal++;
            ObstaclesRemaining++;
        }

        public void ObstacleDestroyed()
        {
            ObstaclesRemaining = Mathf.Max(0, ObstaclesRemaining - 1);
            AddScore(obstaclePoints);
        }

        public void AddScore(int points)
        {
            GameSession.Score += points;
            if (HUD.Instance != null) HUD.Instance.ShowScorePopup(points);
        }

        // ---------- Fin de partida ----------

        public void PlayerFell()
        {
            if (!IsPlaying) return;
            if (playerCamera != null) playerCamera.followPosition = false;
            GameOver("JUEGO TERMINADO", "Has caído al vacío");
        }

        public void PlayerDied()
        {
            if (!IsPlaying) return;
            GameOver("JUEGO TERMINADO", "Tu nivel de vida llegó a 0");
        }

        void GameOver(string title, string reason)
        {
            State = GameState.GameOver;
            if (playerController != null) playerController.InputEnabled = false;
            if (AudioManager.Instance != null) AudioManager.Instance.SetMusicFactor(0.15f);
            AudioManager.Play2D(gameOverClip);
            StartCoroutine(RestartCountdown(title, reason));
        }

        IEnumerator RestartCountdown(string title, string reason)
        {
            float t = restartDelay;
            while (t > 0f)
            {
                if (HUD.Instance != null)
                    HUD.Instance.ShowMessage(title,
                        $"{reason}\nPuntaje: {GameSession.Score}\n\nReiniciando en {Mathf.CeilToInt(t)}...",
                        new Color(1f, 0.3f, 0.25f));
                t -= Time.unscaledDeltaTime;
                yield return null;
            }
            RestartAfterGameOver();
        }

        void RestartAfterGameOver()
        {
            if (restartFromFirstLevel)
            {
                RestartFromBeginning();
                return;
            }
            GameSession.Score = GameSession.ScoreAtLevelStart;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void RestartFromBeginning()
        {
            GameSession.ResetAll();
            string first = string.IsNullOrEmpty(firstSceneName) ? SceneManager.GetActiveScene().name : firstSceneName;
            SceneManager.LoadScene(first);
        }

        IEnumerator LevelCompleteRoutine()
        {
            // Pequeña pausa para que se vea la animación de muerte del último enemigo.
            yield return new WaitForSeconds(1.5f);
            if (!IsPlaying) yield break;

            bool hasNext = !string.IsNullOrEmpty(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName);
            State = hasNext ? GameState.LevelComplete : GameState.Victory;
            if (playerController != null) playerController.InputEnabled = false;
            AudioManager.Play2D(levelCompleteClip);

            if (!hasNext)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (HUD.Instance != null)
                    HUD.Instance.ShowMessage("¡VICTORIA!",
                        $"Destruiste a todos los enemigos\nPuntaje final: {GameSession.Score}\n\nPresiona R para jugar de nuevo",
                        new Color(1f, 0.85f, 0.2f));
                yield break;
            }

            float t = nextLevelDelay;
            while (t > 0f)
            {
                if (HUD.Instance != null)
                    HUD.Instance.ShowMessage("¡NIVEL COMPLETADO!",
                        $"Todos los enemigos destruidos\nPuntaje: {GameSession.Score}\n\nSiguiente nivel en {Mathf.CeilToInt(t)}...",
                        new Color(0.3f, 1f, 0.5f));
                t -= Time.unscaledDeltaTime;
                yield return null;
            }
            SceneManager.LoadScene(nextSceneName);
        }
    }
}
