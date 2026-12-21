using UnityEngine;

namespace AshenCrown
{
    /// <summary>
    /// The game's look for every menu and the HUD: a GUISkin built in code (no image files): dark worn panels with a
    /// bronze frame and corner studs, bevelled buttons that warm up under the cursor, diamond check boxes, inset text
    /// fields and slots, gradient bars. Titles and buttons in Cinzel, text in Alegreya Sans (both OFL, Resources/Fonts).
    /// </summary>
    public static class UiSkin
    {
        static GUISkin skin;
        public static Font Title, Body, BodyBold;
        public static GUIStyle PanelStyle, SlotStyle, SlotHot, BarBack;
        public static Texture2D BarFill, Gloss, Shadow;
        static readonly Color Bronze = new Color(0.62f, 0.47f, 0.24f), BronzeHi = new Color(0.98f, 0.82f, 0.5f), Ink = new Color(0.02f, 0.015f, 0.012f);

        public static GUISkin Get()
        {
            if (skin) return skin;
            Title = Resources.Load<Font>("Fonts/Cinzel-Bold");
            Body = Resources.Load<Font>("Fonts/AlegreyaSans-Medium");
            BodyBold = Resources.Load<Font>("Fonts/AlegreyaSans-Bold");
            skin = Object.Instantiate(GUI.skin);
            skin.name = "AshenCrown";
            if (Body) skin.font = Body;

            var panel = Panel(64, 9);
            PanelStyle = new GUIStyle { normal = { background = panel }, border = new RectOffset(9, 9, 9, 9) };
            skin.box = new GUIStyle(skin.box) { normal = { background = panel, textColor = new Color(0.9f, 0.86f, 0.8f) }, border = new RectOffset(9, 9, 9, 9) };
            skin.window = new GUIStyle(skin.box);

            // buttons: dark bronze, a gold edge; warmer and brighter under the cursor, pressed darker
            var bn = Button(new Color(0.2f, 0.15f, 0.1f), new Color(0.09f, 0.065f, 0.05f), Bronze, 0.22f);
            var bh = Button(new Color(0.36f, 0.24f, 0.12f), new Color(0.15f, 0.09f, 0.05f), BronzeHi, 0.4f);
            var ba = Button(new Color(0.07f, 0.05f, 0.035f), new Color(0.16f, 0.11f, 0.07f), BronzeHi, 0.05f);
            var b = new GUIStyle(skin.button)
            {
                font = Title ? Title : skin.font, fontStyle = FontStyle.Normal,
                border = new RectOffset(9, 9, 9, 9), padding = new RectOffset(12, 12, 6, 6),
                alignment = TextAnchor.MiddleCenter, richText = true,
            };
            b.normal.background = bn; b.normal.textColor = new Color(0.93f, 0.8f, 0.52f);
            b.hover.background = bh; b.hover.textColor = new Color(1f, 0.96f, 0.86f);
            b.active.background = ba; b.active.textColor = new Color(1f, 0.9f, 0.6f);
            b.focused.background = bn; b.focused.textColor = b.normal.textColor;
            b.onNormal.background = bh; b.onNormal.textColor = b.hover.textColor;
            b.onHover.background = bh; b.onHover.textColor = b.hover.textColor;
            b.onActive.background = ba; b.onActive.textColor = b.active.textColor;
            skin.button = b;

            // check boxes: a bronze diamond outline, filled gold when on
            var t = new GUIStyle(skin.toggle) { font = Body, border = new RectOffset(0, 0, 0, 0), padding = new RectOffset(30, 0, 3, 0), overflow = new RectOffset(0, 0, 0, 0), imagePosition = ImagePosition.ImageLeft, fixedHeight = 0 };
            var off = Diamond(false); var on = Diamond(true);
            t.normal.background = off; t.hover.background = off; t.active.background = on; t.focused.background = off;
            t.onNormal.background = on; t.onHover.background = on; t.onActive.background = on; t.onFocused.background = on;
            t.normal.textColor = t.hover.textColor = t.onNormal.textColor = t.onHover.textColor = new Color(0.9f, 0.86f, 0.8f);
            t.hover.textColor = t.onHover.textColor = Color.white;
            t.contentOffset = Vector2.zero;
            t.stretchWidth = false;
            skin.toggle = t;

            // text fields and slots: inset, darker than the panel, a thin bronze line
            var field = Inset(32, new Color(0.03f, 0.025f, 0.02f, 0.95f), Bronze * 0.85f);
            var fieldHot = Inset(32, new Color(0.05f, 0.04f, 0.03f, 0.95f), BronzeHi);
            var tf = new GUIStyle(skin.textField) { font = Body, border = new RectOffset(6, 6, 6, 6), padding = new RectOffset(10, 10, 4, 4) };
            tf.normal.background = field; tf.hover.background = fieldHot; tf.focused.background = fieldHot; tf.active.background = fieldHot;
            tf.onNormal.background = field; tf.onFocused.background = fieldHot;
            tf.normal.textColor = tf.hover.textColor = tf.focused.textColor = new Color(0.95f, 0.9f, 0.82f);
            skin.textField = tf;
            skin.textArea = new GUIStyle(tf);
            skin.settings.cursorColor = BronzeHi;
            skin.settings.selectionColor = new Color(0.6f, 0.45f, 0.2f, 0.5f);

            SlotStyle = new GUIStyle { normal = { background = Inset(32, new Color(0.035f, 0.028f, 0.024f, 0.92f), Bronze * 0.7f) }, border = new RectOffset(6, 6, 6, 6) };
            SlotHot = new GUIStyle { normal = { background = Inset(32, new Color(0.12f, 0.085f, 0.05f, 0.95f), BronzeHi) }, border = new RectOffset(6, 6, 6, 6) };
            BarBack = new GUIStyle { normal = { background = Inset(32, new Color(0.02f, 0.015f, 0.012f, 0.88f), Bronze * 0.9f) }, border = new RectOffset(5, 5, 5, 5) };

            // sliders and scroll bars: a thin dark track, a bronze thumb
            var track = Inset(16, new Color(0.03f, 0.025f, 0.02f, 0.9f), Bronze * 0.6f);
            var thumb = Button(new Color(0.75f, 0.58f, 0.3f), new Color(0.42f, 0.3f, 0.14f), BronzeHi, 0.35f);
            skin.horizontalSlider = new GUIStyle(skin.horizontalSlider) { normal = { background = track }, border = new RectOffset(4, 4, 4, 4), fixedHeight = 10 };
            skin.horizontalSliderThumb = new GUIStyle(skin.horizontalSliderThumb) { normal = { background = thumb }, hover = { background = thumb }, active = { background = thumb }, border = new RectOffset(4, 4, 4, 4), fixedWidth = 14, fixedHeight = 22 };
            skin.verticalScrollbar = new GUIStyle(skin.verticalScrollbar) { normal = { background = track }, border = new RectOffset(4, 4, 4, 4), fixedWidth = 12 };
            skin.verticalScrollbarThumb = new GUIStyle(skin.verticalScrollbarThumb) { normal = { background = thumb }, border = new RectOffset(4, 4, 4, 4), fixedWidth = 12 };

            BarFill = Gradient(new Color(1.0f, 1.0f, 1.0f), new Color(0.55f, 0.55f, 0.55f));
            Gloss = Gradient(new Color(1, 1, 1, 0.28f), new Color(1, 1, 1, 0f));
            Shadow = Gradient(new Color(0, 0, 0, 0f), new Color(0, 0, 0, 0.55f));
            return skin;
        }

        // ------------------------------------------------------------------ textures

        static Texture2D New(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            return t;
        }

        static float Hash(int x, int y) { unchecked { int n = x * 374761393 + y * 668265263; n = (n ^ (n >> 13)) * 1274126177; return ((n ^ (n >> 16)) & 0xffff) / 65535f; } }

        /// <summary>A worn dark panel: faint grain, a black outer line, a bevelled bronze band, a gold hairline and corner studs.</summary>
        static Texture2D Panel(int s, int b)
        {
            var t = New(s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float v = y / (float)(s - 1);   // 0 bottom .. 1 top
                    var c = Color.Lerp(new Color(0.035f, 0.028f, 0.024f), new Color(0.085f, 0.068f, 0.055f), v);
                    float g = (Hash(x, y) - 0.5f) * 0.02f;
                    c = new Color(c.r + g, c.g + g * 0.9f, c.b + g * 0.8f, 0.93f);
                    int e = Mathf.Min(Mathf.Min(x, y), Mathf.Min(s - 1 - x, s - 1 - y));
                    if (e == 0) c = new Color(Ink.r, Ink.g, Ink.b, 0.95f);
                    else if (e <= 3)
                    {
                        // bevel: light on the top and left, dark on the bottom and right
                        bool lit = e == s - 1 - y || (e == x && e != y);   // top and left faces catch the light
                        float k = e == 2 ? 1f : 0.75f;
                        c = Color.Lerp(Bronze * 0.55f, lit ? BronzeHi : Bronze * 0.8f, k); c.a = 1f;
                    }
                    else if (e == 4) c = new Color(Ink.r, Ink.g, Ink.b, 0.9f);
                    else if (e == 6) c = Color.Lerp(c, new Color(0.75f, 0.58f, 0.3f, 0.9f), 0.35f);
                    else if (e < 9) c = Color.Lerp(c, new Color(0.25f, 0.17f, 0.08f, 0.93f), (9 - e) / 20f);   // a warm inner glow (inside the 9 px border)
                    px[y * s + x] = c;
                }
            // corner studs
            foreach (var (cx, cy) in new[] { (5, 5), (s - 6, 5), (5, s - 6), (s - 6, s - 6) })
                for (int y = cy - 3; y <= cy + 3; y++)
                    for (int x = cx - 3; x <= cx + 3; x++)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        if (d > 3.2f) continue;
                        float hl = Mathf.Clamp01(1f - Mathf.Sqrt((x - cx + 1) * (x - cx + 1) + (y - cy - 1) * (y - cy - 1)) / 2.5f);
                        var c = Color.Lerp(Bronze * 0.9f, BronzeHi, hl); c.a = 1f;
                        if (d > 2.4f) c = new Color(Ink.r, Ink.g, Ink.b, 1f);
                        px[y * s + x] = c;
                    }
            t.SetPixels(px); t.Apply(false, true);
            return t;
        }

        /// <summary>A bevelled button face: vertical gradient, a bright top line, an edge colour.</summary>
        static Texture2D Button(Color top, Color bottom, Color edge, float shine)
        {
            int w = 32, h = 32;
            var t = New(w, h);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = y / (float)(h - 1);
                    var c = Color.Lerp(bottom, top, Mathf.SmoothStep(0, 1, v)); c.a = 0.96f;
                    int e = Mathf.Min(Mathf.Min(x, y), Mathf.Min(w - 1 - x, h - 1 - y));
                    if (e == 0) c = new Color(Ink.r, Ink.g, Ink.b, 1f);
                    else if (e == 1) { c = edge; c.a = 1f; if (y < h / 2) c *= 0.7f; c.a = 1f; }
                    else if (e == 2 && y == h - 3) c = Color.Lerp(c, Color.white, shine);
                    else if (e == 2) c = Color.Lerp(c, Ink, 0.4f);
                    px[y * w + x] = c;
                }
            t.SetPixels(px); t.Apply(false, true);
            return t;
        }

        /// <summary>An inset field: darker fill, shadow along the top, a thin edge line.</summary>
        static Texture2D Inset(int s, Color fill, Color edge)
        {
            var t = New(s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var c = fill;
                    int e = Mathf.Min(Mathf.Min(x, y), Mathf.Min(s - 1 - x, s - 1 - y));
                    if (e == 0) { c = edge; c.a = 1f; }
                    else if (e == 1) c = new Color(Ink.r, Ink.g, Ink.b, 0.95f);
                    else if (s - 1 - y <= 3) c = Color.Lerp(c, new Color(0, 0, 0, c.a), 0.35f);   // shadow under the top edge
                    px[y * s + x] = c;
                }
            t.SetPixels(px); t.Apply(false, true);
            return t;
        }

        /// <summary>A diamond check box (24 px).</summary>
        static Texture2D Diamond(bool on)
        {
            int s = 24;
            var t = New(s, s);
            var px = new Color[s * s];
            float c0 = (s - 1) / 2f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Abs(x - c0) + Mathf.Abs(y - c0);
                    var c = new Color(0, 0, 0, 0);
                    if (d <= 10.5f) c = new Color(0.03f, 0.025f, 0.02f, 0.95f);
                    if (d > 8.6f && d <= 10.5f) c = Color.Lerp(Bronze, BronzeHi, y / (float)s);
                    if (on && d <= 6.2f) { c = Color.Lerp(new Color(0.85f, 0.6f, 0.25f), new Color(1f, 0.92f, 0.65f), y / (float)s); c.a = 1f; }
                    if (d > 10.5f && d <= 11.5f) c = new Color(0, 0, 0, 0.8f);
                    px[y * s + x] = c;
                }
            t.SetPixels(px); t.Apply(false, true);
            return t;
        }

        static Texture2D Gradient(Color top, Color bottom)
        {
            var t = New(1, 32);
            for (int y = 0; y < 32; y++) t.SetPixel(0, y, Color.Lerp(bottom, top, y / 31f));
            t.Apply(false, true);
            return t;
        }
    }
}
