using Godot;
using System.Collections.Generic;

namespace AetherSurge.UI;

public static class HudIconFactory
{
    static readonly Dictionary<string, Texture2D> Cache = new();

    public static Texture2D CreateAbilityIcon(string key)
    {
        if (Cache.TryGetValue($"ability:{key}", out var cached))
            return cached;

        var texture = key switch
        {
            "cleave" => CreatePatternIcon(new Color(0.28f, 0.16f, 0.10f), new Color(1f, 0.52f, 0.18f), IconPattern.Slash),
            "stone" => CreatePatternIcon(new Color(0.18f, 0.18f, 0.18f), new Color(0.76f, 0.70f, 0.58f), IconPattern.Shield),
            "slam" => CreatePatternIcon(new Color(0.16f, 0.10f, 0.08f), new Color(0.96f, 0.72f, 0.28f), IconPattern.Wave),
            "fury" => CreatePatternIcon(new Color(0.20f, 0.06f, 0.06f), new Color(1f, 0.20f, 0.14f), IconPattern.Burst),
            "frost" => CreatePatternIcon(new Color(0.08f, 0.14f, 0.22f), new Color(0.72f, 0.92f, 1f), IconPattern.Orb),
            "gust" => CreatePatternIcon(new Color(0.10f, 0.16f, 0.18f), new Color(0.86f, 0.96f, 1f), IconPattern.Wave),
            "volley" => CreatePatternIcon(new Color(0.12f, 0.10f, 0.18f), new Color(0.86f, 0.86f, 1f), IconPattern.Blade),
            "mark" => CreatePatternIcon(new Color(0.10f, 0.10f, 0.14f), new Color(0.98f, 0.94f, 0.72f), IconPattern.Burst),
            "raze_near" => CreatePatternIcon(new Color(0.16f, 0.06f, 0.04f), new Color(1f, 0.42f, 0.14f), IconPattern.Burst),
            "raze_mid" => CreatePatternIcon(new Color(0.18f, 0.07f, 0.04f), new Color(1f, 0.58f, 0.18f), IconPattern.Burst),
            "raze_far" => CreatePatternIcon(new Color(0.20f, 0.08f, 0.04f), new Color(1f, 0.74f, 0.24f), IconPattern.Burst),
            "requiem" => CreatePatternIcon(new Color(0.10f, 0.04f, 0.04f), new Color(1f, 0.36f, 0.18f), IconPattern.Wave),
            _ => CreatePatternIcon(new Color(0.12f, 0.12f, 0.14f), new Color(0.86f, 0.78f, 0.42f), IconPattern.Gem)
        };

        Cache[$"ability:{key}"] = texture;
        return texture;
    }

    public static Texture2D CreateItemIcon(string key)
    {
        if (Cache.TryGetValue($"item:{key}", out var cached))
            return cached;

        var texture = key switch
        {
            "healing_salve" => CreatePatternIcon(new Color(0.14f, 0.20f, 0.12f), new Color(0.28f, 0.92f, 0.34f), IconPattern.Potion),
            "clarity" => CreatePatternIcon(new Color(0.10f, 0.14f, 0.22f), new Color(0.42f, 0.72f, 1f), IconPattern.Potion),
            "tp_scroll" => CreatePatternIcon(new Color(0.16f, 0.08f, 0.20f), new Color(0.88f, 0.58f, 1f), IconPattern.Portal),
            "neutral_charm" => CreatePatternIcon(new Color(0.12f, 0.16f, 0.10f), new Color(0.82f, 1f, 0.64f), IconPattern.Gem),
            "boots" => CreatePatternIcon(new Color(0.18f, 0.10f, 0.06f), new Color(0.90f, 0.64f, 0.30f), IconPattern.Boot),
            "broadsword" => CreatePatternIcon(new Color(0.16f, 0.16f, 0.18f), new Color(0.92f, 0.92f, 0.96f), IconPattern.Blade),
            "chainmail" => CreatePatternIcon(new Color(0.12f, 0.12f, 0.16f), new Color(0.72f, 0.78f, 0.88f), IconPattern.Shield),
            "staff" => CreatePatternIcon(new Color(0.10f, 0.08f, 0.18f), new Color(0.74f, 0.56f, 1f), IconPattern.Staff),
            "ogre_axe" => CreatePatternIcon(new Color(0.18f, 0.08f, 0.08f), new Color(1f, 0.34f, 0.22f), IconPattern.Axe),
            "blade" => CreatePatternIcon(new Color(0.10f, 0.18f, 0.10f), new Color(0.60f, 1f, 0.54f), IconPattern.Blade),
            "ultimate_orb" => CreatePatternIcon(new Color(0.08f, 0.10f, 0.16f), new Color(0.74f, 0.84f, 1f), IconPattern.Orb),
            "mystic_staff" => CreatePatternIcon(new Color(0.08f, 0.06f, 0.18f), new Color(0.76f, 0.56f, 1f), IconPattern.Staff),
            "reaver" => CreatePatternIcon(new Color(0.20f, 0.08f, 0.08f), new Color(1f, 0.52f, 0.40f), IconPattern.Heart),
            "eaglesong" => CreatePatternIcon(new Color(0.08f, 0.12f, 0.08f), new Color(0.72f, 1f, 0.72f), IconPattern.Wing),
            _ => CreatePatternIcon(new Color(0.12f, 0.12f, 0.14f), new Color(0.86f, 0.78f, 0.42f), IconPattern.Gem)
        };

        Cache[$"item:{key}"] = texture;
        return texture;
    }

    public static Texture2D CreateStatusEffectIcon(string label, Color color, bool isDebuff)
    {
        string cacheKey = $"status:{label}:{color.ToHtml()}:{isDebuff}";
        if (Cache.TryGetValue(cacheKey, out var cached))
            return cached;

        string key = label.ToLowerInvariant();
        IconPattern pattern = key switch
        {
            var s when s.Contains("frost") => IconPattern.Orb,
            var s when s.Contains("gust") => IconPattern.Wave,
            var s when s.Contains("stone") => IconPattern.Shield,
            var s when s.Contains("berserk") => IconPattern.Burst,
            var s when s.Contains("mark") => IconPattern.Gem,
            var s when s.Contains("silence") => IconPattern.Portal,
            var s when s.Contains("slow") => IconPattern.Orb,
            _ => isDebuff ? IconPattern.Burst : IconPattern.Gem
        };

        Color background = isDebuff
            ? new Color(0.16f, 0.06f, 0.08f, 1f)
            : new Color(0.08f, 0.12f, 0.10f, 1f);
        var texture = CreatePatternIcon(background, color, pattern);
        Cache[cacheKey] = texture;
        return texture;
    }

    enum IconPattern
    {
        Slash,
        Shield,
        Wave,
        Burst,
        Potion,
        Boot,
        Portal,
        Gem,
        Blade,
        Staff,
        Axe,
        Orb,
        Heart,
        Wing
    }

    static Texture2D CreatePatternIcon(Color background, Color accent, IconPattern pattern)
    {
        const int size = 64;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float tx = x / (float)(size - 1);
                float ty = y / (float)(size - 1);
                Color baseColor = background.Lerp(accent.Darkened(0.65f), (tx * 0.35f) + (ty * 0.15f));
                image.SetPixel(x, y, baseColor);
            }
        }

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - size * 0.5f) / size;
                float ny = (y - size * 0.5f) / size;
                if (MatchesPattern(nx, ny, pattern))
                    image.SetPixel(x, y, accent);
            }
        }

        return ImageTexture.CreateFromImage(image);
    }

    static bool MatchesPattern(float x, float y, IconPattern pattern) => pattern switch
    {
        IconPattern.Slash => Mathf.Abs(y - x * 0.8f) < 0.06f || Mathf.Abs(y - x * 0.8f + 0.12f) < 0.04f,
        IconPattern.Shield => y > -0.28f && y < 0.22f && Mathf.Abs(x) < (0.30f - y * 0.2f) && y + Mathf.Abs(x) < 0.48f,
        IconPattern.Wave => Mathf.Abs(y - (Mathf.Sin((x + 0.5f) * Mathf.Pi * 2f) * 0.12f)) < 0.05f || (y > 0.12f && Mathf.Abs(x) < 0.22f),
        IconPattern.Burst => Mathf.Abs(x) < 0.08f || Mathf.Abs(y) < 0.08f || Mathf.Abs(x - y) < 0.05f || Mathf.Abs(x + y) < 0.05f,
        IconPattern.Potion => y > -0.12f && y < 0.28f && Mathf.Abs(x) < 0.16f + (y * 0.18f) || (y < -0.12f && y > -0.28f && Mathf.Abs(x) < 0.08f),
        IconPattern.Boot => (x > -0.10f && x < 0.10f && y > -0.30f && y < 0.06f) || (y > 0.04f && y < 0.18f && x > -0.10f && x < 0.28f),
        IconPattern.Portal => Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.22f) < 0.04f || Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.10f) < 0.03f,
        IconPattern.Gem => Mathf.Abs(x) + Mathf.Abs(y) < 0.26f && Mathf.Abs(y) < 0.24f,
        IconPattern.Blade => (Mathf.Abs(x) < 0.04f && y > -0.34f && y < 0.20f) || (y < -0.18f && Mathf.Abs(x) < (0.16f + y + 0.34f)) || (y > 0.16f && Mathf.Abs(x) < 0.14f),
        IconPattern.Staff => (Mathf.Abs(x) < 0.04f && y > -0.34f && y < 0.30f) || ((x * x) + ((y + 0.24f) * (y + 0.24f)) < 0.028f),
        IconPattern.Axe => (Mathf.Abs(x) < 0.04f && y > -0.30f && y < 0.30f) || (x > 0.02f && x < 0.24f && y > -0.28f && y < 0.02f) || (x < -0.02f && x > -0.20f && y > -0.22f && y < -0.02f),
        IconPattern.Orb => (x * x) + (y * y) < 0.075f || Mathf.Abs(y - 0.20f) < 0.03f && Mathf.Abs(x) < 0.16f,
        IconPattern.Heart => (Mathf.Pow(x - 0.10f, 2) + Mathf.Pow(y - 0.08f, 2) < 0.025f) || (Mathf.Pow(x + 0.10f, 2) + Mathf.Pow(y - 0.08f, 2) < 0.025f) || (y > 0.04f && Mathf.Abs(x) < (0.28f - y * 0.7f)),
        IconPattern.Wing => (y < 0.04f && y > -0.30f && x < 0.24f && x > -0.24f && (y < -Mathf.Abs(x) * 0.7f + 0.08f)) || (y > -0.04f && y < 0.18f && Mathf.Abs(x) < 0.10f),
        _ => false
    };
}
