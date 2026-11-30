using UnityEngine;
using UnityEngine.InputSystem;

namespace Proyecto
{
    /// <summary>
    /// Cámara orbital en tercera persona controlada con el ratón, con desplazamiento "sobre el hombro"
    /// y colisión para no atravesar paredes. Esc libera el cursor, clic lo vuelve a capturar.
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 pivotOffset = new Vector3(0f, 1.6f, 0f);
        public float distance = 5.5f;
        public float minDistance = 1.2f;
        public float shoulderOffset = 0.55f;
        [Tooltip("Grados por píxel de movimiento del ratón.")]
        public float sensitivity = 0.12f;
        public bool invertY;
        public float minPitch = -30f;
        public float maxPitch = 65f;
        public float collisionRadius = 0.25f;
        public LayerMask collisionMask = ~(1 << 2);

        [HideInInspector] public bool followPosition = true;

        float yaw, pitch = 15f;
        float currentDistance;
        Vector3 smoothedPivot;

        void Start()
        {
            if (target != null)
            {
                yaw = target.eulerAngles.y;
                smoothedPivot = target.position + pivotOffset;
            }
            currentDistance = distance;
            SetCursorLocked(true);
        }

        static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            var gm = GameManager.Instance;
            bool victory = gm != null && gm.State == GameState.Victory;

            if (kb != null && kb.escapeKey.wasPressedThisFrame) SetCursorLocked(false);
            else if (!victory && mouse != null && Cursor.lockState != CursorLockMode.Locked && mouse.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);

            if (Cursor.lockState == CursorLockMode.Locked && mouse != null)
            {
                Vector2 d = mouse.delta.ReadValue() * sensitivity;
                yaw += d.x;
                pitch += invertY ? d.y : -d.y;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }

            if (target == null) return;

            if (!followPosition)
            {
                // El jugador cayó: la cámara se queda quieta y lo mira caer.
                var look = Quaternion.LookRotation(target.position + Vector3.up - transform.position);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-5f * dt));
                return;
            }

            Vector3 pivotTarget = target.position + pivotOffset;
            smoothedPivot = Vector3.Lerp(smoothedPivot, pivotTarget, 1f - Mathf.Exp(-18f * dt));

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 origin = smoothedPivot + rot * Vector3.right * shoulderOffset;
            Vector3 back = rot * Vector3.back;

            float wanted = distance;
            if (Physics.SphereCast(smoothedPivot, collisionRadius, (origin + back * distance - smoothedPivot).normalized,
                    out var hit, Vector3.Distance(smoothedPivot, origin + back * distance), collisionMask, QueryTriggerInteraction.Ignore))
            {
                wanted = Mathf.Max(minDistance, hit.distance - 0.1f);
            }
            currentDistance = wanted < currentDistance ? wanted : Mathf.Lerp(currentDistance, wanted, 1f - Mathf.Exp(-4f * dt));

            transform.position = origin + back * currentDistance;
            transform.rotation = rot;
        }
    }
}
