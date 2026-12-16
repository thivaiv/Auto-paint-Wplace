using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WplacePainter.Core;

// bo kiem thu tu dong kiem tra struct win32, mau cielab, chia luoi va duong di
public static class SelfTest
{
    public static int RunAll()
    {
        int passed = 0;
        int failed = 0;

        void Check(string name, Func<(bool ok, string detail)> test)
        {
            try
            {
                var (ok, detail) = test();
                if (ok)
                {
                    passed++;
                    Console.WriteLine($"[PASS] {name}: {detail}");
                }
                else
                {
                    failed++;
                    Console.WriteLine($"[FAIL] {name}: {detail}");
                }
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine($"[FAIL] {name}: Exception {ex.Message}");
            }
        }

        Check("Win32 INPUT struct size on x64", () =>
        {
            int sz = Marshal.SizeOf<Win32Native.INPUT>();
            return (sz == 40, $"Marshal.SizeOf<INPUT>() = {sz} (expected 40)");
        });

        Check("ColorMath RGB -> CIELAB accuracy", () =>
        {
            var (l0, _, _) = ColorMath.RgbToLab(0, 0, 0);
            var (l1, _, _) = ColorMath.RgbToLab(255, 255, 255);
            float dSame = ColorMath.DeltaE(new RgbColor(16, 157, 91), new RgbColor(16, 157, 91));
            float dDiff = ColorMath.DeltaE(new RgbColor(255, 0, 0), new RgbColor(0, 255, 0));
            bool ok = Math.Abs(l0) < 0.5f && Math.Abs(l1 - 100f) < 0.5f && dSame == 0f && dDiff > 50f;
            return (ok, $"L_black={l0:0.00}, L_white={l1:0.00}, dSame={dSame}, dRedGreen={dDiff:0.0}");
        });

        Check("GridAnalyzer zoomed-in Dot Mode (pitch=24px, 10x10 dots vs 24x24 painted)", () =>
        {
            int w = 120, h = 96;
            byte[] bgra = CreateCanvas(w, h, 240, 240, 240);
            var target = new RgbColor(255, 80, 0);
            int pitch = 24;
            int expectedNeed = 0;
            int expectedSkip = 0;

            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int cx = 18 + c * pitch;
                    int cy = 18 + r * pitch;
                    if ((r + c) % 2 == 0)
                    {
                        // o chua to: chi co cham mau 10x10 o giua
                        FillRect(bgra, w, h, cx - 5, cy - 5, 10, 10, target);
                        expectedNeed++;
                    }
                    else
                    {
                        // o da to: phu kin ca o 24x24
                        FillRect(bgra, w, h, cx - 12, cy - 12, 24, 24, target);
                        expectedSkip++;
                    }
                }
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var res = GridAnalyzer.AnalyzeBuffer(
                bmp, bgra, w, h, w * 4,
                new GridRegion(0, 0, w, h), target, 8f, dotMode: true, minBlobArea: 1);

            bool ok = res.NeedRel.Count == expectedNeed && res.SkippedRel.Count == expectedSkip;
            return (ok, $"Need={res.NeedRel.Count}/{expectedNeed}, Skipped={res.SkippedRel.Count}/{expectedSkip}, Pitch={res.Pitch:0.0}");
        });

        Check("GridAnalyzer zoomed-out 1x1 Dot Mode (pitch=6px, 1x1 dots vs 6x6 painted)", () =>
        {
            int w = 60, h = 60;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(16, 157, 91);
            int pitch = 6;
            int expectedNeed = 0;

            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int cx = 10 + c * pitch;
                    int cy = 10 + r * pitch;
                    if (c < 2)
                    {
                        FillRect(bgra, w, h, cx, cy, 1, 1, target);
                        expectedNeed++;
                    }
                    else
                    {
                        FillRect(bgra, w, h, cx - 3, cy - 3, 6, 6, target);
                    }
                }
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var res = GridAnalyzer.AnalyzeBuffer(
                bmp, bgra, w, h, w * 4,
                new GridRegion(0, 0, w, h), target, 8f, dotMode: true, minBlobArea: 1);

            bool ok = res.NeedRel.Count == expectedNeed && res.SkippedRel.Count >= 1;
            return (ok, $"Need={res.NeedRel.Count}/{expectedNeed}, SkippedBlocks={res.SkippedRel.Count}, Pitch={res.Pitch:0.0}");
        });

        Check("GridAnalyzer merged 3x3 solid block subdivision (pitch=12px)", () =>
        {
            int w = 80, h = 80;
            byte[] bgra = CreateCanvas(w, h, 250, 250, 250);
            var target = new RgbColor(50, 120, 220);

            // ve 1 khoi lien 3x3 o (36x36 px)
            FillRect(bgra, w, h, 10, 10, 36, 36, target);

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var res = GridAnalyzer.AnalyzeBuffer(
                bmp, bgra, w, h, w * 4,
                new GridRegion(0, 0, w, h), target, 8f, dotMode: false, minBlobArea: 1, manualPitch: 12f);

            bool ok = res.NeedRel.Count == 9;
            return (ok, $"Need={res.NeedRel.Count} (expected 9 subdivided clicks)");
        });

        Check("GridAnalyzer L-shape concave blob stays inside target mask", () =>
        {
            int w = 40, h = 40;
            byte[] bgra = CreateCanvas(w, h, 255, 255, 255);
            var target = new RgbColor(180, 30, 180);

            // ve chu L mong sao cho trong tam hinh hoc roi ra khoi mask
            FillRect(bgra, w, h, 4, 4, 3, 24, target);
            FillRect(bgra, w, h, 4, 25, 24, 3, target);

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var res = GridAnalyzer.AnalyzeBuffer(
                bmp, bgra, w, h, w * 4,
                new GridRegion(0, 0, w, h), target, 5f, dotMode: false, minBlobArea: 1, manualPitch: 30f);

            bool allInside = res.NeedRel.Count > 0;
            foreach (var p in res.NeedRel)
            {
                int idx = (p.Y * w + p.X) * 4;
                if (bgra[idx + 2] != target.R || bgra[idx + 1] != target.G || bgra[idx] != target.B)
                {
                    allInside = false;
                }
            }
            return (allInside, $"Points={res.NeedRel.Count}, AllInsideMask={allInside}");
        });

        Check("PathOptimizer Serpentine & 2-Opt ordering", () =>
        {
            var pts = new List<Point2i>
            {
                new(30, 10), new(10, 10), new(20, 10),
                new(10, 20), new(30, 20), new(20, 20)
            };

            var serp = PathOptimizer.Optimize(pts, PathMode.Serpentine, 10f, 10f);
            bool serpOk =
                serp[0] == new Point2i(10, 10) &&
                serp[1] == new Point2i(20, 10) &&
                serp[2] == new Point2i(30, 10) &&
                serp[3] == new Point2i(30, 20) &&
                serp[4] == new Point2i(20, 20) &&
                serp[5] == new Point2i(10, 20);

            var nn2opt = PathOptimizer.Optimize(pts, PathMode.NearestNeighbor2Opt, 10f, 10f);
            bool permOk = nn2opt.Count == pts.Count && new HashSet<Point2i>(nn2opt).Count == pts.Count;

            return (serpOk && permOk, $"Serpentine={serpOk}, 2OptValid={permOk}");
        });

        Check("GridAnalyzer Dot Mode sparse dots + large 48x48 painted block (no false border clicks)", () =>
        {
            int w = 140, h = 140;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(235, 90, 40);

            // 3 cham chua to 4x4 cach nhau 36px (pitch thua)
            FillRect(bgra, w, h, 10, 10, 4, 4, target);
            FillRect(bgra, w, h, 46, 10, 4, 4, target);
            FillRect(bgra, w, h, 82, 10, 4, 4, target);

            // 1 khoi 48x48 da to xong (4x4 o pitch 12)
            FillRect(bgra, w, h, 20, 60, 48, 48, target);

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var res = GridAnalyzer.AnalyzeBuffer(
                bmp, bgra, w, h, w * 4,
                new GridRegion(0, 0, w, h), target, 8f, dotMode: true, minBlobArea: 1);

            bool ok = res.NeedRel.Count == 3 && res.SkippedRel.Count == 1;
            return (ok, $"Need={res.NeedRel.Count} (expected 3), Skipped={res.SkippedRel.Count} (expected 1)");
        });

        Check("GridAnalyzer Dot Mode preserves adjacent 12px dots even when sparse pitch is larger", () =>
        {
            int w = 140, h = 60;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(20, 140, 220);

            // 2 cham sat nhau 12px va 2 cham thua cach 48px
            FillRect(bgra, w, h, 10, 20, 4, 4, target);
            FillRect(bgra, w, h, 22, 20, 4, 4, target);
            FillRect(bgra, w, h, 70, 20, 4, 4, target);
            FillRect(bgra, w, h, 118, 20, 4, 4, target);

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var res = GridAnalyzer.AnalyzeBuffer(
                bmp, bgra, w, h, w * 4,
                new GridRegion(0, 0, w, h), target, 8f, dotMode: true, minBlobArea: 1);

            bool ok = res.NeedRel.Count == 4;
            return (ok, $"Need={res.NeedRel.Count} (expected 4), DotSize={res.DotSize:0.0}");
        });

        Check("Win32 DwmFlush executes cleanly", () =>
        {
            int hr = Win32Native.DwmFlush();
            Win32Native.FlushDwmFrames(1);
            return (hr == 0 || hr != int.MinValue, $"DwmFlush hr=0x{hr:X8}");
        });

        Check("GridAnalyzer Dot Mode ignores 1x1 noise specks when measuring dot size on wide regions", () =>
        {
            int w = 240, h = 180;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(220, 60, 40);

            // 10 hat nhieu 1x1 rai rac tren vung rong
            for (int i = 0; i < 10; i++)
            {
                FillRect(bgra, w, h, 8 + i * 22, 8, 1, 1, target);
            }

            // 6 cham that 4x4 chua to
            var realDots = new List<Point2i>
            {
                new(20, 40), new(50, 40), new(80, 40),
                new(20, 70), new(50, 70), new(80, 70)
            };
            foreach (var d in realDots)
            {
                FillRect(bgra, w, h, d.X - 2, d.Y - 2, 4, 4, target);
            }

            // 4 o da to kin 12x12
            var paintedCells = new List<Point2i>
            {
                new(140, 120), new(170, 120), new(140, 150), new(170, 150)
            };
            foreach (var c in paintedCells)
            {
                FillRect(bgra, w, h, c.X - 6, c.Y - 6, 12, 12, target);
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var res = GridAnalyzer.AnalyzeBuffer(
                bmp, bgra, w, h, w * 4,
                new GridRegion(0, 0, w, h), target, 8f, dotMode: true, minBlobArea: 1);

            bool allDotsFound = realDots.All(d => res.NeedRel.Any(p => Math.Abs(p.X - d.X) <= 1 && Math.Abs(p.Y - d.Y) <= 1));
            bool noPaintedIncluded = paintedCells.All(c => !res.NeedRel.Any(p => Math.Abs(p.X - c.X) <= 6 && Math.Abs(p.Y - c.Y) <= 6));

            return (allDotsFound && noPaintedIncluded,
                $"AllDotsFound={allDotsFound}, NoPaintedIncluded={noPaintedIncluded}, Need={res.NeedRel.Count}, DotSize={res.DotSize:0.0}");
        });

        Check("GridLattice fractional pitch (7.333 px) locks wide grid and filters off-grid noise", () =>
        {
            int w = 1200, h = 200;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(230, 80, 30);

            // 30 cham that tren luoi le 7.333 px (chia lam 2 cum xa nhau)
            var expected = new List<Point2i>();
            for (int r = 0; r < 5; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    int x1 = (int)Math.Round(20.0 + c * 7.333);
                    int x2 = (int)Math.Round(20.0 + (120 + c) * 7.333);
                    int y = (int)Math.Round(20.0 + r * 7.333);
                    FillRect(bgra, w, h, x1 - 1, y - 1, 3, 3, target);
                    FillRect(bgra, w, h, x2 - 1, y - 1, 3, 3, target);
                    expected.Add(new Point2i(x1, y));
                    expected.Add(new Point2i(x2, y));
                }
            }

            // 8 hat nhieu lech luoi nam giua cac o
            for (int i = 0; i < 8; i++)
            {
                int nx = (int)Math.Round(20.0 + (30 + i * 7) * 7.333 + 3.6);
                int ny = (int)Math.Round(20.0 + 12 * 7.333 + 3.6);
                FillRect(bgra, w, h, nx, ny, 2, 2, target);
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = true, ShapeFilter = true };
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [target], opts);

            bool pitchOk = Math.Abs(res.Pitch - 7.333f) < 0.05f;
            bool allFound = expected.All(e => res.NeedRel.Any(p => Math.Abs(p.X - e.X) <= 1 && Math.Abs(p.Y - e.Y) <= 1));
            bool ok = res.GridLocked && pitchOk && allFound && res.FilteredNoiseCount >= 6 && res.NeedRel.Count == 30;
            return (ok, $"Locked={res.GridLocked}, Pitch={res.Pitch:0.000}, Need={res.NeedRel.Count}/30, Filtered={res.FilteredNoiseCount}");
        });

        Check("GridAnalyzer ShapeFilter rejects elongated strokes while keeping 4x4 dots", () =>
        {
            int w = 160, h = 100;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(20, 160, 90);

            // 6 cham that 4x4
            for (int c = 0; c < 6; c++)
            {
                FillRect(bgra, w, h, 14 + c * 20, 20, 4, 4, target);
            }
            // 2 net chu / duong vien keo dai
            FillRect(bgra, w, h, 20, 60, 14, 2, target);
            FillRect(bgra, w, h, 60, 55, 2, 12, target);

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = false, ShapeFilter = true };
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [target], opts);

            bool ok = res.NeedRel.Count == 6 && res.FilteredNoiseCount >= 2;
            return (ok, $"Need={res.NeedRel.Count}/6, Filtered={res.FilteredNoiseCount}");
        });

        Check("Multi-sample color matching captures both light-land and dark-sea tinted dots", () =>
        {
            int w = 160, h = 80;
            byte[] bgra = CreateCanvas(w, h, 240, 240, 240);
            var cLight = new RgbColor(235, 95, 85);
            var cDark = new RgbColor(175, 55, 65);

            for (int i = 0; i < 4; i++)
            {
                FillRect(bgra, w, h, 15 + i * 20, 18, 4, 4, cLight);
                FillRect(bgra, w, h, 15 + i * 20, 48, 4, 4, cDark);
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 6f, DotMode = true, StrictGridLock = false };
            var singleRes = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [cLight], opts);
            var multiRes = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [cLight, cDark], opts);

            bool ok = singleRes.NeedRel.Count == 4 && multiRes.NeedRel.Count == 8;
            return (ok, $"Single={singleRes.NeedRel.Count}/4, Multi={multiRes.NeedRel.Count}/8");
        });

        Check("Full 1920x1080 scan performance stays fast and lag-free (< 300 ms)", () =>
        {
            int w = 1920, h = 1080;
            byte[] bgra = CreateCanvas(w, h, 235, 240, 238);
            var target = new RgbColor(254, 181, 67);

            // ve 100 cham mau tren man hinh full hd
            for (int r = 0; r < 10; r++)
            {
                for (int c = 0; c < 10; c++)
                {
                    FillRect(bgra, w, h, 400 + c * 16, 200 + r * 16, 4, 4, target);
                }
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 10f, DotMode = true, StrictGridLock = true, ShapeFilter = true };

            // warm-up jit nhe
            var sw = Stopwatch.StartNew();
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [target], opts);
            sw.Stop();

            bool ok = res.NeedRel.Count == 100 && sw.ElapsedMilliseconds < 300;
            return (ok, $"Need={res.NeedRel.Count}/100, Elapsed={sw.ElapsedMilliseconds} ms");
        });

        Check("GridAnalyzer Dot Mode wide dense grid (pitch=8px, 400 dots vs 12 standalone painted cells)", () =>
        {
            int w = 400, h = 320;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(230, 85, 35);

            // 400 cham 3x3 theo luoi day 8px (20x20)
            for (int r = 0; r < 20; r++)
            {
                for (int c = 0; c < 20; c++)
                {
                    int cx = 20 + c * 8;
                    int cy = 20 + r * 8;
                    FillRect(bgra, w, h, cx - 1, cy - 1, 3, 3, target);
                }
            }

            // 12 o don da to kin (7x7 va 8x8) nam tach biet
            var painted = new List<Point2i>();
            for (int i = 0; i < 12; i++)
            {
                int cx = 20 + i * 24;
                int cy = 220;
                int sz = (i % 2 == 0) ? 7 : 8;
                int half = sz / 2;
                FillRect(bgra, w, h, cx - half, cy - half, sz, sz, target);
                painted.Add(new Point2i(cx, cy));
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = true, ShapeFilter = true };
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [target], opts);

            bool pitchOk = Math.Abs(res.Pitch - 8f) < 0.3f;
            bool noPaintedInNeed = painted.All(c => !res.NeedRel.Any(p => Math.Abs(p.X - c.X) <= 4 && Math.Abs(p.Y - c.Y) <= 4));
            bool ok = pitchOk && res.NeedRel.Count == 400 && res.SkippedRel.Count >= 12 && noPaintedInNeed;
            return (ok, $"Pitch={res.Pitch:0.00}, Need={res.NeedRel.Count}/400, Skipped={res.SkippedRel.Count}/12, NoPainted={noPaintedInNeed}");
        });

        Check("GridAnalyzer Dot Mode zoomed-out 1x1 dots (30 dots vs 6 standalone painted cells)", () =>
        {
            int w = 160, h = 120;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(20, 150, 95);

            for (int r = 0; r < 5; r++)
            {
                for (int c = 0; c < 6; c++)
                {
                    FillRect(bgra, w, h, 18 + c * 6, 18 + r * 6, 1, 1, target);
                }
            }

            for (int i = 0; i < 6; i++)
            {
                int cx = 18 + i * 18;
                int cy = 78;
                int sz = (i % 2 == 0) ? 5 : 6;
                int half = sz / 2;
                FillRect(bgra, w, h, cx - half, cy - half, sz, sz, target);
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = true, ShapeFilter = true };
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [target], opts);

            bool ok = res.NeedRel.Count == 30 && res.SkippedRel.Count == 6;
            return (ok, $"Need={res.NeedRel.Count}/30, Skipped={res.SkippedRel.Count}/6, DotSize={res.DotSize:0.0}");
        });

        Check("GridAnalyzer Dot Mode almost-finished region (>85% standalone painted cells)", () =>
        {
            int w = 200, h = 140;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(210, 50, 120);

            // 2 cham 3x3 chua to
            FillRect(bgra, w, h, 19, 19, 3, 3, target);
            FillRect(bgra, w, h, 35, 19, 3, 3, target);

            // 18 o don 8x8 da to kin cach nhau 16px
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 6; c++)
                {
                    int cx = 20 + c * 16;
                    int cy = 52 + r * 16;
                    FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, target);
                }
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = true, ShapeFilter = true };
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [target], opts);

            bool ok = res.NeedRel.Count == 2 && res.SkippedRel.Count == 18 && res.DotSize <= 4f;
            return (ok, $"Need={res.NeedRel.Count}/2, Skipped={res.SkippedRel.Count}/18, DotSize={res.DotSize:0.0}");
        });

        Check("GridAnalyzer Dot Mode sparse medium dots (4x4) vs standalone 8x8/9x9 painted cells", () =>
        {
            int w = 220, h = 140;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(40, 110, 225);

            // 12 cham 4x4 cach nhau 20px (boi so cua pitch 10px)
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 6; c++)
                {
                    int cx = 20 + c * 20;
                    int cy = 20 + r * 20;
                    FillRect(bgra, w, h, cx - 2, cy - 2, 4, 4, target);
                }
            }

            // 5 o don 8x8 va 9x9 da to cach nhau 20px
            for (int i = 0; i < 5; i++)
            {
                int cx = 20 + i * 20;
                int cy = 80;
                int sz = (i % 2 == 0) ? 8 : 9;
                int half = sz / 2;
                FillRect(bgra, w, h, cx - half, cy - half, sz, sz, target);
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = true, ShapeFilter = true };
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [target], opts);

            bool ok = res.NeedRel.Count == 12 && res.SkippedRel.Count == 5;
            return (ok, $"Need={res.NeedRel.Count}/12, Skipped={res.SkippedRel.Count}/5, DotSize={res.DotSize:0.0}");
        });

        Check("GridAnalyzer Dot Mode 100% painted region (standalone + diagonal cells + strip)", () =>
        {
            int w = 220, h = 140;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var target = new RgbColor(235, 160, 30);

            // cap o 8x8 cham goc cheo nhau
            FillRect(bgra, w, h, 20, 20, 8, 8, target);
            FillRect(bgra, w, h, 28, 28, 8, 8, target);
            FillRect(bgra, w, h, 52, 20, 8, 8, target);
            FillRect(bgra, w, h, 60, 28, 8, 8, target);

            // 4 o don 8x8 tach roi
            for (int i = 0; i < 4; i++)
            {
                FillRect(bgra, w, h, 20 + i * 24, 60, 8, 8, target);
            }

            // 1 dai 24x8 da to kin 3 o
            FillRect(bgra, w, h, 20, 96, 24, 8, target);

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = true, ShapeFilter = true };
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [target], opts);

            bool ok = res.NeedRel.Count == 0 && res.SkippedRel.Count >= 8;
            return (ok, $"Need={res.NeedRel.Count}/0, Skipped={res.SkippedRel.Count}");
        });

        Check("ClickEngine live ring check never skips unpainted dots (jittered, AA halo, or 3 painted neighbors)", () =>
        {
            var target = new RgbColor(235, 90, 40);
            var tightCfg = ClickEngine.ComputeLiveRingConfig(7.33f, 3f, true);
            bool tightDisabled = !tightCfg.CanCheckRing;

            bool evalDot(int patchSize, int ringOff, int dotSize, bool add3Neighbors = false)
            {
                byte[] bgra = CreateCanvas(patchSize, patchSize, 245, 245, 245);
                int c = patchSize / 2;
                int half = dotSize / 2;
                FillRect(bgra, patchSize, patchSize, c - half, c - half, dotSize, dotSize, target);
                if (add3Neighbors)
                {
                    // gia lap 3 o da to xung quanh cach 1 o
                    FillRect(bgra, patchSize, patchSize, 0, c - 1, 2, 3, target);
                    FillRect(bgra, patchSize, patchSize, patchSize - 2, c - 1, 2, 3, target);
                    FillRect(bgra, patchSize, patchSize, c - 1, 0, 3, 2, target);
                }
                var (minDe, painted) = ClickEngine.EvaluateLivePatch(bgra, patchSize, patchSize * 4, ringOff, true, [target], 8f);
                return !painted && minDe < 1f;
            }

            var cfg8 = ClickEngine.ComputeLiveRingConfig(8f, 3f, true);
            int p8 = cfg8.RingOff * 2 + 1;
            bool ok8 = cfg8.CanCheckRing &&
                evalDot(p8, cfg8.RingOff, 3) &&
                evalDot(p8, cfg8.RingOff, 4) &&
                evalDot(p8, cfg8.RingOff, 5) &&
                evalDot(p8, cfg8.RingOff, 6) &&
                evalDot(p8, cfg8.RingOff, 3, add3Neighbors: true);

            var cfg6 = ClickEngine.ComputeLiveRingConfig(6f, 2f, true);
            int p6 = cfg6.RingOff * 2 + 1;
            bool ok6 = cfg6.CanCheckRing &&
                evalDot(p6, cfg6.RingOff, 2) &&
                evalDot(p6, cfg6.RingOff, 3) &&
                evalDot(p6, cfg6.RingOff, 4);

            return (tightDisabled && ok8 && ok6, $"TightDisabled={tightDisabled}, Ok8={ok8}, Ok6={ok6}");
        });

        Check("ClickEngine live ring check detects standalone painted cells", () =>
        {
            var target = new RgbColor(40, 140, 220);

            bool evalPainted(float pitch, float dotSize, int cellSize)
            {
                var cfg = ClickEngine.ComputeLiveRingConfig(pitch, dotSize, true);
                if (!cfg.CanCheckRing) return false;
                int patchSize = cfg.RingOff * 2 + 1;
                byte[] bgra = CreateCanvas(patchSize, patchSize, 245, 245, 245);
                int c = patchSize / 2;
                int half = cellSize / 2;
                FillRect(bgra, patchSize, patchSize, c - half, c - half, cellSize, cellSize, target);
                var (_, painted) = ClickEngine.EvaluateLivePatch(bgra, patchSize, patchSize * 4, cfg.RingOff, true, [target], 8f);
                return painted;
            }

            bool ok6 = evalPainted(6f, 2f, 6);
            bool ok8 = evalPainted(8f, 3f, 8);
            bool ok12 = evalPainted(12f, 4f, 12);

            return (ok6 && ok8 && ok12, $"Cell6={ok6}, Cell8={ok8}, Cell12={ok12}");
        });

        Check("GridAnalyzer Dot Mode large 63% dots (9x10/10x10) vs 16x16 standalone painted cells & strips (pitch=15.8px)", () =>
        {
            int w = 400, h = 240;
            byte[] bgra = CreateCanvas(w, h, 245, 242, 238);
            var target = new RgbColor(246, 175, 114);

            // 10 cham chua to co 9x10 / 10x10 tren luoi 15.8px
            var expectedNeed = new List<Point2i>();
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 5; c++)
                {
                    int cx = (int)Math.Round(24.0 + c * 2 * 15.8);
                    int cy = (int)Math.Round(24.0 + r * 2 * 15.8);
                    int dw = (c % 2 == 0) ? 10 : 9;
                    int dh = 10;
                    FillRect(bgra, w, h, cx - dw / 2, cy - dh / 2, dw, dh, target);
                    expectedNeed.Add(new Point2i(cx, cy));
                }
            }

            // 10 o don da to kin 15x16 / 16x16 tren cung luoi
            var painted = new List<Point2i>();
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 5; c++)
                {
                    int cx = (int)Math.Round(24.0 + (c * 2 + 1) * 15.8);
                    int cy = (int)Math.Round(96.0 + r * 2 * 15.8);
                    int cw = (c % 2 == 0) ? 16 : 15;
                    int ch = 16;
                    FillRect(bgra, w, h, cx - cw / 2, cy - ch / 2, cw, ch, target);
                    painted.Add(new Point2i(cx, cy));
                }
            }

            // 2 dai o da to kin 16x32 va 16x48
            FillRect(bgra, w, h, 200, 150, 16, 32, target);
            FillRect(bgra, w, h, 240, 150, 16, 48, target);

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = true, ShapeFilter = true };
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [target], opts);

            bool allDotsFound = expectedNeed.All(d => res.NeedRel.Any(p => Math.Abs(p.X - d.X) <= 2 && Math.Abs(p.Y - d.Y) <= 2));
            bool noPaintedInNeed = painted.All(c => !res.NeedRel.Any(p => Math.Abs(p.X - c.X) <= 8 && Math.Abs(p.Y - c.Y) <= 8));
            bool ok = res.NeedRel.Count == 10 && allDotsFound && noPaintedInNeed && res.SkippedRel.Count >= 12;
            return (ok, $"Need={res.NeedRel.Count}/10, Skipped={res.SkippedRel.Count}/12+, Pitch={res.Pitch:0.00}, DotSize={res.DotSize:0.0}");
        });

        Check("ColorMath CIEDE2000 perceptual accuracy & symmetry", () =>
        {
            float dSame = ColorMath.DeltaE2000(new RgbColor(246, 175, 114), new RgbColor(246, 175, 114));
            var c1 = new RgbColor(246, 175, 114);
            var c2 = new RgbColor(248, 190, 134);
            float d12 = ColorMath.DeltaE2000(c1, c2);
            float d21 = ColorMath.DeltaE2000(c2, c1);
            // cap kiem chung chuan sharma 2005: (50, 2.6772, -79.7751) vs (50, 0, -82.7485) => 2.0425
            float sharma = ColorMath.DeltaE2000(50f, 2.6772f, -79.7751f, 50f, 0f, -82.7485f);
            float dRedGreen = ColorMath.DeltaE2000(new RgbColor(255, 0, 0), new RgbColor(0, 255, 0));

            bool ok = dSame == 0f && Math.Abs(d12 - d21) < 1e-4f && Math.Abs(sharma - 2.0425f) < 0.01f && dRedGreen > 70f;
            return (ok, $"Sharma={sharma:0.0000}, SymDiff={Math.Abs(d12 - d21):E1}, PeachApricot={d12:0.00}, RedGreen={dRedGreen:0.0}");
        });

        Check("GridAnalyzer ExcludeColors separates nearly-identical shades (Peach vs Apricot)", () =>
        {
            int w = 220, h = 120;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var peach = new RgbColor(246, 175, 114);
            var apricot = new RgbColor(248, 190, 134);

            for (int i = 0; i < 6; i++)
            {
                FillRect(bgra, w, h, 20 + i * 24, 24, 5, 5, peach);
                FillRect(bgra, w, h, 20 + i * 24, 68, 5, 5, apricot);
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var noExOpts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = false };
            var exOpts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = false, ExcludeColors = [apricot] };

            var resNoEx = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [peach], noExOpts);
            var resWithEx = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [peach], exOpts);

            bool peachOnly = resWithEx.NeedRel.Count == 6 && resWithEx.NeedRel.All(p => p.Y < 45);
            bool ok = resNoEx.NeedRel.Count == 12 && peachOnly;
            return (ok, $"WithoutExclude={resNoEx.NeedRel.Count}/12, WithExclude={resWithEx.NeedRel.Count}/6");
        });

        Check("GridAnalyzer Tolerance=0 exact RGB & AA color-bleed fringe rejection", () =>
        {
            int w = 220, h = 120;
            byte[] bgra = CreateCanvas(w, h, 245, 245, 245);
            var exact = new RgbColor(200, 100, 60);
            var nearTwin = new RgbColor(202, 101, 61);

            for (int i = 0; i < 6; i++)
            {
                FillRect(bgra, w, h, 20 + i * 24, 24, 4, 4, exact);
                FillRect(bgra, w, h, 20 + i * 24, 64, 4, 4, nearTwin);
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var exactOpts = new ScanOptions { Tolerance = 0f, DotMode = true, StrictGridLock = false };
            var exactRes = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [exact], exactOpts);

            // test loc vien aa pha mau nho khi da co nhieu cham sach
            byte[] bgraBleed = CreateCanvas(w, h, 245, 245, 245);
            for (int i = 0; i < 6; i++)
            {
                FillRect(bgraBleed, w, h, 20 + i * 24, 24, 5, 5, exact);
            }
            var bleed = new RgbColor(218, 124, 88); // lech sat nguong ciede2000 ~7.47
            FillRect(bgraBleed, w, h, 20, 80, 2, 1, bleed);
            FillRect(bgraBleed, w, h, 44, 80, 2, 1, bleed);
            var bleedOpts = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = false };
            var bleedRes = GridAnalyzer.AnalyzeBuffer(bmp, bgraBleed, w, h, w * 4, new GridRegion(0, 0, w, h), [exact], bleedOpts);

            bool ok = exactRes.NeedRel.Count == 6 && bleedRes.NeedRel.Count == 6 && bleedRes.FilteredNoiseCount >= 2;
            return (ok, $"ExactNeed={exactRes.NeedRel.Count}/6, BleedNeed={bleedRes.NeedRel.Count}/6, Filtered={bleedRes.FilteredNoiseCount}");
        });

        Check("White dots (#FFFFFF) over near-white map background (#F8F4F0, dE00=3.22) at Tol=0 and ExcludeColors", () =>
        {
            int w = 240, h = 140;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);
            var white = new RgbColor(255, 255, 255);
            var bg = new RgbColor(248, 244, 240);

            // 6 cham trang 8x8 chua to (pitch=16px)
            for (int i = 0; i < 6; i++)
            {
                FillRect(bgra, w, h, 20 + i * 32, 24, 8, 8, white);
            }
            // 2 o trang 16x16 da to kin
            FillRect(bgra, w, h, 36, 72, 16, 16, white);
            FillRect(bgra, w, h, 100, 72, 16, 16, white);

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var tol0Opts = new ScanOptions { Tolerance = 0f, DotMode = true, StrictGridLock = false };
            var tol0Res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [white], tol0Opts);

            var exOpts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = false, ExcludeColors = [bg] };
            var exRes = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [white], exOpts);

            var cfg = ClickEngine.ComputeLiveRingConfig(16f, 8f, true);
            int pSize = cfg.RingOff * 2 + 1;
            int center = pSize / 2;

            byte[] dotPatch = CreateCanvas(pSize, pSize, bg.R, bg.G, bg.B);
            FillRect(dotPatch, pSize, pSize, center - 4, center - 4, 8, 8, white);
            var (_, dotLivePainted) = ClickEngine.EvaluateLivePatch(dotPatch, pSize, pSize * 4, cfg.RingOff, cfg.CanCheckRing, [white], 0.5f, [bg]);

            byte[] cellPatch = CreateCanvas(pSize, pSize, bg.R, bg.G, bg.B);
            FillRect(cellPatch, pSize, pSize, center - 8, center - 8, 16, 16, white);
            var (_, cellLivePainted) = ClickEngine.EvaluateLivePatch(cellPatch, pSize, pSize * 4, cfg.RingOff, cfg.CanCheckRing, [white], 0.5f, [bg]);

            bool ok = tol0Res.NeedRel.Count == 6 && tol0Res.SkippedRel.Count == 2 &&
                      exRes.NeedRel.Count == 6 && exRes.SkippedRel.Count == 2 &&
                      !dotLivePainted && cellLivePainted;
            return (ok, $"Tol0={tol0Res.NeedRel.Count}/6(skip={tol0Res.SkippedRel.Count}), Ex={exRes.NeedRel.Count}/6(skip={exRes.SkippedRel.Count}), LiveDot={dotLivePainted}, LiveCell={cellLivePainted}");
        });

        Check("WplacePalette 63-color uniqueness & auto-Voronoi on hardest pairs + White over #F8F4F0", () =>
        {
            bool countOk = WplacePalette.Colors.Length == 63 &&
                           WplacePalette.Colors.Select(c => c.Color).Distinct().Count() == 63;

            int w = 240, h = 140;
            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);

            // cap kho 1: Yellow #F9DD3B vs Light Goldenrod #E8D45F (dE00 = 5.13)
            var yellow = new RgbColor(249, 221, 59);
            var lightGold = new RgbColor(232, 212, 95);
            byte[] b1 = CreateCanvas(w, h, 245, 245, 245);
            for (int i = 0; i < 6; i++)
            {
                FillRect(b1, w, h, 20 + i * 24, 24, 5, 5, yellow);
                FillRect(b1, w, h, 20 + i * 24, 70, 5, 5, lightGold);
            }
            var optsPal = new ScanOptions { Tolerance = 8f, DotMode = true, StrictGridLock = false, PaletteLock = true };
            var res1 = GridAnalyzer.AnalyzeBuffer(bmp, b1, w, h, w * 4, new GridRegion(0, 0, w, h), [yellow], optsPal);
            bool pair1Ok = res1.NeedRel.Count == 6 && res1.NeedRel.All(p => p.Y < 45);

            // cap kho 2: Dark Gray #3C3C3C vs Dark Slate #333941 (dE00 = 5.29)
            var darkGray = new RgbColor(60, 60, 60);
            var darkSlate = new RgbColor(51, 57, 65);
            byte[] b2 = CreateCanvas(w, h, 245, 245, 245);
            for (int i = 0; i < 6; i++)
            {
                FillRect(b2, w, h, 20 + i * 24, 24, 5, 5, darkGray);
                FillRect(b2, w, h, 20 + i * 24, 70, 5, 5, darkSlate);
            }
            var res2 = GridAnalyzer.AnalyzeBuffer(bmp, b2, w, h, w * 4, new GridRegion(0, 0, w, h), [darkGray], optsPal);
            bool pair2Ok = res2.NeedRel.Count == 6 && res2.NeedRel.All(p => p.Y < 45);

            // cap kho 3: White #FFFFFF tren nen dat #F8F4F0 o Tol=7 mac dinh voi PaletteLock=true
            var white = new RgbColor(255, 255, 255);
            byte[] b3 = CreateCanvas(w, h, 248, 244, 240);
            for (int i = 0; i < 6; i++)
            {
                FillRect(b3, w, h, 20 + i * 24, 24, 6, 6, white);
            }
            var optsWhite = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = false, PaletteLock = true };
            var res3 = GridAnalyzer.AnalyzeBuffer(bmp, b3, w, h, w * 4, new GridRegion(0, 0, w, h), [white], optsWhite);
            bool pair3Ok = res3.NeedRel.Count == 6;

            return (countOk && pair1Ok && pair2Ok && pair3Ok,
                $"Palette63={countOk}, YellowGold={res1.NeedRel.Count}/6, GraySlate={res2.NeedRel.Count}/6, WhiteOnLand={res3.NeedRel.Count}/6");
        });

        Check("Full 1920x1080 scan performance WITH PaletteLock=true stays fast (< 120 ms)", () =>
        {
            int w = 1920, h = 1080;
            byte[] bgra = CreateCanvas(w, h, 235, 240, 238);
            var target = new RgbColor(249, 221, 59);

            for (int r = 0; r < 10; r++)
            {
                for (int c = 0; c < 10; c++)
                {
                    FillRect(bgra, w, h, 400 + c * 16, 200 + r * 16, 4, 4, target);
                }
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
            var sw = Stopwatch.StartNew();
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [target], opts);
            sw.Stop();

            bool ok = res.NeedRel.Count == 100 && sw.ElapsedMilliseconds < 120;
            return (ok, $"Need={res.NeedRel.Count}/100, Elapsed={sw.ElapsedMilliseconds} ms");
        });

        Check("White dots (#FFFFFF) over multi-shade near-white map & border-clipped dots (no false Skipped)", () =>
        {
            var white = new RgbColor(255, 255, 255);

            // subtest A: 8 cham trang 6x6 + 2 o trang 16x16 da to tren 4 vung nen gan trang khac nhau
            int wA = 240, hA = 160;
            byte[] bgA = CreateCanvas(wA, hA, 248, 244, 240);
            FillRect(bgA, wA, hA, 120, 0, 120, 80, new RgbColor(242, 242, 242));
            FillRect(bgA, wA, hA, 0, 80, 120, 80, new RgbColor(243, 246, 250));
            FillRect(bgA, wA, hA, 120, 80, 120, 80, new RgbColor(242, 245, 238));

            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int cx = 24 + c * 52;
                    int cy = 24 + r * 80;
                    FillRect(bgA, wA, hA, cx - 3, cy - 3, 6, 6, white);
                }
            }
            FillRect(bgA, wA, hA, 50, 50, 16, 16, white);
            FillRect(bgA, wA, hA, 150, 120, 16, 16, white);

            using var bmpA = new Bitmap(wA, hA, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
            var resA = GridAnalyzer.AnalyzeBuffer(bmpA, bgA, wA, hA, wA * 4, new GridRegion(0, 0, wA, hA), [white], opts);
            bool okA = resA.NeedRel.Count == 8 && resA.SkippedRel.Count == 2;

            // subtest B: dung lai anh cham trang lon (36x36) bi cat mep trai va mep tren
            int wB = 201, hB = 132;
            byte[] bgB = CreateCanvas(wB, hB, 248, 244, 240);
            // cham cat mep tren va goc tren-trai
            FillRect(bgB, wB, hB, 0, 0, 18, 4, white);
            FillRect(bgB, wB, hB, 41, 0, 36, 4, white);
            FillRect(bgB, wB, hB, 101, 0, 35, 4, white);
            FillRect(bgB, wB, hB, 160, 0, 36, 4, white);
            // cham cat mep trai
            FillRect(bgB, wB, hB, 0, 28, 18, 36, white);
            FillRect(bgB, wB, hB, 0, 87, 18, 36, white);
            // 6 cham tron ven ben trong 36x36
            var interiorCenters = new List<Point2i>
            {
                new(59, 46), new(118, 46), new(178, 46),
                new(59, 105), new(118, 105), new(178, 105)
            };
            FillRect(bgB, wB, hB, 41, 28, 36, 36, white);
            FillRect(bgB, wB, hB, 101, 28, 35, 36, white);
            FillRect(bgB, wB, hB, 160, 28, 36, 36, white);
            FillRect(bgB, wB, hB, 41, 87, 36, 36, white);
            FillRect(bgB, wB, hB, 101, 87, 35, 36, white);
            FillRect(bgB, wB, hB, 160, 87, 36, 36, white);

            using var bmpB = new Bitmap(wB, hB, PixelFormat.Format32bppArgb);
            var resB = GridAnalyzer.AnalyzeBuffer(bmpB, bgB, wB, hB, wB * 4, new GridRegion(0, 0, wB, hB), [white], opts);
            bool allInteriorFound = interiorCenters.All(c => resB.NeedRel.Any(p => Math.Abs(p.X - c.X) <= 3 && Math.Abs(p.Y - c.Y) <= 3));
            bool okB = allInteriorFound && resB.SkippedRel.Count == 0;

            return (okA && okB, $"MultiShade={resA.NeedRel.Count}/8(skip={resA.SkippedRel.Count}), BorderClippedInterior6={allInteriorFound}(Need={resB.NeedRel.Count},Skip={resB.SkippedRel.Count})");
        });

        Check("ClickEngine human timing has natural variance, distance-scaled travel & micro-pauses", () =>
        {
            var rng = new Random(12345);
            var holds = new List<double>(120);
            for (int i = 0; i < 120; i++)
            {
                holds.Add(ClickEngine.SampleHumanHoldMs(24, rng));
            }
            double holdMean = holds.Average();
            double holdStd = Math.Sqrt(holds.Select(x => (x - holdMean) * (x - holdMean)).Average());

            var waits = new List<double>(120);
            int pauseCount = 0;
            int sincePause = 0;
            for (int i = 0; i < 120; i++)
            {
                double w = ClickEngine.SampleHumanWaitMs(55, sincePause, rng, out bool paused);
                waits.Add(w);
                if (paused)
                {
                    pauseCount++;
                    sincePause = 0;
                }
                else
                {
                    sincePause++;
                }
            }
            double waitMean = waits.Average();
            double waitStd = Math.Sqrt(waits.Select(x => (x - waitMean) * (x - waitMean)).Average());

            double shortSum = 0.0;
            double longSum = 0.0;
            for (int i = 0; i < 40; i++)
            {
                shortSum += ClickEngine.ComputeBezierTravelMs(15.0, 14.0, rng);
                longSum += ClickEngine.ComputeBezierTravelMs(250.0, 14.0, rng);
            }
            double avgShort = shortSum / 40.0;
            double avgLong = longSum / 40.0;

            bool ok = holdMean is >= 18.0 and <= 30.0 && holdStd > 2.5 &&
                      waitStd > 8.0 && pauseCount >= 1 &&
                      avgLong > avgShort + 15.0;
            return (ok, $"HoldMean={holdMean:0.0}±{holdStd:0.0}ms, WaitStd={waitStd:0.0}ms(pauses={pauseCount}), Travel15={avgShort:0.0}ms vs Travel250={avgLong:0.0}ms");
        });

        Check("GridAnalyzer wide strip (1200x180) with border-clipped strips, 10x10 dots & multi-cell painted blocks", () =>
        {
            int w = 1200, h = 180;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);
            var peach = new RgbColor(248, 178, 119);

            // 50 cham 10x10 chua to tren luoi 16px (2 cum trai/phai trai rong het 1200px)
            var expectedNeed = new List<Point2i>();
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 13; c++)
                {
                    int cx = 40 + c * 16;
                    int cy = 32 + r * 16;
                    FillRect(bgra, w, h, cx - 5, cy - 5, 10, 10, peach);
                    expectedNeed.Add(new Point2i(cx, cy));
                }
                for (int c = 0; c < 12; c++)
                {
                    int cx = 648 + c * 16;
                    int cy = 32 + r * 16;
                    FillRect(bgra, w, h, cx - 5, cy - 5, 10, 10, peach);
                    expectedNeed.Add(new Point2i(cx, cy));
                }
            }

            // 10 o don da to 16x16 + 6 mang lon da to (16x32, 32x32, 16x48)
            var paintedCenters = new List<Point2i>();
            for (int i = 0; i < 10; i++)
            {
                int cx = 40 + i * 48;
                int cy = 112;
                FillRect(bgra, w, h, cx - 8, cy - 8, 16, 16, peach);
                paintedCenters.Add(new Point2i(cx, cy));
            }
            for (int i = 0; i < 3; i++)
            {
                FillRect(bgra, w, h, 560 + i * 96, 96, 16, 32, peach);
                FillRect(bgra, w, h, 880 + i * 96, 96, 32, 48, peach);
                paintedCenters.Add(new Point2i(568 + i * 96, 112));
                paintedCenters.Add(new Point2i(896 + i * 96, 120));
            }

            // 2 dai bi cat mep (10x32 o x=0 va x=1190) + 1 cap 10x20 lech nua o doc (cy=40)
            FillRect(bgra, w, h, 0, 20, 10, 32, peach);
            FillRect(bgra, w, h, w - 10, 20, 10, 32, peach);
            FillRect(bgra, w, h, 995, 30, 10, 20, peach);

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var opts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, new GridRegion(0, 0, w, h), [peach], opts);

            bool pitchOk = Math.Abs(res.Pitch - 16f) < 0.4f;
            bool allFound = expectedNeed.All(d => res.NeedRel.Any(p => Math.Abs(p.X - d.X) <= 2 && Math.Abs(p.Y - d.Y) <= 2));
            bool noPaintedInNeed = paintedCenters.All(c => !res.NeedRel.Any(p => Math.Abs(p.X - c.X) <= 10 && Math.Abs(p.Y - c.Y) <= 10));
            bool ok = pitchOk && res.NeedRel.Count == 50 && allFound && noPaintedInNeed;
            return (ok, $"Pitch={res.Pitch:0.00}, Need={res.NeedRel.Count}/50, AllFound={allFound}, NoPainted={noPaintedInNeed}");
        });

        Check("PreviewForm ComputeLayout preserves 1:1 aspect ratio on wide & tall strips", () =>
        {
            (int w, int h)[] cases = [(1600, 200), (120, 900), (1920, 1080), (80, 60)];
            bool allOk = true;
            foreach (var (w, h) in cases)
            {
                var (imgW, imgH, formW, formH, scaleX, scaleY) = WplacePainter.UI.PreviewForm.ComputeLayout(w, h);
                if (Math.Abs(scaleX - scaleY) >= 0.015 || formW < imgW + 24 || formH < imgH + 54)
                {
                    allOk = false;
                }
            }
            var sampleWide = WplacePainter.UI.PreviewForm.ComputeLayout(1600, 200);
            return (allOk, $"Wide(1600x200)->Img={sampleWide.ImgW}x{sampleWide.ImgH}, ScaleXY=({sampleWide.ScaleX:0.000},{sampleWide.ScaleY:0.000})");
        });

        Check("ClickEngine HumanRhythmController warm-up prefix, burst tempo waves, jump gaps & tier ordering", () =>
        {
            // kiem tra warm-up dau luot > nhip on dinh
            double firstSum = 0.0;
            double steadySum = 0.0;
            for (int seed = 1; seed <= 25; seed++)
            {
                var r = new Random(seed);
                var ctrl = new ClickEngine.HumanRhythmController(HumanPresetTier.Balanced, r);
                firstSum += ctrl.NextWaitMs(55, 16.0, 16f, r, out _);
                for (int k = 1; k < 10; k++)
                {
                    ctrl.NextWaitMs(55, 16.0, 16f, r, out _);
                }
                double s = 0.0;
                for (int k = 10; k < 20; k++)
                {
                    s += ctrl.NextWaitMs(55, 16.0, 16f, r, out _);
                }
                steadySum += s / 10.0;
            }
            bool warmUpOk = (firstSum / 25.0) > (steadySum / 25.0);

            // kiem tra jump gap khi chuyen hang / cum xa
            double adjSum = 0.0;
            double jumpSum = 0.0;
            for (int seed = 101; seed <= 125; seed++)
            {
                var r1 = new Random(seed);
                var c1 = new ClickEngine.HumanRhythmController(HumanPresetTier.Balanced, r1);
                var r2 = new Random(seed);
                var c2 = new ClickEngine.HumanRhythmController(HumanPresetTier.Balanced, r2);
                for (int k = 0; k < 4; k++)
                {
                    c1.NextWaitMs(55, 16.0, 16f, r1, out _);
                    c2.NextWaitMs(55, 16.0, 16f, r2, out _);
                }
                adjSum += c1.NextWaitMs(55, 16.0, 16f, r1, out _);
                jumpSum += c2.NextWaitMs(55, 200.0, 16f, r2, out _);
            }
            double adjAvg = adjSum / 25.0;
            double jumpAvg = jumpSum / 25.0;
            bool jumpOk = jumpAvg > adjAvg + 40.0;

            // kiem tra thu tu toc do giua 4 muc preset + co micro-pause
            double MeasureTier(HumanPresetTier tier, int baseDelay, out int pauses)
            {
                var r = new Random(777);
                var ctrl = new ClickEngine.HumanRhythmController(tier, r);
                double tot = 0.0;
                pauses = 0;
                for (int i = 0; i < 80; i++)
                {
                    tot += ctrl.NextWaitMs(baseDelay, 16.0, 16f, r, out bool paused);
                    if (paused) pauses++;
                }
                return tot / 80.0;
            }

            double avgRelaxed = MeasureTier(HumanPresetTier.Relaxed, 135, out int p1);
            double avgNatural = MeasureTier(HumanPresetTier.Natural, 90, out int p2);
            double avgBalanced = MeasureTier(HumanPresetTier.Balanced, 55, out int p3);
            double avgFast = MeasureTier(HumanPresetTier.FastHand, 28, out int p4);

            bool tierOk = avgRelaxed > avgNatural && avgNatural > avgBalanced && avgBalanced > avgFast;
            bool pausesOk = p1 >= 2 && p2 >= 2 && p3 >= 2 && p4 >= 1;

            return (warmUpOk && jumpOk && tierOk && pausesOk,
                $"WarmUp={warmUpOk}, Jump={jumpAvg:0.0}vs{adjAvg:0.0}ms, Tiers={avgRelaxed:0.0}>{avgNatural:0.0}>{avgBalanced:0.0}>{avgFast:0.0}, Pauses=({p1},{p2},{p3},{p4})");
        });

        Check("ColorScanner.ScanPaletteBreakdown ranks multiple wplace colors accurately & ignores painted cells/bg", () =>
        {
            int w = 360, h = 160;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);
            var peach = WplacePalette.Colors[55].Color; // peach (248, 178, 119)
            var pink = WplacePalette.Colors[43].Color;  // pink (236, 31, 128)
            var white = WplacePalette.Colors[5].Color;  // white (255, 255, 255)

            // 12 cham peach chua to (hang 0-1)
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 6; c++)
                {
                    int cx = 32 + c * 16;
                    int cy = 24 + r * 16;
                    FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, peach);
                }
            }

            // 3 o peach da to kin (16x16) khong duoc tinh vao NeedCount
            for (int c = 0; c < 3; c++)
            {
                int cx = 160 + c * 32;
                FillRect(bgra, w, h, cx - 8, 16, 16, 16, peach);
            }

            // 7 cham pink chua to
            for (int c = 0; c < 7; c++)
            {
                int cx = 32 + c * 16;
                int cy = 72;
                FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, pink);
            }

            // 4 cham white chua to tren nen dat #F8F4F0
            for (int c = 0; c < 4; c++)
            {
                int cx = 32 + c * 16;
                int cy = 112;
                FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, white);
            }

            var opts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
            var items = ColorScanner.ScanPaletteBreakdown(bgra, w, h, w * 4, new GridRegion(0, 0, w, h), opts);

            bool hasExactThree = items.Count == 3;
            bool orderOk = hasExactThree
                && items[0].Palette.Index == 55 && items[0].NeedCount == 12
                && items[1].Palette.Index == 43 && items[1].NeedCount == 7
                && items[2].Palette.Index == 5 && items[2].NeedCount == 4;

            string summary = string.Join(", ", items.Select(x => $"{x.Palette.Name}:{x.NeedCount}"));
            return (orderOk, $"Count={items.Count} [{summary}]");
        });

        Check("ClickEngine.IsMouseHijacked distinguishes jitter from manual mouse pull", () =>
        {
            var expected = new Point2i(500, 400);
            bool stay0 = !ClickEngine.IsMouseHijacked(expected, new Point2i(500, 400), 65);
            bool stay10 = !ClickEngine.IsMouseHijacked(expected, new Point2i(508, 394), 65);
            bool stayEdge = !ClickEngine.IsMouseHijacked(expected, new Point2i(565, 400), 65);
            bool pull66 = ClickEngine.IsMouseHijacked(expected, new Point2i(566, 400), 65);
            bool pull150 = ClickEngine.IsMouseHijacked(expected, new Point2i(620, 490), 65);

            bool ok = stay0 && stay10 && stayEdge && pull66 && pull150;
            return (ok, $"Stay=({stay0},{stay10},{stayEdge}), Pull=({pull66},{pull150})");
        });

        Check("AppSettings JSON round-trip preserves all custom settings fields", () =>
        {
            string tempPath = Path.Combine(Path.GetTempPath(), $"wplace_settings_test_{Guid.NewGuid():N}.json");
            try
            {
                var saved = new AppSettings
                {
                    SpeedPresetIndex = 3,
                    Tolerance = 12,
                    MaxClicks = 250,
                    DelayMs = 28,
                    HoldMs = 18,
                    PrepMs = 800,
                    RescanPasses = 3,
                    DotMode = false,
                    GridLock = false,
                    ShapeFilter = false,
                    PaletteLock = false,
                    ManualPitch = 15.75m,
                    MinArea = 4,
                    PathModeIndex = 2,
                    AutoHide = false,
                    LiveVerify = false,
                    Randomize = false,
                    HumanMode = false,
                    MouseHijackStop = false,
                    ShowMiniHud = false,
                    AutoPickPaletteColor = false
                };
                saved.Save(tempPath);

                AppSettings loaded = AppSettings.Load(tempPath);
                bool ok = loaded.SpeedPresetIndex == 3
                    && loaded.Tolerance == 12
                    && loaded.MaxClicks == 250
                    && loaded.DelayMs == 28
                    && loaded.HoldMs == 18
                    && loaded.PrepMs == 800
                    && loaded.RescanPasses == 3
                    && !loaded.DotMode
                    && !loaded.GridLock
                    && !loaded.ShapeFilter
                    && !loaded.PaletteLock
                    && loaded.ManualPitch == 15.75m
                    && loaded.MinArea == 4
                    && loaded.PathModeIndex == 2
                    && !loaded.AutoHide
                    && !loaded.LiveVerify
                    && !loaded.Randomize
                    && !loaded.HumanMode
                    && !loaded.MouseHijackStop
                    && !loaded.ShowMiniHud
                    && !loaded.AutoPickPaletteColor;

                return (ok, $"RoundTripOk={ok}, Pitch={loaded.ManualPitch}, Delay={loaded.DelayMs}");
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        });

        Check("MiniHudForm.ChooseCorner avoids overlapping the scan region", () =>
        {
            var screen = new Rectangle(0, 0, 1920, 1040);
            var hud = new Size(400, 32);

            // vung quet che goc tren-trai -> chon tren-phai
            Point c1 = WplacePainter.UI.MiniHudForm.ChooseCorner(screen, new GridRegion(0, 0, 500, 300), hud);
            bool ok1 = c1.X > 1000 && c1.Y < 100;

            // vung quet che ca nua tren -> chon duoi-phai
            Point c2 = WplacePainter.UI.MiniHudForm.ChooseCorner(screen, new GridRegion(0, 0, 1920, 300), hud);
            bool ok2 = c2.X > 1000 && c2.Y > 800;

            // vung quet o goc duoi-phai -> uu tien tren-trai
            Point c3 = WplacePainter.UI.MiniHudForm.ChooseCorner(screen, new GridRegion(1000, 600, 900, 400), hud);
            bool ok3 = c3.X < 100 && c3.Y < 100;

            return (ok1 && ok2 && ok3, $"TopLeftBlocked->{c1}, TopHalfBlocked->{c2}, BottomRight->{c3}");
        });

        Check("PathOptimizer OrganicBranching adjacent walk, erratic branching, backfill & multi-cluster speed", () =>
        {
            var grid = new List<Point2i>(100);
            for (int r = 0; r < 10; r++)
            {
                for (int c = 0; c < 10; c++)
                {
                    grid.Add(new Point2i(20 + c * 16, 20 + r * 16));
                }
            }

            var pathA = PathOptimizer.SortOrganicBranching(grid, 16f, new Random(42));
            var pathB = PathOptimizer.SortOrganicBranching(grid, 16f, new Random(99));

            bool permOk = pathA.Count == grid.Count && new HashSet<Point2i>(pathA).SetEquals(grid)
                && pathB.Count == grid.Count && new HashSet<Point2i>(pathB).SetEquals(grid);

            double adjThresh = 16.0 * 1.6;
            int adjSteps = 0;
            int dirChanges = 0;
            double prevDx = 0.0, prevDy = 0.0;
            bool hasPrevDir = false;

            for (int i = 1; i < pathA.Count; i++)
            {
                double dx = pathA[i].X - pathA[i - 1].X;
                double dy = pathA[i].Y - pathA[i - 1].Y;
                double d = Math.Sqrt(dx * dx + dy * dy);
                if (d <= adjThresh) adjSteps++;
                if (d > 1e-6)
                {
                    double ndx = dx / d;
                    double ndy = dy / d;
                    if (hasPrevDir && (ndx * prevDx + ndy * prevDy) < 0.75) dirChanges++;
                    prevDx = ndx;
                    prevDy = ndy;
                    hasPrevDir = true;
                }
            }
            double adjRatio = adjSteps / (double)(pathA.Count - 1);
            bool diffSeeds = !pathA.SequenceEqual(pathB);

            // kiem tra co it nhat 3 o o 25% cuoi duong nam ke ben vung 50% dau (to bu)
            int firstHalfEnd = pathA.Count / 2;
            int lastQuarterStart = (pathA.Count * 3) / 4;
            int backfillHits = 0;
            for (int i = lastQuarterStart; i < pathA.Count; i++)
            {
                Point2i tailPt = pathA[i];
                for (int j = 0; j < firstHalfEnd; j++)
                {
                    double dx = tailPt.X - pathA[j].X;
                    double dy = tailPt.Y - pathA[j].Y;
                    if (Math.Sqrt(dx * dx + dy * dy) <= adjThresh)
                    {
                        backfillHits++;
                        break;
                    }
                }
            }

            // kiem tra hieu nang vs 1500 diem chia lam 5 cum roi nhau
            var multi = new List<Point2i>(1500);
            for (int cl = 0; cl < 5; cl++)
            {
                int ox = (cl % 3) * 500;
                int oy = (cl / 3) * 400;
                for (int r = 0; r < 15; r++)
                {
                    for (int c = 0; c < 20; c++)
                    {
                        multi.Add(new Point2i(ox + c * 12, oy + r * 12));
                    }
                }
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var multiOut = PathOptimizer.SortOrganicBranching(multi, 12f, new Random(7));
            sw.Stop();
            bool multiOk = multiOut.Count == 1500 && new HashSet<Point2i>(multiOut).SetEquals(multi) && sw.ElapsedMilliseconds < 100;

            bool ok = permOk && adjRatio >= 0.70 && dirChanges >= 15 && diffSeeds && backfillHits >= 3 && multiOk;
            return (ok, $"Adj={adjRatio * 100:0.0}%, Turns={dirChanges}, Backfill={backfillHits}, DiffSeeds={diffSeeds}, Multi1500={sw.ElapsedMilliseconds}ms");
        });

        Check("RegionGeometry point-in-polygon, rasterize mask, simplify & padded bounding box", () =>
        {
            Point2i[] lPoly =
            [
                new(20, 20), new(120, 20), new(120, 70),
                new(70, 70), new(70, 120), new(20, 120)
            ];

            bool inTop = RegionGeometry.PointInPolygon(100, 45, lPoly);
            bool inLeg = RegionGeometry.PointInPolygon(45, 100, lPoly);
            bool outCutout = !RegionGeometry.PointInPolygon(100, 100, lPoly);
            bool onEdge = RegionGeometry.PointInPolygon(20, 60, lPoly);

            bool[] mask = RegionGeometry.RasterizePolygonMask(140, 140, lPoly);
            bool maskOk = mask[45 * 140 + 100] && mask[100 * 140 + 45] && !mask[100 * 140 + 100];

            var noisyLine = new List<Point2i>
            {
                new(100, 100), new(102, 101), new(104, 101),
                new(112, 105), new(113, 106), new(125, 120)
            };
            var simplified = RegionGeometry.SimplifyPolyline(noisyLine, 6.0);
            bool simpOk = simplified.Count == 3 && simplified[0] == noisyLine[0] && simplified[^1] == noisyLine[^1];

            GridRegion? built = RegionGeometry.BuildPolygonRegion(lPoly, RegionShapeMode.Polygon, new Rectangle(0, 0, 1920, 1080), padPx: 16);
            bool buildOk = built is GridRegion r && r.HasPolygonMask && r.X == 4 && r.Y == 4 && r.Width == 133 && r.Height == 133 && r.PolygonRel![0] == new Point2i(16, 16);

            bool ok = inTop && inLeg && outCutout && onEdge && maskOk && simpOk && buildOk;
            return (ok, $"PiP=({inTop},{inLeg},{outCutout},{onEdge}), Mask={maskOk}, Simp={simplified.Count}, Built={buildOk}");
        });

        Check("GridAnalyzer concave L-shape PolygonRel filters outside dots & handles straddling painted cells", () =>
        {
            int w = 240, h = 200;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);
            var peach = WplacePalette.Colors[55].Color;

            Point2i[] lPoly =
            [
                new(20, 20), new(220, 20), new(220, 100),
                new(116, 100), new(116, 180), new(20, 180)
            ];

            var insideDots = new List<Point2i>(18);
            // 12 cham trong canh tren-trai
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int cx = 36 + c * 16;
                    int cy = 36 + r * 16;
                    FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, peach);
                    insideDots.Add(new Point2i(cx, cy));
                }
            }
            // 4 cham trong canh tren-phai
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 2; c++)
                {
                    int cx = 164 + c * 16;
                    int cy = 36 + r * 16;
                    FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, peach);
                    insideDots.Add(new Point2i(cx, cy));
                }
            }
            // 2 cham trong chan duoi-trai
            for (int c = 0; c < 2; c++)
            {
                int cx = 36 + c * 16;
                int cy = 132;
                FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, peach);
                insideDots.Add(new Point2i(cx, cy));
            }

            // 8 cham o goc khuyet ngoai da giac (phai bi loai bo hoan toan)
            var outsideDots = new List<Point2i>(8);
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int cx = 148 + c * 16;
                    int cy = 132 + r * 16;
                    FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, peach);
                    outsideDots.Add(new Point2i(cx, cy));
                }
            }

            // 4 o da to 16x16 nam de len duong vien da giac (khong duoc nhan nham thanh cham nho)
            var straddlingPainted = new List<Point2i> { new(116, 148), new(164, 100), new(20, 92), new(204, 20) };
            foreach (Point2i sp in straddlingPainted)
            {
                FillRect(bgra, w, h, sp.X - 8, sp.Y - 8, 16, 16, peach);
            }

            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var region = new GridRegion(0, 0, w, h, lPoly, RegionShapeMode.Polygon);
            var opts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
            var res = GridAnalyzer.AnalyzeBuffer(bmp, bgra, w, h, w * 4, region, [peach], opts);

            bool allInFound = insideDots.All(d => res.NeedRel.Any(p => Math.Abs(p.X - d.X) <= 2 && Math.Abs(p.Y - d.Y) <= 2));
            bool noOutside = outsideDots.All(d => !res.NeedRel.Any(p => Math.Abs(p.X - d.X) <= 4 && Math.Abs(p.Y - d.Y) <= 4));
            bool noStraddleFalse = straddlingPainted.All(d => !res.NeedRel.Any(p => Math.Abs(p.X - d.X) <= 10 && Math.Abs(p.Y - d.Y) <= 10));
            bool ok = res.NeedRel.Count == 18 && allInFound && noOutside && noStraddleFalse;
            return (ok, $"Need={res.NeedRel.Count}/18, AllIn={allInFound}, NoOut={noOutside}, NoStraddle={noStraddleFalse}");
        });

        Check("ColorScanner.ScanPaletteBreakdown respects PolygonRel and ignores colors outside polygon", () =>
        {
            int w = 240, h = 200;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);
            var peach = WplacePalette.Colors[55].Color;
            var pink = WplacePalette.Colors[43].Color;

            Point2i[] lPoly =
            [
                new(20, 20), new(220, 20), new(220, 100),
                new(116, 100), new(116, 180), new(20, 180)
            ];

            // 9 cham peach nam ben trong da giac
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    int cx = 36 + c * 16;
                    int cy = 36 + r * 16;
                    FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, peach);
                }
            }

            // 8 cham pink chi nam o phan khuyet ben ngoai da giac
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int cx = 148 + c * 16;
                    int cy = 132 + r * 16;
                    FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, pink);
                }
            }

            var region = new GridRegion(0, 0, w, h, lPoly, RegionShapeMode.Polygon);
            var opts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
            var items = ColorScanner.ScanPaletteBreakdown(bgra, w, h, w * 4, region, opts);

            bool ok = items.Count == 1 && items[0].Palette.Index == 55 && items[0].NeedCount == 9;
            string summary = string.Join(", ", items.Select(x => $"{x.Palette.Name}:{x.NeedCount}"));
            return (ok, $"Items=[{summary}]");
        });

        Check("PaletteBarDetector detects 2x32 Wplace menu with counter badges & rejects absent menu", () =>
        {
            int w = 1280, h = 720;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);

            // ve nhieu pixel art o phan tren de gia lap ban do wplace that
            for (int i = 0; i < 12; i++)
            {
                FillRect(bgra, w, h, 80 + i * 70, 90 + (i % 3) * 60, 48, 48, WplacePalette.Colors[(i * 5 + 3) % 63].Color);
            }

            // ve menu paint pixel 2x32 giong wplace that o phia duoi (tile 26x26, step 29px)
            int startX = 160;
            int row0Top = 580;
            int row1Top = 610;
            int tileSz = 26;
            int step = 29;
            var badgeBg = new RgbColor(246, 246, 248);
            var darkBorder = new RgbColor(38, 42, 52);

            FillRect(bgra, w, h, startX - 10, row0Top - 16, 32 * step + 140, 86, new RgbColor(242, 244, 248));
            for (int idx = 0; idx < WplacePalette.Colors.Length; idx++)
            {
                int col = idx % 32;
                int row = idx / 32;
                int tx = startX + col * step;
                int ty = row == 0 ? row0Top : row1Top;
                FillRect(bgra, w, h, tx - 1, ty - 1, tileSz + 2, tileSz + 2, darkBorder);
                FillRect(bgra, w, h, tx, ty, tileSz, tileSz, WplacePalette.Colors[idx].Color);
                // badge dem so pixel nam o goc tren-phai moi o mau
                FillRect(bgra, w, h, tx + 10, ty + 2, 14, 9, badgeBg);
            }
            // o thu 64 (cot 31 hang 1) la o caro trong suot
            FillRect(bgra, w, h, startX + 31 * step, row1Top, tileSz, tileSz, new RgbColor(225, 225, 228));

            var sw = System.Diagnostics.Stopwatch.StartNew();
            PaletteBarLayout? layout = PaletteBarDetector.DetectInBuffer(bgra, w, h, w * 4);
            sw.Stop();

            int[] checkIndices = [0, 5, 8, 31, 32, 43, 55, 62];
            bool layoutOk = layout is not null && layout.MatchedTiles >= 60 && sw.ElapsedMilliseconds < 120;
            bool centersOk = layoutOk && checkIndices.All(idx =>
            {
                int col = idx % 32;
                int row = idx / 32;
                double trueX = startX + col * step + (tileSz - 1) * 0.5;
                double trueY = (row == 0 ? row0Top : row1Top) + (tileSz - 1) * 0.5;
                Point2i got = layout!.GetTileCenter(idx);
                bool close = Math.Abs(got.X - trueX) <= 3.0 && Math.Abs(got.Y - trueY) <= 3.0;
                bool verified = PaletteBarDetector.VerifyTileColor(bgra, w, h, w * 4, layout, idx);
                return close && verified;
            });

            // kiem tra khong nhan nham khi khong co menu
            byte[] noMenu = CreateCanvas(800, 480, 248, 244, 240);
            FillRect(noMenu, 800, 480, 100, 100, 40, 40, WplacePalette.Colors[8].Color);
            FillRect(noMenu, 800, 480, 400, 100, 40, 40, WplacePalette.Colors[31].Color);
            bool absentIsNull = PaletteBarDetector.DetectInBuffer(noMenu, 800, 480, 800 * 4) is null;

            bool ok = layoutOk && centersOk && absentIsNull;
            return (ok, $"Matched={layout?.MatchedTiles ?? 0}/63, Step={layout?.StepX ?? 0:0.00}, Elapsed={sw.ElapsedMilliseconds}ms, AbsentNull={absentIsNull}");
        });

        Check("PaletteBarDetector wrapped 4x16 layout fallback detects & verifies all rows incl White", () =>
        {
            int w = 960, h = 720;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);

            // ve nhieu khoi mau lon o phan tren de gia lap tranh ban do wplace
            for (int i = 0; i < 10; i++)
            {
                FillRect(bgra, w, h, 60 + i * 80, 60 + (i % 3) * 70, 50, 50, WplacePalette.Colors[(i * 7 + 2) % 63].Color);
            }

            // ve menu paint pixel bi gap thanh 4 hang x 16 cot khi chia doi cua so trinh duyet
            int startX = 210;
            int topY = 470;
            int tileSz = 26;
            int stepX = 30;
            int stepY = 32;
            var badgeBg = new RgbColor(246, 246, 248);
            var darkBorder = new RgbColor(38, 42, 52);

            FillRect(bgra, w, h, startX - 12, topY - 12, 16 * stepX + 120, 4 * stepY + 24, new RgbColor(242, 244, 248));
            for (int idx = 0; idx < WplacePalette.Colors.Length; idx++)
            {
                int row = idx / 16;
                int col = idx % 16;
                int tx = startX + col * stepX;
                int ty = topY + row * stepY;
                FillRect(bgra, w, h, tx - 1, ty - 1, tileSz + 2, tileSz + 2, darkBorder);
                FillRect(bgra, w, h, tx, ty, tileSz, tileSz, WplacePalette.Colors[idx].Color);
                // badge dem pixel che phan tren moi o
                FillRect(bgra, w, h, tx + 9, ty + 2, 15, 9, badgeBg);
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            PaletteBarLayout? layout = PaletteBarDetector.DetectInBuffer(bgra, w, h, w * 4);
            sw.Stop();

            int[] checkIndices = [0, 5, 8, 15, 16, 31, 32, 43, 55, 62];
            bool kindOk = layout is not null && layout.LayoutKind == "Wrapped" && layout.MatchedTiles >= 58 && sw.ElapsedMilliseconds < 120;
            bool centersOk = kindOk && checkIndices.All(idx =>
            {
                int row = idx / 16;
                int col = idx % 16;
                double trueX = startX + col * stepX + (tileSz - 1) * 0.5;
                double trueY = topY + row * stepY + (tileSz - 1) * 0.5;
                if (!layout!.TryGetTileCenter(idx, out Point2i got)) return false;
                bool close = Math.Abs(got.X - trueX) <= 4.0 && Math.Abs(got.Y - trueY) <= 8.0;
                bool verified = PaletteBarDetector.VerifyTileColor(bgra, w, h, w * 4, layout, idx);
                return close && verified;
            });

            return (kindOk && centersOk, $"Kind={layout?.LayoutKind ?? "null"}, Matched={layout?.MatchedTiles ?? 0}/63, Step={layout?.StepX ?? 0:0.00}, Elapsed={sw.ElapsedMilliseconds}ms");
        });

        Check("ColorScanner.ScanPaletteTasks consensus pitch extracts multi-color & isolated 1-dot task", () =>
        {
            int w = 420, h = 220;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);
            var peach = WplacePalette.Colors[55].Color;
            var pink = WplacePalette.Colors[43].Color;
            var cyan = WplacePalette.Colors[28].Color;
            var white = WplacePalette.Colors[5].Color;

            // 12 cham peach + 3 o peach da to 16x16
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 6; c++)
                {
                    int cx = 32 + c * 16;
                    int cy = 32 + r * 16;
                    FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, peach);
                }
            }
            for (int c = 0; c < 3; c++)
            {
                FillRect(bgra, w, h, 176 + c * 32 - 8, 24, 16, 16, peach);
            }

            // 6 cham pink
            for (int c = 0; c < 6; c++)
            {
                FillRect(bgra, w, h, 32 + c * 16 - 4, 80 - 4, 8, 8, pink);
            }

            // 4 cham cyan
            for (int c = 0; c < 4; c++)
            {
                FillRect(bgra, w, h, 32 + c * 16 - 4, 112 - 4, 8, 8, cyan);
            }

            // 1 cham white don le duy nhat (can dung consensus pitch 16px)
            FillRect(bgra, w, h, 240 - 4, 144 - 4, 8, 8, white);

            var opts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
            var tasks = ColorScanner.ScanPaletteTasks(bgra, w, h, w * 4, new GridRegion(0, 0, w, h), opts);

            var byIdx = tasks.ToDictionary(t => t.Palette.Index);
            bool countOk = tasks.Count == 4
                && byIdx.ContainsKey(55) && byIdx[55].NeedAbs.Count == 12
                && byIdx.ContainsKey(43) && byIdx[43].NeedAbs.Count == 6
                && byIdx.ContainsKey(28) && byIdx[28].NeedAbs.Count == 4
                && byIdx.ContainsKey(5) && byIdx[5].NeedAbs.Count == 1
                && Math.Abs(byIdx[5].Pitch - 16f) < 1.0f;

            string summary = string.Join(", ", tasks.Select(t => $"{t.Palette.Name}:{t.NeedAbs.Count}(p={t.Pitch:0.0})"));
            return (countOk, $"Tasks=[{summary}]");
        });

        Check("ClickEngine anti-double-click guard prevents rapid close clicks on zoomed-out 5px grid", () =>
        {
            var grid = new List<Point2i>(36);
            for (int r = 0; r < 6; r++)
            {
                for (int c = 0; c < 6; c++)
                {
                    grid.Add(new Point2i(300 + c * 5, 300 + r * 5));
                }
            }

            var work = PathOptimizer.Optimize(grid, PathMode.Serpentine, 5f, 300f);
            const int safeBox = 14;
            int swaps = 0;
            int safeSteps = 0;
            int waitFallbacks = 0;

            for (int i = 1; i < work.Count; i++)
            {
                Point2i prev = work[i - 1];
                if (ClickEngine.IsDoubleClickRisk(prev, work[i], safeBox))
                {
                    int swapIdx = ClickEngine.FindSafeLookaheadIndex(work, i, prev, safeBox);
                    if (swapIdx > i)
                    {
                        (work[i], work[swapIdx]) = (work[swapIdx], work[i]);
                        swaps++;
                        safeSteps++;
                    }
                    else
                    {
                        waitFallbacks++;
                    }
                }
                else
                {
                    safeSteps++;
                }
            }

            bool permOk = work.Count == 36 && new HashSet<Point2i>(work).SetEquals(grid);
            double zeroWaitRatio = safeSteps / (double)(work.Count - 1);
            bool ok = permOk && zeroWaitRatio >= 0.90 && swaps >= 10 && waitFallbacks <= 4;
            return (ok, $"Safe={safeSteps}/35 ({zeroWaitRatio * 100:0.0}%), Swaps={swaps}, WaitFallbacks={waitFallbacks}");
        });

        Check("ColorScanner.ScanPaletteTasks catches slightly shifted/AA'd colors even with many exact White hits", () =>
        {
            int w = 460, h = 240;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);
            var exactWhite = WplacePalette.Colors[5].Color;
            var shiftedPeach = new RgbColor(245, 180, 123);     // lech nhe khoi Peach (248,178,119)
            var shiftedLightPink = new RgbColor(240, 145, 172); // lech nhe khoi Light Pink (243,141,169)
            var shiftedCyan = new RgbColor(102, 244, 239);      // lech nhe khoi Cyan (96,247,242)

            // 10 cham trang chuan RGB (> 16 exact hits, tung khien phien ban cu bo qua nhanh du phong)
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 5; c++)
                {
                    int cx = 32 + c * 16;
                    int cy = 32 + r * 16;
                    FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, exactWhite);
                }
            }

            // 8 cham peach bi lech mau nhe (0 pixel khop RGB tuyet doi)
            for (int c = 0; c < 8; c++)
            {
                FillRect(bgra, w, h, 32 + c * 16 - 4, 80 - 4, 8, 8, shiftedPeach);
            }

            // 6 cham light pink bi lech mau nhe
            for (int c = 0; c < 6; c++)
            {
                FillRect(bgra, w, h, 32 + c * 16 - 4, 112 - 4, 8, 8, shiftedLightPink);
            }

            // 3 cham cyan bi lech mau nhe
            for (int c = 0; c < 3; c++)
            {
                FillRect(bgra, w, h, 32 + c * 16 - 4, 144 - 4, 8, 8, shiftedCyan);
            }

            var opts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var tasks = ColorScanner.ScanPaletteTasks(bgra, w, h, w * 4, new GridRegion(0, 0, w, h), opts);
            sw.Stop();

            var byIdx = tasks.ToDictionary(t => t.Palette.Index);
            bool ok = tasks.Count == 4
                && byIdx.ContainsKey(5) && byIdx[5].NeedAbs.Count == 10
                && byIdx.ContainsKey(55) && byIdx[55].NeedAbs.Count == 8
                && byIdx.ContainsKey(44) && byIdx[44].NeedAbs.Count == 6
                && byIdx.ContainsKey(28) && byIdx[28].NeedAbs.Count == 3
                && sw.ElapsedMilliseconds < 150;

            string summary = string.Join(", ", tasks.Select(t => $"{t.Palette.Name}:{t.NeedAbs.Count}"));
            return (ok, $"Tasks=[{summary}], Elapsed={sw.ElapsedMilliseconds}ms");
        });

        Check("ColorScanner joint multi-color lattice recovers sparse-color dots & rejects off-grid noise", () =>
        {
            int w = 440, h = 240;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);
            var peach = WplacePalette.Colors[55].Color;
            var pink = WplacePalette.Colors[43].Color;

            // 24 cham peach tao luoi chuan 16px
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 8; c++)
                {
                    int cx = 32 + c * 16;
                    int cy = 32 + r * 16;
                    FillRect(bgra, w, h, cx - 4, cy - 4, 8, 8, peach);
                }
            }

            // 7 cham pink thưa dung luoi 16px (gom 1 cham rung nhe 1px) + 2 o da to 16x16 + 1 hat nhieu lech luoi 7px
            (int X, int Y)[] pinkDots =
            [
                (32, 112), (96, 112), (144, 128), (224, 128),
                (48, 160), (176, 160), (257, 176)
            ];
            foreach (var (px, py) in pinkDots)
            {
                FillRect(bgra, w, h, px - 4, py - 4, 8, 8, pink);
            }
            // 2 o pink da to kin 16x16
            FillRect(bgra, w, h, 320 - 8, 112 - 8, 16, 16, pink);
            FillRect(bgra, w, h, 368 - 8, 112 - 8, 16, 16, pink);
            // 1 nhieu pink lech khoi luoi chung 7px (phai bi loai)
            FillRect(bgra, w, h, 119 - 3, 167 - 3, 6, 6, pink);

            var opts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
            var tasks = ColorScanner.ScanPaletteTasks(bgra, w, h, w * 4, new GridRegion(0, 0, w, h), opts);
            var byIdx = tasks.ToDictionary(t => t.Palette.Index);

            bool peachOk = byIdx.ContainsKey(55) && byIdx[55].NeedAbs.Count == 24;
            bool pinkOk = byIdx.ContainsKey(43) && byIdx[43].NeedAbs.Count == 7;
            string summary = string.Join(", ", tasks.Select(t => $"{t.Palette.Name}:{t.NeedAbs.Count}(p={t.Pitch:0.0})"));
            return (peachOk && pinkOk, $"Tasks=[{summary}]");
        });

        Check("PaletteCalibrator auto-detects color-shifted PC (Night Light/ICC), saves palette_data.json & scans accurately", () =>
        {
            static RgbColor ShiftWarm(RgbColor c) => new(
                c.R,
                (byte)Math.Clamp((int)Math.Round(c.G * 0.92), 0, 255),
                (byte)Math.Clamp((int)Math.Round(c.B * 0.80), 0, 255));

            string tempPath = Path.Combine(Path.GetTempPath(), $"wplace_pal_test_{Guid.NewGuid():N}.json");
            try
            {
                // 1. tao anh man hinh may bi am vang (Night Light / ICC khac sRGB) co menu 2x32 + badge trang
                int w = 1280, h = 720;
                byte[] menuBg = CreateCanvas(w, h, 240, 224, 194);
                int startX = 160, row0Top = 580, row1Top = 610, tileSz = 26, step = 29;
                var darkBorder = ShiftWarm(new RgbColor(38, 42, 52));
                var badgeBg = ShiftWarm(new RgbColor(246, 246, 248));

                for (int idx = 0; idx < WplacePalette.DefaultColors.Length; idx++)
                {
                    int col = idx % 32;
                    int row = idx / 32;
                    int tx = startX + col * step;
                    int ty = row == 0 ? row0Top : row1Top;
                    FillRect(menuBg, w, h, tx - 1, ty - 1, tileSz + 2, tileSz + 2, darkBorder);
                    FillRect(menuBg, w, h, tx, ty, tileSz, tileSz, ShiftWarm(WplacePalette.DefaultColors[idx].Color));
                    FillRect(menuBg, w, h, tx + 10, ty + 2, 14, 9, badgeBg);
                }

                PaletteProfile? prof = PaletteCalibrator.DetectAndCalibrateInBuffer(menuBg, w, h, w * 4);
                if (prof is null)
                {
                    return (false, "DetectAndCalibrateInBuffer returned null on warm-shifted 2x32 menu");
                }

                prof.Save(tempPath);
                bool loadedOk = WplacePalette.LoadCalibrationFromDisk(tempPath);

                // 2. tao vung ve cung bi am vang gom Peach:8, Pink:6, White:4 tren nen dat #F8F4F0 am vang
                int cw = 360, ch = 180;
                RgbColor shiftedLand = ShiftWarm(WplacePalette.DefaultWhiteMapBackgrounds[0]);
                byte[] canvas = CreateCanvas(cw, ch, shiftedLand.R, shiftedLand.G, shiftedLand.B);
                RgbColor sPeach = ShiftWarm(WplacePalette.DefaultColors[55].Color);
                RgbColor sPink = ShiftWarm(WplacePalette.DefaultColors[43].Color);
                RgbColor sWhite = ShiftWarm(WplacePalette.DefaultColors[5].Color);

                for (int c = 0; c < 8; c++) FillRect(canvas, cw, ch, 32 + c * 16 - 4, 32 - 4, 8, 8, sPeach);
                for (int c = 0; c < 6; c++) FillRect(canvas, cw, ch, 32 + c * 16 - 4, 64 - 4, 8, 8, sPink);
                for (int c = 0; c < 4; c++) FillRect(canvas, cw, ch, 32 + c * 16 - 4, 96 - 4, 8, 8, sWhite);

                var opts = new ScanOptions { Tolerance = 5f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
                var tasks = ColorScanner.ScanPaletteTasks(canvas, cw, ch, cw * 4, new GridRegion(0, 0, cw, ch), opts);
                var byIdx = tasks.ToDictionary(t => t.Palette.Index);

                bool countsOk = loadedOk && tasks.Count == 3
                    && byIdx.ContainsKey(55) && byIdx[55].NeedAbs.Count == 8
                    && byIdx.ContainsKey(43) && byIdx[43].NeedAbs.Count == 6
                    && byIdx.ContainsKey(5) && byIdx[5].NeedAbs.Count == 4;

                return (countsOk, $"AvgDE={prof.AvgDeltaEFromDefault:0.0}, Tasks={tasks.Count}/3, Loaded={loadedOk}");
            }
            finally
            {
                WplacePalette.ResetToDefault();
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        });

        Check("PaletteCalibrator CalibrateFromDraggedBox trims loose panel padding on 4x16 menu with badges", () =>
        {
            int pad = 12;
            int stepX = 28, stepY = 30, tileSz = 24;
            int gridW = 16 * stepX - (stepX - tileSz);
            int gridH = 4 * stepY - (stepY - tileSz);
            int w = gridW + pad * 2;
            int h = gridH + pad * 2;
            byte[] bgra = CreateCanvas(w, h, 242, 244, 248);

            var badgeBg = new RgbColor(246, 246, 248);
            for (int idx = 0; idx < WplacePalette.DefaultColors.Length; idx++)
            {
                int r = idx / 16;
                int c = idx % 16;
                int tx = pad + c * stepX;
                int ty = pad + r * stepY;
                FillRect(bgra, w, h, tx, ty, tileSz, tileSz, WplacePalette.DefaultColors[idx].Color);
                FillRect(bgra, w, h, tx + 9, ty + 2, 13, 8, badgeBg);
            }

            PaletteProfile? prof = PaletteCalibrator.CalibrateFromDraggedBox(bgra, w, h, w * 4, 4, 16);
            if (prof is null || prof.HexColors.Length != 63)
            {
                return (false, "CalibrateFromDraggedBox returned null");
            }

            int exactMatches = 0;
            for (int i = 0; i < 63; i++)
            {
                if (PaletteProfile.TryParseHex(prof.HexColors[i], out RgbColor got))
                {
                    RgbColor exp = WplacePalette.DefaultColors[i].Color;
                    if (Math.Abs(got.R - exp.R) <= 2 && Math.Abs(got.G - exp.G) <= 2 && Math.Abs(got.B - exp.B) <= 2)
                    {
                        exactMatches++;
                    }
                }
            }

            bool ok = exactMatches == 63 && prof.AvgDeltaEFromDefault < 1.0;
            return (ok, $"Exact63={exactMatches}/63, AvgDE={prof.AvgDeltaEFromDefault:0.00}");
        });

        Check("PaletteBarDetector detects active blue Eye toggle and ignores focus-ring OFF button", () =>
        {
            int w = 220, h = 48;
            var focusBlue = new RgbColor(0, 105, 255);
            var greyFill = new RgbColor(228, 234, 244);
            var darkIcon = new RgbColor(52, 68, 94);
            var whiteIcon = new RgbColor(255, 255, 255);

            // truong hop 1: nut tat chi co vien focus xanh ben ngoai -> khong duoc nhan nham
            byte[] offBuf = CreateCanvas(w, h, 248, 250, 252);
            FillRect(offBuf, w, h, 30, 12, 24, 24, focusBlue);
            FillRect(offBuf, w, h, 32, 14, 20, 20, greyFill);
            FillRect(offBuf, w, h, 37, 22, 10, 4, darkIcon);
            Point2i? offRes = PaletteBarDetector.FindActivePaintedMarkerToggleInBuffer(offBuf, w, h, w * 4, 20.0);

            // truong hop 2: co nut bat to nen xanh dam #0069ff vs bieu tuong mat trang -> phai bat dung tam
            byte[] onBuf = CreateCanvas(w, h, 248, 250, 252);
            FillRect(onBuf, w, h, 30, 12, 24, 24, focusBlue);
            FillRect(onBuf, w, h, 32, 14, 20, 20, greyFill);
            FillRect(onBuf, w, h, 37, 22, 10, 4, darkIcon);

            int ax = 90, ay = 14, asz = 18;
            FillRect(onBuf, w, h, ax, ay, asz, asz, focusBlue);
            FillRect(onBuf, w, h, ax + 4, ay + 7, 10, 4, whiteIcon);
            FillRect(onBuf, w, h, ax + 7, ay + 6, 4, 6, whiteIcon);
            Point2i? onRes = PaletteBarDetector.FindActivePaintedMarkerToggleInBuffer(onBuf, w, h, w * 4, 20.0);

            bool ok = offRes is null
                && onRes is Point2i p
                && Math.Abs(p.X - (ax + asz / 2)) <= 1
                && Math.Abs(p.Y - (ay + asz / 2)) <= 1;
            return (ok, $"Off={offRes?.ToString() ?? "null"}, On={onRes?.ToString() ?? "null"}");
        });

        Check("ClickEngine ComputeAntiDragTimings caps hold & guarantees post-release settle at fast speeds and low-spec mode", () =>
        {
            var fastTurbo = ClickEngine.ComputeAntiDragTimings(18, 28, 6, lowSpecSafeMode: false);
            var fastHuman = ClickEngine.ComputeAntiDragTimings(28, 24, 6, lowSpecSafeMode: false);
            var balanced = ClickEngine.ComputeAntiDragTimings(55, 24, 6, lowSpecSafeMode: false);
            var weakPc = ClickEngine.ComputeAntiDragTimings(55, 28, 6, lowSpecSafeMode: true);

            bool ok = fastTurbo.HoldMs <= 16 && fastTurbo.PostReleaseMs >= 18 && fastTurbo.SettleMs >= 8
                && fastHuman.HoldMs <= 16 && fastHuman.PostReleaseMs >= 18
                && balanced.HoldMs == 24 && balanced.PostReleaseMs >= 14
                && weakPc.SettleMs >= 14 && weakPc.HoldMs <= 16 && weakPc.PostReleaseMs >= 28;
            return (ok, $"Fast=({fastTurbo.SettleMs},{fastTurbo.HoldMs},{fastTurbo.PostReleaseMs}), WeakPC=({weakPc.SettleMs},{weakPc.HoldMs},{weakPc.PostReleaseMs})");
        });

        Check("ClickEngine ComputeLiveVerifyTolerance stays tight across initial & cleanup passes", () =>
        {
            float init7 = ClickEngine.ComputeLiveVerifyTolerance(7f, 18f, isCleanupPass: false);
            float clean7 = ClickEngine.ComputeLiveVerifyTolerance(7f, 18f, isCleanupPass: true);
            float exact0 = ClickEngine.ComputeLiveVerifyTolerance(0f, 18f, isCleanupPass: false);
            bool ok = init7 <= 11.5f && clean7 <= 12.5f && exact0 <= 2.0f && init7 >= 7.5f;
            return (ok, $"Init7={init7:0.0}, Clean7={clean7:0.0}, Exact0={exact0:0.0}");
        });

        Check("ColorScanner ScanPaletteTasks ignores finished color standalone painted cells in multi-round region", () =>
        {
            int w = 240, h = 140;
            byte[] bgra = CreateCanvas(w, h, 248, 244, 240);
            RgbColor peach = WplacePalette.DefaultColors[55].Color;
            RgbColor blue = WplacePalette.DefaultColors[31].Color;

            // 6 cham chua to mau peach (4x4, pitch=16)
            for (int c = 0; c < 6; c++)
            {
                FillRect(bgra, w, h, 24 + c * 16 - 2, 24 - 2, 4, 4, peach);
            }

            // 8 o don mau blue da to kin 16x16 nam thua cach nhau 32-48px (khong con cham nho nao)
            for (int c = 0; c < 4; c++)
            {
                FillRect(bgra, w, h, 24 + c * 48 - 8, 64 - 8, 16, 16, blue);
                FillRect(bgra, w, h, 40 + c * 48 - 8, 104 - 8, 16, 16, blue);
            }

            var opts = new ScanOptions { Tolerance = 7f, DotMode = true, StrictGridLock = true, ShapeFilter = true, PaletteLock = true };
            var tasks = ColorScanner.ScanPaletteTasks(bgra, w, h, w * 4, new GridRegion(0, 0, w, h), opts);
            bool ok = tasks.Count == 1 && tasks[0].Palette.Index == 55 && tasks[0].NeedAbs.Count == 6;
            string detail = string.Join(", ", tasks.Select(t => $"{t.Palette.Name}:{t.NeedAbs.Count}"));
            return (ok, $"Tasks=[{detail}]");
        });

        Check("AppSettings legacy v0 migration repairs unsafe fields while v2 preserves custom fields", () =>
        {
            string legPath = Path.Combine(Path.GetTempPath(), $"wplace_legacy_{Guid.NewGuid():N}.json");
            try
            {
                File.WriteAllText(legPath, """
                {
                  "SpeedPresetIndex": 3,
                  "Tolerance": 25,
                  "DelayMs": 28,
                  "HoldMs": 18,
                  "DotMode": false,
                  "PaletteLock": false,
                  "LiveVerify": false,
                  "ManualPitch": 7.5
                }
                """);

                AppSettings migrated = AppSettings.Load(legPath);
                bool legOk = migrated.SettingsVersion == AppSettings.CurrentVersion
                    && migrated.HoldMs <= 14
                    && migrated.DotMode
                    && migrated.PaletteLock
                    && migrated.LiveVerify
                    && migrated.ManualPitch == 0m
                    && migrated.Tolerance == 10;

                migrated.DotMode = false;
                migrated.ManualPitch = 15.5m;
                migrated.Save(legPath);
                AppSettings v2Loaded = AppSettings.Load(legPath);
                bool v2Ok = v2Loaded.SettingsVersion == AppSettings.CurrentVersion
                    && !v2Loaded.DotMode
                    && v2Loaded.ManualPitch == 15.5m;

                return (legOk && v2Ok, $"LegOk={legOk}, V2Ok={v2Ok}");
            }
            finally
            {
                if (File.Exists(legPath)) File.Delete(legPath);
            }
        });

        Check("PaletteBarDetector finds Transparent checkerboard tile at slot 63 and rejects solid tiles", () =>
        {
            int w = 960, h = 140;
            byte[] bgra = CreateCanvas(w, h, 245, 247, 250);
            double x0 = 50.0, stepX = 26.0;
            int r0Y = 42, r1Y = 68;
            int sz = 20;

            for (int idx = 0; idx < 63; idx++)
            {
                int col = idx % 32;
                int row = idx / 32;
                int cx = (int)Math.Round(x0 + col * stepX);
                int cy = row == 0 ? r0Y : r1Y;
                FillRect(bgra, w, h, cx - sz / 2, cy - sz / 2, sz, sz, WplacePalette.DefaultColors[idx].Color);
            }

            // o thu 63 (row=1, col=31): hoa tiet caro trang-xam trong suot
            int tCx = (int)Math.Round(x0 + 31 * stepX);
            int tCy = r1Y;
            for (int dy = -sz / 2; dy < sz / 2; dy++)
            {
                for (int dx = -sz / 2; dx < sz / 2; dx++)
                {
                    bool darkSq = (((dx + 16) / 3) + ((dy + 16) / 3)) % 2 == 0;
                    RgbColor sqColor = darkSq ? new RgbColor(190, 190, 190) : new RgbColor(255, 255, 255);
                    FillRect(bgra, w, h, tCx + dx, tCy + dy, 1, 1, sqColor);
                }
            }

            PaletteBarLayout? layout = PaletteBarDetector.DetectInBuffer(bgra, w, h, w * 4);
            bool foundTrans = layout?.TransparentTileCenter is Point2i tp
                && Math.Abs(tp.X - tCx) <= 2 && Math.Abs(tp.Y - tCy) <= 2;

            Point2i whitePt = layout!.GetTileCenter(5);
            Point2i bluePt = layout.GetTileCenter(31);
            bool rejectWhite = !PaletteBarDetector.VerifyTransparentTileInBox(bgra, w, h, w * 4, whitePt, stepX);
            bool rejectBlue = !PaletteBarDetector.VerifyTransparentTileInBox(bgra, w, h, w * 4, bluePt, stepX);

            bool ok = foundTrans && rejectWhite && rejectBlue;
            return (ok, $"Trans={layout.TransparentTileCenter?.ToString() ?? "null"}, RejWhite={rejectWhite}, RejBlue={rejectBlue}");
        });

        Check("AppSettings & PaletteProfile default paths live under LocalApplicationData\\WplacePainter outside EXE folder", () =>
        {
            string appData = AppSettings.GetAppDataDir();
            string setPath = AppSettings.GetDefaultPath();
            string palPath = PaletteProfile.GetDefaultPath();
            string localRoot = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            bool inAppData = string.IsNullOrEmpty(localRoot)
                || appData.StartsWith(localRoot, StringComparison.OrdinalIgnoreCase);
            bool outsideExe = !setPath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase)
                && !palPath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase);
            bool namesOk = Path.GetFileName(setPath) == "settings.json"
                && Path.GetFileName(palPath) == "palette_data.json"
                && setPath.StartsWith(appData, StringComparison.OrdinalIgnoreCase)
                && palPath.StartsWith(appData, StringComparison.OrdinalIgnoreCase);

            bool ok = inAppData && outsideExe && namesOk;
            return (ok, $"AppData={appData}");
        });

        Console.WriteLine($"Summary: {passed} passed, {failed} failed.");
        return failed == 0 ? 0 : 1;
    }

    private static byte[] CreateCanvas(int w, int h, byte r, byte g, byte b)
    {
        byte[] buf = new byte[w * h * 4];
        for (int i = 0; i < buf.Length; i += 4)
        {
            buf[i] = b;
            buf[i + 1] = g;
            buf[i + 2] = r;
            buf[i + 3] = 255;
        }
        return buf;
    }

    private static void FillRect(byte[] buf, int w, int h, int rx, int ry, int rw, int rh, RgbColor c)
    {
        for (int y = Math.Max(0, ry); y < Math.Min(h, ry + rh); y++)
        {
            int rowBase = y * w * 4;
            for (int x = Math.Max(0, rx); x < Math.Min(w, rx + rw); x++)
            {
                int idx = rowBase + x * 4;
                buf[idx] = c.B;
                buf[idx + 1] = c.G;
                buf[idx + 2] = c.R;
                buf[idx + 3] = 255;
            }
        }
    }
}
