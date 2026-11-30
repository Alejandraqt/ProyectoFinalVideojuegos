using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Proyecto.EditorTools
{
    /// <summary>
    /// Genera animaciones humanoides (músculos de Mecanim) a partir de la pose de reposo de un clip existente.
    /// Se usan cuando el personaje no trae animación de morir o de atacar.
    /// </summary>
    public static class HumanoidClips
    {
        static readonly Regex IkCurve = new(@"^(Left|Right)(Foot|Hand)[TQ]\.|^Motion[TQ]\.");

        class Pose : Dictionary<string, float>
        {
            public Pose() { }
            public Pose(Pose other) : base(other) { }
            public void Shift(string muscle, float delta) => this[muscle] = Mathf.Clamp(Get(muscle) + delta, -1.5f, 1.5f);
            public void Set(string muscle, float value) => this[muscle] = value;
            public float Get(string muscle) => TryGetValue(muscle, out var v) ? v : 0f;
        }

        static Pose BasePose(AnimationClip idle)
        {
            var pose = new Pose();
            foreach (var m in HumanTrait.MuscleName) pose[m] = 0f;
            pose["RootT.x"] = 0f; pose["RootT.y"] = 1f; pose["RootT.z"] = 0f;
            pose["RootQ.x"] = 0f; pose["RootQ.y"] = 0f; pose["RootQ.z"] = 0f; pose["RootQ.w"] = 1f;
            if (idle == null) return pose;
            foreach (var b in AnimationUtility.GetCurveBindings(idle))
            {
                if (b.type != typeof(Animator) || IkCurve.IsMatch(b.propertyName)) continue;
                var curve = AnimationUtility.GetEditorCurve(idle, b);
                if (curve != null && curve.length > 0) pose[b.propertyName] = curve.Evaluate(0f);
            }
            return pose;
        }

        static Quaternion RootQ(Pose p) => new Quaternion(p.Get("RootQ.x"), p.Get("RootQ.y"), p.Get("RootQ.z"), p.Get("RootQ.w"));

        static void SetRootQ(Pose p, Quaternion q)
        {
            p["RootQ.x"] = q.x; p["RootQ.y"] = q.y; p["RootQ.z"] = q.z; p["RootQ.w"] = q.w;
        }

        static void LimbBoth(Pose p, string muscle, float delta)
        {
            p.Shift("Left " + muscle, delta);
            p.Shift("Right " + muscle, delta);
        }

        static AnimationClip Save(string path, string name, List<(float time, Pose pose)> keys, bool loop)
        {
            var clip = new AnimationClip { name = name, frameRate = 30f };
            var names = keys.SelectMany(k => k.pose.Keys).Distinct();
            foreach (var n in names)
            {
                var curve = new AnimationCurve(keys.Select(k => new Keyframe(k.time, k.pose.Get(n))).ToArray());
                for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), n), curve);
            }
            var s = AnimationUtility.GetAnimationClipSettings(clip);
            s.loopTime = loop;
            s.loopBlendOrientation = true;   // "Bake into pose": la caída se ve aunque no haya root motion
            s.loopBlendPositionY = true;
            s.loopBlendPositionXZ = true;
            s.keepOriginalOrientation = true;
            s.keepOriginalPositionY = true;
            s.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, s);

            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        /// <summary>Se doblan las rodillas y cae de espaldas al suelo.</summary>
        public static AnimationClip Death(string path, AnimationClip idle)
        {
            var p0 = BasePose(idle);
            var q0 = RootQ(p0);
            float y0 = p0.Get("RootT.y");
            float z0 = p0.Get("RootT.z");

            // 1) Impacto: se encoge y arquea un poco hacia atrás.
            var p1 = new Pose(p0);
            LimbBoth(p1, "Lower Leg Stretch", -0.6f);
            LimbBoth(p1, "Upper Leg Front-Back", 0.25f);
            p1.Shift("Spine Front-Back", -0.35f);
            p1.Shift("Chest Front-Back", -0.3f);
            p1.Shift("Head Nod Down-Up", -0.4f);
            LimbBoth(p1, "Arm Down-Up", 0.35f);
            LimbBoth(p1, "Arm Front-Back", 0.3f);
            LimbBoth(p1, "Forearm Stretch", -0.3f);
            p1.Set("RootT.y", y0 * 0.82f);
            p1.Set("RootT.z", z0 - 0.08f);
            SetRootQ(p1, Quaternion.Euler(-12f, 0f, 0f) * q0);

            // 2) Cayendo de rodillas hacia atrás.
            var p2 = new Pose(p1);
            LimbBoth(p2, "Lower Leg Stretch", -0.3f);
            p2.Set("RootT.y", y0 * 0.5f);
            p2.Set("RootT.z", z0 - 0.35f);
            SetRootQ(p2, Quaternion.Euler(-45f, 0f, 0f) * q0);

            // 3) Tendido en el suelo.
            var p3 = new Pose(p0);
            LimbBoth(p3, "Lower Leg Stretch", -0.25f);
            LimbBoth(p3, "Upper Leg Front-Back", 0.2f);
            p3.Shift("Left Upper Leg In-Out", 0.25f);
            p3.Shift("Right Upper Leg In-Out", 0.15f);
            p3.Shift("Spine Front-Back", 0.1f);
            p3.Shift("Head Nod Down-Up", 0.35f);
            p3.Shift("Head Turn Left-Right", 0.4f);
            LimbBoth(p3, "Arm Down-Up", 0.55f);
            LimbBoth(p3, "Arm Front-Back", -0.2f);
            LimbBoth(p3, "Forearm Stretch", -0.2f);
            p3.Set("RootT.y", 0.17f);
            p3.Set("RootT.z", z0 - 0.75f);
            SetRootQ(p3, Quaternion.Euler(-86f, 0f, 0f) * q0);

            // 4) Pequeño rebote final.
            var p4 = new Pose(p3);
            p4.Set("RootT.y", 0.2f);
            SetRootQ(p4, Quaternion.Euler(-82f, 0f, 0f) * q0);

            return Save(path, "Morir_Generado", new List<(float, Pose)>
            {
                (0f, p0), (0.18f, p1), (0.55f, p2), (0.95f, p3), (1.08f, p4), (1.25f, new Pose(p3)), (2f, new Pose(p3)),
            }, false);
        }

        /// <summary>Puñetazo con el brazo derecho.</summary>
        public static AnimationClip Attack(string path, AnimationClip idle)
        {
            var p0 = BasePose(idle);

            var wind = new Pose(p0);
            wind.Shift("Right Arm Front-Back", 0.4f);   // brazo atrás (positivo = hacia atrás)
            wind.Shift("Right Arm Down-Up", 0.2f);
            wind.Shift("Right Forearm Stretch", -0.8f);
            wind.Shift("Spine Twist Left-Right", 0.35f);
            wind.Shift("Chest Twist Left-Right", 0.25f);
            wind.Shift("Left Arm Front-Back", -0.4f);
            wind.Shift("Left Forearm Stretch", -0.6f);

            var hit = new Pose(p0);
            hit.Shift("Right Arm Front-Back", -0.9f);   // golpe hacia delante
            hit.Shift("Right Arm Down-Up", 0.55f);
            hit.Shift("Right Forearm Stretch", 0.6f);
            hit.Shift("Spine Twist Left-Right", -0.35f);
            hit.Shift("Chest Twist Left-Right", -0.3f);
            hit.Shift("Spine Front-Back", 0.2f);
            hit.Shift("Left Arm Front-Back", -0.3f);
            hit.Shift("Left Forearm Stretch", -0.6f);

            return Save(path, "Atacar_Generado", new List<(float, Pose)>
            {
                (0f, p0), (0.18f, wind), (0.3f, hit), (0.42f, new Pose(hit)), (0.75f, new Pose(p0)),
            }, false);
        }
    }
}
