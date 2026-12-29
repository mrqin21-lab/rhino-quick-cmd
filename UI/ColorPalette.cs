using System;
using Eto.Drawing;

namespace RhinoQuickCmd.UI
{
    /// <summary>
    /// 色条选项定义
    /// </summary>
    public sealed class AccentOption
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public Color ColorValue { get; set; }

        public AccentOption(string key, string label, Color colorValue)
        {
            Key = key;
            Label = label;
            ColorValue = colorValue;
        }
    }

    /// <summary>
    /// 自适应 Rhino 8 浅色/深色主题的配色方案
    /// </summary>
    public sealed class ColorPalette
    {
        public Color Background { get; private set; }
        public Color Text { get; private set; }
        public Color MutedText { get; private set; }
        public Color Divider { get; private set; }
        public Color HoverBackground { get; private set; }
        public Color PressedBackground { get; private set; }
        public Color BadgeBackground { get; private set; }
        public Color BadgeText { get; private set; }
        public Color InsertLine { get; private set; }
        public Color FlashBackground { get; private set; }
        public Color DragGhostBackground { get; private set; }
        public bool IsDark { get; private set; }

        public static readonly AccentOption[] AccentOptions = new AccentOption[]
        {
            new AccentOption("None", "无色", Color.FromArgb(0, 0, 0, 0)),
            new AccentOption("Blue", "淡蓝 · 曲线", Color.FromArgb(92, 156, 230)),
            new AccentOption("Green", "淡绿 · 曲面", Color.FromArgb(91, 178, 126)),
            new AccentOption("Orange", "淡橙 · 网格/编辑", Color.FromArgb(230, 158, 76)),
            new AccentOption("Teal", "淡青 · 变换", Color.FromArgb(72, 176, 178)),
            new AccentOption("Purple", "淡紫 · 脚本/插件", Color.FromArgb(155, 126, 214)),
            new AccentOption("Red", "柔和红 · 高频重点", Color.FromArgb(224, 108, 108))
        };

        public static ColorPalette LoadFromRhino()
        {
            ColorPalette p = new ColorPalette();
            Color bg = SystemColors.ControlBackground;
            Color fg = SystemColors.ControlText;
            Color divider = Color.FromArgb(215, 215, 215);

            try
            {
                if (Rhino.UI.ThemeSettings.Content != null)
                {
                    bg = Rhino.UI.ThemeSettings.Content.Background;
                    divider = Rhino.UI.ThemeSettings.Content.Divider;
                    if (Rhino.UI.ThemeSettings.Content.Text != null)
                    {
                        fg = Rhino.UI.ThemeSettings.Content.Text.Enabled;
                    }
                }
            }
            catch
            {
                bg = SystemColors.ControlBackground;
                fg = SystemColors.ControlText;
                divider = Color.FromArgb(215, 215, 215);
            }

            // 根据背景亮度判断深色/浅色主题
            float lum = 0.299f * bg.R + 0.587f * bg.G + 0.114f * bg.B;
            p.IsDark = lum < 0.5f;
            p.Background = bg;
            p.Text = fg;

            if (p.IsDark)
            {
                p.MutedText = Color.FromArgb(165, 165, 170);
                p.Divider = Color.FromArgb(80, 80, 86);
                p.HoverBackground = Color.FromArgb(255, 255, 255, 26);
                p.PressedBackground = Color.FromArgb(255, 255, 255, 44);
                p.BadgeBackground = Color.FromArgb(255, 255, 255, 24);
                p.BadgeText = Color.FromArgb(190, 194, 200);
                p.InsertLine = Color.FromArgb(90, 165, 245);
                p.FlashBackground = Color.FromArgb(235, 190, 70, 95);
                p.DragGhostBackground = Color.FromArgb(90, 155, 235, 55);
            }
            else
            {
                p.MutedText = Color.FromArgb(130, 134, 140);
                p.Divider = Color.FromArgb(
                    (int)Math.Max(0, Math.Min(255, divider.Rb)),
                    (int)Math.Max(0, Math.Min(255, divider.Gb)),
                    (int)Math.Max(0, Math.Min(255, divider.Bb)));
                // 若系统分隔线过浅或过深则微调为柔和灰
                float dLum = 0.299f * p.Divider.R + 0.587f * p.Divider.G + 0.114f * p.Divider.B;
                if (dLum > 0.94f || dLum < 0.55f)
                {
                    p.Divider = Color.FromArgb(218, 222, 228);
                }
                p.HoverBackground = Color.FromArgb(0, 0, 0, 14);
                p.PressedBackground = Color.FromArgb(0, 0, 0, 28);
                p.BadgeBackground = Color.FromArgb(0, 0, 0, 13);
                p.BadgeText = Color.FromArgb(115, 120, 128);
                p.InsertLine = Color.FromArgb(46, 125, 220);
                p.FlashBackground = Color.FromArgb(255, 224, 110, 150);
                p.DragGhostBackground = Color.FromArgb(50, 125, 220, 38);
            }

            return p;
        }

        public static Color GetAccentColor(string key)
        {
            if (string.IsNullOrEmpty(key) || string.Equals(key, "None", StringComparison.OrdinalIgnoreCase))
            {
                return Color.FromArgb(0, 0, 0, 0);
            }
            for (int i = 0; i < AccentOptions.Length; i++)
            {
                if (string.Equals(AccentOptions[i].Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return AccentOptions[i].ColorValue;
                }
            }
            return Color.FromArgb(0, 0, 0, 0);
        }

        public static string GetAccentLabel(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return "无色";
            }
            for (int i = 0; i < AccentOptions.Length; i++)
            {
                if (string.Equals(AccentOptions[i].Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    return AccentOptions[i].Label;
                }
            }
            return "无色";
        }
    }
}
