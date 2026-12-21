// Lightweight world-space UI kit built on uGUI with a custom VR pointer:
// panels are world-space canvases with a box collider; buttons are plain rects
// checked analytically against the ray hit point. No EventSystem is required.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fortgila
{
    public class VRButton : MonoBehaviour
    {
        public RectTransform rect;
        public Image bg;
        public Text label;
        public Action onClick;
        public bool interactable = true;
        public bool selected;
        public bool hover;
        public float hoverScale = 1.035f;
        public Color labelNormal = Color.white, labelHover = Color.white;
        public bool darkLabel;
        Color normal, hoverCol, selectedCol;
        Vector2 basePos, baseSize;
        float animScale = 1f, pressAt = -10f;
        bool ready;

        public void Setup(RectTransform r, Image img, Text txt, Color n, Color h, Color s)
        {
            rect = r; bg = img; label = txt; normal = n; hoverCol = h; selectedCol = s;
            basePos = r.anchoredPosition; baseSize = r.sizeDelta;
            ready = true;
            Refresh();
        }

        public void Refresh()
        {
            if (bg == null) return;
            bg.color = TargetColor();
            if (label != null) label.color = interactable ? (darkLabel ? labelNormal : Color.white) : new Color(1f, 1f, 1f, 0.45f);
        }

        Color TargetColor()
        {
            if (!interactable) return new Color(normal.r * 0.5f, normal.g * 0.5f, normal.b * 0.5f, 0.85f);
            return selected ? selectedCol : hover ? hoverCol : normal;
        }

        // Smooth hover and press animation (scale around the button center).
        void Update()
        {
            if (!ready || rect == null) return;
            float udt = Time.unscaledDeltaTime;
            float want = hover && interactable ? hoverScale : 1f;
            if (Time.unscaledTime - pressAt < 0.13f) want = 0.94f;
            animScale = Mathf.Lerp(animScale, want, 1f - Mathf.Exp(-18f * udt));
            float s = animScale;
            Vector2 sz = baseSize * s;
            rect.sizeDelta = sz;
            rect.anchoredPosition = new Vector2(basePos.x + (baseSize.x - sz.x) * 0.5f, basePos.y - (baseSize.y - sz.y) * 0.5f);
            if (bg != null) bg.color = Color.Lerp(bg.color, TargetColor(), 1f - Mathf.Exp(-14f * udt));
        }

        public void SetHover(bool v)
        {
            if (hover == v) return;
            hover = v;
            if (hover) AudioBank.Play2D("ui", 0.22f, 1.5f);
            if (darkLabel && label != null) label.color = interactable ? (hover ? labelHover : labelNormal) : new Color(0f, 0f, 0f, 0.4f);
        }

        public void SetSelected(bool v) { selected = v; if (darkLabel && label != null) label.color = interactable ? (hover ? labelHover : labelNormal) : new Color(0f, 0f, 0f, 0.4f); }

        public void SetInteractable(bool v) { interactable = v; Refresh(); }

        public void SetLabel(string s) { if (label != null) label.text = s; }

        public void Click()
        {
            if (!interactable) return;
            pressAt = Time.unscaledTime;
            AudioBank.Play2D("ui", 0.5f);
            onClick?.Invoke();
        }
    }

    public class VRPanel : MonoBehaviour
    {
        public Canvas canvas;
        public RectTransform rect;
        public BoxCollider col;
        public readonly List<VRButton> buttons = new List<VRButton>();
        public bool interactive = true;

        public void AddButton(VRButton b)
        {
            buttons.Add(b);
        }
    }

    public static class UIFactory
    {
        public static Font font;
        public static Sprite whiteSprite;
        public static Sprite gradientSprite;
        public static Sprite radialSprite;
        public static readonly Color PanelBg = new Color(0.055f, 0.07f, 0.10f, 0.93f);
        public static readonly Color RowBg = new Color(0.13f, 0.16f, 0.22f, 0.95f);
        public static readonly Color Accent = new Color(0.16f, 0.62f, 0.86f, 1f);
        public static readonly Color AccentHover = new Color(0.30f, 0.78f, 1.0f, 1f);
        public static readonly Color AccentSel = new Color(0.95f, 0.62f, 0.15f, 1f);
        public static readonly Color TextCol = new Color(0.92f, 0.95f, 0.98f, 1f);
        public static readonly Color Dim = new Color(0.62f, 0.68f, 0.76f, 1f);

        public static void EnsureAssets()
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (whiteSprite == null)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                tex.Apply();
                whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f);
            }
            if (gradientSprite == null)
            {
                // Vertical alpha ramp: opaque at the top, transparent at the bottom.
                var tex = new Texture2D(2, 64, TextureFormat.RGBA32, false);
                for (int y = 0; y < 64; y++)
                {
                    float a = Mathf.SmoothStep(0f, 1f, y / 63f);
                    for (int x = 0; x < 2; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                tex.Apply();
                gradientSprite = Sprite.Create(tex, new Rect(0, 0, 2, 64), new Vector2(0.5f, 0.5f), 100f);
            }
            if (radialSprite == null)
            {
                // Soft round glow (alpha falls off toward the edge).
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, d * d));
                    }
                tex.Apply();
                radialSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        public static Image ImgSprite(Transform parent, float x, float y, float w, float h, Color color, Sprite sprite)
        {
            var img = Img(parent, x, y, w, h, color);
            img.sprite = sprite;
            return img;
        }

        public static Image ImgFill(Transform parent, Color color, Sprite sprite)
        {
            EnsureAssets();
            var img = Img(parent, 0, 0, 10, 10, color);
            img.sprite = sprite;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return img;
        }

        public static VRPanel Panel(string name, Transform parent, float w, float h, Color bg, float scale = 0.00135f, bool interactive = true)
        {
            EnsureAssets();
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.layer = Layers.UI;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(w, h);
            rt.localScale = Vector3.one * scale;
            var img = go.AddComponent<Image>();
            img.sprite = whiteSprite;
            img.color = bg;
            img.raycastTarget = false;
            var panel = go.AddComponent<VRPanel>();
            panel.canvas = canvas;
            panel.rect = rt;
            panel.interactive = interactive;
            if (interactive)
            {
                var col = go.AddComponent<BoxCollider>();
                col.size = new Vector3(w, h, 4f);
                panel.col = col;
            }
            return panel;
        }

        public static Image Img(Transform parent, float x, float y, float w, float h, Color color)
        {
            EnsureAssets();
            var go = new GameObject("Img", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            Anchor(rt, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = whiteSprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, float x, float y, float w, float h, string text, int size, TextAnchor anchor, Color color, FontStyle style = FontStyle.Normal, bool wrap = false)
        {
            EnsureAssets();
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            Anchor(rt, x, y, w, h);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.fontStyle = style;
            t.text = text;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static void Anchor(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static VRButton Button(VRPanel panel, float x, float y, float w, float h, string text, int fontSize, Action onClick, Color? normal = null, Color? hover = null, Color? selected = null)
        {
            var btn = MakeButton(panel, x, y, w, h, text, fontSize, onClick, normal ?? RowBg, hover ?? AccentHover, selected ?? AccentSel, TextCol);
            panel.AddButton(btn);
            return btn;
        }

        // Button with a dark label on a bright background (yellow PLAY button etc.).
        public static VRButton BrightButton(VRPanel panel, float x, float y, float w, float h, string text, int fontSize, Action onClick, Color normal, Color hover, Color labelCol)
        {
            var btn = MakeButton(panel, x, y, w, h, text, fontSize, onClick, normal, hover, normal, labelCol);
            btn.darkLabel = true;
            btn.labelNormal = labelCol;
            btn.labelHover = labelCol;
            btn.hoverScale = 1.05f;
            btn.Refresh();
            panel.AddButton(btn);
            return btn;
        }

        // Button that is only decoration (hover highlight, no click action).
        public static VRButton DecoButton(VRPanel panel, float x, float y, float w, float h, string text, int fontSize, Color normal, Color hover, Color labelCol, bool darkLabel = false)
        {
            var btn = MakeButton(panel, x, y, w, h, text, fontSize, null, normal, hover, normal, labelCol);
            btn.darkLabel = darkLabel;
            btn.interactable = true;
            btn.Refresh();
            panel.AddButton(btn);
            return btn;
        }

        static VRButton MakeButton(VRPanel panel, float x, float y, float w, float h, string text, int fontSize, Action onClick, Color normal, Color hover, Color sel, Color textCol)
        {
            EnsureAssets();
            var go = new GameObject("Btn_" + text, typeof(RectTransform));
            go.transform.SetParent(panel.transform, false);
            var rt = go.GetComponent<RectTransform>();
            Anchor(rt, x, y, w, h);
            var img = go.AddComponent<Image>();
            img.sprite = whiteSprite;
            img.color = normal;
            img.raycastTarget = false;
            var txt = Label(go.transform, 0, 0, w, h, text, fontSize, TextAnchor.MiddleCenter, textCol, FontStyle.Bold);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            var btn = go.AddComponent<VRButton>();
            btn.onClick = onClick;
            btn.labelNormal = textCol;
            btn.labelHover = textCol;
            btn.Setup(rt, img, txt, normal, hover, sel);
            return btn;
        }
    }

    // Attached to a GameObject; each frame the owner calls Tick().
    public class VRPointer
    {
        public bool overUI;
        public VRButton hovered;
        VRButton lastHovered;
        LineRenderer ray;
        Transform dot;
        GameObject root;
        Material rayMat, dotMat;

        public void Init(Transform parent)
        {
            root = new GameObject("VRPointerVisual");
            root.transform.SetParent(parent, false);
            ray = root.AddComponent<LineRenderer>();
            rayMat = Island.MakeUnlit("PointerRay", new Color(0.4f, 0.9f, 1f), true, 0.7f);
            ray.material = rayMat;
            ray.positionCount = 2;
            ray.startWidth = 0.006f;
            ray.endWidth = 0.003f;
            ray.useWorldSpace = true;
            ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ray.enabled = false;

            var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.Destroy(d.GetComponent<Collider>());
            d.transform.SetParent(parent, false);
            d.transform.localScale = Vector3.one * 0.03f;
            dotMat = Island.MakeUnlit("PointerDot", new Color(1f, 0.95f, 0.4f), false, 1f);
            d.GetComponent<MeshRenderer>().sharedMaterial = dotMat;
            d.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            d.SetActive(false);
            dot = d.transform;
        }

        public void Tick(Hand hand, Vector3 origin, Vector3 dir, bool click)
        {
            overUI = false;
            hovered = null;
            bool cursorOn = UnityEngine.Cursor.lockState == CursorLockMode.Locked && VRRig.I != null && VRRig.I.desktop;
            if (Physics.Raycast(origin, dir, out RaycastHit hit, 4.5f, Layers.UIMask, QueryTriggerInteraction.Collide))
            {
                var panel = hit.collider.GetComponent<VRPanel>();
                if (panel != null && panel.interactive && panel.gameObject.activeInHierarchy)
                {
                    VRButton best = null;
                    float bestZ = float.MaxValue;
                    for (int i = 0; i < panel.buttons.Count; i++)
                    {
                        var b = panel.buttons[i];
                        if (b == null || !b.gameObject.activeInHierarchy) continue;
                        Vector3 lp = b.rect.InverseTransformPoint(hit.point);
                        Rect r = b.rect.rect;
                        if (lp.x >= r.xMin && lp.x <= r.xMax && lp.y >= r.yMin && lp.y <= r.yMax && Mathf.Abs(lp.z) < bestZ)
                        {
                            // Ignore depth: rect is flat. Track topmost by hit distance instead.
                            bestZ = Mathf.Abs(lp.z);
                            best = b;
                        }
                    }
                    if (best != null)
                    {
                        hovered = best;
                        overUI = true;
                    }
                    if (ray != null)
                    {
                        ray.enabled = true;
                        ray.SetPosition(0, origin);
                        ray.SetPosition(1, hit.point);
                        dot.gameObject.SetActive(true);
                        dot.position = hit.point;
                    }
                }
                else if (ray != null)
                {
                    ray.enabled = false;
                    dot.gameObject.SetActive(false);
                }
            }
            else if (ray != null)
            {
                ray.enabled = false;
                dot.gameObject.SetActive(false);
            }

            if (cursorOn) UnityEngine.Cursor.lockState = CursorLockMode.None;

            if (lastHovered != null && lastHovered != hovered) lastHovered.SetHover(false);
            if (hovered != null) hovered.SetHover(true);
            lastHovered = hovered;
            if (hovered != null && click) hovered.Click();
        }
    }
}
