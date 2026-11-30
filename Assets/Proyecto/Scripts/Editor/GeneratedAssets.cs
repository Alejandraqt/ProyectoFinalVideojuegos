using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Proyecto.EditorTools
{
    /// <summary>
    /// Crea (una sola vez) los recursos de respaldo: sonidos WAV, materiales, prefabs de partículas
    /// y controladores de animación.
    /// </summary>
    public static class GeneratedAssets
    {
        public const string Root = "Assets/Proyecto/Generado";
        public const string AudioDir = Root + "/Audio";
        public const string MatDir = Root + "/Materiales";
        public const string FxDir = Root + "/Efectos";
        public const string AnimDir = Root + "/Animaciones";
        public const string TexDir = Root + "/Texturas";

        public static void EnsureFolders()
        {
            foreach (var path in new[] { "Assets/Proyecto", Root, AudioDir, MatDir, FxDir, AnimDir, TexDir, "Assets/Scenes" })
            {
                if (AssetDatabase.IsValidFolder(path)) continue;
                string parent = Path.GetDirectoryName(path).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
            }
        }

        // ---------------- Audio ----------------

        public static AudioClip Clip(AudioClip assigned, string name, System.Func<float[]> synth, bool music = false)
        {
            if (assigned != null) return assigned;
            string path = $"{AudioDir}/{name}.wav";
            if (!File.Exists(path))
            {
                ProceduralAudio.WriteWav(path, synth());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                if (music && AssetImporter.GetAtPath(path) is AudioImporter ai)
                {
                    var s = ai.defaultSampleSettings;
                    s.loadType = AudioClipLoadType.CompressedInMemory;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = 0.6f;
                    ai.defaultSampleSettings = s;
                    ai.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        public static void DeleteGeneratedAudio()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));
        }

        // ---------------- Texturas y materiales ----------------

        static Texture2D SoftDot()
        {
            string path = $"{TexDir}/PuntoSuave.png";
            if (!File.Exists(path))
            {
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Texture2D NoiseTexture(string name, Color a, Color b, float scale, int seed)
        {
            string path = $"{TexDir}/{name}.png";
            if (!File.Exists(path))
            {
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
                float ox = seed * 13.37f, oy = seed * 7.77f;
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // Ruido periódico (se repite sin costuras) con varias octavas.
                    float v = 0f, amp = 0.55f, freq = scale;
                    for (int o = 0; o < 4; o++)
                    {
                        float u = (float)x / n * Mathf.PI * 2f, w = (float)y / n * Mathf.PI * 2f;
                        v += amp * Mathf.PerlinNoise(ox + Mathf.Cos(u) * freq + Mathf.Sin(w) * 0.3f, oy + Mathf.Sin(u) * freq + Mathf.Cos(w) * freq);
                        amp *= 0.5f;
                        freq *= 2f;
                    }
                    tex.SetPixel(x, y, Color.Lerp(a, b, Mathf.Clamp01(v)));
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material SaveMaterial(Material m, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = m.shader;
                existing.CopyPropertiesFromMaterial(m);
                existing.shaderKeywords = m.shaderKeywords;
                existing.renderQueue = m.renderQueue;
                Object.DestroyImmediate(m);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        public static Material ParticleMaterial(string name, Color tint, bool additive)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", SoftDot());
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_BLENDMODE_ADD"); // no-op en versiones que no lo usan
            m.renderQueue = (int)RenderQueue.Transparent;
            return SaveMaterial(m, $"{MatDir}/{name}.mat");
        }

        public static Material LitMaterial(string name, Color color, Texture2D tex = null, Color? emission = null, float smoothness = 0.25f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_MainTex", tex);
            }
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return SaveMaterial(m, $"{MatDir}/{name}.mat");
        }

        public static Material TextureLit(string name, Color a, Color b, float scale, int seed, Color tint)
        {
            var tex = NoiseTexture("Tex_" + name, a, b, scale, seed);
            return LitMaterial(name, tint, tex);
        }

        public static Material Skybox(string name, LevelTheme theme)
        {
            var m = new Material(Shader.Find("Skybox/Procedural")) { name = name };
            m.SetFloat("_SunDisk", 2f);
            m.SetFloat("_SunSize", 0.045f);
            m.SetFloat("_SunSizeConvergence", 6f);
            m.SetFloat("_AtmosphereThickness", theme.skyThickness);
            m.SetColor("_SkyTint", theme.skyTint);
            m.SetColor("_GroundColor", theme.skyGround);
            m.SetFloat("_Exposure", theme.skyExposure);
            return SaveMaterial(m, $"{MatDir}/{name}.mat");
        }

        // ---------------- Prefabs de partículas ----------------

        public class FxSet
        {
            public GameObject muzzle, impact, obstacleHit, obstacleDestroy, enemyHit, enemyDeath;
        }

        public static FxSet Effects(ProjectBuildConfig cfg, bool forceRebuild = false)
        {
            var add = ParticleMaterial("Particula_Aditiva", new Color(2.2f, 2.2f, 2.2f, 1f), true);
            var alpha = ParticleMaterial("Particula_Humo", new Color(1f, 1f, 1f, 1f), false);
            return new FxSet
            {
                muzzle = cfg.muzzleFx != null ? cfg.muzzleFx : FxPrefab("FX_Disparo", forceRebuild, go =>
                {
                    Burst(go, add, 14, 0.12f, 0.25f, 4f, 0.25f, new Color(0.5f, 1f, 1f), new Color(0.1f, 0.5f, 1f), ParticleSystemShapeType.Cone, 12f, 0f, stretch: true);
                }),
                impact = cfg.impactFx != null ? cfg.impactFx : FxPrefab("FX_Impacto", forceRebuild, go =>
                {
                    Burst(go, add, 26, 0.2f, 0.45f, 7f, 0.12f, new Color(1f, 0.95f, 0.5f), new Color(1f, 0.45f, 0.1f), ParticleSystemShapeType.Cone, 35f, 1.2f, stretch: true);
                    Burst(Child(go, "Destello"), add, 2, 0.08f, 0.12f, 0f, 1.1f, new Color(0.6f, 0.95f, 1f), new Color(0.3f, 0.7f, 1f), ParticleSystemShapeType.Sphere, 0f, 0f);
                }),
                obstacleHit = cfg.obstacleHitFx != null ? cfg.obstacleHitFx : FxPrefab("FX_GolpeObstaculo", forceRebuild, go =>
                {
                    Burst(go, alpha, 18, 0.5f, 0.9f, 4f, 0.22f, new Color(0.55f, 0.4f, 0.28f), new Color(0.35f, 0.25f, 0.18f), ParticleSystemShapeType.Cone, 40f, 2f);
                    Burst(Child(go, "Chispas"), add, 20, 0.25f, 0.5f, 8f, 0.1f, new Color(1f, 0.8f, 0.3f), new Color(1f, 0.3f, 0.05f), ParticleSystemShapeType.Cone, 45f, 1.5f, stretch: true);
                }),
                obstacleDestroy = cfg.obstacleDestroyFx != null ? cfg.obstacleDestroyFx : FxPrefab("FX_Explosion", forceRebuild, go =>
                {
                    Burst(go, add, 30, 0.35f, 0.7f, 3.5f, 1.4f, new Color(1f, 0.75f, 0.25f), new Color(0.9f, 0.2f, 0.05f), ParticleSystemShapeType.Sphere, 0f, -0.1f, radius: 0.8f);
                    Burst(Child(go, "Chispas"), add, 70, 0.5f, 1.2f, 14f, 0.15f, new Color(1f, 0.9f, 0.4f), new Color(1f, 0.35f, 0.05f), ParticleSystemShapeType.Sphere, 0f, 1.5f, stretch: true, radius: 0.5f);
                    Burst(Child(go, "Escombros"), alpha, 40, 1.0f, 1.8f, 9f, 0.3f, new Color(0.45f, 0.32f, 0.22f), new Color(0.3f, 0.22f, 0.15f), ParticleSystemShapeType.Sphere, 0f, 2.2f, radius: 0.6f);
                    Burst(Child(go, "Humo"), alpha, 25, 1.4f, 2.6f, 2f, 2.2f, new Color(0.3f, 0.28f, 0.3f, 0.7f), new Color(0.15f, 0.14f, 0.16f, 0f), ParticleSystemShapeType.Sphere, 0f, -0.15f, radius: 1f);
                }),
                enemyHit = cfg.enemyHitFx != null ? cfg.enemyHitFx : FxPrefab("FX_GolpeEnemigo", forceRebuild, go =>
                {
                    Burst(go, add, 24, 0.2f, 0.5f, 6f, 0.13f, new Color(0.5f, 1f, 1f), new Color(0.2f, 0.4f, 1f), ParticleSystemShapeType.Cone, 50f, 0.8f, stretch: true);
                }),
                enemyDeath = cfg.enemyDeathFx != null ? cfg.enemyDeathFx : FxPrefab("FX_MuerteEnemigo", forceRebuild, go =>
                {
                    Burst(go, add, 90, 0.5f, 1.2f, 9f, 0.14f, new Color(0.4f, 1f, 1f), new Color(0.7f, 0.2f, 1f), ParticleSystemShapeType.Sphere, 0f, 0.4f, stretch: true, radius: 0.6f);
                    Burst(Child(go, "Nucleo"), add, 12, 0.4f, 0.7f, 1.5f, 1.6f, new Color(0.6f, 0.9f, 1f), new Color(0.6f, 0.2f, 1f), ParticleSystemShapeType.Sphere, 0f, -0.2f, radius: 0.5f);
                    Burst(Child(go, "Humo"), alpha, 20, 1.2f, 2.2f, 1.6f, 1.6f, new Color(0.25f, 0.22f, 0.35f, 0.7f), new Color(0.1f, 0.08f, 0.15f, 0f), ParticleSystemShapeType.Sphere, 0f, -0.1f, radius: 0.7f);
                }),
            };
        }

        static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        static GameObject FxPrefab(string name, bool forceRebuild, System.Action<GameObject> build)
        {
            string path = $"{FxDir}/{name}.prefab";
            if (!forceRebuild)
            {
                var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (existing != null) return existing;
            }
            var go = new GameObject(name);
            build(go);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        static void Burst(GameObject go, Material mat, int count, float lifeMin, float lifeMax, float speed, float size,
            Color c1, Color c2, ParticleSystemShapeType shapeType, float angle, float gravity, bool stretch = false, float radius = 0.05f)
        {
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(count * 2, 50);
            main.stopAction = ParticleSystemStopAction.None; // FxUtil.Spawn destruye el objeto al terminar

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = shapeType;
            shape.angle = angle;
            shape.radius = radius;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.Lerp(c2, Color.black, 0.2f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            bool grows = gravity < 0f;
            sol.size = new ParticleSystem.MinMaxCurve(1f, grows
                ? new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.4f))
                : new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.1f)));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.04f;
                r.lengthScale = 1.5f;
            }
            else r.renderMode = ParticleSystemRenderMode.Billboard;
        }

        // ---------------- Animación ----------------

        static readonly string[] Ignore = { "__preview__" };

        /// <summary>Busca un clip por palabras clave cerca del modelo (misma carpeta y carpeta raíz del paquete).</summary>
        public static AnimationClip FindClip(GameObject model, string[] keywords, string[] exclude = null)
        {
            if (model == null) return null;
            string modelPath = AssetDatabase.GetAssetPath(model);
            if (string.IsNullOrEmpty(modelPath)) return null;
            string folder = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            var parts = folder.Split('/');
            string packageRoot = parts.Length >= 2 ? parts[0] + "/" + parts[1] : folder;

            var candidates = new List<(AnimationClip clip, int score)>();
            var seen = new HashSet<string>();
            foreach (var f in new[] { folder, packageRoot })
            {
                if (!AssetDatabase.IsValidFolder(f)) continue;
                var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { f })
                    .Concat(AssetDatabase.FindAssets("t:Model", new[] { f }));
                foreach (var guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!seen.Add(path)) continue;
                    foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())
                    {
                        if (Ignore.Any(i => clip.name.StartsWith(i))) continue;
                        string n = (clip.name + " " + Path.GetFileNameWithoutExtension(path)).ToLowerInvariant();
                        if (exclude != null && exclude.Any(e => n.Contains(e))) continue;
                        int k = System.Array.FindIndex(keywords, kw => n.Contains(kw));
                        if (k < 0) continue;
                        int score = 100 - k * 10 + CommonPrefix(path, modelPath);
                        candidates.Add((clip, score));
                    }
                }
            }
            return candidates.OrderByDescending(c => c.score).Select(c => c.clip).FirstOrDefault();
        }

        static int CommonPrefix(string a, string b)
        {
            int i = 0;
            while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
            return i;
        }

        /// <summary>Ajusta bucle y "bake into pose" del clip para que la animación no se desplace sola.</summary>
        public static AnimationClip PrepareClip(AnimationClip clip, bool loop, bool bakeHeight)
        {
            if (clip == null) return null;
            string path = AssetDatabase.GetAssetPath(clip);
            string clipName = clip.name;
            try
            {
                if (path.EndsWith(".anim"))
                {
                    var s = AnimationUtility.GetAnimationClipSettings(clip);
                    if (s.loopTime != loop)
                    {
                        s.loopTime = loop;
                        AnimationUtility.SetAnimationClipSettings(clip, s);
                        EditorUtility.SetDirty(clip);
                    }
                    return clip;
                }
                if (AssetImporter.GetAtPath(path) is ModelImporter mi)
                {
                    var clips = mi.clipAnimations;
                    if (clips == null || clips.Length == 0) clips = mi.defaultClipAnimations;
                    bool changed = false;
                    for (int i = 0; i < clips.Length; i++)
                    {
                        var c = clips[i];
                        if (c.name != clipName) continue;
                        if (c.loopTime != loop || !c.lockRootRotation || !c.lockRootPositionXZ || c.lockRootHeightY != bakeHeight)
                        {
                            c.loopTime = loop;
                            c.lockRootRotation = true;
                            c.keepOriginalOrientation = true;
                            c.lockRootPositionXZ = true;
                            c.keepOriginalPositionXZ = true;
                            c.lockRootHeightY = bakeHeight;
                            c.keepOriginalPositionY = true;
                            clips[i] = c;
                            changed = true;
                        }
                    }
                    if (changed)
                    {
                        mi.clipAnimations = clips;
                        mi.SaveAndReimport();
                        var reloaded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName);
                        if (reloaded != null) return reloaded;
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"No se pudo ajustar el clip {clipName}: {e.Message}");
            }
            return clip;
        }

        public static AnimatorController CreateCharacterAnimator(string name, AnimationClip idle, AnimationClip walk, AnimationClip run,
            float walkSpeed, float runSpeed, AnimationClip jump, AnimationClip attack, AnimationClip die)
        {
            string path = $"{AnimDir}/{name}.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var sm = ctrl.layers[0].stateMachine;

            var loco = ctrl.CreateBlendTreeInController("Locomocion", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            var moving = walk != null ? walk : run;
            if (idle != null) tree.AddChild(idle, 0f);
            else if (moving != null) tree.AddChild(moving, 0f);
            if (walk != null) tree.AddChild(walk, walkSpeed);
            if (run != null) tree.AddChild(run, runSpeed);
            if (walk != null && run == null) tree.AddChild(walk, runSpeed); // camina más rápido en vez de quedarse sin animación
            sm.defaultState = loco;

            if (jump != null)
            {
                ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
                var ps = ctrl.parameters;
                foreach (var p in ps) if (p.name == "Grounded") p.defaultBool = true;
                ctrl.parameters = ps;

                var air = sm.AddState("Aire");
                air.motion = jump;
                var toAir = loco.AddTransition(air);
                toAir.hasExitTime = false;
                toAir.duration = 0.1f;
                toAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
                var toGround = air.AddTransition(loco);
                toGround.hasExitTime = false;
                toGround.duration = 0.12f;
                toGround.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
            }

            if (attack != null)
            {
                ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
                var atk = sm.AddState("Atacar");
                atk.motion = attack;
                var toAtk = loco.AddTransition(atk);
                toAtk.hasExitTime = false;
                toAtk.duration = 0.08f;
                toAtk.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
                var back = atk.AddTransition(loco);
                back.hasExitTime = true;
                back.exitTime = 0.85f;
                back.duration = 0.15f;
            }

            if (die != null)
            {
                ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
                var dieState = sm.AddState("Morir");
                dieState.motion = die;
                var t = sm.AddAnyStateTransition(dieState);
                t.hasExitTime = false;
                t.duration = 0.1f;
                t.canTransitionToSelf = false;
                t.AddCondition(AnimatorConditionMode.If, 0f, "Die");
            }

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        /// <summary>Avatar del FBX de origen del modelo (para añadir un Animator si el prefab no lo trae).</summary>
        public static Avatar FindAvatar(GameObject model)
        {
            if (model == null) return null;
            var existing = model.GetComponentInChildren<Animator>(true);
            if (existing != null && existing.avatar != null) return existing.avatar;
            var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(model);
            if (source == null) source = model;
            string path = AssetDatabase.GetAssetPath(source);
            if (string.IsNullOrEmpty(path)) return null;
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        }
    }
}
