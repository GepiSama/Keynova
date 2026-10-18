using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Keynova.Config;
using Keynova.Gameplay;
using System;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Keynova.Managers
{
    /// <summary>
    /// 物理输入事件结构体
    /// </summary>
    public struct HitEvent
    {
        // Input System 事件时间（realtimeSinceStartup 时间轴，秒）。
        // 注意：Windows 键盘事件可能被输入批次量化，不是硬件扫描时间。
        public double osClickTime;
        public string keyName;
    }

    /// <summary>
    /// 全局输入总管家：监听硬件按键，补偿延迟，并分发给对应赛道
    /// </summary>
    public class InputManager : MonoBehaviour
    {
        public static InputManager Instance { get; private set; }

        [Header("核心字典引用")]
        [Tooltip("请拖入我们上一步创建的 DefaultKeyMapping 配置文件")]
        public KeyMappingConfig keyMappingConfig;

        // 物理敲击队列：应对同一帧多指齐按的极端情况，确保先按先判！
        private Queue<HitEvent> hitQueue = new Queue<HitEvent>();

        // 动态生成的“全键盘监听器”
        private InputAction anyKeyAction;

        // Windows Raw Input 的按下状态，用于过滤按住不放产生的重复按键事件
        private readonly HashSet<long> windowsPressedKeys = new HashSet<long>();
        // Raw Input 当前按住的按键名，供 Hold body 的持续按压判定使用
        private readonly HashSet<string> windowsHeldNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            // 重复 Awake 时不要重复创建 InputAction / 重复订阅回调。
            if (Instance == this && anyKeyAction != null)
                return;

            Instance = this;

            // 1. 初始化按键词典（将二维列表变成 O(1) 的极速哈希表）
            if (keyMappingConfig != null)
            {
                keyMappingConfig.InitializeCache();
            }

            // 2. 🌟 神级语法：通过代码动态绑定所有键盘按键！
            // 这样你就不需要去 inputactions 资源文件里傻傻地配 43 个按键了！
            anyKeyAction = new InputAction(type: InputActionType.PassThrough, binding: "<Keyboard>/<Button>");
            anyKeyAction.performed += OnKeyPressed;
        }

        private void OnEnable()
        {
            anyKeyAction?.Enable();

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            WindowsKeyTimestamp.Start();
            Debug.Log(
                $"[InputManager] Windows key timestamp running: {WindowsKeyTimestamp.IsRunning}");
#endif
        }

        private void OnDisable()
        {
            anyKeyAction?.Disable();

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            WindowsKeyTimestamp.Stop();
#endif
            windowsPressedKeys.Clear();
            windowsHeldNames.Clear();
        }

        private void OnApplicationQuit()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            WindowsKeyTimestamp.Stop();
#endif
            windowsPressedKeys.Clear();
            windowsHeldNames.Clear();
        }

        /// <summary>
        /// 硬件级回调：在玩家按下的瞬间被底层的 C++ 唤醒
        /// </summary>
        private void OnKeyPressed(InputAction.CallbackContext context)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // Windows 下命中路径由 Raw Input 负责，避免同一次按键被判定两次。
            if (WindowsKeyTimestamp.IsRunning) return;
#endif

            // 如果是松开键盘的事件，直接过滤掉 (我们目前只处理按下)
            if (!context.ReadValueAsButton()) return;

            // 把这根手指的动作塞进排队通道
            hitQueue.Enqueue(new HitEvent
            {
                osClickTime = context.time,
                keyName = context.control.name
            });
        }

        private void Update()
        {
            if (Conductor.Instance == null) return;
            if (PlayfieldManager.Instance == null || PlayfieldManager.Instance.TrackGrid == null) return;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            ProcessWindowsHits();
#endif

            // 非 Windows 平台，或 Raw Input 启动失败时，退回 Input System 事件。
            if (hitQueue.Count > 0)
                ProcessAndDispatchHits();
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        /// <summary>
        /// 消费 Windows Raw Input 事件。时间戳在处理 WM_INPUT 时由 QPC 生成，
        /// 因此这里只扣除“事件发生到本帧 Update”的排队时间。
        /// </summary>
        private void ProcessWindowsHits()
        {
            if (!IsGameFocused())
            {
                // Raw Input 是全局的；失焦时丢弃事件，避免在别的窗口打字产生幽灵判定。
                WindowsKeyTimestamp.Clear();
                windowsPressedKeys.Clear();
                windowsHeldNames.Clear();
                return;
            }

            if (PlayerSettingsManager.Instance == null) return;

            double currentSongTime =
                Conductor.Instance.SongPositionInMillisecondsPrecise;

            double globalOffset =
                PlayerSettingsManager.Instance.CurrentSettings.audioOffset;

            long nowTicks = WindowsKeyTimestamp.NowTicks();

            while (WindowsKeyTimestamp.TryDequeue(out WinKeyEvent hitEvent))
            {
                if (hitEvent.IsInjected) continue;

                string keyName = WindowsKeyTimestamp.GetControlName(
                    hitEvent.VKey,
                    hitEvent.ScanCode,
                    hitEvent.IsExtended);

                if (!hitEvent.IsDown)
                {
                    windowsPressedKeys.Remove(hitEvent.KeyId);
                    if (!string.IsNullOrEmpty(keyName))
                        windowsHeldNames.Remove(keyName);
                    continue;
                }

                // 按住不放会持续收到 WM_KEYDOWN，只接受第一次按下。
                if (!windowsPressedKeys.Add(hitEvent.KeyId)) continue;

                if (string.IsNullOrEmpty(keyName)) continue;

                windowsHeldNames.Add(keyName);

                Vector2Int gridPos = keyMappingConfig.GetGridByKey(keyName);
                if (gridPos.x == -1) continue;

                double delayMs = WindowsKeyTimestamp.TicksToMilliseconds(
                    nowTicks - hitEvent.Timestamp);

                if (delayMs < 0) delayMs = 0;

                double finalHitTimeExact =
                    currentSongTime - delayMs + globalOffset;

                int finalHitTimeMs = (int)Math.Round(
                    finalHitTimeExact,
                    MidpointRounding.AwayFromZero);

                TrackSlot targetTrack =
                    PlayfieldManager.Instance.TrackGrid[gridPos.x][gridPos.y];

                targetTrack.lastHitTime = finalHitTimeMs;

                double eventQpcMs =
                    WindowsKeyTimestamp.TicksToMilliseconds(
                        hitEvent.Timestamp);

                Debug.Log(
                    $"<color=#00FF00>[InputMonitor] ✔️有效点击！</color> " +
                    $"按键: <b>[{keyName.ToUpperInvariant()}]</b> -> " +
                    $"赛道: <b>(行{gridPos.x}, 列{gridPos.y})</b> -> " +
                    $"QPC事件: <b>{eventQpcMs:F3} ms</b> | " +
                    $"WinMsg: <b>{hitEvent.Win32MessageTimeMs} ms</b> | " +
                    $"排队: <b>{delayMs:F3} ms</b> | " +
                    $"歌时间: <b>{currentSongTime:F3} ms</b> | " +
                    $"精确命中: <b>{finalHitTimeExact:F3} ms</b> -> " +
                    $"注入 lastHitTime: <b>{finalHitTimeMs} ms</b> " +
                    $"[frame {Time.frameCount}]");
            }
        }
#endif

        private static bool IsGameFocused()
        {
#if UNITY_EDITOR
            // Application.isFocused 在编辑器里只代表 Editor 窗口有焦点；
            // 进一步要求 Game 视图是当前焦点窗口，避免在 Inspector 打字触发判定。
            EditorWindow focused = EditorWindow.focusedWindow;
            return Application.isFocused &&
                   focused != null &&
                   focused.GetType().Name == "GameView";
#else
            return Application.isFocused;
#endif
        }

        /// <summary>
        /// 核心“同声传译”算法：把底层信号转化为赛道开关
        /// </summary>
        private void ProcessAndDispatchHits()
        {
            if (PlayerSettingsManager.Instance == null) return;

            double currentOsTime = Time.realtimeSinceStartupAsDouble;
            double currentSongTime =
                Conductor.Instance.SongPositionInMillisecondsPrecise;
            double globalOffset =
                PlayerSettingsManager.Instance.CurrentSettings.audioOffset;

            while (hitQueue.Count > 0)
            {
                HitEvent hitEvent = hitQueue.Dequeue();

                double delayTimeMs = (currentOsTime - hitEvent.osClickTime) * 1000.0;
                if (delayTimeMs < 0) delayTimeMs = 0;

                double finalHitTimeExact =
                    currentSongTime - delayTimeMs + globalOffset;

                int finalHitTimeMs = (int)Math.Round(
                    finalHitTimeExact,
                    MidpointRounding.AwayFromZero);

                // 2. 查字典：翻译按键！
                Vector2Int gridPos = keyMappingConfig.GetGridByKey(hitEvent.keyName);

                if (gridPos.x != -1)
                {
                    TrackSlot targetTrack = PlayfieldManager.Instance.TrackGrid[gridPos.x][gridPos.y];
                    targetTrack.lastHitTime = finalHitTimeMs;

                    Debug.Log($"<color=#00FF00>[InputMonitor] ✔️有效点击！</color> " +
                              $"按键: <b>[{hitEvent.keyName.ToUpperInvariant()}]</b> -> " +
                              $"赛道: <b>(行{gridPos.x}, 列{gridPos.y})</b> -> " +
                              $"歌时间: <b>{currentSongTime:F3} ms</b> | " +
                              $"排队: <b>{delayTimeMs:F3} ms</b> | " +
                              $"精确命中: <b>{finalHitTimeExact:F3} ms</b> -> " +
                              $"注入 lastHitTime: <b>{finalHitTimeMs} ms</b> " +
                              $"[frame {Time.frameCount}]");
                }
                else
                {
                    // 【可选】：如果你想知道自己是不是瞎按到了没绑定的键，可以解开下面这行注释
                    // Debug.Log($"<color=#888888>[InputMonitor] ❌无效过滤：按下了未绑定的键 [{hitEvent.keyName}]</color>");
                }
            }
        }
        
        // ==========================================
        // 🌟 核心接口：给 JudgementManager 查询 Hold 状态
        // ==========================================
        public bool IsKeyHeld(int gridX, int gridY)
        {
            if (keyMappingConfig == null) return false;

            // 1. 直接问配置文件要按键名！
            string keyName = keyMappingConfig.GetKeyNameByGridXY(gridX, gridY);
            // Debug.Log($"KeyName: {keyName}");

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // Raw Input 与命中时间戳共用同一套事件源，优先使用它。
            if (!string.IsNullOrEmpty(keyName) &&
                windowsHeldNames.Contains(keyName))
            {
                return true;
            }
#endif

            // 2. 向 Unity 新版输入系统 (New Input System) 查状态！
            if (!string.IsNullOrEmpty(keyName) && Keyboard.current != null)
            {
                try 
                {
                    // 获取对应的物理按键
                    var keyControl = (UnityEngine.InputSystem.Controls.KeyControl)Keyboard.current[keyName];
                    if (keyControl != null) 
                    {
                        return keyControl.isPressed; // 只要按住，这里就是 true
                    }
                }
                catch 
                {
                    // 防止配错按键名导致报错卡死
                    return false;
                }
            }

            return false;
        }
        
    }
}
