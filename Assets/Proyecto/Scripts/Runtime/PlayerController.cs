using UnityEngine;
using UnityEngine.InputSystem;

namespace Proyecto
{
    public class PlayerController : MonoBehaviour
    {
        [Header("Movimiento")]
        public float moveSpeed = 5f;
        public float sprintSpeed = 7.5f;
        public float groundAcceleration = 40f;
        public float airAcceleration = 16f;
        public float turnSpeed = 720f;

        [Header("Salto")]
        public float jumpHeight = 1.6f;
        public float gravity = -22f;
        public float maxFallSpeed = 40f;
        public float coyoteTime = 0.12f;
        public float jumpBufferTime = 0.15f;

        [Header("Referencias")]
        public Transform cameraTransform;
        public Animator animator;
        public AudioClip jumpClip;

        public bool InputEnabled = true;
        public bool IsGrounded { get; private set; }
        public Vector3 PlanarVelocity => planarVelocity;

        CharacterController cc;
        AnimatorBridge anim;
        Vector3 planarVelocity;
        float verticalVelocity;
        float lastGroundedTime = -10f;
        float lastJumpPressedTime = -10f;
        float aimLockTimer;
        Quaternion aimRotation;
        const int IgnoreRaycastLayer = 2;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            anim = new AnimatorBridge(animator);
        }

        void Start()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
            anim.SetFloat("MotionSpeed", 1f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 input = Vector2.zero;
            bool sprint = false, jumpPressed = false;

            var kb = Keyboard.current;
            if (InputEnabled && kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
                sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                jumpPressed = kb.spaceKey.wasPressedThisFrame;
            }
            input = Vector2.ClampMagnitude(input, 1f);

            // Dirección relativa a la cámara.
            Vector3 fwd = Vector3.forward, right = Vector3.right;
            if (cameraTransform != null)
            {
                fwd = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up).normalized;
            }
            Vector3 desired = (fwd * input.y + right * input.x) * (sprint ? sprintSpeed : moveSpeed);

            bool grounded = cc.isGrounded;
            if (grounded) lastGroundedTime = Time.time;
            IsGrounded = Time.time - lastGroundedTime < 0.1f;

            float accel = grounded ? groundAcceleration : airAcceleration;
            planarVelocity = Vector3.MoveTowards(planarVelocity, desired, accel * dt);

            if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;

            if (jumpPressed) lastJumpPressedTime = Time.time;
            bool canJump = Time.time - lastGroundedTime <= coyoteTime && verticalVelocity <= 0.1f;
            if (Time.time - lastJumpPressedTime <= jumpBufferTime && canJump)
            {
                verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
                lastJumpPressedTime = -10f;
                lastGroundedTime = -10f;
                IsGrounded = false;
                anim.Trigger("Jump");
                AudioManager.Play(jumpClip, transform.position, 0.5f, 0.3f);
            }

            verticalVelocity = Mathf.Max(verticalVelocity + gravity * dt, -maxFallSpeed);

            Vector3 platformDelta = GetPlatformDelta(grounded);
            Vector3 motion = (planarVelocity + Vector3.up * verticalVelocity) * dt + platformDelta;
            var flags = cc.Move(motion);
            if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f) verticalVelocity = 0f;

            // Rotación: hacia donde apunta si acaba de disparar, si no hacia donde se mueve.
            if (aimLockTimer > 0f)
            {
                aimLockTimer -= dt;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, aimRotation, turnSpeed * 2f * dt);
            }
            else if (desired.sqrMagnitude > 0.01f)
            {
                var targetRot = Quaternion.LookRotation(desired.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * dt);
            }

            float speed = new Vector3(planarVelocity.x, 0f, planarVelocity.z).magnitude;
            anim.SetFloat("Speed", speed);
            anim.SetBool("Grounded", IsGrounded);
            anim.SetBool("FreeFall", !IsGrounded && verticalVelocity < -3f);
            anim.SetFloat("VerticalSpeed", verticalVelocity);
            if (IsGrounded) anim.SetBool("Jump", false);
        }

        Vector3 GetPlatformDelta(bool grounded)
        {
            if (!grounded && Time.time - lastGroundedTime > 0.05f) return Vector3.zero;
            Vector3 origin = transform.position + Vector3.up * 0.3f;
            if (Physics.Raycast(origin, Vector3.down, out var hit, 0.7f, ~(1 << IgnoreRaycastLayer), QueryTriggerInteraction.Ignore))
            {
                var mp = hit.collider.GetComponentInParent<MovingPlatform>();
                if (mp != null) return mp.Delta;
            }
            return Vector3.zero;
        }

        /// <summary>Gira al personaje inmediatamente hacia la dirección de disparo.</summary>
        public void FaceAim(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            aimRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = aimRotation;
            aimLockTimer = 0.35f;
        }
    }
}
