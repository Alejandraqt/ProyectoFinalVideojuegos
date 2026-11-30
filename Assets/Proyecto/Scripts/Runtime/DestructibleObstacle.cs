using System.Collections.Generic;
using UnityEngine;

namespace Proyecto
{
    /// <summary>
    /// Obstáculo que bloquea el camino hasta que se destruye con rayos.
    /// Algunos requieren varios impactos (hitsRequired &gt; 1).
    /// </summary>
    public class DestructibleObstacle : MonoBehaviour, IDamageable
    {
        [Min(1)] public int hitsRequired = 1;
        public Transform visual;
        public GameObject forceField;

        [Header("Efectos (sistemas de partículas)")]
        public GameObject hitFxPrefab;
        public GameObject destroyFxPrefab;

        [Header("Sonidos")]
        public AudioClip hitClip;
        public AudioClip destroyClip;

        [Header("Daño visual")]
        public Color damageTint = new Color(1f, 0.35f, 0.15f, 1f);

        public bool IsAlive => !destroyed;
        public int HitsRemaining => Mathf.Max(0, hitsRequired - hits);

        int hits;
        bool destroyed;
        float shake;
        Vector3 visualBase;
        WorldHealthBar bar;
        readonly List<(Renderer renderer, int index, Color original)> tintTargets = new();
        MaterialPropertyBlock block;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Start()
        {
            if (GameManager.Instance != null) GameManager.Instance.RegisterObstacle();
            if (visual == null) visual = transform;
            visualBase = visual.localPosition;
            block = new MaterialPropertyBlock();

            foreach (var r in visual.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is LineRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    Color c = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white;
                    tintTargets.Add((r, i, c));
                }
            }

            if (hitsRequired > 1)
            {
                float top = 3f;
                var rs = visual.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    top = b.max.y - transform.position.y;
                }
                bar = WorldHealthBar.Create(transform, new Vector3(0f, top + 0.6f, 0f), new Color(1f, 0.6f, 0.1f),
                    RemainingText(), 1.6f);
            }
        }

        string RemainingText() => $"{HitsRemaining} rayos";

        public void TakeHit(float damage, Vector3 point, Vector3 normal)
        {
            if (destroyed) return;
            hits++;
            shake = 0.25f;

            if (hits >= hitsRequired)
            {
                Break();
                return;
            }

            ApplyTint((float)hits / hitsRequired);
            FxUtil.Spawn(hitFxPrefab, point, Quaternion.LookRotation(normal), 3f);
            AudioManager.Play(hitClip, point, 0.9f);
            if (bar != null) bar.SetFraction((float)HitsRemaining / hitsRequired, RemainingText());
        }

        void ApplyTint(float amount)
        {
            foreach (var (r, index, original) in tintTargets)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block, index);
                var c = Color.Lerp(original, damageTint, Mathf.Clamp01(amount) * 0.7f);
                block.SetColor(BaseColorId, c);
                block.SetColor(ColorId, c);
                r.SetPropertyBlock(block, index);
            }
        }

        void Break()
        {
            destroyed = true;
            Vector3 center = transform.position + Vector3.up * 1.5f;
            var rs = visual.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                center = b.center;
            }
            FxUtil.Spawn(destroyFxPrefab, center, Quaternion.identity, 5f);
            AudioManager.Play(destroyClip, center, 1f);
            if (GameManager.Instance != null) GameManager.Instance.ObstacleDestroyed();
            Destroy(gameObject);
        }

        void Update()
        {
            if (shake <= 0f) return;
            shake -= Time.deltaTime;
            visual.localPosition = shake > 0f ? visualBase + Random.insideUnitSphere * (0.12f * shake / 0.25f) : visualBase;
        }
    }
}
