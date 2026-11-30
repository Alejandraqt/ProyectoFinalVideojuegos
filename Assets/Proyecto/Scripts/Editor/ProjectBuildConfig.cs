using System;
using System.Collections.Generic;
using UnityEngine;

namespace Proyecto.EditorTools
{
    public enum PlatformColliderMode
    {
        [Tooltip("Caja ajustada a la parte superior del modelo (recomendado: suelo plano y fiable).")]
        CajaAjustada,
        [Tooltip("Usa los colliders que ya trae el prefab.")]
        CollidersDelPrefab,
        [Tooltip("Añade MeshCollider a cada malla del prefab.")]
        MeshColliders
    }

    [Serializable]
    public class LevelTheme
    {
        public string sceneName = "Nivel1";
        public string displayName = "Nivel 1";

        [Header("Assets del Asset Store")]
        [Tooltip("Prefabs de plataformas (losas, islas flotantes, suelos sci-fi...). Se escalan automáticamente.")]
        public List<GameObject> platformPrefabs = new();
        [Tooltip("Opcional: prefabs para las plataformas grandes (arenas). Si está vacío se usan los de arriba.")]
        public List<GameObject> arenaPlatformPrefabs = new();
        [Tooltip("Opcional: modelo bajo cada plataforma (roca, maquinaria...) para que parezcan islas flotantes. Sin colisión.")]
        public List<GameObject> platformUndersidePrefabs = new();
        [Tooltip("Girar la base 180° (útil con rocas: la parte ancha queda arriba).")]
        public bool flipUnderside = true;
        [Range(0.3f, 1.5f)] public float undersideScale = 1f;
        [Tooltip("Obstáculos que se destruyen con UN rayo (barriles, cajas, rocas...).")]
        public List<GameObject> obstaclePrefabs = new();
        [Tooltip("Obstáculos que necesitan VARIOS rayos (puertas, rejas, barricadas...). Si está vacío se usan los de arriba.")]
        public List<GameObject> strongObstaclePrefabs = new();
        [Tooltip("Decoración sobre las plataformas (árboles, cristales, lámparas...). Sin colisión.")]
        public List<GameObject> decorationPrefabs = new();
        [Tooltip("Decoración lejana de fondo (rocas flotantes, montañas, edificios...). Sin colisión.")]
        public List<GameObject> backgroundPrefabs = new();
        [Tooltip("Material de cielo (Skybox). Si está vacío se genera uno procedural.")]
        public Material skybox;
        public AudioClip music;

        [Header("Ajuste de plataformas")]
        public PlatformColliderMode colliderMode = PlatformColliderMode.CajaAjustada;
        [Tooltip("Baja (+) o sube (-) la superficie de colisión respecto al punto más alto del modelo.")]
        public float surfaceOffset = 0f;
        [Tooltip("Grosor visual mínimo y máximo de las plataformas (m).")]
        public Vector2 thicknessRange = new Vector2(0.6f, 4f);

        [Header("Ambiente")]
        public Color skyTint = new Color(0.46f, 0.52f, 0.6f);
        public Color skyGround = new Color(0.42f, 0.55f, 0.72f);
        public float skyExposure = 1.25f;
        public float skyThickness = 0.85f;
        public Color sunColor = new Color(1f, 0.93f, 0.8f);
        public float sunIntensity = 1.4f;
        public Vector3 sunRotation = new Vector3(42f, -35f, 0f);
        public Color ambientSky = new Color(0.55f, 0.65f, 0.85f);
        public Color ambientEquator = new Color(0.45f, 0.45f, 0.5f);
        public Color ambientGround = new Color(0.25f, 0.22f, 0.25f);
        public Color fogColor = new Color(0.62f, 0.74f, 0.9f);
        public float fogDensity = 0.004f;
        [Tooltip("Color de las luces de acento (cristales, plataformas móviles...).")]
        public Color accentColor = new Color(0.3f, 0.85f, 1f);
        public Color beamColor = new Color(0.25f, 0.9f, 1f);
        public bool accentLights = false;
        public float bloomIntensity = 0.8f;
        public Color colorFilter = Color.white;

        [Header("Enemigos de este nivel")]
        public float enemyHealth = 3f;
        public float enemyChaseSpeed = 3.0f;
        public int enemyDamage = 10;
        public float enemyDetection = 20f;

        [Header("Colores de respaldo (solo si no hay prefabs asignados)")]
        public Color fallbackPlatformColor = new Color(0.45f, 0.38f, 0.32f);
        public Color fallbackTopColor = new Color(0.3f, 0.6f, 0.3f);
        public Color fallbackObstacleColor = new Color(0.55f, 0.35f, 0.2f);
    }

    /// <summary>
    /// Toda la configuración del proyecto: aquí se arrastran los assets del Asset Store
    /// y luego se usa el menú "Proyecto" para construir los niveles.
    /// </summary>
    [CreateAssetMenu(menuName = "Proyecto/Configuración del proyecto", fileName = "ConfiguracionProyecto")]
    public class ProjectBuildConfig : ScriptableObject
    {
        [Header("Jugador")]
        [Tooltip("Modelo del jugador (prefab o FBX con Animator humanoide). Se escala a 1.8 m.")]
        public GameObject playerModel;
        [Tooltip("Si se dejan vacías, se buscan automáticamente en la carpeta del modelo por nombre (idle, walk, run, jump...).")]
        public AnimationClip playerIdle, playerWalk, playerRun, playerJump;
        public float playerHeight = 1.8f;

        [Header("Enemigo (ej. Cyborg Character)")]
        public GameObject enemyModel;
        [Tooltip("Si se dejan vacías, se buscan automáticamente (idle, walk, run, attack, death/die).")]
        public AnimationClip enemyIdle, enemyWalk, enemyRun, enemyAttack, enemyDie;
        [Tooltip("Opcional: más modelos de enemigo (mismo tipo de rig) para variar su aspecto. Usan las mismas animaciones.")]
        public List<GameObject> extraEnemyModels = new();
        public float enemyHeight = 1.9f;

        [Header("Sonidos (vacío = se generan sonidos por defecto)")]
        public AudioClip shootClip;
        public AudioClip impactClip;
        public AudioClip obstacleHitClip;
        public AudioClip obstacleDestroyClip;
        public AudioClip enemyDeathClip;
        public AudioClip enemyAttackClip;
        public AudioClip playerHurtClip;
        public AudioClip jumpClip;
        public AudioClip gameOverClip;
        public AudioClip levelCompleteClip;

        [Header("Efectos de partículas (vacío = se generan por defecto)")]
        public GameObject muzzleFx;
        public GameObject impactFx;
        public GameObject obstacleHitFx;
        public GameObject obstacleDestroyFx;
        public GameObject enemyHitFx;
        public GameObject enemyDeathFx;

        [Header("Interfaz")]
        [Tooltip("Prefab de barra de progreso (asset ProgressBar) usado como barra de vida. Vacío = se busca en el proyecto.")]
        public GameObject healthBarPrefab;
        [Tooltip("Pitido de vida baja de la barra. Vacío = se usa el del asset (beep).")]
        public AudioClip lowHealthClip;

        [Header("Reglas")]
        public int obstaclePoints = 50;
        [Tooltip("Muestra un campo de energía translúcido que cubre todo el ancho bloqueado por cada obstáculo.")]
        public bool showForceFields = true;
        [Tooltip("Al perder: falso = reinicia el nivel actual, verdadero = vuelve al Nivel 1.")]
        public bool restartFromFirstLevel = false;

        [Header("Niveles")]
        public LevelTheme level1 = DefaultLevel1();
        public LevelTheme level2 = DefaultLevel2();

        public static LevelTheme DefaultLevel1() => new LevelTheme
        {
            sceneName = "Nivel1",
            displayName = "Nivel 1 - Isla",
        };

        public static LevelTheme DefaultLevel2() => new LevelTheme
        {
            sceneName = "Nivel2",
            displayName = "Nivel 2 - Espacio",
            skyTint = new Color(0.55f, 0.35f, 0.75f),
            skyGround = new Color(0.16f, 0.09f, 0.26f),
            skyExposure = 0.8f,
            skyThickness = 0.6f,
            sunColor = new Color(1f, 0.62f, 0.72f),
            sunIntensity = 1.0f,
            sunRotation = new Vector3(15f, 140f, 0f),
            ambientSky = new Color(0.45f, 0.36f, 0.68f),
            ambientEquator = new Color(0.36f, 0.24f, 0.45f),
            ambientGround = new Color(0.14f, 0.09f, 0.2f),
            fogColor = new Color(0.3f, 0.18f, 0.38f),
            fogDensity = 0.006f,
            accentColor = new Color(0.25f, 0.9f, 1f),
            beamColor = new Color(1f, 0.35f, 0.2f),
            accentLights = true,
            bloomIntensity = 1.3f,
            colorFilter = new Color(0.95f, 0.9f, 1f),
            enemyHealth = 4f,
            enemyChaseSpeed = 3.8f,
            enemyDamage = 12,
            enemyDetection = 24f,
            fallbackPlatformColor = new Color(0.25f, 0.27f, 0.35f),
            fallbackTopColor = new Color(0.2f, 0.75f, 0.85f),
            fallbackObstacleColor = new Color(0.45f, 0.2f, 0.5f),
        };
    }
}
