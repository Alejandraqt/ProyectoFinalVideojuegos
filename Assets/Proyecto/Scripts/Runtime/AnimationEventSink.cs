using UnityEngine;

namespace Proyecto
{
    /// <summary>
    /// Receptor vacío para eventos de animación que traen algunos assets (OnFootstep, OnLand...),
    /// evita errores "AnimationEvent has no receiver".
    /// </summary>
    public class AnimationEventSink : MonoBehaviour
    {
        public void OnFootstep(AnimationEvent e) { }
        public void OnLand(AnimationEvent e) { }
        public void FootR() { }
        public void FootL() { }
        public void Hit() { }
        public void Shoot() { }
    }
}
