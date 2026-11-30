using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Proyecto
{
    /// <summary>
    /// Enemigo con NavMeshAgent: patrulla, persigue al jugador caminando cuando lo detecta,
    /// le quita vida al alcanzarlo y reproduce la animación de morir al ser destruido por los rayos.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyAI : MonoBehaviour, IDamageable
    {
        [Header("Vida")]
        public float maxHealth = 3f;

        [Header("Comportamiento")]
        public float detectionRange = 22f;
        public float attackRange = 1.7f;
        public float attackInterval = 1f;
        public int attackDamage = 10;
        public float patrolSpeed = 1.4f;
        public float chaseSpeed = 3.2f;
        public float patrolRadius = 3f;

        [Header("Referencias")]
        public Animator animator;
        public GameObject hitFxPrefab;
        public GameObject deathFxPrefab;
        public AudioClip hitClip;
        public AudioClip deathClip;
        public AudioClip attackClip;
        public float corpseTime = 4f;

        public bool IsAlive => !dead;

        NavMeshAgent agent;
        AnimatorBridge anim;
        Transform player;
        PlayerHealth playerHealth;
        WorldHealthBar bar;
        Vector3 home;
        float health, nextAttack, nextRepath, nextPatrol, staggerTimer;
        bool dead, inRange;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            anim = new AnimatorBridge(animator);
            health = maxHealth;
        }

        void Start()
        {
            if (GameManager.Instance != null) GameManager.Instance.RegisterEnemy();
            var p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                player = p.transform;
                playerHealth = p.GetComponent<PlayerHealth>();
            }

            if (NavMesh.SamplePosition(transform.position, out var hit, 4f, NavMesh.AllAreas))
                agent.Warp(hit.position);
            home = transform.position;
            nextPatrol = Time.time + Random.Range(0.5f, 2.5f);

            bar = WorldHealthBar.Create(transform, new Vector3(0f, agent.height + 0.45f, 0f), new Color(0.95f, 0.2f, 0.25f), null, 1.1f);
        }

        void Update()
        {
            if (dead) return;

            var gm = GameManager.Instance;
            if ((gm != null && !gm.IsPlaying) || !agent.isOnNavMesh || player == null)
            {
                if (agent.isOnNavMesh) agent.isStopped = true;
                anim.SetFloat("Speed", 0f);
                return;
            }

            if (staggerTimer > 0f) staggerTimer -= Time.deltaTime;

            Vector3 toPlayer = player.position - transform.position;
            float dy = Mathf.Abs(toPlayer.y);
            toPlayer.y = 0f;
            float flat = toPlayer.magnitude;
            bool playerAlive = playerHealth == null || !playerHealth.IsDead;

            if (playerAlive && flat <= detectionRange && dy < 8f)
            {
                agent.speed = chaseSpeed;
                if (flat <= attackRange && dy < 1.6f)
                {
                    // Alcanzó al jugador: se detiene, lo mira y ataca a intervalos.
                    agent.isStopped = true;
                    if (!inRange)
                    {
                        inRange = true;
                        nextAttack = Mathf.Max(nextAttack, Time.time + 0.35f);
                    }
                    if (toPlayer.sqrMagnitude > 0.001f)
                        transform.rotation = Quaternion.RotateTowards(transform.rotation,
                            Quaternion.LookRotation(toPlayer.normalized), 540f * Time.deltaTime);
                    if (Time.time >= nextAttack)
                    {
                        nextAttack = Time.time + attackInterval;
                        anim.Trigger("Attack");
                        AudioManager.Play(attackClip, transform.position, 0.8f);
                        if (playerHealth != null) playerHealth.TakeDamage(attackDamage);
                    }
                }
                else
                {
                    inRange = false;
                    agent.isStopped = staggerTimer > 0f;
                    if (Time.time >= nextRepath)
                    {
                        nextRepath = Time.time + 0.2f;
                        Vector3 dest = player.position;
                        if (NavMesh.SamplePosition(player.position, out var h, 4f, NavMesh.AllAreas)) dest = h.position;
                        agent.SetDestination(dest);
                    }
                }
            }
            else
            {
                // Patrulla tranquila alrededor de su punto de inicio.
                inRange = false;
                agent.speed = patrolSpeed;
                agent.isStopped = staggerTimer > 0f;
                if (!agent.pathPending && agent.remainingDistance < 0.4f && Time.time >= nextPatrol)
                {
                    nextPatrol = Time.time + Random.Range(2f, 4.5f);
                    Vector2 r = Random.insideUnitCircle * patrolRadius;
                    if (NavMesh.SamplePosition(home + new Vector3(r.x, 0f, r.y), out var h, 2f, NavMesh.AllAreas))
                        agent.SetDestination(h.position);
                }
            }

            anim.SetFloat("Speed", agent.isStopped ? 0f : agent.velocity.magnitude);
        }

        public void TakeHit(float damage, Vector3 point, Vector3 normal)
        {
            if (dead) return;
            health -= damage;
            staggerTimer = 0.15f;
            detectionRange = Mathf.Max(detectionRange, 45f); // Si le disparan, se enfada y persigue desde más lejos.
            FxUtil.Spawn(hitFxPrefab, point, Quaternion.LookRotation(normal), 2.5f);
            AudioManager.Play(hitClip, point, 0.8f);
            if (bar != null) bar.SetFraction(health / maxHealth);
            if (health <= 0f) Die();
        }

        void Die()
        {
            dead = true;
            if (agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            agent.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (bar != null) Destroy(bar.gameObject);

            bool hasDieAnim = anim.Has("Die");
            anim.SetFloat("Speed", 0f);
            anim.Trigger("Die");

            Vector3 center = transform.position + Vector3.up * (agent.height * 0.5f);
            FxUtil.Spawn(deathFxPrefab, center, Quaternion.identity, 5f);
            AudioManager.Play(deathClip, center, 1f);
            if (GameManager.Instance != null) GameManager.Instance.EnemyKilled();

            StartCoroutine(DeathRoutine(hasDieAnim));
        }

        IEnumerator DeathRoutine(bool hasDieAnim)
        {
            if (!hasDieAnim)
            {
                // Sin animación de morir: el modelo se desploma hacia atrás.
                Quaternion from = transform.rotation;
                Quaternion to = from * Quaternion.Euler(-85f, 0f, 0f);
                for (float t = 0f; t < 0.6f; t += Time.deltaTime)
                {
                    float k = t / 0.6f;
                    transform.rotation = Quaternion.Slerp(from, to, k * k);
                    yield return null;
                }
                transform.rotation = to;
            }

            yield return new WaitForSeconds(Mathf.Max(0.5f, corpseTime - 1.2f));

            // Se hunde en la plataforma y desaparece.
            Vector3 start = transform.position;
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                transform.position = start + Vector3.down * (1.8f * t / 1.2f);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
