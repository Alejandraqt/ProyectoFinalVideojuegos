using UnityEngine;

namespace Proyecto
{
    /// <summary>
    /// Datos que sobreviven al cambio de escena (puntaje acumulado entre niveles).
    /// </summary>
    public static class GameSession
    {
        public static int Score;
        public static int ScoreAtLevelStart;

        public static void ResetAll()
        {
            Score = 0;
            ScoreAtLevelStart = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => ResetAll();
    }

    /// <summary>Cualquier cosa que pueda recibir el impacto de un rayo.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeHit(float damage, Vector3 point, Vector3 normal);
    }

    public static class FxUtil
    {
        public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, float lifetime = 4f)
        {
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, position, rotation);
            Object.Destroy(go, lifetime);
            return go;
        }
    }

    /// <summary>
    /// Acceso seguro a los parámetros de un Animator: si el parámetro no existe no hace nada
    /// (así los scripts funcionan con cualquier modelo/controlador).
    /// </summary>
    public class AnimatorBridge
    {
        readonly Animator animator;
        readonly System.Collections.Generic.Dictionary<int, AnimatorControllerParameterType> parameters = new();

        public AnimatorBridge(Animator animator)
        {
            this.animator = animator;
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (var p in animator.parameters) parameters[p.nameHash] = p.type;
        }

        public bool Has(string name) => parameters.ContainsKey(Animator.StringToHash(name));

        public void SetFloat(string name, float value)
        {
            int h = Animator.StringToHash(name);
            if (parameters.TryGetValue(h, out var t) && t == AnimatorControllerParameterType.Float) animator.SetFloat(h, value);
        }

        public void SetBool(string name, bool value)
        {
            int h = Animator.StringToHash(name);
            if (parameters.TryGetValue(h, out var t) && t == AnimatorControllerParameterType.Bool) animator.SetBool(h, value);
        }

        public void Trigger(string name)
        {
            int h = Animator.StringToHash(name);
            if (!parameters.TryGetValue(h, out var t)) return;
            if (t == AnimatorControllerParameterType.Trigger) animator.SetTrigger(h);
            else if (t == AnimatorControllerParameterType.Bool) animator.SetBool(h, true);
        }
    }
}
