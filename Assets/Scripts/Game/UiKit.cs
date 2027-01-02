using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TMPro;

namespace Lakpura
{
    /// <summary>Small helpers for building uGUI from code.</summary>
    public static class UiKit
    {
        public static readonly Color Panel = new Color(0.13f, 0.10f, 0.08f, 0.88f), Button = new Color(0.33f, 0.24f, 0.16f, 1f);
        public static readonly Color Accent = new Color(0.80f, 0.56f, 0.18f, 1f), Ink = new Color(0.97f, 0.93f, 0.84f, 1f), Muted = new Color(0.80f, 0.74f, 0.63f, 1f);
        public static readonly Color Good = new Color(0.30f, 0.52f, 0.22f, 1f), Bad = new Color(0.60f, 0.22f, 0.17f, 1f);

        static Sprite rounded, disc;

        static Sprite Rounded
        {
            get
            {
                if (rounded != null) return rounded;
                const int n = 32; const float r = 9f;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = Mathf.Max(0, Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r))), dy = Mathf.Max(0, Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r)));
                        float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                rounded = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
                return rounded;
            }
        }

        public static Canvas Canvas()
        {
            var go = new GameObject("HUD");
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            var s = go.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1280, 720);
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // always room for 1280 x 720, tablets included
            go.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            return c;
        }

        /// <summary>Anchors to one point of the parent; x and y are offsets from it.</summary>
        public static RectTransform Place(Component c, float ax, float ay, float x, float y, float w, float h)
        {
            var r = (RectTransform)c.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(ax, ay);
            r.anchoredPosition = new Vector2(x, y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        public static RectTransform Fill(Component c, float pad = 0)
        {
            var r = (RectTransform)c.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(pad, pad); r.offsetMax = new Vector2(-pad, -pad);
            return r;
        }

        public static RectTransform Group(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image Box(Transform parent, string name, Color color, bool blocksTouch = true)
        {
            var img = Group(parent, name).gameObject.AddComponent<Image>();
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = blocksTouch;
            return img;
        }

        /// <summary>Filled circle. It doesn't take touches.</summary>
        public static Image Disc(Transform parent, string name, Color color)
        {
            if (disc == null)
            {
                const int n = 256;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = x + 0.5f - n * 0.5f, dy = y + 0.5f - n * 0.5f;
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(n * 0.5f - Mathf.Sqrt(dx * dx + dy * dy))));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            }
            var img = Group(parent, name).gameObject.AddComponent<Image>();
            img.sprite = disc;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, int size, TextAnchor align, Color color, bool bold = false)
        {
            var t = Group(parent, "Label").gameObject.AddComponent<TextMeshProUGUI>();
            t.font = Catalog.Get.font;
            t.enableAdvancedText = Texts.NeedsShaping(text);
            t.text = Texts.Ui(text);
            t.fontSize = size;
            if (Texts.Language != "en") { t.enableAutoSizing = true; t.fontSizeMax = size * 1.2f; t.fontSizeMin = Mathf.Min(size, Mathf.Max(12f, size * 0.6f)); } // Sinhala letters are smaller, and its words longer: as large as fits the box
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.alignment = Align(align);
            t.color = color;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        static TextAlignmentOptions Align(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                default: return TextAlignmentOptions.Center;
            }
        }

        public static RawImage Picture(Transform parent, Texture tex)
        {
            var r = Group(parent, "Picture").gameObject.AddComponent<RawImage>();
            r.texture = tex;
            r.raycastTarget = false;
            return r;
        }

        /// <summary>Called on every button press, for the tap sound.</summary>
        public static Action Clicked;

        public static Button MakeButton(Transform parent, string text, int size, Color color, Action click)
        {
            var img = Box(parent, text, color);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => { if (Clicked != null) Clicked(); click(); });
            if (text.Length > 0) Fill(Label(img.transform, text, size, TextAnchor.MiddleCenter, Ink, true), 4);
            return b;
        }
    }
}
