using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Keynova.Managers
{
    public class GameModeKeyBlocker : MonoBehaviour
    {
        private static GameModeKeyBlocker instance;

        [Header("双击 Esc 退出（毫秒）")]
        public int doubleTapEscTimeMs = 500;

        private int lastEscTick = 0;
        private bool scheduleDisable = false;

        private static IntPtr _hookID = IntPtr.Zero;
        private static LowLevelKeyboardProc _proc = HookCallback;

        // 记录修饰键状态，避免误判
        private static bool altDown = false;
        private static bool ctrlDown = false;

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;

        private const uint VK_TAB = 0x09;
        private const uint VK_ESCAPE = 0x1B;
        private const uint VK_CONTROL = 0x11;
        private const uint VK_MENU = 0x12;   // Alt
        private const uint VK_LWIN = 0x5B;
        private const uint VK_RWIN = 0x5C;
        private const uint VK_LCONTROL = 0xA2;
        private const uint VK_RCONTROL = 0xA3;
        private const uint VK_LMENU = 0xA4;
        private const uint VK_RMENU = 0xA5;
        private const uint VK_F4 = 0x73;

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        private void OnEnable()
        {
            instance = this;
            scheduleDisable = false;


            if (_hookID == IntPtr.Zero)
            {
                _hookID = SetHook(_proc);
                if (_hookID == IntPtr.Zero)
                {
                    int errorCode = Marshal.GetLastWin32Error();
                    
                    Debug.LogError($"[KeyBlocker] 键盘钩子挂载失败，Win32 Error: {errorCode}");
                }
                else
                {
                    Debug.Log("[KeyBlocker] 全局防误触已开启。");
                }
            }

        }

        private void OnDisable()
        {

            if (_hookID != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookID);
                _hookID = IntPtr.Zero;
                Debug.Log("[KeyBlocker] 全局防误触已关闭。");
            }

        }

        private void OnApplicationQuit()
        {
            if (_hookID != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookID);
                _hookID = IntPtr.Zero;
            }
        }

        private void Update()
        {
            if (scheduleDisable)
            {
                scheduleDisable = false;
                enabled = false;
            }
        }

        private static IntPtr SetHook(LowLevelKeyboardProc proc)
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr hMod = GetModuleHandle(curModule.ModuleName);
                return SetWindowsHookEx(WH_KEYBOARD_LL, proc, hMod, 0);
            }
        }

        [AOT.MonoPInvokeCallback(typeof(LowLevelKeyboardProc))]
        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode < 0)
                return CallNextHookEx(_hookID, nCode, wParam, lParam);

            int msg = wParam.ToInt32();
            if (msg != WM_KEYDOWN && msg != WM_KEYUP && msg != WM_SYSKEYDOWN && msg != WM_SYSKEYUP)
                return CallNextHookEx(_hookID, nCode, wParam, lParam);

            KBDLLHOOKSTRUCT kbd = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            uint vk = kbd.vkCode;

            bool keyDown = (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN);
            bool keyUp = (msg == WM_KEYUP || msg == WM_SYSKEYUP);

            // 跟踪 Alt / Ctrl 状态
            if (vk == VK_MENU || vk == VK_LMENU || vk == VK_RMENU)
                altDown = keyDown;
            else if (vk == VK_CONTROL || vk == VK_LCONTROL || vk == VK_RCONTROL)
                ctrlDown = keyDown;

            // Win 键：全局屏蔽
            if (vk == VK_LWIN || vk == VK_RWIN)
                return (IntPtr)1;

            // Ctrl+Esc：全局屏蔽
            if (keyDown && ctrlDown && vk == VK_ESCAPE)
                return (IntPtr)1;

            // Alt+Tab / Alt+Esc：全局屏蔽
            // 这里用“当前已知 Alt 状态”判断，不拦裸 Tab，不拦裸 Esc
            if (keyDown && altDown && (vk == VK_TAB || vk == VK_ESCAPE))
                return (IntPtr)1;

            // 保留你的“双击 Esc 退出”
            if (vk == VK_ESCAPE)
            {
                if (keyDown)
                {
                    if (instance != null)
                    {
                        int now = Environment.TickCount;
                        if (now - instance.lastEscTick <= instance.doubleTapEscTimeMs)
                        {
                            instance.lastEscTick = 0;
                            instance.scheduleDisable = true;
                            return CallNextHookEx(_hookID, nCode, wParam, lParam);
                        }

                        instance.lastEscTick = now;
                    }

                    return (IntPtr)1;
                }

                if (keyUp)
                    return (IntPtr)1;
            }

            // F4 不拦截，Alt+F4 交给系统/窗口处理
            if (vk == VK_F4)
                return CallNextHookEx(_hookID, nCode, wParam, lParam);

            return CallNextHookEx(_hookID, nCode, wParam, lParam);
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);
    }
}