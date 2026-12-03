using System;
using KnotStudios.XR;
using UnityEngine;
using UnityEngine.XR;

public class XRInputsSimulator : MonoBehaviour
{
    [SerializeField] private bool overrideInputs = false;
    [SerializeField] private XRInputOverride inputOverride;

    #if UNITY_EDITOR
    [SerializeField] private bool debugGUI;
    [SerializeField] private float debugGUIScale = 1f;
    #endif

    #if UNITY_EDITOR
    public void OnGUI()
    {
        if (!debugGUI || Event.current.type != EventType.Repaint) return;

        SimGUI.Draw(overrideInputs, debugGUIScale);
    }

    private static class SimGUI
    {
        private const float PanelWidth = 260f;
        private const float PanelMargin = 16f;
        private const float PadX = 14f;
        private const float PadY = 12f;
        private const float ColumnGap = 10f;
        private const float StickBoxSize = 72f;
        private const int MaxQuads = 512;
        private const float ModeRect = 0f;
        private const float ModeGlyph = 1f;
        private const float ModeCircle = 2f;
        private const string Charset = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";

        private struct Vertex
        {
            public Vector3 position;
            public Color32 color;
            public Vector4 uv;
        }

        private static Material material;
        private static Font font;
        private static Vertex[] vertices;
        private static int quadCount;

        private static Color32 panelColor, barBgColor, barFillColor, stickFillColor, stickRingColor, stickDotColor;
        private static Color32 headerColor, statusColor, sectionColor, labelColor, valueColor, onColor, offColor;

        private static string[] unitCache;
        private static string[] percentCache;

        public static void Draw(bool overrideActive, float scale)
        {
            Init();
            Build(overrideActive);

            material.mainTexture = font.material.mainTexture;

            float sw = Screen.width;
            int count = quadCount * 4;

            GL.PushMatrix();
            GL.LoadPixelMatrix();
            material.SetPass(0);
            GL.Begin(GL.QUADS);

            for (int i = 0; i < count; i++)
            {
                ref Vertex v = ref vertices[i];
                GL.Color(v.color);
                GL.MultiTexCoord3(0, v.uv.x, v.uv.y, v.uv.z);
                GL.MultiTexCoord2(1, v.uv.w, 0f);
                GL.Vertex3(sw + (v.position.x - sw) * scale, v.position.y * scale, 0f);
            }

            GL.End();
            GL.PopMatrix();
        }

        private static void Init()
        {
            if (material != null) return;

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            material = new Material(Shader.Find("KnotStudios/XR Inputs GUI")) { hideFlags = HideFlags.HideAndDontSave };
            vertices = new Vertex[MaxQuads * 4];

            panelColor = ToGui(new Color(0.07f, 0.07f, 0.09f, 0.92f));
            barBgColor = ToGui(new Color(1f, 1f, 1f, 0.08f));
            barFillColor = ToGui(new Color(0.35f, 0.75f, 1f, 1f));
            stickFillColor = ToGui(new Color(1f, 1f, 1f, 0.07f));
            stickRingColor = ToGui(new Color(1f, 1f, 1f, 0.28f));
            stickDotColor = ToGui(new Color(0.35f, 0.85f, 1f, 1f));
            headerColor = ToGui(new Color(0.92f, 0.95f, 1f));
            statusColor = ToGui(new Color(0.5f, 0.8f, 1f));
            sectionColor = ToGui(new Color(0.55f, 0.8f, 1f));
            labelColor = ToGui(new Color(0.75f, 0.78f, 0.85f));
            valueColor = ToGui(Color.white);
            onColor = ToGui(new Color(0.4f, 1f, 0.6f));
            offColor = ToGui(new Color(1f, 1f, 1f, 0.22f));

            unitCache = new string[101];
            for (int i = 0; i <= 100; i++) unitCache[i] = (i / 100f).ToString("F2");

            percentCache = new string[101];
            for (int i = 0; i <= 100; i++) percentCache[i] = i + "%";
        }

        private static Color32 ToGui(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? new Color(c.linear.r, c.linear.g, c.linear.b, c.a) : c;

        private static string FormatUnit(float v01) => unitCache[Mathf.RoundToInt(Mathf.Clamp01(v01) * 100f)];
        private static string FormatPercent(float v01) => percentCache[Mathf.RoundToInt(Mathf.Clamp01(v01) * 100f)];

        private static void Build(bool overrideActive)
        {
            font.RequestCharactersInTexture(Charset, 14, FontStyle.Bold);
            font.RequestCharactersInTexture(Charset, 11, FontStyle.Bold);
            font.RequestCharactersInTexture(Charset, 11, FontStyle.Normal);
            font.RequestCharactersInTexture(Charset, 10, FontStyle.Normal);

            quadCount = 0;

            float px = Screen.width - PanelWidth - PanelMargin;
            float py = PanelMargin;
            int panelQuad = quadCount;
            Box(0f, 0f, 0f, 0f, panelColor);

            float x = px + PadX;
            float y = py + PadY;
            float w = PanelWidth - PadX * 2f;

            Text("XR INPUT MONITOR", x, y, 20f, 14, FontStyle.Bold, headerColor);
            y += 22f;

            Circle(x + 4f, y + 7f, 3.5f, 0f, statusColor);
            Text(overrideActive ? "OVERRIDE ACTIVE" : "LIVE DEVICE", x + 12f, y, 14f, 10, FontStyle.Normal, statusColor);
            y += 22f;

            float colW = (w - ColumnGap) * 0.5f;
            float end = Column(true, x, y, colW);
            Column(false, x + colW + ColumnGap, y, colW);

            SetRect(panelQuad, px, py, PanelWidth, end + PadY - py, panelColor);
        }

        private static float Column(bool left, float x, float y, float w)
        {
            Text(left ? "LEFT HAND" : "RIGHT HAND", x, y, 16f, 11, FontStyle.Bold, sectionColor);
            y += 20f;

            y = BarRow("Trigger", XRInputs.TriggerValue(left), x, y, w);
            y = BarRow("Grip", XRInputs.GripValue(left), x, y, w);
            y += 2f;

            y = BoolRow("Primary", XRInputs.PrimaryDown(left), x, y, w);
            y = BoolRow("Secondary", XRInputs.SecondaryDown(left), x, y, w);
            y = BoolRow("Stick Click", XRInputs.ThumbstickDown(left), x, y, w);
            y = BoolRow("Tracked", XRInputs.IsTracked(left), x, y, w);
            y += 6f;

            Stick(XRInputs.ThumbstickValue(left), x + (w - StickBoxSize) * 0.5f, y);
            y += StickBoxSize + 6f;

            float battery = XRInputs.BatteryLevel(left);
            Text("Battery", x, y, 16f, 11, FontStyle.Normal, labelColor);
            TextRight(battery > 0f ? FormatPercent(battery) : "--", x + w, y, 16f, 11, FontStyle.Bold, valueColor);
            return y + 16f;
        }

        private static float BarRow(string label, float value, float x, float y, float w)
        {
            const float labelW = 48f;
            const float valueW = 32f;

            Text(label, x, y, 16f, 11, FontStyle.Normal, labelColor);

            float barX = x + labelW;
            float barW = w - labelW - valueW;
            Box(barX, y + 3f, barW, 10f, barBgColor);
            Box(barX, y + 3f, barW * Mathf.Clamp01(value), 10f, barFillColor);

            TextRight(FormatUnit(value), x + w, y, 16f, 11, FontStyle.Bold, valueColor);
            return y + 18f;
        }

        private static float BoolRow(string label, bool value, float x, float y, float w)
        {
            Text(label, x, y, 16f, 11, FontStyle.Normal, labelColor);
            Circle(x + w - 6f, y + 8f, 4f, 0f, value ? onColor : offColor);
            return y + 16f;
        }

        private static void Stick(Vector2 value, float x, float y)
        {
            float r = StickBoxSize * 0.5f;
            float cx = x + r;
            float cy = y + r;

            Circle(cx, cy, r, 0f, stickFillColor);
            Circle(cx, cy, r, 1f - 1.5f / r, stickRingColor);

            Vector2 v = value.sqrMagnitude > 1f ? value.normalized : value;
            float travel = r - 9f;
            Circle(cx + v.x * travel, cy - v.y * travel, 8f, 0f, stickDotColor);
        }

        private static void Box(float x, float y, float w, float h, Color32 c)
        {
            if (quadCount >= MaxQuads) return;
            SetRect(quadCount++, x, y, w, h, c);
        }

        private static void SetRect(int quad, float x, float y, float w, float h, Color32 c)
        {
            Vector4 uv = new(0f, 0f, ModeRect, 0f);
            SetQuad(quad, x, y, x + w, y + h, c, uv, uv, uv, uv);
        }

        private static void Circle(float cx, float cy, float r, float inner, Color32 c)
        {
            if (quadCount >= MaxQuads) return;
            SetQuad(quadCount++, cx - r, cy - r, cx + r, cy + r, c,
                new Vector4(-1f, -1f, ModeCircle, inner),
                new Vector4(1f, -1f, ModeCircle, inner),
                new Vector4(1f, 1f, ModeCircle, inner),
                new Vector4(-1f, 1f, ModeCircle, inner));
        }

        private static float Measure(string s, int size, FontStyle style)
        {
            float width = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                if (font.GetCharacterInfo(s[i], out CharacterInfo ci, size, style)) width += ci.advance;
            }
            return width;
        }

        private static void TextRight(string s, float right, float top, float lineHeight, int size, FontStyle style, Color32 c)
        {
            Text(s, right - Measure(s, size, style), top, lineHeight, size, style, c);
        }

        private static void Text(string s, float x, float top, float lineHeight, int size, FontStyle style, Color32 c)
        {
            float capHeight = font.GetCharacterInfo('H', out CharacterInfo cap, size, style) ? cap.maxY : size * 0.7f;
            float baseline = Mathf.Round(top + (lineHeight + capHeight) * 0.5f);
            float pen = Mathf.Round(x);

            for (int i = 0; i < s.Length; i++)
            {
                if (!font.GetCharacterInfo(s[i], out CharacterInfo ci, size, style)) continue;

                if (ci.maxX > ci.minX && ci.maxY > ci.minY && quadCount < MaxQuads)
                {
                    SetQuad(quadCount++, pen + ci.minX, baseline - ci.maxY, pen + ci.maxX, baseline - ci.minY, c,
                        new Vector4(ci.uvTopLeft.x, ci.uvTopLeft.y, ModeGlyph, 0f),
                        new Vector4(ci.uvTopRight.x, ci.uvTopRight.y, ModeGlyph, 0f),
                        new Vector4(ci.uvBottomRight.x, ci.uvBottomRight.y, ModeGlyph, 0f),
                        new Vector4(ci.uvBottomLeft.x, ci.uvBottomLeft.y, ModeGlyph, 0f));
                }

                pen += ci.advance;
            }
        }

        private static void SetQuad(int quad, float x0, float y0, float x1, float y1, Color32 c, Vector4 uvTL, Vector4 uvTR, Vector4 uvBR, Vector4 uvBL)
        {
            int v = quad * 4;
            vertices[v] = new Vertex { position = new Vector3(x0, y0, 0f), color = c, uv = uvTL };
            vertices[v + 1] = new Vertex { position = new Vector3(x1, y0, 0f), color = c, uv = uvTR };
            vertices[v + 2] = new Vertex { position = new Vector3(x1, y1, 0f), color = c, uv = uvBR };
            vertices[v + 3] = new Vertex { position = new Vector3(x0, y1, 0f), color = c, uv = uvBL };
        }
    }

    #endif

    [Serializable]
    public struct XRInputOverride
    {
        [Range(0, 1)] public float triggerR;
        [Range(0, 1)] public float triggerL;
        [Range(0, 1)] public float gripR;
        [Range(0, 1)] public float gripL;

        [Space]

        public bool buttonAR;
        public bool buttonBR;
        public bool buttonYL;
        public bool buttonXL;

        [Space]

        public bool menuL;
        public bool menuR;

        [Space]

        public bool joystickClickR;
        public bool joystickClickL;

        [Space]

        public Vector2 joystickR;
        public Vector2 joystickL;
    }

    public void Update()
    {
        if (!overrideInputs)
        {
            XRInputs.ClearOverrides();
            return;
        }

        XRInputs.SetOverride(XRNode.LeftHand, CommonUsages.menuButton, inputOverride.menuL);
        XRInputs.SetOverride(XRNode.RightHand, CommonUsages.menuButton, inputOverride.menuR);

        XRInputs.SetOverride(XRNode.LeftHand, CommonUsages.trigger, inputOverride.triggerL);
        XRInputs.SetOverride(XRNode.LeftHand, CommonUsages.grip, inputOverride.gripL);
        XRInputs.SetOverride(XRNode.LeftHand, CommonUsages.primary2DAxis, inputOverride.joystickL);
        XRInputs.SetOverride(XRNode.LeftHand, CommonUsages.primary2DAxisClick, inputOverride.joystickClickL);
        XRInputs.SetOverride(XRNode.LeftHand, CommonUsages.primaryButton, inputOverride.buttonXL);
        XRInputs.SetOverride(XRNode.LeftHand, CommonUsages.secondaryButton, inputOverride.buttonYL);

        XRInputs.SetOverride(XRNode.RightHand, CommonUsages.trigger, inputOverride.triggerR);
        XRInputs.SetOverride(XRNode.RightHand, CommonUsages.grip, inputOverride.gripR);
        XRInputs.SetOverride(XRNode.RightHand, CommonUsages.primary2DAxis, inputOverride.joystickR);
        XRInputs.SetOverride(XRNode.RightHand, CommonUsages.primary2DAxisClick, inputOverride.joystickClickR);
        XRInputs.SetOverride(XRNode.RightHand, CommonUsages.primaryButton, inputOverride.buttonAR);
        XRInputs.SetOverride(XRNode.RightHand, CommonUsages.secondaryButton, inputOverride.buttonBR);
    }
}
