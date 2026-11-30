using UnityEngine;

namespace Proyecto
{
    /// <summary>
    /// Plataforma que se mueve de forma periódica. El jugador lee <see cref="Delta"/>
    /// para desplazarse junto con ella.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class MovingPlatform : MonoBehaviour
    {
        [Tooltip("Desplazamiento máximo respecto a la posición inicial.")]
        public Vector3 offset = new Vector3(0f, 0f, 2f);
        public float period = 4f;
        [Tooltip("Desfase (0..1) para que varias plataformas no se muevan iguales.")]
        [Range(0f, 1f)] public float phase;
        [Tooltip("Falso: oscila alrededor del inicio (-offset..+offset). Verdadero: va del inicio a inicio+offset (ascensor).")]
        public bool fromStart;
        [Tooltip("Fracción del ciclo que se queda quieta en cada extremo (solo con 'fromStart').")]
        [Range(0f, 0.4f)] public float dwell = 0.15f;

        public Vector3 Delta { get; private set; }

        Vector3 origin;

        void Awake() => origin = transform.position;

        void Update()
        {
            float t = (Time.time / Mathf.Max(0.1f, period) + phase) * Mathf.PI * 2f;
            Vector3 target;
            if (fromStart)
            {
                float k = 0.5f - 0.5f * Mathf.Cos(t);
                k = Mathf.Clamp01((k - dwell) / Mathf.Max(0.01f, 1f - 2f * dwell));
                k = k * k * (3f - 2f * k);
                target = origin + offset * k;
            }
            else
            {
                target = origin + offset * Mathf.Sin(t);
            }
            Delta = target - transform.position;
            transform.position = target;
            Physics.SyncTransforms();
        }
    }
}
