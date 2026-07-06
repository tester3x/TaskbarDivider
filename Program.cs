// TaskbarDivider
// The pinned icon is the product. The taskbar's running indicator and
// Alt-Tab both track *windows*, so the default launch path creates no
// window and exits immediately: the pinned icon stays a plain divider
// with no dot, no Alt-Tab entry, and no background process.
//
// `--pin` is a one-time setup helper: it holds an invisible top-level
// window alive so a real taskbar button appears, letting you right-click
// it -> Pin to taskbar -> Close window. This sidesteps Windows 11's flaky
// "pin an .exe from the context menu" path. The helper window is fully
// transparent (layered, alpha 0), click-through (WS_EX_TRANSPARENT),
// never takes focus (WS_EX_NOACTIVATE), parked off-screen, and forced
// onto the taskbar (WS_EX_APPWINDOW). Its message loop blocks in
// GetMessage, so idle CPU is zero.

using System.Runtime.InteropServices;

internal static class Program
{
    private const string WindowClassName = "TaskbarDividerWindow";
    private const string WindowTitle = "Taskbar Divider — right-click → Pin to taskbar, then Close window";

    private const uint WS_POPUP = 0x80000000;
    private const uint WS_EX_LAYERED = 0x00080000;
    private const uint WS_EX_TRANSPARENT = 0x00000020;
    private const uint WS_EX_NOACTIVATE = 0x08000000;
    private const uint WS_EX_APPWINDOW = 0x00040000;
    private const uint LWA_ALPHA = 0x00000002;
    private const int SW_SHOWNOACTIVATE = 4;
    private const uint WM_DESTROY = 0x0002;
    private const uint WM_SETICON = 0x0080;

    // Keep the delegate alive for the process lifetime so the GC never
    // collects the thunk the window class points at.
    private static readonly WndProcDelegate s_wndProc = WndProc;

    private static void Main(string[] args)
    {
        // Default path: clicking the pinned divider (or double-clicking the
        // exe) lands here. Exit before any window exists so the taskbar
        // never shows a running indicator.
        if (args.Length == 0 || !string.Equals(args[0], "--pin", StringComparison.OrdinalIgnoreCase))
            return;

        RunPinHelper();
    }

    private static void RunPinHelper()
    {
        // One helper = one taskbar button; a second `--pin` launch just exits.
        using var mutex = new Mutex(initiallyOwned: true, @"Local\TaskbarDivider.SingleInstance", out bool isFirstInstance);
        if (!isFirstInstance)
            return;

        IntPtr hInstance = GetModuleHandle(null);
        IntPtr hIcon = LoadDividerIcon(hInstance);

        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProc),
            hInstance = hInstance,
            hIcon = hIcon,
            hIconSm = hIcon,
            lpszClassName = WindowClassName,
        };
        if (RegisterClassEx(ref wc) == 0)
            return;

        IntPtr hwnd = CreateWindowEx(
            WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_APPWINDOW,
            WindowClassName,
            WindowTitle,
            WS_POPUP,
            -32000, -32000, 1, 1,
            IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);
        if (hwnd == IntPtr.Zero)
            return;

        // Alpha 0: the window must be "shown" to get a taskbar button, but
        // never paints a single pixel.
        SetLayeredWindowAttributes(hwnd, 0, 0, LWA_ALPHA);
        ShowWindow(hwnd, SW_SHOWNOACTIVATE);

        if (hIcon != IntPtr.Zero)
        {
            SendMessage(hwnd, WM_SETICON, (IntPtr)1 /* ICON_BIG */, hIcon);
            SendMessage(hwnd, WM_SETICON, (IntPtr)0 /* ICON_SMALL */, hIcon);
        }

        while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
    }

    private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_DESTROY)
        {
            PostQuitMessage(0);
            return IntPtr.Zero;
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private static IntPtr LoadDividerIcon(IntPtr hInstance)
    {
        // The exe's own icon (ApplicationIcon in the .csproj); index 0 is
        // the first icon resource.
        string? exePath = Environment.ProcessPath;
        if (exePath is not null)
        {
            IntPtr hIcon = ExtractIcon(hInstance, exePath, 0);
            if (hIcon != IntPtr.Zero && hIcon != (IntPtr)1)
                return hIcon;
        }
        return IntPtr.Zero;
    }

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszMenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    // Entry points are pinned to the W exports with ExactSpelling: without
    // it the runtime can bind the ANSI variants, which read our UTF-16
    // strings up to the first null byte — the class name and title come out
    // as "T".
    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll", EntryPoint = "RegisterClassExW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll", EntryPoint = "SendMessageW", ExactSpelling = true)]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "GetMessageW", ExactSpelling = true)]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll", EntryPoint = "DispatchMessageW", ExactSpelling = true)]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll", EntryPoint = "DefWindowProcW", ExactSpelling = true)]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int nExitCode);

    [DllImport("shell32.dll", EntryPoint = "ExtractIconW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr ExtractIcon(IntPtr hInst, string lpszExeFileName, int nIconIndex);
}
