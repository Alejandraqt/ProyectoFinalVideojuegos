using UnityEngine;

namespace Proyecto
{
    /// <summary>Rayo visible (LineRenderer) que se desvanece rápidamente, con destello de luz en el impacto.</summary>
    public class BeamEffect : MonoBehaviour
    {
        LineRenderer line;
        Light flash;
        float life, t, width, flashIntensity;
        Color color;

        public static void Spawn(Vector3 from, Vector3 to, Material material, Color color, float width, float duration, bool impactLight)
        {
            var go = new GameObject("Rayo");
            var b = go.AddComponent<BeamEffect>();
            b.life = Mathf.Max(0.02f, duration);
            b.width = width;
            b.color = color;

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.sharedMaterial = material;
            lr.numCapVertices = 4;
            lr.widthMultiplier = width;
            lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.8f));
            lr.startColor = color;
            lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            b.line = lr;

            if (impactLight)
            {
                var lgo = new GameObject("Destello");
                lgo.transform.SetParent(go.transform, false);
                lgo.transform.position = to - (to - from).normalized * 0.3f;
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = color;
                l.range = 5f;
                l.intensity = 4f;
                l.shadows = LightShadows.None;
                b.flash = l;
                b.flashIntensity = l.intensity;
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(1f - t / life);
            line.widthMultiplier = width * k;
            var c = color;
            c.a = k;
            line.startColor = c;
            line.endColor = c;
            if (flash != null) flash.intensity = flashIntensity * k;
            if (t >= life * 1.5f) Destroy(gameObject);
        }
    }
}
