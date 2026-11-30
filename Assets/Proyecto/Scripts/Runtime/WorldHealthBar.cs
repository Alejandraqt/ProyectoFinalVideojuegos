using UnityEngine;
using UnityEngine.UI;

namespace Proyecto
{
    /// <summary>Barra flotante (Canvas en el mundo) que mira siempre a la cámara.</summary>
    public class WorldHealthBar : MonoBehaviour
    {
        RectTransform fill;
        Text label;
        Image fillImage;
        Transform cam;

        public static WorldHealthBar Create(Transform parent, Vector3 localPosition, Color color, string text, float worldWidth = 1.4f)
        {
            var go = new GameObject("BarraResistencia", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(160f, 40f);
            float s = worldWidth / 160f;
            rt.localScale = new Vector3(s, s, s);

            var bar = go.AddComponent<WorldHealthBar>();
            var bg = NewImage("Fondo", rt, new Color(0.05f, 0.05f, 0.1f, 0.8f));
            var bgRt = (RectTransform)bg.transform;
            bgRt.anchorMin = new Vector2(0f, 0f);
            bgRt.anchorMax = new Vector2(1f, 0.45f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            bar.fillImage = NewImage("Relleno", bgRt, color);
            bar.fill = (RectTransform)bar.fillImage.transform;
            bar.fill.anchorMin = Vector2.zero;
            bar.fill.anchorMax = Vector2.one;
            bar.fill.offsetMin = new Vector2(3f, 3f);
            bar.fill.offsetMax = new Vector2(-3f, -3f);

            if (!string.IsNullOrEmpty(text))
            {
                var tgo = new GameObject("Texto", typeof(RectTransform));
                tgo.transform.SetParent(rt, false);
                var trt = (RectTransform)tgo.transform;
                trt.anchorMin = new Vector2(0f, 0.45f);
                trt.anchorMax = new Vector2(1f, 1f);
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
                bar.label = tgo.AddComponent<Text>();
                bar.label.font = HUD.GetFont();
                bar.label.fontSize = 20;
                bar.label.fontStyle = FontStyle.Bold;
                bar.label.alignment = TextAnchor.MiddleCenter;
                bar.label.color = Color.Lerp(color, new Color(1f, 0.95f, 0.7f), 0.5f);
                bar.label.text = text;
                tgo.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            }
            return bar;
        }

        static Image NewImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public void SetFraction(float f, string text = null)
        {
            f = Mathf.Clamp01(f);
            fill.anchorMax = new Vector2(f, 1f);
            if (label != null && text != null) label.text = text;
        }

        void LateUpdate()
        {
            if (cam == null)
            {
                var c = Camera.main;
                if (c == null) return;
                cam = c.transform;
            }
            transform.rotation = cam.rotation;
        }
    }
}
