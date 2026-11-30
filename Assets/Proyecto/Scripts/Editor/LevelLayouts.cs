using System.Collections.Generic;
using UnityEngine;

namespace Proyecto.EditorTools
{
    public enum PlatformKind { Inicio, Normal, Arena, Movil, Ascensor }

    /// <summary>Un paso del recorrido: girar, dejar un hueco, subir/bajar y colocar la siguiente plataforma.</summary>
    public struct PlatformStep
    {
        public float turn, gap, dy;
        public Vector2 size;
        public PlatformKind kind;
        public int obstacleHits; // 0 = sin obstáculo en la salida de esta plataforma
        public int enemies;

        public PlatformStep(float turn, float gap, float dy, float sx, float sz, PlatformKind kind, int obstacleHits = 0, int enemies = 0)
        {
            this.turn = turn; this.gap = gap; this.dy = dy;
            size = new Vector2(sx, sz);
            this.kind = kind; this.obstacleHits = obstacleHits; this.enemies = enemies;
        }
    }

    public class PlacedPlatform
    {
        public int index;
        public Vector3 top;      // centro de la superficie superior
        public float yaw;
        public Vector2 size;     // x = ancho (local X), y = largo (local Z)
        public PlatformKind kind;
        public int obstacleHits;
        public int enemies;
        public Vector3 heading;  // dirección por la que se llega
        public Vector3 exitDir;  // dirección hacia la siguiente plataforma

        public Vector3 Right => Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        public Vector3 Forward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        /// <summary>Distancia del centro al borde en una dirección horizontal.</summary>
        public float Support(Vector3 dir)
        {
            dir.y = 0f;
            dir.Normalize();
            return Mathf.Abs(Vector3.Dot(dir, Right)) * size.x * 0.5f + Mathf.Abs(Vector3.Dot(dir, Forward)) * size.y * 0.5f;
        }
    }

    public class LevelLayout
    {
        public Vector2 startSize = new Vector2(8f, 8f);
        public List<PlatformStep> steps = new();
        public int startObstacleHits;
        public float movingAmplitude = 1.2f;
        public float movingPeriod = 4.5f;
        public float elevatorRise = 4.3f;
        public float elevatorPeriod = 9f;

        public List<PlacedPlatform> Place()
        {
            var list = new List<PlacedPlatform>();
            var start = new PlacedPlatform
            {
                index = 0, top = Vector3.zero, yaw = 0f, size = startSize, kind = PlatformKind.Inicio,
                obstacleHits = startObstacleHits, heading = Vector3.forward
            };
            list.Add(start);
            float heading = 0f;
            foreach (var s in steps)
            {
                heading += s.turn;
                Vector3 dir = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
                var prev = list[list.Count - 1];
                prev.exitDir = dir;
                float dist = prev.Support(dir) + s.gap + s.size.y * 0.5f;
                var p = new PlacedPlatform
                {
                    index = list.Count,
                    top = prev.top + dir * dist + Vector3.up * s.dy,
                    yaw = heading,
                    size = s.size,
                    kind = s.kind,
                    obstacleHits = s.obstacleHits,
                    enemies = s.enemies,
                    heading = dir,
                };
                list.Add(p);
            }
            var last = list[list.Count - 1];
            last.exitDir = last.heading;
            return list;
        }

        // Saltos: altura 1.6 m, velocidad 5 m/s (7.5 corriendo). Huecos de 2.2–3.2 m y subidas ≤ 0.9 m.
        // Las combinaciones de giros/alturas están comprobadas para que no se pueda saltar
        // de una plataforma a otra no consecutiva (y así evitar un obstáculo).

        /// <summary>Nivel 1: camino en zigzag con giros de 90°, 18 plataformas, 11 obstáculos (6 resistentes), 11 enemigos.</summary>
        public static LevelLayout Level1()
        {
            const PlatformKind N = PlatformKind.Normal, A = PlatformKind.Arena;
            var l = new LevelLayout { startSize = new Vector2(8f, 8f) };
            l.steps.AddRange(new[]
            {
                new PlatformStep(0, 2.2f, 0f, 5, 5, N, obstacleHits: 1),          // 1
                new PlatformStep(0, 2.5f, 0.5f, 5, 5, N, obstacleHits: 3),        // 2
                new PlatformStep(0, 2.5f, 0f, 14, 14, A, enemies: 2),             // 3  arena
                new PlatformStep(90, 2.5f, 0.6f, 5, 5, N, obstacleHits: 1),       // 4
                new PlatformStep(0, 2.6f, 0.4f, 6, 4, N, obstacleHits: 3),        // 5
                new PlatformStep(0, 2.4f, 0.9f, 7, 7, N, enemies: 1),             // 6
                new PlatformStep(-90, 2.6f, 0.9f, 5, 5, N, obstacleHits: 4),      // 7
                new PlatformStep(0, 2.5f, 0f, 14, 14, A, enemies: 3),             // 8  arena
                new PlatformStep(-90, 2.6f, 0.6f, 5, 5, N, obstacleHits: 1),      // 9
                new PlatformStep(0, 2.4f, -0.4f, 5, 5, N, obstacleHits: 4),       // 10
                new PlatformStep(0, 2.6f, 0.9f, 7, 7, N, enemies: 1),             // 11
                new PlatformStep(90, 2.5f, 0.9f, 5, 5, N, obstacleHits: 1),       // 12
                new PlatformStep(0, 2.7f, 0.5f, 5, 5, N, obstacleHits: 5),        // 13
                new PlatformStep(0, 2.4f, 0.9f, 7, 7, N),                         // 14
                new PlatformStep(90, 2.6f, 0.9f, 5, 5, N, obstacleHits: 1),       // 15
                new PlatformStep(0, 2.5f, 0.5f, 5, 5, N, obstacleHits: 3),        // 16
                new PlatformStep(0, 2.6f, 0f, 16, 16, A, enemies: 4),             // 17 arena final
            });
            return l;
        }

        /// <summary>
        /// Nivel 2: espiral curva ascendente con plataformas móviles y un ascensor hasta la arena final,
        /// 14 plataformas, 10 obstáculos (5 resistentes), 9 enemigos.
        /// </summary>
        public static LevelLayout Level2()
        {
            const PlatformKind N = PlatformKind.Normal, A = PlatformKind.Arena, M = PlatformKind.Movil, E = PlatformKind.Ascensor;
            var l = new LevelLayout { startSize = new Vector2(8f, 8f), startObstacleHits = 1 };
            l.steps.AddRange(new[]
            {
                new PlatformStep(25, 2.4f, 0.6f, 5, 5, N, obstacleHits: 1),       // 1
                new PlatformStep(25, 2.4f, 0.6f, 5, 5, N, obstacleHits: 3),       // 2
                new PlatformStep(25, 3.2f, 0.5f, 4.5f, 4.5f, M),                  // 3 móvil
                new PlatformStep(25, 3.2f, 0.5f, 9, 9, A, obstacleHits: 1, enemies: 2), // 4
                new PlatformStep(25, 2.4f, 0.6f, 5, 5, N, obstacleHits: 1),       // 5
                new PlatformStep(25, 2.4f, 0.6f, 5, 5, N, obstacleHits: 3),       // 6
                new PlatformStep(25, 3.2f, 0.5f, 4.5f, 4.5f, M),                  // 7 móvil
                new PlatformStep(25, 3.2f, 0.5f, 9, 9, A, obstacleHits: 4, enemies: 3), // 8
                new PlatformStep(25, 2.4f, 0.6f, 5, 5, N, obstacleHits: 1),       // 9
                new PlatformStep(22, 2.4f, 0.6f, 5, 5, N, obstacleHits: 4),       // 10
                new PlatformStep(22, 2.4f, 0.6f, 5, 5, N, obstacleHits: 5),       // 11
                new PlatformStep(25, 2.0f, 0f, 4, 4, E),                          // 12 ascensor
                new PlatformStep(-60, 1.5f, 4.0f, 16, 16, A, enemies: 4),         // 13 arena final
            });
            return l;
        }

        /// <summary>Devuelve avisos si dos plataformas no consecutivas quedan al alcance de un salto.</summary>
        public static List<string> Validate(List<PlacedPlatform> plats)
        {
            var warnings = new List<string>();
            for (int i = 0; i < plats.Count; i++)
            for (int j = i + 2; j < plats.Count; j++)
            {
                float d = RectDistance(plats[i], plats[j]);
                float dy = plats[j].top.y - plats[i].top.y;
                float lim = dy < -1f ? 7.5f : 6.5f;
                if ((d < lim && dy < 1.5f) || d <= 0f)
                    warnings.Add($"Plataformas {i} y {j} demasiado cerca ({d:0.0} m, dy {dy:0.0} m)");
            }
            return warnings;
        }

        static Vector2[] Corners(PlacedPlatform p)
        {
            Vector3 r = p.Right * p.size.x * 0.5f, f = p.Forward * p.size.y * 0.5f, c = p.top;
            Vector3[] w = { c + r + f, c + r - f, c - r - f, c - r + f };
            var res = new Vector2[4];
            for (int i = 0; i < 4; i++) res[i] = new Vector2(w[i].x, w[i].z);
            return res;
        }

        static float RectDistance(PlacedPlatform a, PlacedPlatform b)
        {
            var A = Corners(a);
            var B = Corners(b);
            if (Inside(A[0], B) || Inside(B[0], A)) return 0f;
            float best = float.MaxValue;
            for (int i = 0; i < 4; i++)
            for (int k = 0; k < 4; k++)
            {
                best = Mathf.Min(best, SegDist(A[i], B[k], B[(k + 1) % 4]));
                best = Mathf.Min(best, SegDist(B[i], A[k], A[(k + 1) % 4]));
            }
            return best;
        }

        static bool Inside(Vector2 p, Vector2[] poly)
        {
            bool? sign = null;
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % 4];
                float c = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                bool s = c > 0f;
                if (sign == null) sign = s;
                else if (sign != s) return false;
            }
            return true;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
