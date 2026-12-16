using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace WplacePainter.Core;

// lop goi win32 api truc tiep cho chuot, ban phim, man hinh va timer
public static class Win32Native
{
    public const int SM_CXDOUBLECLK = 36;
    public const int SM_CYDOUBLECLK = 37;
    public const int SM_XVIRTUALSCREEN = 76;
    public const int SM_YVIRTUALSCREEN = 77;
    public const int SM_CXVIRTUALSCREEN = 78;
    public const int SM_CYVIRTUALSCREEN = 79;

    public const uint INPUT_MOUSE = 0;
    public const uint MOUSEEVENTF_MOVE = 0x0001;
    public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    public const uint MOUSEEVENTF_LEFTUP = 0x0004;
    public const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;
    public const uint MOUSEEVENTF_ABSOLUTE = 0x8000;

    public const int VK_LBUTTON = 0x01;
    public const int VK_ESCAPE = 0x1B;
    public const int VK_F2 = 0x71;
    public const int VK_F6 = 0x75;
    public const int VK_F7 = 0x76;
    public const int VK_F8 = 0x77;

    public const int WM_HOTKEY = 0x0312;
    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_SHOWWINDOW = 0x0040;
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_LAYERED = 0x00080000;
    public const int WS_EX_NOACTIVATE = 0x08000000;
    public const int WS_EX_TOPMOST = 0x00000008;

    public const int SRCCOPY = 0x00CC0020;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct INPUT_UNION
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public INPUT_UNION U;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    public static extern uint GetDoubleClickTime();

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("winmm.dll")]
    public static extern uint timeBeginPeriod(uint uPeriod);

    [DllImport("winmm.dll")]
    public static extern uint timeEndPeriod(uint uPeriod);

    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool BitBlt(IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight,
        IntPtr hdcSrc, int nXSrc, int nYSrc, int dwRop);

    [DllImport("dwmapi.dll")]
    public static extern int DwmFlush();

    // cho dwm ket xuat xong khung hinh de khong con bong cua so cu khi chup man hinh
    public static void FlushDwmFrames(int count = 2)
    {
        for (int i = 0; i < count; i++)
        {
            try
            {
                DwmFlush();
            }
            catch
            {
                break;
            }
        }
    }

    // lay kich thuoc toan bo man hinh ao (ho tro nhieu man hinh)
    public static Rectangle GetVirtualScreenRect()
    {
        int x = GetSystemMetrics(SM_XVIRTUALSCREEN);
        int y = GetSystemMetrics(SM_YVIRTUALSCREEN);
        int w = GetSystemMetrics(SM_CXVIRTUALSCREEN);
        int h = GetSystemMetrics(SM_CYVIRTUALSCREEN);
        if (w <= 0 || h <= 0)
        {
            return new Rectangle(0, 0, 1920, 1080);
        }
        return new Rectangle(x, y, w, h);
    }

    public static Point2i GetCursorPosPoint()
    {
        GetCursorPos(out POINT pt);
        return new Point2i(pt.X, pt.Y);
    }

    public static bool IsKeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    // lay ban kinh an toan tranh kich hoat double-click zoom ban do tren trinh duyet
    public static int GetDoubleClickSafeBoxPx()
    {
        int cx = Math.Max(4, GetSystemMetrics(SM_CXDOUBLECLK));
        int cy = Math.Max(4, GetSystemMetrics(SM_CYDOUBLECLK));
        return Math.Max(14, Math.Max(cx, cy) * 2 + 4);
    }

    // lay thoi gian an toan vuot nguong double-click cua windows
    public static int GetDoubleClickSafeIntervalMs()
    {
        uint ms = GetDoubleClickTime();
        if (ms == 0) ms = 500;
        return Math.Clamp((int)ms + 60, 560, 1200);
    }

    // di chuyen chuot theo toa do vat ly chuan xac (khong bi sai so chia ty le 65535)
    public static void SendMouseMoveAbsolute(int x, int y)
    {
        SetCursorPos(x, y);

        INPUT[] inputs =
        [
            new INPUT
            {
                type = INPUT_MOUSE,
                U = new INPUT_UNION
                {
                    mi = new MOUSEINPUT
                    {
                        dx = 0,
                        dy = 0,
                        mouseData = 0,
                        dwFlags = MOUSEEVENTF_MOVE,
                        time = 0,
                        dwExtraInfo = UIntPtr.Zero
                    }
                }
            }
        ];
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendMouseDown()
    {
        INPUT[] inputs =
        [
            new INPUT
            {
                type = INPUT_MOUSE,
                U = new INPUT_UNION
                {
                    mi = new MOUSEINPUT
                    {
                        dwFlags = MOUSEEVENTF_LEFTDOWN
                    }
                }
            }
        ];
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    public static void SendMouseUp()
    {
        INPUT[] inputs =
        [
            new INPUT
            {
                type = INPUT_MOUSE,
                U = new INPUT_UNION
                {
                    mi = new MOUSEINPUT
                    {
                        dwFlags = MOUSEEVENTF_LEFTUP
                    }
                }
            }
        ];
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    // cho chinh xac theo miligiay co kiem tra dung khan cap
    public static bool PreciseWait(double ms, Func<bool> shouldAbort)
    {
        if (ms <= 0) return !shouldAbort();

        long start = Stopwatch.GetTimestamp();
        double freqMs = Stopwatch.Frequency / 1000.0;
        long targetTicks = start + (long)(ms * freqMs);

        while (true)
        {
            if (shouldAbort()) return false;
            long now = Stopwatch.GetTimestamp();
            double remainingMs = (targetTicks - now) / freqMs;
            if (remainingMs <= 0) return true;

            if (remainingMs > 3.0)
            {
                Thread.Sleep(2);
            }
            else
            {
                Thread.SpinWait(64);
            }
        }
    }

    // di chuyen, cho on dinh frame trinh duyet roi nhan giu + giu yen sau khi nha chuot de tranh keo lech map
    public static bool MoveAndClick(int x, int y, int settleMs, int holdMs, Func<bool> shouldAbort, int postReleaseMs = 14)
    {
        SendMouseMoveAbsolute(x, y);
        if (!PreciseWait(Math.Max(6, settleMs), shouldAbort)) return false;

        SendMouseDown();
        bool ok = PreciseWait(Math.Clamp(holdMs, 8, 120), shouldAbort);
        // luon nha chuot du bi dung giua chung de tranh ket phim
        SendMouseUp();
        if (!ok) return false;

        // giu con tro dung yen cho trinh duyet xu ly xong pointerup truoc khi di tiep
        if (!PreciseWait(Math.Max(12, postReleaseMs), shouldAbort)) return false;

        if (IsKeyDown(VK_LBUTTON))
        {
            SendMouseUp();
            for (int k = 0; k < 10 && IsKeyDown(VK_LBUTTON); k++)
            {
                if (!PreciseWait(2, shouldAbort)) return false;
            }
        }
        return true;
    }
}
