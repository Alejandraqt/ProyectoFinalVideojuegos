using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Proyecto.EditorTools
{
    /// <summary>
    /// Construye automáticamente las escenas Nivel1 y Nivel2 a partir de la configuración
    /// (Assets/Proyecto/ConfiguracionProyecto.asset): plataformas, obstáculos, enemigos, jugador,
    /// cámara, HUD, música, iluminación, post-procesado y NavMesh.
    /// </summary>
    public static class LevelBuilder
    {
        public const string ConfigPath = "Assets/Proyecto/ConfiguracionProyecto.asset";
        const string ScenesDir = "Assets/Scenes";
        const int IgnoreRaycastLayer = 2;

        // ---------------- Menú ----------------

        [MenuItem("Proyecto/1. Abrir configuración (asignar assets)", false, 1)]
        public static void SelectConfig()
        {
            var cfg = LoadOrCreateConfig();
            Selection.activeObject = cfg;
            EditorGUIUtility.PingObject(cfg);
        }

        [MenuItem("Proyecto/2. Construir Nivel 1", false, 20)]
        static void MenuBuild1() => BuildFromMenu(1);

        [MenuItem("Proyecto/3. Construir Nivel 2", false, 21)]
        static void MenuBuild2() => BuildFromMenu(2);

        [MenuItem("Proyecto/4. Construir ambos niveles", false, 22)]
        static void MenuBuildAll() => BuildFromMenu(1, 2);

        [MenuItem("Proyecto/Utilidades/Convertir materiales de los assets asignados a URP", false, 40)]
        static void MenuConvertMaterials()
        {
            var cfg = LoadOrCreateConfig();
            int n = AllConfiguredPrefabs(cfg).Sum(UpgradeMaterials);
            EditorUtility.DisplayDialog("Proyecto", $"Materiales convertidos a URP: {n}", "OK");
        }

        [MenuItem("Proyecto/Utilidades/Regenerar sonidos y efectos por defecto", false, 41)]
        static void MenuRegenerate()
        {
            GeneratedAssets.EnsureFolders();
            GeneratedAssets.DeleteGeneratedAudio();
            GeneratedAssets.Effects(LoadOrCreateConfig(), true);
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Proyecto", "Se regenerarán los sonidos al construir los niveles. Efectos regenerados.", "OK");
        }

        /// <summary>Punto de entrada para modo batch: -executeMethod Proyecto.EditorTools.LevelBuilder.BuildAllBatch</summary>
        public static void BuildAllBatch()
        {
            var cfg = LoadOrCreateConfig();
            Debug.Log(Build(cfg, 1));
            Debug.Log(Build(cfg, 2));
            EditorSceneManager.OpenScene($"{ScenesDir}/{cfg.level1.sceneName}.unity");
        }

        static void BuildFromMenu(params int[] levels)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var cfg = LoadOrCreateConfig();
            var sb = new StringBuilder();
            try
            {
                foreach (int l in levels)
                {
                    EditorUtility.DisplayProgressBar("Proyecto", $"Construyendo Nivel {l}...", (l - 1) / 2f);
                    sb.AppendLine(Build(cfg, l));
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            var theme = levels[0] == 1 ? cfg.level1 : cfg.level2;
            EditorSceneManager.OpenScene($"{ScenesDir}/{theme.sceneName}.unity");
            Debug.Log(sb.ToString());
            EditorUtility.DisplayDialog("Proyecto", sb.ToString(), "OK");
        }

        public static ProjectBuildConfig LoadOrCreateConfig()
        {
            GeneratedAssets.EnsureFolders();
            var cfg = AssetDatabase.LoadAssetAtPath<ProjectBuildConfig>(ConfigPath);
            if (cfg != null) return cfg;
            cfg = ScriptableObject.CreateInstance<ProjectBuildConfig>();
            AssetDatabase.CreateAsset(cfg, ConfigPath);
            AssetDatabase.SaveAssets();
            return cfg;
        }

        static IEnumerable<GameObject> AllConfiguredPrefabs(ProjectBuildConfig cfg)
        {
            var list = new List<GameObject> { cfg.playerModel, cfg.enemyModel, cfg.muzzleFx, cfg.impactFx, cfg.obstacleHitFx, cfg.obstacleDestroyFx, cfg.enemyHitFx, cfg.enemyDeathFx };
            list.AddRange(cfg.extraEnemyModels);
            foreach (var t in new[] { cfg.level1, cfg.level2 })
            {
                list.AddRange(t.platformPrefabs);
                list.AddRange(t.platformUndersidePrefabs);
                list.AddRange(t.arenaPlatformPrefabs);
                list.AddRange(t.obstaclePrefabs);
                list.AddRange(t.strongObstaclePrefabs);
                list.AddRange(t.decorationPrefabs);
                list.AddRange(t.backgroundPrefabs);
            }
            return list.Where(g => g != null).Distinct();
        }

        // ---------------- Contexto de construcción ----------------

        class Ctx
        {
            public ProjectBuildConfig cfg;
            public LevelTheme theme;
            public LevelLayout layout;
            public int level;
            public GeneratedAssets.FxSet fx;
            public AudioClip shoot, impact, obstacleHit, obstacleDestroy, enemyDeath, enemyAttack, hurt, jump, gameOver, levelComplete, music;
            public Material beam, forceField, accentGlow;
            public Material fbRock, fbTop, fbWood, fbMetal, fbEnemy, fbEnemyEyes, fbPlayer, fbVisor;
            public RuntimeAnimatorController playerCtrl, enemyCtrl;
            public bool enemyHasDie, enemyHasWalk;
            public System.Random rng;
            public List<string> warnings = new();
            public List<string> fallbacks = new();
            public List<string> notes = new();
            public float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        }

        // ---------------- Construcción ----------------

        public static string Build(ProjectBuildConfig cfg, int level)
        {
            GeneratedAssets.EnsureFolders();
            var c = new Ctx
            {
                cfg = cfg,
                level = level,
                theme = level == 1 ? cfg.level1 : cfg.level2,
                layout = level == 1 ? LevelLayout.Level1() : LevelLayout.Level2(),
                rng = new System.Random(1000 + level),
            };
            var theme = c.theme;

            foreach (var go in AllConfiguredPrefabs(cfg)) UpgradeMaterials(go);
            PrepareResources(c);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string sceneDir = $"{ScenesDir}/{theme.sceneName}";
            if (!AssetDatabase.IsValidFolder(sceneDir)) AssetDatabase.CreateFolder(ScenesDir, theme.sceneName);
            foreach (var f in new[] { "NavMesh.asset", "PostProcesado.asset", "Iluminacion.lighting" })
                if (File.Exists($"{sceneDir}/{f}")) AssetDatabase.DeleteAsset($"{sceneDir}/{f}");

            var plats = c.layout.Place();
            c.warnings.AddRange(LevelLayout.Validate(plats));

            var platformsRoot = new GameObject("Plataformas").transform;
            var movingRoot = new GameObject("PlataformasMoviles").transform;
            var obstaclesRoot = new GameObject("Obstaculos").transform;
            var enemiesRoot = new GameObject("Enemigos").transform;
            var decoRoot = new GameObject("Decoracion").transform;

            int obstacleCount = 0, strongCount = 0, enemyCount = 0;
            foreach (var p in plats)
            {
                bool moving = p.kind == PlatformKind.Movil || p.kind == PlatformKind.Ascensor;
                var root = BuildPlatform(c, p, moving ? movingRoot : platformsRoot);
                if (moving) SetupMovingPlatform(c, p, root);
                else GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

                if (p.obstacleHits > 0)
                {
                    BuildObstacle(c, p, obstaclesRoot, ++obstacleCount);
                    if (p.obstacleHits > 1) strongCount++;
                }
                for (int k = 0; k < p.enemies; k++) BuildEnemy(c, p, k, p.enemies, enemiesRoot, ++enemyCount);
                if (!moving) Decorate(c, p, decoRoot);
                if (theme.accentLights && (p.index % 2 == 0 || moving)) AccentLight(c, p, root.transform);
            }

            var levelBounds = new Bounds(plats[0].top, Vector3.one);
            foreach (var p in plats) levelBounds.Encapsulate(new Bounds(p.top, new Vector3(p.size.x, 4f, p.size.y)));
            Background(c, levelBounds);

            SetupEnvironment(c, levelBounds, sceneDir);

            var player = BuildPlayer(c, plats[0]);
            var cam = BuildCamera(c, player);
            BuildSystems(c, plats, player, cam);

            // Malla de navegación (solo plataformas fijas).
            var surface = platformsRoot.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            string scenePath = $"{ScenesDir}/{theme.sceneName}.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            if (surface.navMeshData != null)
            {
                AssetDatabase.CreateAsset(surface.navMeshData, $"{sceneDir}/NavMesh.asset");
                EditorUtility.SetDirty(surface);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, scenePath);
            }
            else c.warnings.Add("No se pudo generar la malla de navegación.");

            UpdateBuildSettings(cfg);
            AssetDatabase.SaveAssets();

            var sb = new StringBuilder();
            sb.AppendLine($"=== {theme.displayName} ({scenePath}) ===");
            sb.AppendLine($"Plataformas: {plats.Count}  |  Obstáculos: {obstacleCount} ({strongCount} de varios rayos)  |  Enemigos: {enemyCount}");
            if (c.fallbacks.Count > 0)
                sb.AppendLine("SIN ASSET ASIGNADO (se usaron figuras temporales, asígnalos en la configuración): " + string.Join(", ", c.fallbacks.Distinct()));
            foreach (var w in c.warnings.Distinct()) sb.AppendLine("Aviso: " + w);
            foreach (var n in c.notes.Distinct()) sb.AppendLine("Nota: " + n);
            return sb.ToString();
        }

        static void PrepareResources(Ctx c)
        {
            var cfg = c.cfg;
            c.shoot = GeneratedAssets.Clip(cfg.shootClip, "disparo_rayo", ProceduralAudio.Laser);
            c.impact = GeneratedAssets.Clip(cfg.impactClip, "impacto_rayo", ProceduralAudio.Impact);
            c.obstacleHit = GeneratedAssets.Clip(cfg.obstacleHitClip, "golpe_obstaculo", ProceduralAudio.MetalHit);
            c.obstacleDestroy = GeneratedAssets.Clip(cfg.obstacleDestroyClip, "explosion_obstaculo", ProceduralAudio.Explosion);
            c.enemyDeath = GeneratedAssets.Clip(cfg.enemyDeathClip, "muerte_enemigo", ProceduralAudio.EnemyDeath);
            c.enemyAttack = GeneratedAssets.Clip(cfg.enemyAttackClip, "ataque_enemigo", ProceduralAudio.Swoosh);
            c.hurt = GeneratedAssets.Clip(cfg.playerHurtClip, "danio_jugador", ProceduralAudio.Hurt);
            c.jump = GeneratedAssets.Clip(cfg.jumpClip, "salto", ProceduralAudio.Jump);
            c.gameOver = GeneratedAssets.Clip(cfg.gameOverClip, "juego_terminado", () => ProceduralAudio.Jingle(false));
            c.levelComplete = GeneratedAssets.Clip(cfg.levelCompleteClip, "nivel_completado", () => ProceduralAudio.Jingle(true));
            c.music = GeneratedAssets.Clip(c.theme.music, $"musica_nivel{c.level}", () => ProceduralAudio.Music(c.level - 1), true);

            c.fx = GeneratedAssets.Effects(cfg);

            var b = c.theme.beamColor;
            c.beam = GeneratedAssets.ParticleMaterial($"Rayo_Nivel{c.level}", new Color(b.r * 3f, b.g * 3f, b.b * 3f, 1f), true);
            var a = c.theme.accentColor;
            c.forceField = ForceFieldMaterial(c.level, a);
            c.accentGlow = GeneratedAssets.LitMaterial($"Brillo_Nivel{c.level}", a * 0.5f, null, a * 2.5f, 0.6f);

            // Materiales de respaldo (con textura, nunca blancos).
            var t = c.theme;
            c.fbRock = GeneratedAssets.TextureLit($"Respaldo_Roca_N{c.level}", t.fallbackPlatformColor * 0.7f, t.fallbackPlatformColor * 1.25f, 6f, c.level, Color.white);
            c.fbTop = GeneratedAssets.TextureLit($"Respaldo_Superficie_N{c.level}", t.fallbackTopColor * 0.75f, t.fallbackTopColor * 1.2f, 10f, c.level + 10, Color.white);
            c.fbWood = GeneratedAssets.TextureLit($"Respaldo_Madera_N{c.level}", t.fallbackObstacleColor * 0.7f, t.fallbackObstacleColor * 1.3f, 14f, c.level + 20, Color.white);
            c.fbMetal = GeneratedAssets.LitMaterial($"Respaldo_Metal_N{c.level}", new Color(0.35f, 0.38f, 0.45f), null, null, 0.7f);
            c.fbEnemy = GeneratedAssets.LitMaterial("Respaldo_Enemigo", new Color(0.55f, 0.12f, 0.12f), null, null, 0.6f);
            c.fbEnemyEyes = GeneratedAssets.LitMaterial("Respaldo_EnemigoOjos", new Color(1f, 0.3f, 0.1f), null, new Color(4f, 1f, 0.2f), 0.8f);
            c.fbPlayer = GeneratedAssets.LitMaterial("Respaldo_Jugador", new Color(0.15f, 0.35f, 0.7f), null, null, 0.5f);
            c.fbVisor = GeneratedAssets.LitMaterial("Respaldo_JugadorVisor", new Color(0.2f, 0.9f, 1f), null, new Color(0.4f, 2f, 2.5f), 0.9f);

            // Animaciones del jugador.
            if (cfg.playerModel != null)
            {
                var m = cfg.playerModel;
                string[] dirs = { "back", "left", "right", "strafe", "backward", "land" };
                var idle = GeneratedAssets.PrepareClip(Or(cfg.playerIdle, () => GeneratedAssets.FindClip(m, new[] { "idle", "stand" })), true, true);
                var walk = GeneratedAssets.PrepareClip(Or(cfg.playerWalk, () => GeneratedAssets.FindClip(m, new[] { "walk" }, dirs)), true, true);
                var run = GeneratedAssets.PrepareClip(Or(cfg.playerRun, () => GeneratedAssets.FindClip(m, new[] { "run", "sprint", "jog" }, dirs)), true, true);
                var jump = GeneratedAssets.PrepareClip(Or(cfg.playerJump, () => GeneratedAssets.FindClip(m, new[] { "jump", "inair", "falling", "fall" }, new[] { "land" })), false, false);
                if (idle != null || walk != null || run != null)
                    c.playerCtrl = GeneratedAssets.CreateCharacterAnimator("Jugador", idle, walk, run, 2f, 5f, jump, null, null);
                else c.warnings.Add("No se encontraron animaciones para el jugador (se usará su Animator original si lo tiene).");
            }

            // Animaciones del enemigo.
            if (cfg.enemyModel != null)
            {
                var m = cfg.enemyModel;
                string[] dirs = { "back", "left", "right", "strafe", "backward", "land" };
                var idle = GeneratedAssets.PrepareClip(Or(cfg.enemyIdle, () => GeneratedAssets.FindClip(m, new[] { "idle", "stand" })), true, true);
                var walk = GeneratedAssets.PrepareClip(Or(cfg.enemyWalk, () => GeneratedAssets.FindClip(m, new[] { "walk" }, dirs)), true, true);
                var run = GeneratedAssets.PrepareClip(Or(cfg.enemyRun, () => GeneratedAssets.FindClip(m, new[] { "run", "sprint", "jog" }, dirs)), true, true);
                var attack = GeneratedAssets.PrepareClip(Or(cfg.enemyAttack, () => GeneratedAssets.FindClip(m, new[] { "attack", "punch", "slash", "swipe", "strike" })), false, true);
                var die = GeneratedAssets.PrepareClip(Or(cfg.enemyDie, () => GeneratedAssets.FindClip(m, new[] { "death", "dying", "die", "dead" })), false, false);
                // Si el modelo es humanoide y no trae morir/atacar, se generan a partir de su pose de reposo.
                var avatar = GeneratedAssets.FindAvatar(m);
                bool humanoid = avatar != null && avatar.isHuman;
                var basePose = idle != null ? idle : walk;
                if (die == null && humanoid)
                {
                    die = HumanoidClips.Death($"{GeneratedAssets.AnimDir}/Morir_Generado.anim", basePose);
                    c.notes.Add("Se generó la animación 'Morir' para el enemigo (el modelo no traía una).");
                }
                if (attack == null && humanoid)
                    attack = HumanoidClips.Attack($"{GeneratedAssets.AnimDir}/Atacar_Generado.anim", basePose);
                c.enemyHasDie = die != null;
                c.enemyHasWalk = walk != null || run != null;
                if (!c.enemyHasWalk) c.warnings.Add("El enemigo no tiene animación de caminar/correr. Asigna una (p. ej. Mixamo 'Walking' en modo In Place).");
                if (!c.enemyHasDie) c.warnings.Add("El enemigo no tiene animación de morir. Asigna una (p. ej. Mixamo 'Dying').");
                if (idle != null || walk != null || run != null || die != null)
                    c.enemyCtrl = GeneratedAssets.CreateCharacterAnimator($"Enemigo_Nivel{c.level}", idle, walk, run, 1.4f, c.theme.enemyChaseSpeed, null, attack, die);
            }
        }

        static Material ForceFieldMaterial(int level, Color color)
        {
            string texPath = $"{GeneratedAssets.TexDir}/Rayas.png";
            if (!File.Exists(texPath))
            {
                var tex = new Texture2D(8, 64, TextureFormat.RGBA32, false);
                for (int y = 0; y < 64; y++)
                for (int x = 0; x < 8; x++)
                {
                    float a = 0.25f + 0.75f * Mathf.Pow(Mathf.Abs(Mathf.Sin(y / 64f * Mathf.PI * 4f)), 12f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
                var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            var m = GeneratedAssets.ParticleMaterial($"CampoEnergia_Nivel{level}", new Color(color.r * 1.2f, color.g * 1.2f, color.b * 1.2f, 0.09f), true);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetTextureScale("_BaseMap", new Vector2(1f, 2f));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------- Utilidades de ajuste ----------------

        static T Or<T>(T assigned, System.Func<T> fallback) where T : Object => assigned != null ? assigned : fallback();

        static bool WorldBounds(GameObject go, out Bounds b, bool allowFlat = false)
        {
            b = default;
            bool has = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || !r.enabled) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return has && b.size.x > 0.0001f && b.size.z > 0.0001f && (allowFlat || b.size.y > 0.0001f);
        }

        /// <summary>Instancia un prefab sin colisiones ni scripts (solo lo visual).</summary>
        static GameObject InstantiateVisual(GameObject prefab, Transform parent, bool keepColliders = false)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (go == null) go = Object.Instantiate(prefab, parent);
            if (PrefabUtility.IsPartOfPrefabInstance(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;

            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                    TryDestroy(mb);
            }
            foreach (var comp in go.GetComponentsInChildren<Component>(true))
            {
                if (comp == null) continue;
                if (comp is Rigidbody || comp is Joint || comp is CharacterController || comp is NavMeshAgent ||
                    comp is NavMeshObstacle || comp is Camera || comp is AudioListener)
                    TryDestroy(comp);
            }
            if (!keepColliders)
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) TryDestroy(col);
            return go;
        }

        static void TryDestroy(Object o)
        {
            if (o == null) return;
            try { Object.DestroyImmediate(o); }
            catch { /* dependencias: se intentará en la siguiente pasada */ }
        }

        static GameObject Pick(List<GameObject> list, int index, System.Random rng)
        {
            var valid = list.Where(g => g != null).ToList();
            if (valid.Count == 0) return null;
            return valid[(index + rng.Next(valid.Count)) % valid.Count];
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat, string name)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        // ---------------- Plataformas ----------------

        static GameObject BuildPlatform(Ctx c, PlacedPlatform p, Transform parent)
        {
            var theme = c.theme;
            var root = new GameObject($"Plataforma_{p.index:00}_{p.kind}");
            root.transform.SetParent(parent, false);
            root.transform.position = p.top;

            bool big = p.kind == PlatformKind.Arena || p.kind == PlatformKind.Inicio;
            var list = big && theme.arenaPlatformPrefabs.Any(g => g != null) ? theme.arenaPlatformPrefabs : theme.platformPrefabs;
            var prefab = Pick(list, p.index, c.rng);
            float thickness;

            if (prefab != null)
            {
                var container = new GameObject("Modelo").transform;
                container.SetParent(root.transform, false);
                var vis = InstantiateVisual(prefab, container, theme.colliderMode == PlatformColliderMode.CollidersDelPrefab);
                if (!WorldBounds(vis, out var b, true))
                {
                    c.warnings.Add($"El prefab {prefab.name} no tiene mallas visibles.");
                    Object.DestroyImmediate(container.gameObject);
                    thickness = FallbackPlatform(c, p, root.transform);
                }
                else
                {
                    // Girar 90° si así encaja mejor con la forma de la plataforma.
                    bool wantLongX = p.size.x > p.size.y * 1.15f, wantLongZ = p.size.y > p.size.x * 1.15f;
                    if ((wantLongX && b.size.z > b.size.x * 1.15f) || (wantLongZ && b.size.x > b.size.z * 1.15f))
                    {
                        vis.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                        WorldBounds(vis, out b, true);
                    }
                    float sx = p.size.x / b.size.x, sz = p.size.y / b.size.z;
                    bool flat = b.size.y < 0.05f; // losas planas: se dejan finas y la colisión toma el grosor mínimo
                    float thick = flat ? b.size.y : Mathf.Clamp(b.size.y * (sx + sz) * 0.5f, theme.thicknessRange.x, Mathf.Max(theme.thicknessRange.x, theme.thicknessRange.y));
                    container.localScale = new Vector3(sx, flat ? 1f : thick / b.size.y, sz);
                    WorldBounds(vis, out b, true);
                    container.localPosition = new Vector3(-(b.center.x - p.top.x), -(b.max.y - p.top.y) + theme.surfaceOffset, -(b.center.z - p.top.z));
                    thickness = Mathf.Max(b.size.y, theme.thicknessRange.x);

                    if (theme.colliderMode == PlatformColliderMode.MeshColliders)
                    {
                        foreach (var mf in vis.GetComponentsInChildren<MeshFilter>())
                            if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    }
                    else if (theme.colliderMode == PlatformColliderMode.CollidersDelPrefab && vis.GetComponentInChildren<Collider>() != null)
                    {
                        // se conservan
                    }
                    else
                    {
                        var box = root.AddComponent<BoxCollider>();
                        box.center = new Vector3(0f, -thickness * 0.5f, 0f);
                        box.size = new Vector3(p.size.x, thickness, p.size.y);
                    }
                }
            }
            else
            {
                c.fallbacks.Add($"plataformas (Nivel {c.level})");
                thickness = FallbackPlatform(c, p, root.transform);
            }

            AddUnderside(c, p, root.transform, thickness);
            root.transform.rotation = Quaternion.Euler(0f, p.yaw, 0f);
            return root;
        }

        /// <summary>Modelo decorativo bajo la plataforma (p. ej. una roca) para que parezca una isla flotante.</summary>
        static void AddUnderside(Ctx c, PlacedPlatform p, Transform root, float thickness)
        {
            var prefab = Pick(c.theme.platformUndersidePrefabs, p.index, c.rng);
            if (prefab == null) return;
            var container = new GameObject("Base").transform;
            container.SetParent(root, false);
            var vis = InstantiateVisual(prefab, container);
            if (!WorldBounds(vis, out var b)) { Object.DestroyImmediate(container.gameObject); return; }
            float k = c.theme.undersideScale;
            float depth = Mathf.Clamp(Mathf.Min(p.size.x, p.size.y) * 0.55f * k, 1.2f, 7f);
            container.localScale = new Vector3(p.size.x * 0.88f * k / b.size.x, depth / b.size.y, p.size.y * 0.88f * k / b.size.z);
            if (c.theme.flipUnderside) container.localRotation = Quaternion.Euler(180f, c.Rand(0f, 360f), 0f);
            WorldBounds(vis, out b);
            container.position += new Vector3(p.top.x - b.center.x, (p.top.y - thickness + 0.15f) - b.max.y, p.top.z - b.center.z);
        }

        static float FallbackPlatform(Ctx c, PlacedPlatform p, Transform root)
        {
            const float thick = 1.4f;
            Prim(PrimitiveType.Cube, root, new Vector3(0f, -0.15f - (thick - 0.3f) * 0.5f, 0f), new Vector3(p.size.x * 0.96f, thick - 0.3f, p.size.y * 0.96f), c.fbRock, "Base");
            Prim(PrimitiveType.Cube, root, new Vector3(0f, -0.15f, 0f), new Vector3(p.size.x, 0.3f, p.size.y), c.fbTop, "Superficie");
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -thick * 0.5f, 0f);
            box.size = new Vector3(p.size.x, thick, p.size.y);
            return thick;
        }

        static void SetupMovingPlatform(Ctx c, PlacedPlatform p, GameObject root)
        {
            var mp = root.AddComponent<MovingPlatform>();
            if (p.kind == PlatformKind.Ascensor)
            {
                mp.fromStart = true;
                mp.offset = Vector3.up * c.layout.elevatorRise;
                mp.period = c.layout.elevatorPeriod;
                mp.dwell = 0.18f;
            }
            else
            {
                mp.offset = p.heading * c.layout.movingAmplitude;
                mp.period = c.layout.movingPeriod;
                mp.phase = (p.index * 0.17f) % 1f;
            }
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            // Brillo inferior para distinguir las plataformas móviles.
            var glow = new GameObject("LuzInferior");
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0f, -1.5f, 0f);
            var l = glow.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c.theme.accentColor;
            l.range = 6f;
            l.intensity = 3f;
            l.shadows = LightShadows.None;
        }

        // ---------------- Obstáculos ----------------

        static void BuildObstacle(Ctx c, PlacedPlatform p, Transform parent, int n)
        {
            var theme = c.theme;
            int hits = p.obstacleHits;
            Vector3 dir = p.exitDir;
            dir.y = 0f;
            dir.Normalize();
            Vector3 perp = Vector3.Cross(Vector3.up, dir).normalized;
            float edge = p.Support(dir);
            float width = p.Support(perp) * 2f;

            var list = hits > 1 && theme.strongObstaclePrefabs.Any(g => g != null) ? theme.strongObstaclePrefabs : theme.obstaclePrefabs;
            var prefab = Pick(list, n, c.rng);

            var root = new GameObject($"Obstaculo_{n:00}_{hits}{(hits > 1 ? "rayos" : "rayo")}");
            root.transform.SetParent(parent, false);
            root.transform.position = p.top;
            var container = new GameObject("Modelo").transform;
            container.SetParent(root.transform, false);

            float h, w, d;
            if (prefab != null)
            {
                var vis = InstantiateVisual(prefab, container);
                if (!WorldBounds(vis, out var b))
                {
                    c.warnings.Add($"El obstáculo {prefab.name} no tiene mallas visibles.");
                    Object.DestroyImmediate(vis);
                    FallbackObstacle(c, container, hits, width, out h, out w, out d);
                }
                else
                {
                    if (b.size.x < b.size.z * 0.8f)
                    {
                        vis.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                        WorldBounds(vis, out b);
                    }
                    float targetH = hits > 1 ? 3.2f : 2.6f;
                    float s = targetH / b.size.y;
                    if (b.size.x * s > width * 0.92f) s = width * 0.92f / b.size.x;
                    var scale = new Vector3(s, s, s);
                    float hh = b.size.y * s;
                    if (hh < 2.2f) scale.y *= 2.2f / hh;            // siempre más alto que el salto del jugador
                    float ww = b.size.x * scale.x;
                    if (ww < width * 0.75f) scale.x *= Mathf.Min(width * 0.85f / ww, 2.2f); // cubrir el ancho del camino
                    float dd = b.size.z * scale.z;
                    if (dd > 2f) scale.z *= 2f / dd;
                    container.localScale = scale;
                    WorldBounds(vis, out b);
                    container.localPosition = new Vector3(-(b.center.x - p.top.x), -(b.min.y - p.top.y), -(b.center.z - p.top.z));
                    h = b.size.y; w = b.size.x; d = b.size.z;
                }
            }
            else
            {
                c.fallbacks.Add($"obstáculos (Nivel {c.level})");
                FallbackObstacle(c, container, hits, width, out h, out w, out d);
            }

            root.transform.position = p.top + dir * Mathf.Max(0.3f, edge - d * 0.5f - 0.15f);
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            // Zona de impacto del modelo.
            var hitBox = root.AddComponent<BoxCollider>();
            hitBox.center = new Vector3(0f, h * 0.5f, 0f);
            hitBox.size = new Vector3(w, h, Mathf.Max(0.4f, d));

            // Barrera: bloquea todo el ancho (y más) para que no se pueda rodear ni saltar.
            var barrier = new GameObject("Barrera");
            barrier.transform.SetParent(root.transform, false);
            var bc = barrier.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 3.5f, 0f);
            bc.size = new Vector3(width + 6f, 7f, 0.5f);

            if (c.cfg.showForceFields)
            {
                var ff = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ff.name = "CampoEnergia";
                Object.DestroyImmediate(ff.GetComponent<Collider>());
                ff.transform.SetParent(root.transform, false);
                ff.transform.localPosition = new Vector3(0f, 2.1f, 0f);
                ff.transform.localScale = new Vector3(width + 0.6f, 4.2f, 1f);
                var r = ff.GetComponent<MeshRenderer>();
                r.sharedMaterial = c.forceField;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            var navObs = root.AddComponent<NavMeshObstacle>();
            navObs.shape = NavMeshObstacleShape.Box;
            navObs.center = hitBox.center;
            navObs.size = hitBox.size;
            navObs.carving = true;

            var obs = root.AddComponent<DestructibleObstacle>();
            obs.hitsRequired = hits;
            obs.visual = container;
            obs.forceField = root.transform.Find("CampoEnergia")?.gameObject;
            obs.hitFxPrefab = c.fx.obstacleHit;
            obs.destroyFxPrefab = c.fx.obstacleDestroy;
            obs.hitClip = c.obstacleHit;
            obs.destroyClip = c.obstacleDestroy;
        }

        static void FallbackObstacle(Ctx c, Transform container, int hits, float width, out float h, out float w, out float d)
        {
            if (hits <= 1)
            {
                // Pila de cajas.
                w = Mathf.Min(width * 0.9f, 3.6f); h = 2.4f; d = 1.2f;
                Prim(PrimitiveType.Cube, container, new Vector3(-w * 0.25f, 0.6f, 0f), new Vector3(w * 0.48f, 1.2f, d), c.fbWood, "Caja");
                Prim(PrimitiveType.Cube, container, new Vector3(w * 0.25f, 0.6f, 0f), new Vector3(w * 0.48f, 1.2f, d), c.fbWood, "Caja");
                Prim(PrimitiveType.Cube, container, new Vector3(0f, 1.8f, 0f), new Vector3(w * 0.5f, 1.2f, d * 0.9f), c.fbWood, "Caja");
            }
            else
            {
                // Reja metálica.
                w = Mathf.Min(width * 0.92f, 4.5f); h = 3.2f; d = 0.5f;
                Prim(PrimitiveType.Cube, container, new Vector3(0f, h - 0.15f, 0f), new Vector3(w, 0.3f, d), c.fbMetal, "Travesano");
                Prim(PrimitiveType.Cube, container, new Vector3(0f, 0.15f, 0f), new Vector3(w, 0.3f, d), c.fbMetal, "Travesano");
                int bars = 7;
                for (int i = 0; i < bars; i++)
                {
                    float x = Mathf.Lerp(-w * 0.45f, w * 0.45f, i / (float)(bars - 1));
                    Prim(PrimitiveType.Cylinder, container, new Vector3(x, h * 0.5f, 0f), new Vector3(0.18f, h * 0.5f, 0.18f), c.fbWood, "Barrote");
                }
            }
        }

        // ---------------- Enemigos ----------------

        static void BuildEnemy(Ctx c, PlacedPlatform p, int k, int count, Transform parent, int n)
        {
            var cfg = c.cfg;
            float radius = count == 1 ? 0f : Mathf.Min(p.size.x, p.size.y) * 0.25f;
            float ang = 360f * k / Mathf.Max(1, count) + 30f;
            Vector3 pos = p.top + Quaternion.Euler(0f, p.yaw + ang, 0f) * Vector3.forward * radius;

            var root = new GameObject($"Enemigo_{n:00}");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            float height = cfg.enemyHeight;
            Animator animator = null;

            var models = new List<GameObject> { cfg.enemyModel };
            models.AddRange(cfg.extraEnemyModels);
            models = models.Where(g => g != null).ToList();
            var enemyModel = models.Count > 0 ? models[n % models.Count] : null;
            if (enemyModel != null)
            {
                var vis = InstantiateVisual(enemyModel, root.transform);
                if (WorldBounds(vis, out var b))
                {
                    float s = height / b.size.y;
                    vis.transform.localScale = vis.transform.localScale * s;
                    WorldBounds(vis, out b);
                    vis.transform.localPosition = new Vector3(-(b.center.x - pos.x), -(b.min.y - pos.y), -(b.center.z - pos.z));
                }
                animator = SetupAnimator(vis, enemyModel, c.enemyCtrl);
            }
            else
            {
                c.fallbacks.Add("enemigo (Cyborg Character)");
                FallbackCharacter(root.transform, height, c.fbEnemy, c.fbEnemyEyes, true);
            }

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, height * 0.5f, 0f);
            col.height = height;
            col.radius = 0.4f;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f;
            agent.height = height;
            agent.speed = c.theme.enemyChaseSpeed;
            agent.angularSpeed = 600f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 1.1f;
            agent.autoBraking = true;

            var ai = root.AddComponent<EnemyAI>();
            ai.animator = animator;
            ai.maxHealth = c.theme.enemyHealth;
            ai.chaseSpeed = c.theme.enemyChaseSpeed;
            ai.attackDamage = c.theme.enemyDamage;
            ai.detectionRange = c.theme.enemyDetection;
            ai.patrolRadius = Mathf.Clamp(Mathf.Min(p.size.x, p.size.y) * 0.25f, 0.8f, 4f);
            ai.hitFxPrefab = c.fx.enemyHit;
            ai.deathFxPrefab = c.fx.enemyDeath;
            ai.deathClip = c.enemyDeath;
            ai.attackClip = c.enemyAttack;

            root.transform.rotation = Quaternion.LookRotation(-p.heading, Vector3.up);
        }

        static Animator SetupAnimator(GameObject vis, GameObject sourceModel, RuntimeAnimatorController ctrl)
        {
            var animator = vis.GetComponentInChildren<Animator>();
            if (animator == null)
            {
                animator = vis.AddComponent<Animator>();
                animator.avatar = GeneratedAssets.FindAvatar(sourceModel);
            }
            if (ctrl != null) animator.runtimeAnimatorController = ctrl;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.GetComponent<AnimationEventSink>() == null) animator.gameObject.AddComponent<AnimationEventSink>();
            return animator;
        }

        static void FallbackCharacter(Transform root, float height, Material body, Material accent, bool enemy)
        {
            float k = height / 1.8f;
            Prim(PrimitiveType.Capsule, root, new Vector3(0f, 0.75f * k, 0f), new Vector3(0.7f, 0.75f, 0.55f) * k, body, "Cuerpo");
            Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.55f * k, 0f), new Vector3(0.45f, 0.45f, 0.45f) * k, body, "Cabeza");
            Prim(PrimitiveType.Cube, root, new Vector3(0f, 1.58f * k, 0.18f * k), new Vector3(enemy ? 0.32f : 0.36f, 0.09f, 0.12f) * k, accent, enemy ? "Ojos" : "Visor");
            Prim(PrimitiveType.Capsule, root, new Vector3(-0.42f * k, 0.95f * k, 0f), new Vector3(0.18f, 0.38f, 0.18f) * k, body, "BrazoI");
            Prim(PrimitiveType.Capsule, root, new Vector3(0.42f * k, 0.95f * k, 0f), new Vector3(0.18f, 0.38f, 0.18f) * k, body, "BrazoD");
        }

        // ---------------- Jugador, cámara y sistemas ----------------

        static GameObject BuildPlayer(Ctx c, PlacedPlatform start)
        {
            var cfg = c.cfg;
            var root = new GameObject("Jugador") { tag = "Player" };
            root.transform.position = start.top + Vector3.up * 0.05f;
            float height = cfg.playerHeight;
            Animator animator = null;

            if (cfg.playerModel != null)
            {
                var vis = InstantiateVisual(cfg.playerModel, root.transform);
                if (WorldBounds(vis, out var b))
                {
                    float s = height / b.size.y;
                    vis.transform.localScale = vis.transform.localScale * s;
                    WorldBounds(vis, out b);
                    var pos = root.transform.position;
                    vis.transform.localPosition = new Vector3(-(b.center.x - pos.x), -(b.min.y - pos.y), -(b.center.z - pos.z));
                }
                animator = SetupAnimator(vis, cfg.playerModel, c.playerCtrl);
            }
            else
            {
                c.fallbacks.Add("jugador");
                FallbackCharacter(root.transform, height, c.fbPlayer, c.fbVisor, false);
            }
            SetLayerRecursive(root, IgnoreRaycastLayer);

            var cc = root.AddComponent<CharacterController>();
            cc.height = height;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, height * 0.5f + 0.02f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;
            cc.minMoveDistance = 0f;

            var muzzle = new GameObject("PuntoDisparo").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = new Vector3(0.3f, height * 0.72f, 0.55f);
            muzzle.gameObject.layer = IgnoreRaycastLayer;

            var health = root.AddComponent<PlayerHealth>();
            health.hurtClip = c.hurt;

            var pc = root.AddComponent<PlayerController>();
            pc.animator = animator;
            pc.jumpClip = c.jump;

            var shooter = root.AddComponent<PlayerShooter>();
            shooter.muzzle = muzzle;
            shooter.beamMaterial = c.beam;
            shooter.beamColor = c.theme.beamColor;
            shooter.muzzleFxPrefab = c.fx.muzzle;
            shooter.impactFxPrefab = c.fx.impact;
            shooter.shootClip = c.shoot;
            shooter.impactClip = c.impact;

            root.transform.rotation = Quaternion.LookRotation(start.exitDir, Vector3.up);
            return root;
        }

        static Camera BuildCamera(Ctx c, GameObject player)
        {
            var go = new GameObject("CamaraPrincipal") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 800f;
            cam.clearFlags = CameraClearFlags.Skybox;
            go.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var tpc = go.AddComponent<ThirdPersonCamera>();
            tpc.target = player.transform;
            go.transform.position = player.transform.position - player.transform.forward * 5.5f + Vector3.up * 2.6f;
            go.transform.LookAt(player.transform.position + Vector3.up * 1.6f);
            return cam;
        }

        static void BuildSystems(Ctx c, List<PlacedPlatform> plats, GameObject player, Camera cam)
        {
            var go = new GameObject("Sistema");
            var gm = go.AddComponent<GameManager>();
            gm.levelDisplayName = c.theme.displayName;
            gm.nextSceneName = c.level == 1 ? c.cfg.level2.sceneName : "";
            gm.firstSceneName = c.cfg.level1.sceneName;
            gm.obstaclePoints = c.cfg.obstaclePoints;
            gm.killY = plats.Min(p => p.top.y) - 12f;
            gm.restartFromFirstLevel = c.cfg.restartFromFirstLevel;
            gm.player = player.transform;
            gm.playerHealth = player.GetComponent<PlayerHealth>();
            gm.playerController = player.GetComponent<PlayerController>();
            gm.playerCamera = cam.GetComponent<ThirdPersonCamera>();
            gm.gameOverClip = c.gameOver;
            gm.levelCompleteClip = c.levelComplete;

            var am = go.AddComponent<AudioManager>();
            am.music = c.music;

            var hud = go.AddComponent<HUD>();
            hud.accentColor = c.theme.accentColor;
            hud.healthBarPrefab = Or(c.cfg.healthBarPrefab, FindHealthBarPrefab);
            hud.lowHealthClip = Or(c.cfg.lowHealthClip, () => FindNear<AudioClip>(hud.healthBarPrefab, "beep"));
            if (hud.healthBarPrefab == null) c.fallbacks.Add("barra de vida (asset ProgressBar)");
        }

        /// <summary>Busca en el proyecto el prefab de barra de progreso (componente ProgressBar).</summary>
        static GameObject FindHealthBarPrefab()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (go != null && go.GetComponent<ProgressBar>() != null) return go;
            }
            return null;
        }

        static T FindNear<T>(Object anchor, string keyword) where T : Object
        {
            if (anchor == null) return null;
            var dir = Path.GetDirectoryName(AssetDatabase.GetAssetPath(anchor))?.Replace('\\', '/');
            if (string.IsNullOrEmpty(dir)) return null;
            foreach (var guid in AssetDatabase.FindAssets($"{keyword} t:{typeof(T).Name}", new[] { dir }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) return asset;
            }
            return null;
        }

        // ---------------- Decoración ----------------

        static void Decorate(Ctx c, PlacedPlatform p, Transform parent)
        {
            var list = c.theme.decorationPrefabs.Where(g => g != null).ToList();
            if (list.Count == 0) return;

            var spots = new List<(Vector3 local, float maxH, float maxW)>();
            float hx = p.size.x * 0.5f, hz = p.size.y * 0.5f;
            if (p.kind == PlatformKind.Arena || p.kind == PlatformKind.Inicio)
            {
                float m = 0.9f;
                spots.Add((new Vector3(hx - m, 0, hz - m), 3.5f, 2f));
                spots.Add((new Vector3(-hx + m, 0, hz - m), 3.5f, 2f));
                spots.Add((new Vector3(hx - m, 0, -hz + m), 3.5f, 2f));
                spots.Add((new Vector3(-hx + m, 0, -hz + m), 3.5f, 2f));
                if (p.kind == PlatformKind.Arena)
                {
                    spots.Add((new Vector3(hx - m, 0, 0), 2.5f, 1.5f));
                    spots.Add((new Vector3(-hx + m, 0, 0), 2.5f, 1.5f));
                }
            }
            else if (c.rng.NextDouble() < 0.75)
            {
                float side = c.rng.NextDouble() < 0.5 ? -1f : 1f;
                spots.Add((new Vector3(side * (hx - 0.55f), 0, c.Rand(-hz * 0.3f, hz * 0.3f)), 1.8f, 0.9f));
            }

            var rot = Quaternion.Euler(0f, p.yaw, 0f);
            foreach (var (local, maxH, maxW) in spots)
            {
                var prefab = list[c.rng.Next(list.Count)];
                var holder = new GameObject("Deco_" + prefab.name).transform;
                holder.SetParent(parent, false);
                Vector3 world = p.top + rot * local;
                holder.position = world;
                var vis = InstantiateVisual(prefab, holder);
                if (!WorldBounds(vis, out var b)) { Object.DestroyImmediate(holder.gameObject); continue; }
                float s = Mathf.Min(maxH * c.Rand(0.7f, 1f) / b.size.y, maxW / Mathf.Max(b.size.x, b.size.z), 1.5f); // objetos pequeños: casi a su tamaño real
                vis.transform.localScale *= s;
                WorldBounds(vis, out b);
                vis.transform.localPosition = new Vector3(-(b.center.x - world.x), -(b.min.y - world.y), -(b.center.z - world.z));
                holder.rotation = Quaternion.Euler(0f, c.Rand(0f, 360f), 0f);
            }
        }

        static void Background(Ctx c, Bounds level)
        {
            var list = c.theme.backgroundPrefabs.Where(g => g != null).ToList();
            if (list.Count == 0) return;
            var parent = new GameObject("Fondo").transform;
            float baseR = Mathf.Max(level.extents.x, level.extents.z);
            for (int i = 0; i < 20; i++)
            {
                var prefab = list[i % list.Count];
                float ang = i / 20f * Mathf.PI * 2f + c.Rand(-0.1f, 0.1f);
                float r = baseR + c.Rand(45f, 110f);
                Vector3 pos = level.center + new Vector3(Mathf.Cos(ang) * r, c.Rand(-45f, 15f), Mathf.Sin(ang) * r);
                var holder = new GameObject("Fondo_" + prefab.name).transform;
                holder.SetParent(parent, false);
                holder.position = pos;
                var vis = InstantiateVisual(prefab, holder);
                if (!WorldBounds(vis, out var b)) { Object.DestroyImmediate(holder.gameObject); continue; }
                float s = c.Rand(10f, 26f) / Mathf.Max(b.size.x, b.size.y, b.size.z);
                vis.transform.localScale *= s;
                WorldBounds(vis, out b);
                vis.transform.localPosition = new Vector3(-(b.center.x - pos.x), -(b.center.y - pos.y), -(b.center.z - pos.z));
                holder.rotation = Quaternion.Euler(0f, c.Rand(0f, 360f), 0f);
            }
        }

        static void AccentLight(Ctx c, PlacedPlatform p, Transform platform)
        {
            var go = new GameObject("LuzAcento");
            go.transform.SetParent(platform, false);
            go.transform.localPosition = new Vector3(0f, p.kind == PlatformKind.Arena ? 4f : 2.5f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c.theme.accentColor;
            l.range = p.kind == PlatformKind.Arena ? 16f : 9f;
            l.intensity = p.kind == PlatformKind.Arena ? 4f : 2.5f;
            l.shadows = LightShadows.None;
        }

        // ---------------- Ambiente ----------------

        static void SetupEnvironment(Ctx c, Bounds level, string sceneDir)
        {
            var t = c.theme;
            var sunGo = new GameObject("Sol");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = t.sunColor;
            sun.intensity = t.sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(t.sunRotation);

            RenderSettings.skybox = t.skybox != null ? t.skybox : GeneratedAssets.Skybox($"Cielo_Nivel{c.level}", t);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = t.ambientSky;
            RenderSettings.ambientEquatorColor = t.ambientEquator;
            RenderSettings.ambientGroundColor = t.ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = t.fogColor;
            RenderSettings.fogDensity = t.fogDensity;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            var ls = new LightingSettings { name = "Iluminacion", bakedGI = false, realtimeGI = false };
            AssetDatabase.CreateAsset(ls, $"{sceneDir}/Iluminacion.lighting");
            Lightmapping.lightingSettings = ls;

            var probeGo = new GameObject("SondaReflejos");
            probeGo.transform.position = level.center;
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = level.size + new Vector3(60f, 60f, 60f);
            probe.resolution = 128;

            // Post-procesado.
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, $"{sceneDir}/PostProcesado.asset");
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.value = t.bloomIntensity;
            bloom.threshold.value = 1f;
            bloom.scatter.value = 0.65f;
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.Neutral;
            var ca = profile.Add<ColorAdjustments>(true);
            ca.saturation.value = 12f;
            ca.contrast.value = 8f;
            ca.postExposure.value = c.level == 1 ? 0.1f : 0.25f;
            ca.colorFilter.value = t.colorFilter;
            ca.hueShift.overrideState = false;
            var vig = profile.Add<Vignette>(true);
            vig.intensity.value = 0.28f;
            vig.smoothness.value = 0.45f;
            vig.center.overrideState = false;
            vig.color.overrideState = false;
            vig.rounded.overrideState = false;
            foreach (var comp in profile.components)
            {
                comp.name = comp.GetType().Name;
                AssetDatabase.AddObjectToAsset(comp, profile);
            }
            EditorUtility.SetDirty(profile);

            var volGo = new GameObject("PostProcesado");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
        }

        static void UpdateBuildSettings(ProjectBuildConfig cfg)
        {
            var scenes = new List<EditorBuildSettingsScene>();
            foreach (var t in new[] { cfg.level1, cfg.level2 })
            {
                string path = $"{ScenesDir}/{t.sceneName}.unity";
                if (File.Exists(path)) scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ---------------- Conversión de materiales a URP ----------------

        static readonly string[] BuiltinShaders = { "Standard", "Standard (Specular setup)", "Autodesk Interactive" };

        static bool NeedsUpgrade(Shader s)
        {
            if (s == null) return false;
            string n = s.name;
            return BuiltinShaders.Contains(n) || n.StartsWith("Legacy Shaders/") || n.StartsWith("Mobile/") ||
                   n.StartsWith("Nature/") || n.StartsWith("Particles/") || n.StartsWith("Unlit/");
        }

        public static int UpgradeMaterials(GameObject prefab)
        {
            if (prefab == null) return 0;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return 0;
            int count = 0;
            var done = new HashSet<Material>();
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || !done.Add(m) || !NeedsUpgrade(m.shader)) continue;
                if (!AssetDatabase.IsOpenForEdit(m) || AssetDatabase.GetAssetPath(m).EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                {
                    // Materiales embebidos en el FBX: no se pueden editar directamente.
                    continue;
                }
                Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Vector2 tiling = m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : Vector2.one;
                Vector2 offset = m.HasProperty("_MainTex") ? m.GetTextureOffset("_MainTex") : Vector2.zero;
                Color color = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                float bumpScale = m.HasProperty("_BumpScale") ? m.GetFloat("_BumpScale") : 1f;
                Texture metalMap = m.HasProperty("_MetallicGlossMap") ? m.GetTexture("_MetallicGlossMap") : null;
                float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                bool specularSetup = m.shader.name.Contains("Specular");
                Texture specMap = m.HasProperty("_SpecGlossMap") ? m.GetTexture("_SpecGlossMap") : null;
                Color specColor = m.HasProperty("_SpecColor") ? m.GetColor("_SpecColor") : new Color(0.2f, 0.2f, 0.2f);
                float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : m.HasProperty("_Shininess") ? m.GetFloat("_Shininess") : 0.3f;
                Texture occl = m.HasProperty("_OcclusionMap") ? m.GetTexture("_OcclusionMap") : null;
                Texture emisMap = m.HasProperty("_EmissionMap") ? m.GetTexture("_EmissionMap") : null;
                Color emis = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                bool emissive = m.IsKeywordEnabled("_EMISSION") && (emis.maxColorComponent > 0.01f);
                float mode = m.HasProperty("_Mode") ? m.GetFloat("_Mode") : 0f;
                float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;
                string oldName = m.shader.name;
                bool legacyCutout = oldName.Contains("Cutout") || oldName.Contains("Leaves") || (oldName.StartsWith("Particles/") && main != null && m.HasProperty("_Cutoff"));
                bool legacyTransparent = (oldName.Contains("Transparent") || (oldName.StartsWith("Particles/") && !legacyCutout)) && !legacyCutout;
                if (m.HasProperty("_Mode") && oldName.StartsWith("Particles/") && mode == 1f) legacyCutout = true;

                m.shader = lit;
                m.SetTexture("_BaseMap", main);
                m.SetTextureScale("_BaseMap", tiling);
                m.SetTextureOffset("_BaseMap", offset);
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", Mathf.Clamp01(gloss));
                m.SetFloat("_Metallic", metallic);
                if (specularSetup)
                {
                    m.SetFloat("_WorkflowMode", 0f);
                    m.EnableKeyword("_SPECULAR_SETUP");
                    m.SetColor("_SpecColor", specColor);
                    if (specMap != null) { m.SetTexture("_SpecGlossMap", specMap); m.EnableKeyword("_SPECGLOSSMAP"); }
                }
                if (bump != null) { m.SetTexture("_BumpMap", bump); m.SetFloat("_BumpScale", bumpScale); m.EnableKeyword("_NORMALMAP"); }
                if (metalMap != null) { m.SetTexture("_MetallicGlossMap", metalMap); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                if (occl != null) { m.SetTexture("_OcclusionMap", occl); m.EnableKeyword("_OCCLUSIONMAP"); }
                if (emissive)
                {
                    m.SetTexture("_EmissionMap", emisMap);
                    m.SetColor("_EmissionColor", emis);
                    m.EnableKeyword("_EMISSION");
                }
                if (mode == 1f || legacyCutout)
                {
                    m.SetFloat("_AlphaClip", 1f);
                    m.SetFloat("_Cutoff", cutoff);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.renderQueue = (int)RenderQueue.AlphaTest;
                }
                else if (mode >= 2f || legacyTransparent)
                {
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_Blend", 0f);
                    m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = (int)RenderQueue.Transparent;
                }
                EditorUtility.SetDirty(m);
                count++;
            }
            return count;
        }
    }
}
