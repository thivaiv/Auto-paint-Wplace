namespace WplacePainter.Core;

// thong tin 1 mau chuan trong bang 63 mau chinh thuc cua wplace
public readonly record struct PaletteColor(int Index, string Name, RgbColor Color);

// bang 63 mau dac chinh thuc cua wplace ho tro hieu chuan theo tung may tinh
public static class WplacePalette
{
    public static readonly RgbColor[] DefaultWhiteMapBackgrounds =
    [
        new(248, 244, 240), // #F8F4F0 nen dat am
        new(242, 242, 242), // #F2F2F2 nen xam trang trung tinh
        new(243, 246, 250), // #F3F6FA nen trang anh xanh nhat
        new(242, 245, 238)  // #F2F5EE nen cong vien trang nhat
    ];

    public static readonly PaletteColor[] DefaultColors =
    [
        // hang 1 (32 mau)
        new(0, "Black", new RgbColor(0, 0, 0)),
        new(1, "Dark Gray", new RgbColor(60, 60, 60)),
        new(2, "Gray", new RgbColor(120, 120, 120)),
        new(3, "Medium Gray", new RgbColor(170, 170, 170)),
        new(4, "Light Gray", new RgbColor(210, 210, 210)),
        new(5, "White", new RgbColor(255, 255, 255)),
        new(6, "Deep Red", new RgbColor(96, 0, 24)),
        new(7, "Dark Red", new RgbColor(165, 14, 30)),
        new(8, "Red", new RgbColor(237, 28, 36)),
        new(9, "Light Red", new RgbColor(250, 128, 114)),
        new(10, "Dark Orange", new RgbColor(228, 92, 26)),
        new(11, "Orange", new RgbColor(255, 127, 39)),
        new(12, "Gold", new RgbColor(246, 170, 9)),
        new(13, "Yellow", new RgbColor(249, 221, 59)),
        new(14, "Light Yellow", new RgbColor(255, 250, 188)),
        new(15, "Dark Goldenrod", new RgbColor(156, 132, 49)),
        new(16, "Goldenrod", new RgbColor(197, 173, 49)),
        new(17, "Light Goldenrod", new RgbColor(232, 212, 95)),
        new(18, "Dark Olive", new RgbColor(74, 107, 58)),
        new(19, "Olive", new RgbColor(90, 148, 74)),
        new(20, "Light Olive", new RgbColor(132, 197, 115)),
        new(21, "Dark Green", new RgbColor(14, 185, 104)),
        new(22, "Green", new RgbColor(19, 230, 123)),
        new(23, "Light Green", new RgbColor(135, 255, 94)),
        new(24, "Dark Teal", new RgbColor(12, 129, 110)),
        new(25, "Teal", new RgbColor(16, 174, 166)),
        new(26, "Light Teal", new RgbColor(19, 225, 190)),
        new(27, "Dark Cyan", new RgbColor(15, 121, 159)),
        new(28, "Cyan", new RgbColor(96, 247, 242)),
        new(29, "Light Cyan", new RgbColor(187, 250, 242)),
        new(30, "Dark Blue", new RgbColor(40, 80, 158)),
        new(31, "Blue", new RgbColor(64, 147, 228)),

        // hang 2 (31 mau dac)
        new(32, "Light Blue", new RgbColor(125, 199, 255)),
        new(33, "Dark Indigo", new RgbColor(77, 49, 184)),
        new(34, "Indigo", new RgbColor(107, 80, 246)),
        new(35, "Light Indigo", new RgbColor(153, 177, 251)),
        new(36, "Dark Slate Blue", new RgbColor(74, 66, 132)),
        new(37, "Slate Blue", new RgbColor(122, 113, 196)),
        new(38, "Light Slate Blue", new RgbColor(181, 174, 241)),
        new(39, "Dark Purple", new RgbColor(120, 12, 153)),
        new(40, "Purple", new RgbColor(170, 56, 185)),
        new(41, "Light Purple", new RgbColor(224, 159, 249)),
        new(42, "Dark Pink", new RgbColor(203, 0, 122)),
        new(43, "Pink", new RgbColor(236, 31, 128)),
        new(44, "Light Pink", new RgbColor(243, 141, 169)),
        new(45, "Dark Peach", new RgbColor(155, 82, 73)),
        new(46, "Medium Peach", new RgbColor(209, 128, 120)),
        new(47, "Salmon", new RgbColor(250, 182, 164)),
        new(48, "Dark Brown", new RgbColor(104, 70, 52)),
        new(49, "Brown", new RgbColor(149, 104, 42)),
        new(50, "Light Brown", new RgbColor(219, 164, 99)),
        new(51, "Dark Tan", new RgbColor(123, 99, 82)),
        new(52, "Tan", new RgbColor(156, 132, 107)),
        new(53, "Light Tan", new RgbColor(214, 181, 148)),
        new(54, "Dark Beige", new RgbColor(209, 128, 81)),
        new(55, "Peach", new RgbColor(248, 178, 119)),
        new(56, "Light Peach", new RgbColor(255, 197, 165)),
        new(57, "Dark Khaki", new RgbColor(109, 100, 63)),
        new(58, "Khaki", new RgbColor(148, 140, 107)),
        new(59, "Light Khaki", new RgbColor(205, 197, 158)),
        new(60, "Dark Slate", new RgbColor(51, 57, 65)),
        new(61, "Slate", new RgbColor(109, 117, 141)),
        new(62, "Light Slate", new RgbColor(179, 185, 209))
    ];

    public static PaletteColor[] Colors { get; private set; } = (PaletteColor[])DefaultColors.Clone();
    public static RgbColor[] WhiteMapBackgrounds { get; private set; } = (RgbColor[])DefaultWhiteMapBackgrounds.Clone();
    public static RgbColor MapLandBg => WhiteMapBackgrounds[0];
    public static int Version { get; private set; } = 1;
    public static bool IsCalibrated { get; private set; }
    public static PaletteProfile? ActiveProfile { get; private set; }

    public static bool LoadCalibrationFromDisk(string? path = null)
    {
        PaletteProfile? profile = PaletteProfile.Load(path);
        if (profile is null) return false;
        return ApplyCalibration(profile);
    }

    public static bool ApplyCalibration(PaletteProfile profile)
    {
        if (profile.HexColors.Length != DefaultColors.Length)
        {
            return false;
        }

        var nextColors = new PaletteColor[DefaultColors.Length];
        var nextRgbs = new RgbColor[DefaultColors.Length];
        for (int i = 0; i < DefaultColors.Length; i++)
        {
            if (!PaletteProfile.TryParseHex(profile.HexColors[i], out RgbColor rgb))
            {
                return false;
            }
            nextRgbs[i] = rgb;
            nextColors[i] = new PaletteColor(i, DefaultColors[i].Name, rgb);
        }

        var nextBgs = new List<RgbColor>(DefaultWhiteMapBackgrounds.Length);
        if (profile.MapBackgroundHex is { Length: > 0 })
        {
            foreach (string hex in profile.MapBackgroundHex)
            {
                if (PaletteProfile.TryParseHex(hex, out RgbColor bg))
                {
                    nextBgs.Add(bg);
                }
            }
        }
        if (nextBgs.Count == 0)
        {
            nextBgs.AddRange(ComputeAdaptedMapBackgrounds(nextRgbs));
        }

        Colors = nextColors;
        WhiteMapBackgrounds = nextBgs.ToArray();
        IsCalibrated = true;
        ActiveProfile = profile;
        Version++;
        return true;
    }

    public static void ResetToDefault()
    {
        Colors = (PaletteColor[])DefaultColors.Clone();
        WhiteMapBackgrounds = (RgbColor[])DefaultWhiteMapBackgrounds.Clone();
        IsCalibrated = false;
        ActiveProfile = null;
        Version++;
    }

    // noi suy cac nen ban do gan trang theo ty le mau trang va xam nhat da hieu chuan cua may hien tai
    public static RgbColor[] ComputeAdaptedMapBackgrounds(IReadOnlyList<RgbColor> calibrated63)
    {
        if (calibrated63.Count < 6)
        {
            return (RgbColor[])DefaultWhiteMapBackgrounds.Clone();
        }

        RgbColor cGray = calibrated63[4];
        RgbColor cWhite = calibrated63[5];

        static byte AdaptChannel(byte defVal, byte calGray, byte calWhite)
        {
            // noi suy tuyen tinh giua moc Light Gray (210) va White (255)
            double t = (defVal - 210.0) / 45.0;
            double v = calGray + t * (calWhite - calGray);
            if (calWhite <= calGray)
            {
                v = defVal * (calWhite / 255.0);
            }
            return (byte)Math.Clamp((int)Math.Round(v), 0, 255);
        }

        var adapted = new RgbColor[DefaultWhiteMapBackgrounds.Length];
        for (int i = 0; i < DefaultWhiteMapBackgrounds.Length; i++)
        {
            RgbColor def = DefaultWhiteMapBackgrounds[i];
            adapted[i] = new RgbColor(
                AdaptChannel(def.R, cGray.R, cWhite.R),
                AdaptChannel(def.G, cGray.G, cWhite.G),
                AdaptChannel(def.B, cGray.B, cWhite.B));
        }
        return adapted;
    }

    public static (PaletteColor Nearest, float DeltaE) FindNearest(RgbColor color)
    {
        PaletteColor[] palette = Colors;
        PaletteColor best = palette[0];
        float bestDe = float.MaxValue;
        for (int i = 0; i < palette.Length; i++)
        {
            float d = ColorMath.DeltaE2000(color, palette[i].Color);
            if (d < bestDe)
            {
                bestDe = d;
                best = palette[i];
                if (d == 0f) break;
            }
        }
        return (best, bestDe);
    }

    public static bool TryFindExact(RgbColor color, out PaletteColor match)
    {
        PaletteColor[] palette = Colors;
        for (int i = 0; i < palette.Length; i++)
        {
            if (palette[i].Color == color)
            {
                match = palette[i];
                return true;
            }
        }
        match = default;
        return false;
    }

    // tu dong lay danh sach toi da 10 mau hang xom gan nhat trong bang 63 mau de ne
    public static List<RgbColor> GetAutoExcludes(
        IReadOnlyList<RgbColor> targets,
        float tolerance,
        IReadOnlyList<RgbColor>? manualExcludes = null)
    {
        var result = new List<RgbColor>(14);
        if (targets.Count == 0) return result;

        PaletteColor[] palette = Colors;
        var matchedIndices = new HashSet<int>();
        foreach (var t in targets)
        {
            bool anyClose = false;
            for (int i = 0; i < palette.Length; i++)
            {
                if (ColorMath.DeltaE2000(t, palette[i].Color) <= 2.0f)
                {
                    matchedIndices.Add(i);
                    anyClose = true;
                }
            }

            if (!anyClose)
            {
                var (nearest, d) = FindNearest(t);
                if (d <= 4.0f)
                {
                    matchedIndices.Add(nearest.Index);
                }
            }
        }

        float maxNeighborDist = Math.Max(22f, tolerance * 2.4f + 10f);
        var rivals = new List<(float Dist, RgbColor Color)>();
        for (int i = 0; i < palette.Length; i++)
        {
            if (matchedIndices.Contains(i)) continue;
            float minDe = ColorMath.MinDeltaE(palette[i].Color, targets);
            if (minDe <= maxNeighborDist)
            {
                rivals.Add((minDe, palette[i].Color));
            }
        }

        rivals.Sort((a, b) => a.Dist.CompareTo(b.Dist));
        int take = Math.Min(10, rivals.Count);
        for (int i = 0; i < take; i++)
        {
            result.Add(rivals[i].Color);
        }

        // neu dang chon mau trang, tu dong ne them cac nen ban do gan trang
        RgbColor white = palette[5].Color;
        for (int i = 0; i < targets.Count; i++)
        {
            if (ColorMath.DeltaE2000(targets[i], white) <= 1.5f)
            {
                foreach (var bg in WhiteMapBackgrounds)
                {
                    if (!result.Contains(bg) && !targets.Contains(bg))
                    {
                        result.Add(bg);
                    }
                }
                break;
            }
        }

        if (manualExcludes is not null)
        {
            foreach (var ex in manualExcludes)
            {
                if (!result.Contains(ex) && !targets.Contains(ex))
                {
                    result.Add(ex);
                }
            }
        }

        return result;
    }
}
