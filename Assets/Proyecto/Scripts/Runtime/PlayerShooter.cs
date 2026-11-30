using UnityEngine;
using UnityEngine.InputSystem;

namespace Proyecto
{
    /// <summary>
    /// Disparo de rayos (Raycast) hacia el centro de la pantalla con clic izquierdo.
    /// Dibuja el rayo, genera partículas y sonido en el impacto y daña a obstáculos/enemigos.
    /// </summary>
    public class PlayerShooter : MonoBehaviour
    {
        public Camera aimCamera;
        public Transform muzzle;
        public float range = 90f;
        public float fireInterval = 0.2f;
        public float damage = 1f;
        public LayerMask hitMask = ~(1 << 2);

        [Header("Rayo")]
        public Material beamMaterial;
        public Color beamColor = new Color(0.2f, 0.9f, 1f, 1f);
        public float beamWidth = 0.09f;
        public float beamDuration = 0.09f;

        [Header("Efectos (sistemas de partículas)")]
        public GameObject muzzleFxPrefab;
        public GameObject impactFxPrefab;

        [Header("Sonidos")]
        public AudioClip shootClip;
        public AudioClip impactClip;

        PlayerController controller;
        AnimatorBridge anim;
        float nextFire;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            anim = new AnimatorBridge(GetComponentInChildren<Animator>());
        }

        void Start()
        {
            if (aimCamera == null) aimCamera = Camera.main;
            if (muzzle == null) muzzle = transform;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm != null && !gm.IsPlaying) return;
            if (controller != null && !controller.InputEnabled) return;
            if (Cursor.lockState != CursorLockMode.Locked) return;
            var mouse = Mouse.current;
            if (mouse == null || aimCamera == null) return;

            if (mouse.leftButton.isPressed && Time.time >= nextFire) Fire();
        }

        void Fire()
        {
            nextFire = Time.time + fireInterval;

            // 1) Rayo desde la cámara al centro de la pantalla para saber a qué apunta el jugador.
            Ray aim = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            float skip = Mathf.Max(0f, Vector3.Dot(transform.position - aim.origin, aim.direction) - 0.5f);
            aim.origin += aim.direction * skip;
            Vector3 target = aim.GetPoint(range);
            bool camHit = Physics.Raycast(aim, out var cameraHit, range, hitMask, QueryTriggerInteraction.Ignore);
            if (camHit) target = cameraHit.point;

            if (controller != null) controller.FaceAim(aim.direction);
            anim.Trigger("Shoot");

            // 2) Rayo real desde el arma hasta el punto apuntado.
            Vector3 origin = muzzle.position;
            Vector3 toTarget = target - origin;
            float dist = toTarget.magnitude;
            RaycastHit hit = default;
            bool didHit = false;
            if (dist > 0.01f)
                didHit = Physics.Raycast(origin, toTarget / dist, out hit, dist + 0.3f, hitMask, QueryTriggerInteraction.Ignore);
            if (!didHit && camHit)
            {
                hit = cameraHit;
                didHit = true;
            }
            Vector3 end = didHit ? hit.point : target;

            BeamEffect.Spawn(origin, end, beamMaterial, beamColor, beamWidth, beamDuration, didHit);
            FxUtil.Spawn(muzzleFxPrefab, origin, Quaternion.LookRotation(end - origin), 1.5f);
            AudioManager.Play(shootClip, origin, 0.7f, 0.2f);

            if (!didHit) return;

            FxUtil.Spawn(impactFxPrefab, hit.point, Quaternion.LookRotation(hit.normal), 2.5f);
            AudioManager.Play(impactClip, hit.point, 0.8f);

            var damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable != null && damageable.IsAlive) damageable.TakeHit(damage, hit.point, hit.normal);
        }
    }
}
