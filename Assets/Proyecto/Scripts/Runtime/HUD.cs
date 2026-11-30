using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Proyecto
{
    /// <summary>
    /// Interfaz gráfica creada por código: puntaje, vida (en números y con la barra de progreso
    /// del asset ProgressBar), enemigos y obstáculos restantes, mira, mensajes y destello de daño.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        public static HUD Instance { get; private set; }

        public Color accentColor = new Color(0.25f, 0.85f, 1f);
        [Tooltip("Prefab \"UI ProgressBar\" del Asset Store que se usa como barra de vida.")]
        public GameObject healthBarPrefab;
        [Tooltip("Pitido que suena con la vida baja (20 o menos).")]
        public AudioClip lowHealthClip;
        public int lowHealthAlert = 20;
        [TextArea] public string controlsHint =
            "WASD: moverse   ·   Shift: correr   ·   Espacio: saltar   ·   Clic izquierdo: disparar rayo   ·   Esc: liberar cursor";

        Text scoreText, healthText, popupText, levelText, enemiesText, obstaclesText, hintText, titleText, bodyText;
        RectTransform healthFill;
        Image healthFillImage, damageFlash, messagePanel;
        GameObject messageRoot;
        float popupTimer, flashAlpha, hintTimer = 12f;
        int lastScore = int.MinValue, lastHealth = int.MinValue, lastEnemies = -1, lastObstacles = -1;
        PlayerHealth playerHealth;
        ProgressBar healthBar;

        static Font font;

        public static Font GetFont()
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }

        void Awake()
        {
            Instance = this;
            Build();
        }

        void Start()
        {
            var gm = GameManager.Instance;
            if (gm != null)
            {
                playerHealth = gm.playerHealth;
                levelText.text = gm.levelDisplayName.ToUpperInvariant();
            }
            if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------------- Construcción ----------------

        void Build()
        {
            var canvasGo = new GameObject("CanvasHUD", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvasGo.transform;

            // Destello rojo de daño (pantalla completa).
            damageFlash = Img(root, "DestelloDanio", new Color(0.9f, 0.05f, 0.05f, 0f));
            Stretch(damageFlash.rectTransform);

            // Panel superior izquierdo: puntaje + vida.
            var left = Img(root, "PanelJugador", new Color(0.03f, 0.06f, 0.14f, 0.65f));
            Anchor(left.rectTransform, new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(430f, 190f));
            AddFrame(left.rectTransform);

            scoreText = Txt(left.rectTransform, "Puntaje", "PUNTOS: 0", 42, new Color(1f, 0.85f, 0.25f), TextAnchor.MiddleLeft);
            Anchor(scoreText.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -12f), new Vector2(390f, 60f));

            popupText = Txt(root, "PopupPuntos", "", 34, new Color(1f, 0.95f, 0.5f), TextAnchor.MiddleLeft);
            Anchor(popupText.rectTransform, new Vector2(0f, 1f), new Vector2(475f, -45f), new Vector2(250f, 50f));

            healthText = Txt(left.rectTransform, "Vida", "VIDA: 100", 38, new Color(0.4f, 1f, 0.5f), TextAnchor.MiddleLeft);
            Anchor(healthText.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -72f), new Vector2(390f, 52f));

            if (!BuildAssetHealthBar(left.rectTransform, new Vector2(22f, -128f), 386f))
            {
                var barBg = Img(left.rectTransform, "BarraVidaFondo", new Color(0f, 0f, 0f, 0.55f));
                Anchor(barBg.rectTransform, new Vector2(0f, 1f), new Vector2(22f, -138f), new Vector2(386f, 22f));
                healthFillImage = Img(barBg.rectTransform, "BarraVida", new Color(0.3f, 0.95f, 0.45f));
                healthFill = healthFillImage.rectTransform;
                healthFill.anchorMin = Vector2.zero;
                healthFill.anchorMax = Vector2.one;
                healthFill.offsetMin = new Vector2(3f, 3f);
                healthFill.offsetMax = new Vector2(-3f, -3f);
            }

            // Panel superior derecho: nivel + objetivos.
            var right = Img(root, "PanelObjetivos", new Color(0.03f, 0.06f, 0.14f, 0.65f));
            Anchor(right.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(430f, 175f));
            AddFrame(right.rectTransform);
            levelText = Txt(right.rectTransform, "Nivel", "NIVEL", 36, accentColor, TextAnchor.MiddleRight);
            Anchor(levelText.rectTransform, new Vector2(1f, 1f), new Vector2(-22f, -12f), new Vector2(390f, 52f));
            enemiesText = Txt(right.rectTransform, "Enemigos", "Enemigos: 0/0", 30, new Color(1f, 0.55f, 0.5f), TextAnchor.MiddleRight);
            Anchor(enemiesText.rectTransform, new Vector2(1f, 1f), new Vector2(-22f, -68f), new Vector2(390f, 44f));
            obstaclesText = Txt(right.rectTransform, "Obstaculos", "Obstáculos: 0/0", 30, new Color(1f, 0.75f, 0.4f), TextAnchor.MiddleRight);
            Anchor(obstaclesText.rectTransform, new Vector2(1f, 1f), new Vector2(-22f, -114f), new Vector2(390f, 44f));

            // Mira.
            var cross = new GameObject("Mira", typeof(RectTransform)).GetComponent<RectTransform>();
            cross.SetParent(root, false);
            cross.anchorMin = cross.anchorMax = new Vector2(0.5f, 0.5f);
            cross.sizeDelta = new Vector2(40f, 40f);
            var cc = accentColor;
            CrossBar(cross, new Vector2(0f, 11f), new Vector2(3f, 10f), cc);
            CrossBar(cross, new Vector2(0f, -11f), new Vector2(3f, 10f), cc);
            CrossBar(cross, new Vector2(11f, 0f), new Vector2(10f, 3f), cc);
            CrossBar(cross, new Vector2(-11f, 0f), new Vector2(10f, 3f), cc);
            CrossBar(cross, Vector2.zero, new Vector2(4f, 4f), new Color(1f, 0.9f, 0.3f));

            // Ayuda de controles.
            hintText = Txt(root, "Controles", controlsHint, 24, new Color(0.85f, 0.92f, 1f, 1f), TextAnchor.MiddleCenter);
            Anchor(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1700f, 40f));

            // Mensaje central (game over / nivel completado / victoria).
            messagePanel = Img(root, "PanelMensaje", new Color(0.02f, 0.02f, 0.06f, 0.75f));
            Stretch(messagePanel.rectTransform);
            messageRoot = messagePanel.gameObject;
            titleText = Txt(messagePanel.rectTransform, "Titulo", "", 96, Color.red, TextAnchor.MiddleCenter);
            Anchor(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 130f), new Vector2(1600f, 140f));
            bodyText = Txt(messagePanel.rectTransform, "Texto", "", 42, new Color(0.92f, 0.95f, 1f), TextAnchor.UpperCenter);
            Anchor(bodyText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(1500f, 320f));
            messageRoot.SetActive(false);
        }

        /// <summary>
        /// Instancia la barra de progreso del asset y la ajusta al ancho indicado. Su valor (0-100)
        /// se actualiza con la vida del jugador en Update.
        /// </summary>
        bool BuildAssetHealthBar(RectTransform parent, Vector2 topLeft, float width)
        {
            if (healthBarPrefab == null || healthBarPrefab.GetComponent<ProgressBar>() == null) return false;

            var go = Instantiate(healthBarPrefab, parent, false);
            go.name = "BarraVida_ProgressBar";
            healthBar = go.GetComponent<ProgressBar>();

            var rt = (RectTransform)go.transform;
            float baseWidth = Mathf.Max(1f, rt.sizeDelta.x);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.localScale = Vector3.one * (width / baseWidth);
            rt.anchoredPosition = topLeft;

            // El número de vida ya se muestra en el texto "VIDA"; se oculta el texto propio de la barra ("Health 50%").
            var fill = go.transform.Find("Bar");
            if (fill != null) fill.localScale = Vector3.Scale(fill.localScale, new Vector3(1f, 1.7f, 1f));

            var label = go.transform.Find("Text");
            if (label != null) label.gameObject.SetActive(false);

            healthBar.Title = "";
            healthBar.TitleFont = GetFont();
            healthBar.TitleColor = Color.clear;
            healthBar.BarColor = new Color(0.35f, 1f, 0.45f);
            healthBar.BarAlertColor = new Color(1f, 0.2f, 0.15f);
            healthBar.BarBackGroundColor = new Color(0.08f, 0.1f, 0.16f, 0.9f);
            healthBar.Alert = lowHealthClip != null ? lowHealthAlert : -1;
            healthBar.sound = lowHealthClip;
            healthBar.RepeatRate = 1f;

            var src = go.GetComponent<AudioSource>();
            if (src == null) src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0.35f;

            foreach (var g in go.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            healthBar.BarValue = 100f;
            return true;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static Image Img(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        void AddFrame(RectTransform panel)
        {
            var line = Img(panel, "Borde", new Color(accentColor.r, accentColor.g, accentColor.b, 0.9f));
            line.rectTransform.anchorMin = new Vector2(0f, 0f);
            line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.pivot = new Vector2(0.5f, 0f);
            line.rectTransform.sizeDelta = new Vector2(0f, 4f);
            line.rectTransform.anchoredPosition = Vector2.zero;
        }

        static void CrossBar(RectTransform parent, Vector2 pos, Vector2 size, Color c)
        {
            var img = Img(parent, "Linea", c);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = size;
        }

        static Text Txt(Transform parent, string name, string text, int size, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = GetFont();
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        // ---------------- Actualización ----------------

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            int score = GameSession.Score;
            if (score != lastScore)
            {
                lastScore = score;
                scoreText.text = $"PUNTOS: {score}";
            }

            if (playerHealth != null && playerHealth.Current != lastHealth)
            {
                lastHealth = playerHealth.Current;
                float f = Mathf.Clamp01((float)lastHealth / Mathf.Max(1, playerHealth.maxHealth));
                healthText.text = $"VIDA: {lastHealth}";
                var c = f > 0.5f
                    ? Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(0.35f, 1f, 0.45f), (f - 0.5f) * 2f)
                    : Color.Lerp(new Color(1f, 0.2f, 0.15f), new Color(1f, 0.85f, 0.2f), f * 2f);
                healthText.color = c;
                if (healthBar != null)
                {
                    healthBar.BarColor = c;
                    healthBar.BarValue = f * 100f;
                }
                else
                {
                    healthFillImage.color = c;
                    healthFill.anchorMax = new Vector2(f, 1f);
                }
            }

            var gm = GameManager.Instance;
            // El pitido de vida baja solo suena mientras se juega.
            if (healthBar != null) healthBar.enabled = (gm == null || gm.IsPlaying) && lastHealth > 0;

            if (gm != null)
            {
                if (gm.EnemiesAlive != lastEnemies)
                {
                    lastEnemies = gm.EnemiesAlive;
                    enemiesText.text = $"Enemigos: {gm.EnemiesAlive}/{gm.EnemiesTotal}";
                }
                if (gm.ObstaclesRemaining != lastObstacles)
                {
                    lastObstacles = gm.ObstaclesRemaining;
                    obstaclesText.text = $"Obstáculos: {gm.ObstaclesRemaining}/{gm.ObstaclesTotal}";
                }
            }

            if (popupTimer > 0f)
            {
                popupTimer -= dt;
                var c = popupText.color;
                c.a = Mathf.Clamp01(popupTimer / 0.6f);
                popupText.color = c;
            }

            if (flashAlpha > 0f)
            {
                flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, dt * 1.2f);
                var c = damageFlash.color;
                c.a = flashAlpha;
                damageFlash.color = c;
            }

            if (hintTimer > 0f)
            {
                hintTimer -= dt;
                var c = hintText.color;
                c.a = Mathf.Clamp01(hintTimer / 2f);
                hintText.color = c;
            }
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) hintTimer = 8f;
        }

        public void ShowScorePopup(int points)
        {
            popupText.text = $"+{points}";
            popupTimer = 1.4f;
        }

        public void FlashDamage() => flashAlpha = 0.45f;

        public void ShowMessage(string title, string body, Color titleColor)
        {
            messageRoot.SetActive(true);
            titleText.text = title;
            titleText.color = titleColor;
            bodyText.text = body;
        }
    }
}
