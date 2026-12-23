using UnityEngine;

namespace DebugxLog.Console
{
    /// <summary>
    /// How a member's configured colour is shown by the two Consoles and the settings pages. The configured colour isn't
    /// changed; only its hue is kept (a gray stays gray), so it reads on the skin it is shown on. <c>darkSkin</c> is true
    /// for the editor's dark skin and for the in-game Console, which is always dark.
    /// 两个 Console 与设置页怎么显示成员配置的颜色。配置的颜色不改；换算时只保留色相（灰色仍是灰色），使它在所在的皮肤上看得清。
    /// <c>darkSkin</c> 在编辑器深色皮肤与游戏内 Console（一直是深色）时为 true。
    /// </summary>
    internal static class ConsoleColorUtil
    {
        // The editor's window background; the in-game panel is darker than the dark one, so what reads here reads there.
        // 编辑器的窗口底色；游戏内面板比深色底更暗，这里看得清的在那里也看得清。
        private static readonly Color DarkBackground = new Color32(0x38, 0x38, 0x38, 0xFF);
        private static readonly Color LightBackground = new Color32(0xC8, 0xC8, 0xC8, 0xFF);

        // WCAG's minimum contrast for normal text. WCAG 对普通文字的最低对比度。
        private const float MinContrast = 4.5f;

        /// <summary>The colours of a member's tag. 成员标签的底色与字色。</summary>
        /// <param name="member">The member's configured colour. 成员配置的颜色。</param>
        /// <param name="darkSkin">Shown on a dark background. 显示在深色底上。</param>
        /// <param name="background">Tag background. 标签底色。</param>
        /// <param name="text">Tag text. 标签字色。</param>
        public static void MemberTag(Color member, bool darkSkin, out Color background, out Color text)
        {
            if (!TryGetHue(member, out float h))
            {
                background = darkSkin ? new Color32(0x5B, 0x5B, 0x5B, 0xFF) : new Color32(0xA6, 0xA6, 0xA6, 0xFF);
                text = darkSkin ? new Color32(0xF0, 0xF0, 0xF0, 0xFF) : new Color32(0x0C, 0x0C, 0x0C, 0xFF);
                return;
            }

            background = Hsl(h, darkSkin ? 0.38f : 0.48f, darkSkin ? 0.31f : 0.76f);
            text = Hsl(h, darkSkin ? 0.75f : 0.70f, darkSkin ? 0.90f : 0.14f);
        }

        /// <summary>The colour square next to a member's name in lists. 成员列表里名字旁的色块颜色。</summary>
        /// <param name="member">The member's configured colour. 成员配置的颜色。</param>
        /// <param name="darkSkin">Shown on a dark background. 显示在深色底上。</param>
        public static Color MemberSwatch(Color member, bool darkSkin)
        {
            if (!TryGetHue(member, out float h))
                return darkSkin ? new Color32(0xD8, 0xD8, 0xD8, 0xFF) : new Color32(0x5A, 0x5A, 0x5A, 0xFF);
            return Hsl(h, darkSkin ? 0.52f : 0.60f, darkSkin ? 0.62f : 0.38f);
        }

        /// <summary>
        /// The colour for a member's log text: the configured one when it reads on the background (contrast 4.5 or more),
        /// else a readable one of the same hue.
        /// 成员日志正文的颜色：配置的颜色在底色上看得清（对比度不低于 4.5）就用它，否则换成同色相的可读颜色。
        /// </summary>
        /// <param name="member">The member's configured colour. 成员配置的颜色。</param>
        /// <param name="darkSkin">Shown on a dark background. 显示在深色底上。</param>
        public static Color MemberText(Color member, bool darkSkin)
        {
            float a = Luminance(member), b = Luminance(darkSkin ? DarkBackground : LightBackground);
            if ((Mathf.Max(a, b) + 0.05f) / (Mathf.Min(a, b) + 0.05f) >= MinContrast) return member;

            // The same values ColorDispenser gives new members. 与 ColorDispenser 给新成员的值相同。
            float s = TryGetHue(member, out float h) ? (darkSkin ? 0.15f : 0.75f) : 0f;
            return Color.HSVToRGB(h, s, darkSkin ? 0.95f : 0.17f);
        }

        // False for white / gray / black, as in ColorDispenser. 白/灰/黑返回 false，与 ColorDispenser 一致。
        private static bool TryGetHue(Color color, out float h)
        {
            Color.RGBToHSV(color, out h, out float s, out _);
            return s >= 0.01f;
        }

        private static Color Hsl(float h, float s, float l)
        {
            float v = l + s * Mathf.Min(l, 1f - l);
            return Color.HSVToRGB(h, v > 0f ? 2f * (1f - l / v) : 0f, v);
        }

        // Relative luminance (WCAG). 相对亮度（WCAG）。
        private static float Luminance(Color c) =>
            0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);

        private static float Linear(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
    }
}
