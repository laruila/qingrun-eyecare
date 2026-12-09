using System;
using System.Collections.Generic;
using System.Drawing;

namespace QingRunEyeCare
{
    internal sealed class ThemePreset
    {
        private static readonly Color DefaultCustomColor = Color.FromArgb(220, 235, 214);

        internal string Id;
        internal string Name;
        internal Color Tint;
        internal string Detail;

        internal string Hex
        {
            get { return string.Format("#{0:X2}{1:X2}{2:X2}", Tint.R, Tint.G, Tint.B); }
        }

        internal static List<ThemePreset> BuiltIn()
        {
            List<ThemePreset> list = new List<ThemePreset>();
            list.Add(New("beans", "豆沙绿", 220, 234, 216, "柔和经典"));
            list.Add(New("sage", "鼠尾草", 216, 228, 207, "低饱和"));
            list.Add(New("forest", "森林晨雾", 211, 228, 211, "清透自然"));
            list.Add(New("mint", "薄荷青", 214, 237, 229, "清爽提神"));
            list.Add(New("olive", "橄榄纸", 231, 232, 201, "温润偏黄"));
            list.Add(New("celadon", "青瓷", 215, 231, 226, "安静平衡"));
            list.Add(New("sand", "暖沙", 241, 226, 202, "夜间柔和"));
            list.Add(New("almond", "杏仁", 242, 231, 216, "暖白舒适"));
            list.Add(New("rose", "淡玫瑰", 241, 222, 224, "柔和低刺激"));
            list.Add(New("mistblue", "雾蓝", 220, 231, 237, "清凉舒缓"));
            list.Add(New("bamboo", "竹影", 224, 235, 216, "清雅均衡"));
            return list;
        }

        internal static ThemePreset New(
            string id,
            string name,
            int red,
            int green,
            int blue,
            string detail)
        {
            ThemePreset preset = new ThemePreset();
            preset.Id = id;
            preset.Name = name;
            preset.Tint = Color.FromArgb(red, green, blue);
            preset.Detail = detail;
            return preset;
        }

        internal static ThemePreset Custom(Color color)
        {
            Color safe = MakeComfortableTint(color);
            ThemePreset preset = new ThemePreset();
            preset.Id = "custom";
            preset.Name = "自定义";
            preset.Tint = safe;
            preset.Detail = "个人色";
            return preset;
        }

        internal static ThemePreset DefaultCustom()
        {
            return Custom(DefaultCustomColor);
        }

        internal double[] GetMultipliers(int intensityPercent)
        {
            double strength = Math.Max(20, Math.Min(90, intensityPercent)) / 100.0;
            double red = 1.0 - (1.0 - Tint.R / 255.0) * strength;
            double green = 1.0 - (1.0 - Tint.G / 255.0) * strength;
            double blue = 1.0 - (1.0 - Tint.B / 255.0) * strength;

            return new double[]
            {
                Math.Max(0.62, Math.Min(1.0, red)),
                Math.Max(0.62, Math.Min(1.0, green)),
                Math.Max(0.62, Math.Min(1.0, blue))
            };
        }

        private static Color MakeComfortableTint(Color input)
        {
            double hue;
            double saturation;
            double lightness;
            ToHsl(input, out hue, out saturation, out lightness);

            double safeSaturation = Math.Min(0.34, Math.Max(0.08, saturation));
            double safeLightness = 0.90;
            return FromHsl(hue, safeSaturation, safeLightness);
        }

        private static void ToHsl(Color color, out double hue, out double saturation, out double lightness)
        {
            double r = color.R / 255.0;
            double g = color.G / 255.0;
            double b = color.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;

            lightness = (max + min) / 2.0;
            if (delta < 0.000001)
            {
                hue = 0;
                saturation = 0;
                return;
            }

            saturation = lightness > 0.5
                ? delta / (2.0 - max - min)
                : delta / (max + min);

            if (max == r)
            {
                hue = (g - b) / delta + (g < b ? 6.0 : 0.0);
            }
            else if (max == g)
            {
                hue = (b - r) / delta + 2.0;
            }
            else
            {
                hue = (r - g) / delta + 4.0;
            }

            hue /= 6.0;
        }

        private static Color FromHsl(double hue, double saturation, double lightness)
        {
            if (saturation <= 0.000001)
            {
                int gray = (int)Math.Round(lightness * 255.0);
                return Color.FromArgb(gray, gray, gray);
            }

            double q = lightness < 0.5
                ? lightness * (1.0 + saturation)
                : lightness + saturation - lightness * saturation;
            double p = 2.0 * lightness - q;

            int red = (int)Math.Round(HueToRgb(p, q, hue + 1.0 / 3.0) * 255.0);
            int green = (int)Math.Round(HueToRgb(p, q, hue) * 255.0);
            int blue = (int)Math.Round(HueToRgb(p, q, hue - 1.0 / 3.0) * 255.0);
            return Color.FromArgb(
                Math.Max(0, Math.Min(255, red)),
                Math.Max(0, Math.Min(255, green)),
                Math.Max(0, Math.Min(255, blue)));
        }

        private static double HueToRgb(double p, double q, double t)
        {
            if (t < 0.0)
            {
                t += 1.0;
            }
            if (t > 1.0)
            {
                t -= 1.0;
            }
            if (t < 1.0 / 6.0)
            {
                return p + (q - p) * 6.0 * t;
            }
            if (t < 1.0 / 2.0)
            {
                return q;
            }
            if (t < 2.0 / 3.0)
            {
                return p + (q - p) * (2.0 / 3.0 - t) * 6.0;
            }
            return p;
        }
    }
}
