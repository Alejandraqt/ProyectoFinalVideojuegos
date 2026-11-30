using UnityEngine;

namespace Proyecto
{
    /// <summary>Vida del jugador (se muestra en números en el HUD).</summary>
    public class PlayerHealth : MonoBehaviour
    {
        public int maxHealth = 100;
        public AudioClip hurtClip;
        [Tooltip("Tiempo de invulnerabilidad después de recibir daño.")]
        public float invulnerableTime = 0.4f;

        public int Current { get; private set; }
        public bool IsDead => Current <= 0;

        float lastHitTime = -10f;

        void Awake() => Current = maxHealth;

        public void TakeDamage(int amount)
        {
            if (IsDead) return;
            var gm = GameManager.Instance;
            if (gm != null && !gm.IsPlaying) return;
            if (Time.time - lastHitTime < invulnerableTime) return;
            lastHitTime = Time.time;

            Current = Mathf.Max(0, Current - amount);
            AudioManager.Play(hurtClip, transform.position, 0.9f, 0.2f);
            if (HUD.Instance != null) HUD.Instance.FlashDamage();

            if (Current <= 0 && gm != null) gm.PlayerDied();
        }
    }
}
