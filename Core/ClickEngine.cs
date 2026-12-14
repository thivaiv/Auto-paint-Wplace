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

            Point2i? lastPlacedCursor = null;
            bool mouseHijacked = false;

            bool ShouldAbort() =>
                ct.IsCancellationRequested ||
                Win32Native.IsKeyDown(Win32Native.VK_ESCAPE) ||
                Win32Native.IsKeyDown(Win32Native.VK_F8);

            bool CheckAbortWithHijack(Point2i? expected)
            {
                if (ShouldAbort()) return true;
                if (config.MouseHijackStop && expected is Point2i exp &&
                    IsMouseHijacked(exp, Win32Native.GetCursorPosPoint(), config.MouseHijackThresholdPx))
                {
                    mouseHijacked = true;
                    return true;
                }
                return false;
            }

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

                        IReadOnlyList<RgbColor> targets = currentScan.TargetColors.Count > 0
                            ? currentScan.TargetColors
                            : [currentScan.TargetColor];
                        IReadOnlyList<RgbColor> excludes = currentScan.ExcludeColors;
                        double maxSafeJitter = Math.Min(Math.Max(0.0, currentScan.Pitch * 0.20), Math.Max(0.0, currentScan.DotSize * 0.35));
                        float liveTol = currentScan.Tolerance <= 2f
                            ? Math.Max(1.5f, currentScan.Tolerance + 1f)
                            : Math.Max(currentScan.Tolerance + 8f, config.LiveVerifyTolerance);
                        float strictRingTol = currentScan.Tolerance <= 0f ? 0.5f : currentScan.Tolerance;
                        var (canLiveRingCheck, ringOff) = ComputeLiveRingConfig(currentScan.Pitch, currentScan.DotSize, currentScan.DotMode);
                        int patchRadius = canLiveRingCheck ? Math.Max(1, ringOff) : 1;
                        int patchSize = patchRadius * 2 + 1;
                        int consecutiveMisses = 0;
                        var rhythm = new HumanRhythmController(config.HumanTier, rng);
                        lastPlacedCursor = null;

                        for (int i = 0; i < passTotal; i++)
                        {
                            if (CheckAbortWithHijack(lastPlacedCursor))
                            {
                                aborted = true;
                                reason = mouseHijacked
                                    ? "Đã tự dừng vì bạn giật chuột ra ngoài (Mouse Failsafe)."
                                    : "Đã dừng khẩn cấp (ESC / F8).";
                                break;
                            }

                            Point2i target = points[i];

                            // kiem tra live truoc khi click bang 1 lan chup patch duy nhat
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
                                    ReportIfDue(ref lastUiTick, freqMs, totalClickedOrSkipped, totalPlanned, skippedLive, pass, onProgress);
                                    continue;
                                }

                                if (dE > liveTol)
                                {
                                    consecutiveMisses++;
                                    skippedLive++;
                                    totalClickedOrSkipped++;
                                    ReportIfDue(ref lastUiTick, freqMs, totalClickedOrSkipped, totalPlanned, skippedLive, pass, onProgress);
                                    if (consecutiveMisses >= 12)
                                    {
                                        aborted = true;
                                        reason = "Phát hiện map bị lệch / đổi tab (12 ô liên tiếp sai màu) -> Tự dừng an toàn!";
                                        break;
                                    }
                                    continue;
                                }
                                else
                                {
                                    consecutiveMisses = 0;
                                }
                            }

                            bool clickOk;
                            if (config.HumanMode)
                            {
                                clickOk = SmoothBezierClick(
                                    target.X, target.Y, profile, rhythm.GlideMs,
                                    config.HoldMs, config.PreClickSettleMs,
                                    maxSafeJitter, rng, ShouldAbort,
                                    config.MouseHijackStop, config.MouseHijackThresholdPx,
                                    out bool bezierHijacked, out Point2i placedPos);
                                lastPlacedCursor = placedPos;
                                if (!clickOk)
                                {
                                    aborted = true;
                                    reason = bezierHijacked
                                        ? "Đã tự dừng vì bạn giật chuột ra ngoài (Mouse Failsafe)."
                                        : "Đã dừng khẩn cấp (ESC / F8).";
                                    break;
                                }

                                double distToNext = 0.0;
                                if (i + 1 < passTotal)
                                {
                                    Point2i nxt = points[i + 1];
                                    double dxn = nxt.X - target.X;
                                    double dyn = nxt.Y - target.Y;
                                    distToNext = Math.Sqrt(dxn * dxn + dyn * dyn);
                                }

                                double waitMs = rhythm.NextWaitMs(config.DelayMs, distToNext, currentScan.Pitch, rng, out _);
                                if (!Win32Native.PreciseWait(waitMs, () => CheckAbortWithHijack(lastPlacedCursor)))
                                {
                                    aborted = true;
                                    reason = mouseHijacked
                                        ? "Đã tự dừng vì bạn giật chuột ra ngoài (Mouse Failsafe)."
                                        : "Đã dừng khẩn cấp (ESC / F8).";
                                    break;
                                }
                            }
                            else
                            {
                                int cx = target.X;
                                int cy = target.Y;
                                int hold = config.HoldMs;
                                int settle = config.PreClickSettleMs;
                                double delay = config.DelayMs;

                                if (config.RandomizeClassic)
                                {
                                    if (maxSafeJitter >= 1.0)
                                    {
                                        int j = Math.Min(1, (int)Math.Floor(maxSafeJitter));
                                        cx += rng.Next(-j, j + 1);
                                        cy += rng.Next(-j, j + 1);
                                    }
                                    hold = Math.Clamp((int)Math.Round(NextGaussian(rng, config.HoldMs, Math.Max(2.0, config.HoldMs * 0.22))), 8, 180);
                                    settle = Math.Max(3, config.PreClickSettleMs + rng.Next(-2, 3));
                                    delay = Math.Clamp(NextGaussian(rng, config.DelayMs, Math.Max(4.0, config.DelayMs * 0.25)), 4.0, 5000.0);
                                }

                                clickOk = Win32Native.MoveAndClick(cx, cy, settle, hold, ShouldAbort);
                                lastPlacedCursor = new Point2i(cx, cy);
                                if (!clickOk)
                                {
                                    aborted = true;
                                    reason = "Đã dừng khẩn cấp (ESC / F8).";
                                    break;
                                }

                                if (!Win32Native.PreciseWait(delay, () => CheckAbortWithHijack(lastPlacedCursor)))
                                {
                                    aborted = true;
                                    reason = mouseHijacked
                                        ? "Đã tự dừng vì bạn giật chuột ra ngoài (Mouse Failsafe)."
                                        : "Đã dừng khẩn cấp (ESC / F8).";
                                    break;
                                }
                            }

                            totalClickedOrSkipped++;
                            ReportIfDue(ref lastUiTick, freqMs, totalClickedOrSkipped, totalPlanned, skippedLive, pass, onProgress);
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
                    if (dE <= dT * 1.08f)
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
                    if (dE <= dT * 1.08f) continue;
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

    private static bool SmoothBezierClick(
        int targetX, int targetY, RhythmProfile profile, double baseGlideMs,
        int baseHoldMs, int preSettleMs, double maxSafeJitter,
        Random rng, Func<bool> shouldAbort,
        bool checkMouseHijack, int hijackThresholdPx,
        out bool wasHijacked, out Point2i placedPos)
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

        int settle = Math.Max(3, preSettleMs + rng.Next(-2, 3));
        int holdMs = SampleHumanHoldMs(baseHoldMs, rng);
        return Win32Native.MoveAndClick(ex, ey, settle, holdMs, shouldAbort);
    }

    private static double NextGaussian(Random rng, double mean, double stdDev)
    {
        double u1 = Math.Max(1e-9, 1.0 - rng.NextDouble());
        double u2 = 1.0 - rng.NextDouble();
        double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
        return mean + z * stdDev;
    }
}
