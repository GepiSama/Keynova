#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Keynova.Managers
{
    /// <summary>
    /// 一条来自 Windows Raw Input 的按键事件。
    /// Timestamp 使用 Stopwatch/QPC tick，表示 Windows 处理这条 WM_INPUT 的时刻。
    /// </summary>
    public readonly struct WinKeyEvent
    {
        public readonly int VKey;
        public readonly int ScanCode;
        public readonly bool IsDown;
        public readonly bool IsExtended;
        public readonly bool IsInjected;
        public readonly uint Win32MessageTimeMs;
        public readonly long Timestamp;

        public WinKeyEvent(
            int vKey,
            int scanCode,
            bool isDown,
            bool isExtended,
            bool isInjected,
            uint win32MessageTimeMs,
            long timestamp)
        {
            VKey = vKey;
            ScanCode = scanCode;
            IsDown = isDown;
            IsExtended = isExtended;
            IsInjected = isInjected;
            Win32MessageTimeMs = win32MessageTimeMs;
            Timestamp = timestamp;
        }

        public long KeyId => ((long)VKey << 32) | (uint)ScanCode;
    }

    /// <summary>
    /// Windows 系统层键盘时间戳采集器（Raw Input 版本）。
    /// 独立的 message-only 窗口线程接收 WM_INPUT，并在处理消息时用 QPC 打戳。
    /// 该时间戳是 Windows 收到并处理 HID 键盘报告的时刻，不是键盘固件的扫描时刻。
    /// </summary>
    public static class WindowsKeyTimestamp
    {
        private const int WM_INPUT = 0x00FF;
        private const int WM_QUIT = 0x0012;

        private const uint RID_INPUT = 0x10000003;
        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const uint RIDEV_REMOVE = 0x00000001;
        private const int RIM_TYPEKEYBOARD = 1;

        private const ushort HID_USAGE_PAGE_GENERIC = 0x01;
        private const ushort HID_USAGE_GENERIC_KEYBOARD = 0x06;

        private const uint RI_KEY_BREAK = 0x01;
        private const uint RI_KEY_E0 = 0x02;
        private const uint RI_KEY_E1 = 0x04;

        private static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

        private delegate IntPtr WndProcDelegate(
            IntPtr hWnd,
            uint msg,
            IntPtr wParam,
            IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public WndProcDelegate lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint dwType;
            public uint dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWKEYBOARD
        {
            public ushort MakeCode;
            public ushort Flags;
            public ushort Reserved;
            public ushort VKey;
            public uint Message;
            public uint ExtraInformation;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public UIntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterClass(
            string lpClassName,
            IntPtr hInstance);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateWindowEx(
            uint dwExStyle,
            string lpClassName,
            string lpWindowName,
            uint dwStyle,
            int x,
            int y,
            int nWidth,
            int nHeight,
            IntPtr hWndParent,
            IntPtr hMenu,
            IntPtr hInstance,
            IntPtr lpParam);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProc(
            IntPtr hWnd,
            uint msg,
            IntPtr wParam,
            IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterRawInputDevices(
            RAWINPUTDEVICE[] pRawInputDevices,
            uint uiNumDevices,
            uint cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(
            IntPtr hRawInput,
            uint uiCommand,
            IntPtr pData,
            ref uint pcbSize,
            uint cbSizeHeader);

        [DllImport("user32.dll")]
        private static extern int GetMessage(
            out MSG lpMsg,
            IntPtr hWnd,
            uint wMsgFilterMin,
            uint wMsgFilterMax);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern bool PostThreadMessage(
            uint idThread,
            uint msg,
            IntPtr wParam,
            IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern uint GetMessageTime();

        private static readonly ConcurrentQueue<WinKeyEvent> s_events =
            new ConcurrentQueue<WinKeyEvent>();

        private static readonly ManualResetEventSlim s_ready =
            new ManualResetEventSlim(false);

        private static Thread s_thread;
        private static volatile bool s_running;
        private static uint s_threadId;
        private static IntPtr s_window;
        private static WndProcDelegate s_wndProc;
        private static string s_className;

        public static bool IsRunning => s_running;

        public static void Start()
        {
            if (s_running) return;

            s_ready.Reset();
            s_running = true;

            UnityEngine.Debug.Log(
                "[WindowsKeyTimestamp] Starting Raw Input thread...");

            s_thread = new Thread(RawInputThread)
            {
                IsBackground = true,
                Name = "WindowsKeyTimestamp",
                Priority = ThreadPriority.Highest
            };

            s_thread.Start();
            s_ready.Wait(1000);
        }

        public static void Stop()
        {
            if (!s_running) return;

            s_running = false;

            if (s_threadId != 0)
                PostThreadMessage(s_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);

            if (s_thread != null && !s_thread.Join(500))
                UnityEngine.Debug.LogWarning(
                    "[WindowsKeyTimestamp] Raw Input thread did not stop in 500ms.");

            s_thread = null;
            s_threadId = 0;

            UnityEngine.Debug.Log("[WindowsKeyTimestamp] Raw Input stopped.");
        }

        public static bool TryDequeue(out WinKeyEvent e)
            => s_events.TryDequeue(out e);

        public static void Clear()
        {
            while (s_events.TryDequeue(out _))
            {
            }
        }

        public static long NowTicks()
            => Stopwatch.GetTimestamp();

        public static double TicksToMilliseconds(long ticks)
            => ticks * 1000.0 / Stopwatch.Frequency;

        public static string GetControlName(int vKey, int scanCode, bool isExtended)
        {
            if (vKey >= 0x41 && vKey <= 0x5A)
                return ((char)vKey).ToString().ToLowerInvariant();

            if (vKey >= 0x30 && vKey <= 0x39)
                return ((char)vKey).ToString();

            switch (vKey)
            {
                case 0x20: return "space";
                case 0xBA: return "semicolon";
                case 0xBB: return "equals";
                case 0xBC: return "comma";
                case 0xBD: return "minus";
                case 0xBE: return "period";
                case 0xBF: return "slash";
                case 0xC0: return "backquote";
                case 0xDB: return "leftBracket";
                case 0xDC: return "backslash";
                case 0xDD: return "rightBracket";
                case 0xDE: return "quote";
                case 0x25: return "leftArrow";
                case 0x26: return "upArrow";
                case 0x27: return "rightArrow";
                case 0x28: return "downArrow";
                case 0x0D: return "enter";
                case 0x1B: return "escape";
                case 0x09: return "tab";
                case 0x08: return "backspace";
                case 0x10: return scanCode == 0x36 ? "rightShift" : "leftShift";
                case 0x11: return isExtended ? "rightCtrl" : "leftCtrl";
                case 0x12: return isExtended ? "rightAlt" : "leftAlt";
                default: return null;
            }
        }

        private static void RawInputThread()
        {
            s_threadId = GetCurrentThreadId();

            IntPtr hInstance = GetModuleHandle(null);
            s_className = "KeynovaRawInput_" + Guid.NewGuid().ToString("N");
            s_wndProc = WndProc;

            WNDCLASSEX wndClass = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                style = 0,
                lpfnWndProc = s_wndProc,
                hInstance = hInstance,
                lpszClassName = s_className
            };

            ushort atom = RegisterClassEx(ref wndClass);
            if (atom == 0)
            {
                UnityEngine.Debug.LogError(
                    $"[WindowsKeyTimestamp] RegisterClassEx failed: {Marshal.GetLastWin32Error()}");
                s_running = false;
                s_ready.Set();
                return;
            }

            s_window = CreateWindowEx(
                0,
                s_className,
                "KeynovaRawInput",
                0,
                0, 0, 0, 0,
                HWND_MESSAGE,
                IntPtr.Zero,
                hInstance,
                IntPtr.Zero);

            if (s_window == IntPtr.Zero)
            {
                UnityEngine.Debug.LogError(
                    $"[WindowsKeyTimestamp] CreateWindowEx failed: {Marshal.GetLastWin32Error()}");
                s_running = false;
                s_ready.Set();
                return;
            }

            RAWINPUTDEVICE[] devices =
            {
                new RAWINPUTDEVICE
                {
                    usUsagePage = HID_USAGE_PAGE_GENERIC,
                    usUsage = HID_USAGE_GENERIC_KEYBOARD,
                    dwFlags = RIDEV_INPUTSINK,
                    hwndTarget = s_window
                }
            };

            bool registered = RegisterRawInputDevices(
                devices,
                1,
                (uint)Marshal.SizeOf<RAWINPUTDEVICE>());

            s_ready.Set();

            if (!registered)
            {
                UnityEngine.Debug.LogError(
                    $"[WindowsKeyTimestamp] RegisterRawInputDevices failed: {Marshal.GetLastWin32Error()}");
                s_running = false;
                DestroyWindow(s_window);
                s_window = IntPtr.Zero;
                return;
            }

            UnityEngine.Debug.Log(
                $"[WindowsKeyTimestamp] Raw Input active. QPC frequency={Stopwatch.Frequency} Hz");

            while (s_running)
            {
                int result = GetMessage(out MSG msg, IntPtr.Zero, 0, 0);
                if (result <= 0) break;

                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            s_running = false;

            RAWINPUTDEVICE[] removeDevices =
            {
                new RAWINPUTDEVICE
                {
                    usUsagePage = HID_USAGE_PAGE_GENERIC,
                    usUsage = HID_USAGE_GENERIC_KEYBOARD,
                    dwFlags = RIDEV_REMOVE,
                    hwndTarget = IntPtr.Zero
                }
            };

            RegisterRawInputDevices(
                removeDevices,
                1,
                (uint)Marshal.SizeOf<RAWINPUTDEVICE>());

            DestroyWindow(s_window);
            s_window = IntPtr.Zero;
            UnregisterClass(s_className, hInstance);

            UnityEngine.Debug.Log("[WindowsKeyTimestamp] Raw Input message loop exited.");
        }

        private static IntPtr WndProc(
            IntPtr hWnd,
            uint msg,
            IntPtr wParam,
            IntPtr lParam)
        {
            if (msg == WM_INPUT)
            {
                HandleRawInput(lParam);
            }

            return DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private static void HandleRawInput(IntPtr rawInputHandle)
        {
            uint size = 0;
            uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();

            GetRawInputData(
                rawInputHandle,
                RID_INPUT,
                IntPtr.Zero,
                ref size,
                headerSize);

            if (size == 0) return;

            IntPtr buffer = Marshal.AllocHGlobal((int)size);

            try
            {
                long ticks = Stopwatch.GetTimestamp();
                uint result = GetRawInputData(
                    rawInputHandle,
                    RID_INPUT,
                    buffer,
                    ref size,
                    headerSize);

                if (result == uint.MaxValue) return;

                RAWINPUTHEADER header =
                    Marshal.PtrToStructure<RAWINPUTHEADER>(buffer);

                if (header.dwType != RIM_TYPEKEYBOARD) return;

                IntPtr keyboardPtr = IntPtr.Add(
                    buffer,
                    Marshal.SizeOf<RAWINPUTHEADER>());

                RAWKEYBOARD keyboard =
                    Marshal.PtrToStructure<RAWKEYBOARD>(keyboardPtr);

                bool isDown = (keyboard.Flags & RI_KEY_BREAK) == 0;
                bool isExtended =
                    (keyboard.Flags & (RI_KEY_E0 | RI_KEY_E1)) != 0;

                s_events.Enqueue(new WinKeyEvent(
                    keyboard.VKey,
                    keyboard.MakeCode,
                    isDown,
                    isExtended,
                    false, // Raw Input 不提供 LLKHF_INJECTED 标志
                    GetMessageTime(),
                    ticks));
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }
}
#endif
