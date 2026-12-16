using System.Diagnostics;

namespace WplacePainter.Core;

public sealed record ClickProgressInfo(int Done, int Total, int SkippedLive, double Progress, string? StatusMessage = null);

public sealed record ClickFinishedInfo(int Done, int Total, int SkippedLive, bool Aborted, string? Reason);

// bo may click tu dong voi timer 1ms, multi-sample live verify va tu quet bu
public static class ClickEngine
{
    public static Task RunAsync(
        ScanResult scan,
        ClickConfig config,
        RhythmProfile profile,
        CancellationToken ct,
        Action<ClickProgressInfo> onProgress,
        Action<ClickFinishedInfo> onFinished,
        Func<ScanResult>? rescanFn = null)
    {
        var tcs = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            int totalClickedOrSkipped = 0;
            int totalPlanned = 0;
            int skippedLive = 0;
            bool aborted = false;
            string? reason = null;

            bool ShouldAbort() =>
                ct.IsCancellationRequested ||
                Win32Native.IsKeyDown(Win32Native.VK_ESCAPE) ||
                Win32Native.IsKeyDown(Win32Native.VK_F8);

            // tang do phan giai timer windows len 1ms trong suot phien chay
            Win32Native.timeBeginPeriod(1);
            try
            {
                ScanResult currentScan = scan;
                bool ownsCurrentScan = false;
                int maxPasses = rescanFn is not null ? Math.Clamp(config.AutoRescanPasses, 0, 3) : 0;
                var rng = new Random();
                long lastUiTick = Stopwatch.GetTimestamp();
                double freqMs = Stopwatch.Frequency / 1000.0;

                try
                {
                    for (int pass = 0; pass <= maxPasses; pass++)
                    {
                        List<Point2i> points;
                        if (config.MaxClicks > 0)
                        {
                            int remainingBudget = config.MaxClicks - totalClickedOrSkipped;
                            if (remainingBudget <= 0) break;
                            points = remainingBudget < currentScan.NeedAbs.Count
                                ? currentScan.NeedAbs.GetRange(0, remainingBudget)
                                : new List<Point2i>(currentScan.NeedAbs);
                        }
                        else
                        {
                            points = new List<Point2i>(currentScan.NeedAbs);
                        }

                        int passTotal = points.Count;
                        if (passTotal == 0)
                        {
                            if (pass > 0 && reason is null)
                            {
                                reason = $"Hoàn tất! Đã quét bù {pass + 1} lượt và ko còn ô sót.";
                            }
                            break;
                        }

                        if (pass == 0)
                        {
                            totalPlanned = passTotal;
                            // dem nguoc chuan bi o luot dau tien
                            if (config.PrepDelayMs > 0)
                            {
                                int steps = Math.Max(1, config.PrepDelayMs / 250);
                                double stepMs = config.PrepDelayMs / (double)steps;
                                for (int s = 0; s < steps; s++)
                                {
                                    if (ShouldAbort())
                                    {
                                        aborted = true;
                                        reason = "Đã dừng trong lúc chuẩn bị.";
                                        break;
                                    }
                                    double remainSec = (config.PrepDelayMs - s * stepMs) / 1000.0;
                                    onProgress(new ClickProgressInfo(0, totalPlanned, 0, 0.0,
                                        $"Chuẩn bị chấm {totalPlanned} ô sau {remainSec:0.0}s... (ESC / F8 để dừng)"));
                                    if (!Win32Native.PreciseWait(stepMs, ShouldAbort))
                                    {
                                        aborted = true;
                                        reason = "Đã dừng khẩn cấp.";
                                        break;
                                    }
                                }
                            }
                        }
                        else
                        {
                            totalPlanned += passTotal;
                        }

                        if (aborted) break;

                        if (pass == 0)
                        {
                            PaletteBarLayout? layout = PaletteBarDetector.DetectOnScreen(currentScan.Region);
                            if (layout is not null && !EnsurePaintedMarkerDisabled(
                                layout, config, profile, rng, ShouldAbort, onProgress, out string? eyeErr))
                            {
                                aborted = true;
                                reason = eyeErr;
                                break;
                            }

                            if (config.AutoPickPaletteColor)
                            {
                                var (pal, palDe) = WplacePalette.FindNearest(currentScan.TargetColor);
                                if (palDe <= 6.0f)
                                {
                                    onProgress(new ClickProgressInfo(0, totalPlanned, 0, 0.0,
                                        $"Đang tìm menu Paint để tự pick màu {pal.Name}..."));

                                    if (layout is null)
                                    {
                                        aborted = true;
                                        reason = "Không thấy bảng màu Wplace đang mở để tự pick màu! Hãy bấm nút Paint trên web rồi thử lại (hoặc tắt Tự pick màu).";
                                        break;
                                    }

                                    if (!PickPaletteTile(layout, pal, config, profile, rng, ShouldAbort, out string? pickErr))
                                    {
                                        aborted = true;
                                        reason = pickErr;
                                        break;
                                    }

                                    onProgress(new ClickProgressInfo(0, totalPlanned, 0, 0.0,
                                        $"Đã tự chọn {pal.Name} ({pal.Color.ToHex()}) trong menu Paint — bắt đầu chấm!"));
                                }
                            }
                        }

                        IReadOnlyList<RgbColor> targets = currentScan.TargetColors.Count > 0
                            ? currentScan.TargetColors
                            : [currentScan.TargetColor];
                        var rhythm = new HumanRhythmController(config.HumanTier, rng);

                        bool batchOk = ExecuteDotBatch(
                            points, targets, currentScan.ExcludeColors,
                            currentScan.Pitch, currentScan.DotSize, currentScan.Tolerance, currentScan.DotMode,
                            config, profile, rhythm, rng, ShouldAbort,
                            ref totalClickedOrSkipped, totalPlanned, ref skippedLive,
                            ref lastUiTick, freqMs,
                            (done, total, skip) => pass > 0
                                ? $"Quét bù lượt {pass + 1}: {done}/{total} (Bỏ qua live: {skip}) — ESC / F8 để dừng"
                                : null,
                            onProgress,
                            out string? batchAbortReason,
                            isCleanupPass: pass > 0);

                        if (!batchOk)
                        {
                            aborted = true;
                            reason = batchAbortReason;
                            break;
                        }

                        if (aborted || pass >= maxPasses || rescanFn is null)
                        {
                            break;
                        }

                        if (config.MaxClicks > 0 && totalClickedOrSkipped >= config.MaxClicks)
                        {
                            break;
                        }

                        // cho trinh duyet cap nhat pixel xong roi quet bu
                        if (!Win32Native.PreciseWait(350, ShouldAbort))
                        {
                            aborted = true;
                            reason = "Đã dừng khẩn cấp (ESC / F8).";
                            break;
                        }

                        onProgress(new ClickProgressInfo(
                            totalClickedOrSkipped, totalPlanned, skippedLive,
                            totalPlanned > 0 ? totalClickedOrSkipped / (double)totalPlanned : 0.99,
                            $"Đang quét bù lượt {pass + 2} để kiểm tra ô sót..."));

                        ScanResult nextScan = rescanFn();
                        int prevCount = currentScan.NeedAbs.Count;
                        if (ownsCurrentScan)
                        {
                            currentScan.Dispose();
                        }
                        currentScan = nextScan;
                        ownsCurrentScan = true;

                        if (currentScan.NeedAbs.Count == 0)
                        {
                            reason = $"Hoàn tất sạch 100%! (Đã tự quét bù tới lượt {pass + 2})";
                            break;
                        }

                        if (currentScan.NeedAbs.Count >= prevCount)
                        {
                            reason = $"Quét bù lượt {pass + 2} ko giảm thêm ô ({currentScan.NeedAbs.Count} ô — có thể đã hết Charge) -> Tự dừng.";
                            break;
                        }
                    }
                }
                finally
                {
                    if (ownsCurrentScan)
                    {
                        currentScan.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                aborted = true;
                reason = "Lỗi khi click: " + ex.Message;
            }
            finally
            {
                Win32Native.timeEndPeriod(1);
                onFinished(new ClickFinishedInfo(totalClickedOrSkipped, totalPlanned, skippedLive, aborted, reason));
                tcs.TrySetResult();
            }
        })
        {
            IsBackground = true,
            Name = "WplaceClickWorker"
        };

        thread.Start();
        return tcs.Task;
    }

    // tu dong quet toan bo mau con sot trong vung, pick tung mau tren menu paint va to lan luot
    public static Task RunMultiColorAsync(
        GridRegion region,
        ScanOptions scanOpts,
        ClickConfig config,
        RhythmProfile profile,
        CancellationToken ct,
        Action<ClickProgressInfo> onProgress,
        Action<ClickFinishedInfo> onFinished,
        Func<ScanOptions, List<PaletteScanTask>>? captureTasksFn = null)
    {
        var tcs = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            int totalClickedOrSkipped = 0;
            int totalPlanned = 0;
            int skippedLive = 0;
            int skippedColors = 0;
            bool aborted = false;
            string? reason = null;

            bool ShouldAbort() =>
                ct.IsCancellationRequested ||
                Win32Native.IsKeyDown(Win32Native.VK_ESCAPE) ||
                Win32Native.IsKeyDown(Win32Native.VK_F8);

            Win32Native.timeBeginPeriod(1);
            try
            {
                int maxPasses = Math.Clamp(config.AutoRescanPasses, 0, 3);
                var rng = new Random();
                long lastUiTick = Stopwatch.GetTimestamp();
                double freqMs = Stopwatch.Frequency / 1000.0;
                int prevPassDots = int.MaxValue;
                float? lockedMultiPitch = scanOpts.ManualPitch;
                float? lockedMultiDotSize = scanOpts.ReferenceDotSize;

                if (config.PrepDelayMs > 0)
                {
                    int steps = Math.Max(1, config.PrepDelayMs / 250);
                    double stepMs = config.PrepDelayMs / (double)steps;
                    for (int s = 0; s < steps; s++)
                    {
                        if (ShouldAbort())
                        {
                            aborted = true;
                            reason = "Đã dừng trong lúc chuẩn bị.";
                            break;
                        }
                        double remainSec = (config.PrepDelayMs - s * stepMs) / 1000.0;
                        onProgress(new ClickProgressInfo(0, 0, 0, 0.0,
                            $"Chuẩn bị quét đa màu sau {remainSec:0.0}s... (ESC / F8 dừng)"));
                        if (!Win32Native.PreciseWait(stepMs, ShouldAbort))
                        {
                            aborted = true;
                            reason = "Đã dừng khẩn cấp.";
                            break;
                        }
                    }
                }

                for (int pass = 0; !aborted && pass <= maxPasses; pass++)
                {
                    if (config.MaxClicks > 0 && totalClickedOrSkipped >= config.MaxClicks)
                    {
                        break;
                    }

                    // phat hien bang mau truoc khi quet luot dau de kip tat dau danh dau pixel da to (tranh nham vien den)
                    PaletteBarLayout? pass0Layout = null;
                    if (pass == 0)
                    {
                        pass0Layout = PaletteBarDetector.DetectOnScreen(region);
                        if (pass0Layout is null)
                        {
                            aborted = true;
                            reason = "Không thấy bảng màu Wplace đang mở để tự pick màu! Hãy bấm nút Paint trên web rồi thử lại.";
                            break;
                        }

                        if (!EnsurePaintedMarkerDisabled(
                            pass0Layout, config, profile, rng, ShouldAbort, onProgress, out string? eyeErr))
                        {
                            aborted = true;
                            reason = eyeErr;
                            break;
                        }
                    }

                    onProgress(new ClickProgressInfo(
                        totalClickedOrSkipped, totalPlanned, skippedLive,
                        totalPlanned > 0 ? totalClickedOrSkipped / (double)totalPlanned : 0.0,
                        pass == 0
                            ? "Đang quét toàn bộ các màu cần tô trong vùng..."
                            : $"Đang quét bù đa màu lượt {pass + 1}..."));

                    ScanOptions passOpts = pass > 0 && ((scanOpts.ManualPitch is null && lockedMultiPitch is > 0) || (scanOpts.ReferenceDotSize is null && lockedMultiDotSize is > 0))
                        ? new ScanOptions
                        {
                            Tolerance = scanOpts.Tolerance,
                            DotMode = scanOpts.DotMode,
                            MinBlobArea = scanOpts.MinBlobArea,
                            ManualPitch = scanOpts.ManualPitch ?? lockedMultiPitch,
                            ReferenceDotSize = scanOpts.ReferenceDotSize ?? lockedMultiDotSize,
                            PathMode = scanOpts.PathMode,
                            StrictGridLock = scanOpts.StrictGridLock,
                            ShapeFilter = scanOpts.ShapeFilter,
                            PaletteLock = scanOpts.PaletteLock,
                            ExcludeColors = scanOpts.ExcludeColors
                        }
                        : scanOpts;

                    List<PaletteScanTask> tasks = captureTasksFn is not null
                        ? captureTasksFn(passOpts)
                        : ColorScanner.ScanTasksOnScreen(region, passOpts);

                    if (tasks.Count == 0)
                    {
                        reason = pass > 0
                            ? $"Hoàn tất sạch 100% đa màu! (Đã quét bù lượt {pass + 1})"
                            : "Không tìm thấy chấm màu chuẩn Wplace nào cần tô trong vùng!";
                        break;
                    }

                    // luu lai co o va co cham nho chuan tu luot dau de cac luot quet bu it diem khong bi lech pitch hoac bat nham o da to
                    if (pass == 0)
                    {
                        if (lockedMultiPitch is null)
                        {
                            var pitchSamples = tasks.Where(t => t.Pitch >= 4f).Select(t => t.Pitch).OrderBy(p => p).ToList();
                            if (pitchSamples.Count > 0)
                            {
                                lockedMultiPitch = pitchSamples[pitchSamples.Count / 2];
                            }
                        }
                        if (lockedMultiDotSize is null)
                        {
                            var dotSamples = tasks.Where(t => t.DotSize > 0f && t.Pitch >= 4f && t.DotSize < t.Pitch * 0.68f).Select(t => t.DotSize).OrderBy(d => d).ToList();
                            if (dotSamples.Count > 0)
                            {
                                lockedMultiDotSize = dotSamples[dotSamples.Count / 2];
                            }
                        }
                    }

                    int passDots = 0;
                    foreach (var t in tasks) passDots += t.NeedAbs.Count;

                    if (pass > 0 && passDots >= prevPassDots)
                    {
                        reason = $"Quét bù đa màu lượt {pass + 1} ko giảm thêm ô ({passDots} ô — có thể hết Charge) -> Tự dừng.";
                        break;
                    }
                    prevPassDots = passDots;

                    if (config.MaxClicks > 0)
                    {
                        int remBudget = config.MaxClicks - totalClickedOrSkipped;
                        totalPlanned += Math.Min(remBudget, passDots);
                    }
                    else
                    {
                        totalPlanned += passDots;
                    }

                    // dung lai layout luot dau hoac quet lai bang mau o cac luot quet bu
                    PaletteBarLayout? layout = pass0Layout ?? PaletteBarDetector.DetectOnScreen(region);
                    if (layout is null)
                    {
                        aborted = true;
                        reason = "Không thấy bảng màu Wplace đang mở để tự pick màu! Hãy bấm nút Paint trên web rồi thử lại.";
                        break;
                    }

                    // tron nhe thu tu cac mau it o o che do human de trinh tu khong cung nhac
                    if (config.HumanMode && tasks.Count > 2)
                    {
                        for (int k = 0; k + 1 < tasks.Count; k++)
                        {
                            if (tasks[k].NeedAbs.Count <= 12 && tasks[k + 1].NeedAbs.Count <= 12 && rng.NextDouble() < 0.45)
                            {
                                (tasks[k], tasks[k + 1]) = (tasks[k + 1], tasks[k]);
                            }
                        }
                    }

                    var rhythm = new HumanRhythmController(config.HumanTier, rng);

                    for (int cIdx = 0; cIdx < tasks.Count; cIdx++)
                    {
                        if (ShouldAbort())
                        {
                            aborted = true;
                            reason = "Đã dừng khẩn cấp (ESC / F8).";
                            break;
                        }

                        if (config.MaxClicks > 0 && totalClickedOrSkipped >= config.MaxClicks)
                        {
                            break;
                        }

                        PaletteScanTask task = tasks[cIdx];
                        List<Point2i> batchPts = task.NeedAbs;
                        if (config.MaxClicks > 0)
                        {
                            int rem = config.MaxClicks - totalClickedOrSkipped;
                            if (rem <= 0) break;
                            if (rem < batchPts.Count) batchPts = batchPts.GetRange(0, rem);
                        }

                        onProgress(new ClickProgressInfo(
                            totalClickedOrSkipped, totalPlanned, skippedLive,
                            totalPlanned > 0 ? totalClickedOrSkipped / (double)totalPlanned : 0.0,
                            $"Màu {cIdx + 1}/{tasks.Count}: Đang pick {task.Palette.Name} ({batchPts.Count} ô)..."));

                        if (!PickPaletteTile(layout, task.Palette, config, profile, rng, ShouldAbort, out _))
                        {
                            if (ShouldAbort())
                            {
                                aborted = true;
                                reason = "Đã dừng trong lúc pick màu.";
                                break;
                            }
                            // bo qua mau bi an/khoa hoac chua mua trong menu paint va tiep tuc mau khac
                            skippedColors++;
                            continue;
                        }

                        string labelColor = task.Palette.Name;
                        int colorNo = cIdx + 1;
                        int colorTotal = tasks.Count;
                        bool batchOk = ExecuteDotBatch(
                            batchPts, [task.Palette.Color], task.ExcludeColors,
                            task.Pitch, task.DotSize, task.Tolerance, task.DotMode,
                            config, profile, rhythm, rng, ShouldAbort,
                            ref totalClickedOrSkipped, totalPlanned, ref skippedLive,
                            ref lastUiTick, freqMs,
                            (done, total, skip) => $"Màu {colorNo}/{colorTotal} ({labelColor}): {done}/{total} · ESC/F8 dừng",
                            onProgress,
                            out string? batchAbortReason,
                            isCleanupPass: pass > 0);

                        if (!batchOk)
                        {
                            aborted = true;
                            reason = batchAbortReason;
                            break;
                        }

                        if (cIdx + 1 < tasks.Count)
                        {
                            int betweenWait = config.HumanMode ? rng.Next(140, 300) : 60;
                            if (!Win32Native.PreciseWait(betweenWait, ShouldAbort))
                            {
                                aborted = true;
                                reason = "Đã dừng khẩn cấp (ESC / F8).";
                                break;
                            }
                        }
                    }

                    if (aborted || pass >= maxPasses)
                    {
                        break;
                    }
                    if (config.MaxClicks > 0 && totalClickedOrSkipped >= config.MaxClicks)
                    {
                        break;
                    }
                    if (!Win32Native.PreciseWait(350, ShouldAbort))
                    {
                        aborted = true;
                        reason = "Đã dừng khẩn cấp (ESC / F8).";
                        break;
                    }
                }

                if (!aborted && reason is null)
                {
                    reason = skippedColors > 0
                        ? $"Xong đa màu! Đã xử lý {totalClickedOrSkipped} ô (bỏ qua {skippedColors} màu bị khóa/ko thấy trên menu)."
                        : $"Hoàn tất đa màu! Đã xử lý {totalClickedOrSkipped} ô.";
                }
            }
            catch (Exception ex)
            {
                aborted = true;
                reason = "Lỗi khi tô đa màu: " + ex.Message;
            }
            finally
            {
                Win32Native.timeEndPeriod(1);
                onFinished(new ClickFinishedInfo(totalClickedOrSkipped, totalPlanned, skippedLive, aborted, reason));
                tcs.TrySetResult();
            }
        })
        {
            IsBackground = true,
            Name = "WplaceMultiColorWorker"
        };

        thread.Start();
        return tcs.Task;
    }

    private static bool ClickUiPoint(
        Point2i pt,
        ClickConfig config,
        RhythmProfile profile,
        Random rng,
        Func<bool> shouldAbort,
        int waitMinMs,
        int waitMaxMs,
        int waitFixedMs,
        string abortClickMsg,
        string abortWaitMsg,
        out string? errorReason)
    {
        errorReason = null;
        bool ok = config.HumanMode
            ? SmoothBezierClick(
                pt.X, pt.Y, profile, 14.0,
                Math.Clamp(config.HoldMs, 18, 45), 10, 1.5, rng, shouldAbort,
                checkMouseHijack: false, config.MouseHijackThresholdPx,
                out _, out _, postReleaseMs: 16, maxHoldCapMs: 45)
            : Win32Native.MoveAndClick(
                pt.X, pt.Y, 10, Math.Clamp(config.HoldMs, 18, 45), shouldAbort, postReleaseMs: 16);

        if (!ok)
        {
            errorReason = abortClickMsg;
            return false;
        }

        int waitMs = config.HumanMode ? rng.Next(waitMinMs, waitMaxMs) : waitFixedMs;
        if (!Win32Native.PreciseWait(waitMs, shouldAbort))
        {
            errorReason = abortWaitMsg;
            return false;
        }

        return true;
    }

    // tu dong tat nut "hien thi dau danh dau pixel da to" neu no dang bat (sang xanh)
    private static bool EnsurePaintedMarkerDisabled(
        PaletteBarLayout layout,
        ClickConfig config,
        RhythmProfile profile,
        Random rng,
        Func<bool> shouldAbort,
        Action<ClickProgressInfo> onProgress,
        out string? errorReason)
    {
        errorReason = null;
        Point2i? activeEye = PaletteBarDetector.FindActivePaintedMarkerToggleOnScreen(layout);
        if (activeEye is not Point2i eyePt)
        {
            return true;
        }

        onProgress(new ClickProgressInfo(0, 0, 0, 0.0,
            "Phát hiện nút 'Hiển thị dấu đã tô' đang bật — đang tự tắt để tránh quét nhầm viền đen..."));

        if (!ClickUiPoint(
            eyePt, config, profile, rng, shouldAbort,
            150, 240, 140,
            "Đã dừng trong lúc tự tắt dấu đánh dấu pixel đã tô.",
            "Đã dừng sau khi tự tắt dấu đánh dấu pixel đã tô.",
            out errorReason))
        {
            return false;
        }

        Win32Native.FlushDwmFrames(2);
        return true;
    }

    private static bool PickPaletteTile(
        PaletteBarLayout layout,
        PaletteColor pal,
        ClickConfig config,
        RhythmProfile profile,
        Random rng,
        Func<bool> shouldAbort,
        out string? errorReason)
    {
        errorReason = null;
        if (!layout.TryGetTileCenter(pal.Index, out Point2i tilePt))
        {
            errorReason = $"Không tìm thấy ô màu {pal.Name} trong menu Paint — có thể màu bị ẩn hoặc khóa!";
            return false;
        }

        if (!PaletteBarDetector.VerifyTileColorOnScreen(tilePt, layout.StepX, pal.Color))
        {
            errorReason = $"Không xác minh được ô màu {pal.Name} trong menu Paint — hãy đảm bảo bảng màu không bị che!";
            return false;
        }

        // bam vao o trong suot truoc roi moi chon mau muc tieu de tranh web tu keo camera khi bam lai mau dang chon
        if (layout.TransparentTileCenter is Point2i transPt &&
            PaletteBarDetector.VerifyTransparentTileOnScreen(transPt, layout.StepX))
        {
            if (!ClickUiPoint(
                transPt, config, profile, rng, shouldAbort,
                80, 140, 75,
                "Đã dừng trong lúc chọn ô trong suốt.",
                "Đã dừng sau khi chọn ô trong suốt.",
                out errorReason))
            {
                return false;
            }
        }

        return ClickUiPoint(
            tilePt, config, profile, rng, shouldAbort,
            140, 240, 140,
            "Đã dừng trong lúc tự pick màu.",
            "Đã dừng trong lúc chờ chuyển màu.",
            out errorReason);
    }

    // kiem tra 2 click lien tiep co nam trong vung nguy co bi trinh duyet hieu nham la double-click zoom hay khong
    internal static bool IsDoubleClickRisk(Point2i prev, Point2i next, int safeBoxPx) =>
        Math.Abs(next.X - prev.X) <= safeBoxPx && Math.Abs(next.Y - prev.Y) <= safeBoxPx;

    // tim diem ke tiep nam ngoai vung double-click de hoan vi khong can cho delay
    internal static int FindSafeLookaheadIndex(
        IReadOnlyList<Point2i> queue, int startIdx, Point2i prevClicked, int safeBoxPx, int maxWindow = 48)
    {
        int end = Math.Min(queue.Count - 1, startIdx + maxWindow);
        int bestIdx = -1;
        long bestD2 = long.MaxValue;

        for (int j = startIdx + 1; j <= end; j++)
        {
            Point2i cand = queue[j];
            if (IsDoubleClickRisk(prevClicked, cand, safeBoxPx)) continue;

            long dx = cand.X - prevClicked.X;
            long dy = cand.Y - prevClicked.Y;
            long d2 = dx * dx + dy * dy;
            if (d2 < bestD2)
            {
                bestD2 = d2;
                bestIdx = j;
            }
        }

        return bestIdx;
    }

    // thuc thi click danh sach diem co live verify, chong double-click zoom va failsafe giat chuot
    private static bool ExecuteDotBatch(
        IReadOnlyList<Point2i> points,
        IReadOnlyList<RgbColor> targets,
        IReadOnlyList<RgbColor> excludes,
        float pitch,
        float dotSize,
        float tolerance,
        bool dotMode,
        ClickConfig config,
        RhythmProfile profile,
        HumanRhythmController rhythm,
        Random rng,
        Func<bool> shouldAbort,
        ref int totalClickedOrSkipped,
        int totalPlanned,
        ref int skippedLive,
        ref long lastUiTick,
        double freqMs,
        Func<int, int, int, string?>? statusMsgFn,
        Action<ClickProgressInfo> onProgress,
        out string? abortReason,
        bool isCleanupPass = false)
    {
        abortReason = null;
        var workPts = new List<Point2i>(points);
        int safeDblPx = Win32Native.GetDoubleClickSafeBoxPx();
        int safeDblMs = Win32Native.GetDoubleClickSafeIntervalMs();

        Point2i? lastPlacedCursor = null;
        Point2i? lastClickedPos = null;
        long lastClickTick = 0;
        bool mouseHijacked = false;

        bool CheckAbortWithHijack(Point2i? expected)
        {
            if (shouldAbort()) return true;
            if (config.MouseHijackStop && expected is Point2i exp &&
                IsMouseHijacked(exp, Win32Native.GetCursorPosPoint(), config.MouseHijackThresholdPx))
            {
                mouseHijacked = true;
                return true;
            }
            return false;
        }

        double maxSafeJitter = Math.Min(Math.Max(0.0, pitch * 0.20), Math.Max(0.0, dotSize * 0.35));
        float liveTol = ComputeLiveVerifyTolerance(tolerance, config.LiveVerifyTolerance, isCleanupPass);
        float strictRingTol = tolerance <= 0f ? 0.5f : tolerance;
        var (canLiveRingCheck, ringOff) = ComputeLiveRingConfig(pitch, dotSize, dotMode);
        int patchRadius = canLiveRingCheck ? Math.Max(1, ringOff) : 1;
        int patchSize = patchRadius * 2 + 1;
        int consecutiveMisses = 0;

        for (int i = 0; i < workPts.Count; i++)
        {
            if (CheckAbortWithHijack(lastPlacedCursor))
            {
                abortReason = mouseHijacked
                    ? "Đã tự dừng vì bạn giật chuột ra ngoài (Mouse Failsafe)."
                    : "Đã dừng khẩn cấp (ESC / F8).";
                return false;
            }

            // chong double-click gay zoom ban do khi click hai o sat nhau (< ~14px) trong < 560ms
            if (lastClickedPos is Point2i prevClick && IsDoubleClickRisk(prevClick, workPts[i], safeDblPx))
            {
                double sinceLastClickMs = (Stopwatch.GetTimestamp() - lastClickTick) / freqMs;
                if (sinceLastClickMs < safeDblMs)
                {
                    int swapIdx = FindSafeLookaheadIndex(workPts, i, prevClick, safeDblPx);
                    if (swapIdx > i)
                    {
                        (workPts[i], workPts[swapIdx]) = (workPts[swapIdx], workPts[i]);
                    }
                    else
                    {
                        double remainWait = safeDblMs - sinceLastClickMs;
                        if (remainWait > 0.0 && !Win32Native.PreciseWait(remainWait, () => CheckAbortWithHijack(lastPlacedCursor)))
                        {
                            abortReason = mouseHijacked
                                ? "Đã tự dừng vì bạn giật chuột ra ngoài (Mouse Failsafe)."
                                : "Đã dừng khẩn cấp (ESC / F8).";
                            return false;
                        }
                    }
                }
            }

            Point2i target = workPts[i];

            if (config.LiveVerify)
            {
                var (patchBmp, patchBgra, patchStride) = ScreenCapture.CaptureRegion(
                    new GridRegion(target.X - patchRadius, target.Y - patchRadius, patchSize, patchSize));
                float dE;
                bool alreadyPainted;
                using (patchBmp)
                {
                    (dE, alreadyPainted) = EvaluateLivePatch(
                        patchBgra, patchSize, patchStride,
                        ringOff, canLiveRingCheck, targets, strictRingTol, excludes);
                }

                if (alreadyPainted)
                {
                    skippedLive++;
                    totalClickedOrSkipped++;
                    consecutiveMisses = 0;
                    ReportBatchIfDue(ref lastUiTick, freqMs, totalClickedOrSkipped, totalPlanned, skippedLive, statusMsgFn, onProgress);
                    continue;
                }

                if (dE > liveTol)
                {
                    consecutiveMisses++;
                    skippedLive++;
                    totalClickedOrSkipped++;
                    ReportBatchIfDue(ref lastUiTick, freqMs, totalClickedOrSkipped, totalPlanned, skippedLive, statusMsgFn, onProgress);
                    if (consecutiveMisses >= 6)
                    {
                        abortReason = "Phát hiện map bị lệch / đổi màu (6 ô liên tiếp sai màu) -> Tự dừng an toàn!";
                        return false;
                    }
                    continue;
                }
                else
                {
                    consecutiveMisses = 0;
                }
            }

            bool clickOk;
            var (baseSettle, effHold, postReleaseMs) = ComputeAntiDragTimings(
                config.DelayMs, config.HoldMs, config.PreClickSettleMs, config.LowSpecSafeMode);
            int maxHoldCap = (config.LowSpecSafeMode || config.DelayMs <= 35) ? 16 : 120;
            // click dau tien cua moi mau doi cho hover canvas on dinh hon sau khi nhay tu menu paint len
            int effSettle = i == 0 ? Math.Max(26, baseSettle) : baseSettle;
            if (config.HumanMode)
            {
                clickOk = SmoothBezierClick(
                    target.X, target.Y, profile, rhythm.GlideMs,
                    effHold, effSettle,
                    maxSafeJitter, rng, shouldAbort,
                    config.MouseHijackStop, config.MouseHijackThresholdPx,
                    out bool bezierHijacked, out Point2i placedPos,
                    postReleaseMs, maxHoldCap);
                lastPlacedCursor = placedPos;
                if (!clickOk)
                {
                    abortReason = bezierHijacked
                        ? "Đã tự dừng vì bạn giật chuột ra ngoài (Mouse Failsafe)."
                        : "Đã dừng khẩn cấp (ESC / F8).";
                    return false;
                }

                lastClickedPos = placedPos;
                lastClickTick = Stopwatch.GetTimestamp();

                double distToNext = 0.0;
                if (i + 1 < workPts.Count)
                {
                    Point2i nxt = workPts[i + 1];
                    double dxn = nxt.X - target.X;
                    double dyn = nxt.Y - target.Y;
                    distToNext = Math.Sqrt(dxn * dxn + dyn * dyn);
                }

                double rawWait = rhythm.NextWaitMs(config.DelayMs, distToNext, pitch, rng, out _);
                double waitMs = Math.Max(config.LowSpecSafeMode ? 10.0 : 4.0, rawWait - postReleaseMs);
                if (!Win32Native.PreciseWait(waitMs, () => CheckAbortWithHijack(lastPlacedCursor)))
                {
                    abortReason = mouseHijacked
                        ? "Đã tự dừng vì bạn giật chuột ra ngoài (Mouse Failsafe)."
                        : "Đã dừng khẩn cấp (ESC / F8).";
                    return false;
                }
            }
            else
            {
                int cx = target.X;
                int cy = target.Y;
                int hold = effHold;
                int settle = effSettle;
                double rawDelay = config.DelayMs;

                if (config.RandomizeClassic)
                {
                    if (maxSafeJitter >= 1.0)
                    {
                        int j = Math.Min(1, (int)Math.Floor(maxSafeJitter));
                        cx += rng.Next(-j, j + 1);
                        cy += rng.Next(-j, j + 1);
                    }
                    int classicCap = (config.LowSpecSafeMode || config.DelayMs <= 35) ? 16 : 180;
                    hold = Math.Clamp((int)Math.Round(NextGaussian(rng, effHold, Math.Max(2.0, effHold * 0.22))), 8, classicCap);
                    settle = Math.Max(config.LowSpecSafeMode ? 12 : 6, effSettle + rng.Next(-2, 3));
                    rawDelay = Math.Clamp(NextGaussian(rng, config.DelayMs, Math.Max(4.0, config.DelayMs * 0.25)), 4.0, 5000.0);
                }

                clickOk = Win32Native.MoveAndClick(cx, cy, settle, hold, shouldAbort, postReleaseMs);
                lastPlacedCursor = new Point2i(cx, cy);
                if (!clickOk)
                {
                    abortReason = "Đã dừng khẩn cấp (ESC / F8).";
                    return false;
                }

                lastClickedPos = lastPlacedCursor;
                lastClickTick = Stopwatch.GetTimestamp();

                double delay = Math.Max(config.LowSpecSafeMode ? 10.0 : 4.0, rawDelay - postReleaseMs);
                if (!Win32Native.PreciseWait(delay, () => CheckAbortWithHijack(lastPlacedCursor)))
                {
                    abortReason = mouseHijacked
                        ? "Đã tự dừng vì bạn giật chuột ra ngoài (Mouse Failsafe)."
                        : "Đã dừng khẩn cấp (ESC / F8).";
                    return false;
                }
            }

            totalClickedOrSkipped++;
            ReportBatchIfDue(ref lastUiTick, freqMs, totalClickedOrSkipped, totalPlanned, skippedLive, statusMsgFn, onProgress);
        }

        return true;
    }

    private static void ReportBatchIfDue(
        ref long lastUiTick, double freqMs, int done, int total, int skippedLive,
        Func<int, int, int, string?>? statusMsgFn,
        Action<ClickProgressInfo> onProgress)
    {
        long now = Stopwatch.GetTimestamp();
        if ((now - lastUiTick) / freqMs >= 50.0 || done >= total)
        {
            lastUiTick = now;
            double prog = total > 0 ? Math.Min(1.0, done / (double)total) : 0.99;
            string? msg = statusMsgFn?.Invoke(done, total, skippedLive);
            onProgress(new ClickProgressInfo(done, total, skippedLive, prog, msg));
        }
    }

    private static void ReportIfDue(
        ref long lastUiTick, double freqMs, int done, int total, int skippedLive, int pass,
        Action<ClickProgressInfo> onProgress)
    {
        long now = Stopwatch.GetTimestamp();
        if ((now - lastUiTick) / freqMs >= 50.0 || done >= total)
        {
            lastUiTick = now;
            double prog = total > 0 ? done / (double)total : 1.0;
            string? msg = pass > 0
                ? $"Quét bù lượt {pass + 1}: {done}/{total} (Bỏ qua live: {skippedLive}) — ESC / F8 để dừng"
                : null;
            onProgress(new ClickProgressInfo(done, total, skippedLive, prog, msg));
        }
    }

    private static readonly (int dx, int dy)[] RingDirs8 =
    [
        (-1, 0), (1, 0), (0, -1), (0, 1),
        (-1, -1), (1, -1), (-1, 1), (1, 1)
    ];

    internal static (bool CanCheckRing, int RingOff) ComputeLiveRingConfig(float pitch, float dotSize, bool dotMode)
    {
        if (!dotMode) return (false, 2);
        int minSafeRingOff = dotSize >= 3f
            ? (int)Math.Ceiling(dotSize * 0.5) + 1
            : Math.Max(2, (int)Math.Floor(dotSize * 0.5) + 1);
        int maxSafeCellOff = (int)Math.Floor((pitch - 1f) * 0.45f);
        return (maxSafeCellOff >= minSafeRingOff, minSafeRingOff);
    }

    // tinh nguong live verify chat che theo tolerance quet de khong de chom nham len mau hang xom
    internal static float ComputeLiveVerifyTolerance(float scanTolerance, float configuredLiveTol, bool isCleanupPass)
    {
        if (scanTolerance <= 2f)
        {
            return isCleanupPass ? Math.Max(2.6f, scanTolerance + 1.4f) : Math.Max(1.5f, scanTolerance + 0.9f);
        }

        float ceiling = Math.Clamp(configuredLiveTol, 7.5f, 13.5f);
        return Math.Clamp(scanTolerance + (isCleanupPass ? 4.5f : 3.5f), 7.5f, ceiling);
    }

    // kiem tra dong thoi tam cham 3x3 va vong 8 diem ngoai cham tren cung 1 buffer patch
    internal static (float CenterMinDe, bool AlreadyPainted) EvaluateLivePatch(
        byte[] bgra, int size, int stride, int ringOff, bool checkRing,
        IReadOnlyList<RgbColor> targets, float ringTol,
        IReadOnlyList<RgbColor>? excludes = null)
    {
        if (targets.Count == 0 || size <= 0)
        {
            return (float.MaxValue, false);
        }

        bool hasExcludes = excludes is { Count: > 0 };
        int c = size / 2;
        int minXy = Math.Max(0, c - 1);
        int maxXy = Math.Min(size - 1, c + 1);
        float centerMinDe = float.MaxValue;

        for (int y = minXy; y <= maxXy; y++)
        {
            int rowBase = y * stride;
            for (int x = minXy; x <= maxXy; x++)
            {
                int px = rowBase + x * 4;
                var rgb = new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]);
                float dT = ColorMath.MinDeltaE(rgb, targets);
                if (hasExcludes)
                {
                    float dE = ColorMath.MinDeltaE(rgb, excludes!);
                    if (dE <= dT * 1.15f)
                    {
                        dT = 999f;
                    }
                }
                if (dT < centerMinDe) centerMinDe = dT;
            }
        }

        if (!checkRing || ringOff < 2 || c - ringOff < 0 || c + ringOff >= size)
        {
            return (centerMinDe, false);
        }

        int matched = 0;
        foreach (var (dx, dy) in RingDirs8)
        {
            int rx = c + dx * ringOff;
            int ry = c + dy * ringOff;
            int px = ry * stride + rx * 4;
            var rgb = new RgbColor(bgra[px + 2], bgra[px + 1], bgra[px]);
            float dT = ColorMath.MinDeltaE(rgb, targets);
            if (dT <= ringTol)
            {
                if (hasExcludes)
                {
                    float dE = ColorMath.MinDeltaE(rgb, excludes!);
                    if (dE <= dT * 1.15f) continue;
                }
                matched++;
            }
        }

        return (centerMinDe, matched >= 7);
    }

    // tinh thoi gian di chuot theo khoang cach (luat fitts) kem bien thien tu nhien
    internal static double ComputeBezierTravelMs(double dist, double baseGlide, Random rng)
    {
        double raw = Math.Max(6.0, baseGlide) + Math.Min(70.0, Math.Pow(Math.Max(0.0, dist), 0.72) * 1.45);
        double factor = 0.82 + rng.NextDouble() * 0.36;
        return Math.Clamp(raw * factor, 8.0, 120.0);
    }

    // tao thoi gian giu chuot ngau nhien quanh muc baseHoldMs
    internal static int SampleHumanHoldMs(int baseHoldMs, Random rng)
    {
        double std = Math.Max(3.5, baseHoldMs * 0.25);
        return (int)Math.Clamp(Math.Round(NextGaussian(rng, baseHoldMs, std)), 12, 140);
    }

    // tao khoang nghi giua cac click va thi thoang chen micro-pause giong nguoi that
    internal static double SampleHumanWaitMs(int baseDelayMs, int clicksSincePause, Random rng, out bool didMicroPause)
    {
        double std = Math.Max(8.0, baseDelayMs * 0.28);
        double wait = Math.Clamp(
            NextGaussian(rng, baseDelayMs, std),
            Math.Max(8.0, baseDelayMs * 0.45),
            baseDelayMs * 2.4 + 40.0);

        if ((clicksSincePause >= 26 && rng.NextDouble() < 0.08) || rng.NextDouble() < 0.035)
        {
            wait += 110.0 + rng.NextDouble() * 190.0;
            didMicroPause = true;
        }
        else
        {
            didMicroPause = false;
        }

        return wait;
    }

    // bo dieu khien nhip tay human theo cum toc do, warm-up dau luot va nghi khi nhay dong
    internal sealed class HumanRhythmController
    {
        private static readonly double[] WarmUpPrefix = [1.40, 1.22, 1.08];

        private readonly double[] _tempoTable;
        private readonly int _burstMin;
        private readonly int _burstMax;
        private readonly double _jumpMinMs;
        private readonly double _jumpMaxMs;
        private readonly int _pauseMinClicks;
        private readonly int _pauseMaxClicks;
        private readonly double _pauseMinMs;
        private readonly double _pauseMaxMs;

        private int _totalClicks;
        private int _clicksSincePause;
        private int _nextPauseAt;
        private int _burstRemaining;
        private int _lastTempoIdx = -1;
        private double _currentTempo = 1.0;
        private double _targetTempo = 1.0;

        public double GlideMs { get; }

        public HumanRhythmController(HumanPresetTier tier, Random rng)
        {
            switch (tier)
            {
                case HumanPresetTier.Relaxed:
                    _tempoTable = [0.85, 1.04, 1.24, 0.92, 1.34, 1.00, 1.18];
                    _burstMin = 7;
                    _burstMax = 15;
                    _jumpMinMs = 100.0;
                    _jumpMaxMs = 230.0;
                    _pauseMinClicks = 14;
                    _pauseMaxClicks = 24;
                    _pauseMinMs = 220.0;
                    _pauseMaxMs = 480.0;
                    GlideMs = 22.0;
                    break;
                case HumanPresetTier.Natural:
                    _tempoTable = [0.84, 0.98, 1.15, 0.90, 1.26, 1.02, 1.12];
                    _burstMin = 8;
                    _burstMax = 17;
                    _jumpMinMs = 75.0;
                    _jumpMaxMs = 175.0;
                    _pauseMinClicks = 18;
                    _pauseMaxClicks = 28;
                    _pauseMinMs = 160.0;
                    _pauseMaxMs = 360.0;
                    GlideMs = 18.0;
                    break;
                case HumanPresetTier.FastHand:
                    _tempoTable = [0.85, 0.95, 1.08, 0.90, 1.16, 1.00];
                    _burstMin = 12;
                    _burstMax = 24;
                    _jumpMinMs = 30.0;
                    _jumpMaxMs = 85.0;
                    _pauseMinClicks = 28;
                    _pauseMaxClicks = 44;
                    _pauseMinMs = 75.0;
                    _pauseMaxMs = 170.0;
                    GlideMs = 10.0;
                    break;
                default: // balanced
                    _tempoTable = [0.82, 0.94, 1.05, 1.18, 0.88, 1.00, 1.24, 0.92];
                    _burstMin = 9;
                    _burstMax = 19;
                    _jumpMinMs = 55.0;
                    _jumpMaxMs = 135.0;
                    _pauseMinClicks = 22;
                    _pauseMaxClicks = 34;
                    _pauseMinMs = 120.0;
                    _pauseMaxMs = 270.0;
                    GlideMs = 14.0;
                    break;
            }

            _nextPauseAt = rng.Next(_pauseMinClicks, _pauseMaxClicks + 1);
            PickNextBurst(rng);
            _currentTempo = _targetTempo;
        }

        private void PickNextBurst(Random rng)
        {
            int idx = rng.Next(_tempoTable.Length);
            if (_tempoTable.Length > 1 && idx == _lastTempoIdx)
            {
                idx = (idx + 1 + rng.Next(_tempoTable.Length - 1)) % _tempoTable.Length;
            }
            _lastTempoIdx = idx;
            _targetTempo = _tempoTable[idx];
            _burstRemaining = rng.Next(_burstMin, _burstMax + 1);
        }

        public double NextWaitMs(int baseDelayMs, double distToNext, float pitch, Random rng, out bool didPause)
        {
            if (_burstRemaining <= 0)
            {
                PickNextBurst(rng);
            }
            _burstRemaining--;
            _currentTempo = _currentTempo * 0.55 + _targetTempo * 0.45;

            double warmUpMult = _totalClicks < WarmUpPrefix.Length ? WarmUpPrefix[_totalClicks] : 1.0;
            double effectiveMean = Math.Max(8.0, baseDelayMs) * _currentTempo * warmUpMult;
            double std = Math.Max(6.0, effectiveMean * 0.22);
            double wait = Math.Clamp(
                NextGaussian(rng, effectiveMean, std),
                Math.Max(6.0, effectiveMean * 0.48),
                effectiveMean * 2.2 + 40.0);

            double jumpThresh = Math.Max(20.0, pitch * 2.4);
            if (distToNext > jumpThresh)
            {
                double tScale = Math.Min(1.0, distToNext / 240.0);
                double jumpMean = _jumpMinMs + (_jumpMaxMs - _jumpMinMs) * tScale;
                double jumpStd = (_jumpMaxMs - _jumpMinMs) * 0.20;
                wait += Math.Clamp(NextGaussian(rng, jumpMean, Math.Max(4.0, jumpStd)), _jumpMinMs * 0.65, _jumpMaxMs * 1.25);
            }

            _totalClicks++;
            _clicksSincePause++;
            if (_clicksSincePause >= _nextPauseAt)
            {
                double p = _pauseMinMs + rng.NextDouble() * (_pauseMaxMs - _pauseMinMs);
                if (_totalClicks >= 45 && rng.NextDouble() < 0.15)
                {
                    p *= 1.45;
                }
                wait += p;
                _clicksSincePause = 0;
                _nextPauseAt = rng.Next(_pauseMinClicks, _pauseMaxClicks + 1);
                didPause = true;
            }
            else
            {
                didPause = false;
            }

            return wait;
        }
    }

    // kiem tra nguoi dung co giat chuot ra xa vi tri engine vua dat hay khong
    internal static bool IsMouseHijacked(Point2i expected, Point2i actual, int thresholdPx)
    {
        if (thresholdPx <= 0) return false;
        long dx = actual.X - expected.X;
        long dy = actual.Y - expected.Y;
        long thresh = thresholdPx;
        return dx * dx + dy * dy > thresh * thresh;
    }

    // tinh thoi gian settle + giu chuot + dung yen sau nha chuot de tranh map pan nham tren laptop yeu
    internal static (int SettleMs, int HoldMs, int PostReleaseMs) ComputeAntiDragTimings(
        int delayMs, int holdMs, int preSettleMs, bool lowSpecSafeMode)
    {
        if (lowSpecSafeMode)
        {
            return (
                Math.Max(14, preSettleMs),
                Math.Clamp(holdMs, 8, 16),
                28);
        }

        bool fastSpeed = delayMs <= 35;
        return (
            Math.Max(8, preSettleMs),
            fastSpeed ? Math.Clamp(holdMs, 8, 16) : Math.Clamp(holdMs, 10, 120),
            fastSpeed ? 18 : 14);
    }

    private static bool SmoothBezierClick(
        int targetX, int targetY, RhythmProfile profile, double baseGlideMs,
        int baseHoldMs, int preSettleMs, double maxSafeJitter,
        Random rng, Func<bool> shouldAbort,
        bool checkMouseHijack, int hijackThresholdPx,
        out bool wasHijacked, out Point2i placedPos,
        int postReleaseMs = 14, int maxHoldCapMs = 120)
    {
        wasHijacked = false;
        Point2i start = Win32Native.GetCursorPosPoint();
        double jRad = Math.Clamp(profile.JitterPx, 0.0, maxSafeJitter);
        double ox = jRad > 0.05 ? Math.Clamp(NextGaussian(rng, 0, jRad * 0.45), -jRad, jRad) : 0.0;
        double oy = jRad > 0.05 ? Math.Clamp(NextGaussian(rng, 0, jRad * 0.45), -jRad, jRad) : 0.0;

        int ex = (int)Math.Round(targetX + ox);
        int ey = (int)Math.Round(targetY + oy);
        placedPos = new Point2i(ex, ey);

        double dx = ex - start.X;
        double dy = ey - start.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);

        if (dist >= 4.0)
        {
            double travelMs = ComputeBezierTravelMs(dist, baseGlideMs, rng);
            double tMid = 0.35 + rng.NextDouble() * 0.30;
            double mx = start.X + dx * tMid;
            double my = start.Y + dy * tMid;
            double arc = (rng.NextDouble() * 0.28 - 0.14) * Math.Min(dist, 90.0);
            double nx = -dy / dist;
            double ny = dx / dist;
            double cx = mx + nx * arc;
            double cy = my + ny * arc;

            int steps = Math.Clamp((int)Math.Round(travelMs / 2.5), 4, 20);
            double stepSleep = travelMs / steps;
            bool hijackedLocal = false;

            for (int s = 1; s <= steps; s++)
            {
                if (shouldAbort()) return false;
                double tLin = s / (double)steps;
                double u = tLin * tLin * (3.0 - 2.0 * tLin);
                double oneU = 1.0 - u;
                int px = (int)Math.Round(oneU * oneU * start.X + 2.0 * oneU * u * cx + u * u * ex);
                int py = (int)Math.Round(oneU * oneU * start.Y + 2.0 * oneU * u * cy + u * u * ey);
                Win32Native.SendMouseMoveAbsolute(px, py);

                var stepExpected = new Point2i(px, py);
                if (!Win32Native.PreciseWait(stepSleep, () =>
                    {
                        if (shouldAbort()) return true;
                        if (checkMouseHijack && IsMouseHijacked(stepExpected, Win32Native.GetCursorPosPoint(), hijackThresholdPx))
                        {
                            hijackedLocal = true;
                            return true;
                        }
                        return false;
                    }))
                {
                    wasHijacked = hijackedLocal;
                    return false;
                }
            }
        }

        int settle = Math.Max(8, preSettleMs + rng.Next(-2, 3));
        int holdMs = Math.Clamp(SampleHumanHoldMs(baseHoldMs, rng), 8, Math.Max(10, maxHoldCapMs));
        return Win32Native.MoveAndClick(ex, ey, settle, holdMs, shouldAbort, postReleaseMs);
    }

    private static double NextGaussian(Random rng, double mean, double stdDev)
    {
        double u1 = Math.Max(1e-9, 1.0 - rng.NextDouble());
        double u2 = 1.0 - rng.NextDouble();
        double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
        return mean + z * stdDev;
    }
}
