using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Keynova.Config;
using Keynova.Gameplay;

namespace Keynova.Managers
{
    /// <summary>
    /// 物理输入事件结构体
    /// </summary>
    public struct HitEvent
    {
        public double osClickTime; // 硬件底层的极低延迟时间戳
        public string keyName;     // 按键名称 (如 "d", "semicolon", "space")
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

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);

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

        private void OnEnable() => anyKeyAction?.Enable();
        private void OnDisable() => anyKeyAction?.Disable();

        /// <summary>
        /// 硬件级回调：在玩家按下的瞬间被底层的 C++ 唤醒
        /// </summary>
        private void OnKeyPressed(InputAction.CallbackContext context)
        {
            // 如果是松开键盘的事件，直接过滤掉 (我们目前只处理按下)
            if (!context.ReadValueAsButton()) return;

            // 把这根手指的动作塞进排队通道
            hitQueue.Enqueue(new HitEvent
            {
                osClickTime = context.time,         // 获取操作系统底层的纳秒级时间
                keyName = context.control.name      // 获取按键真名
            });
        }

        private void Update()
        {
            // 防御：确保音乐时间轴、场景赛道都已经准备就绪
            if (hitQueue.Count == 0 || Conductor.Instance == null) return;
            if (PlayfieldManager.Instance == null || PlayfieldManager.Instance.TrackGrid == null) return;

            // 清空这一帧积累的所有物理按键
            ProcessAndDispatchHits();
        }

        /// <summary>
        /// 核心“同声传译”算法：把底层信号转化为赛道开关
        /// </summary>
        private void ProcessAndDispatchHits()
        {
            // 获取当前 Unity 系统的总时间
            double currentOsTime = Time.realtimeSinceStartupAsDouble;
            
            // 获取当前音乐播放到的时间
            float currentSongTime = Conductor.Instance.SongPositionInMilliseconds;
            
            // 获取玩家在设置里自己调的偏移量
            float globalOffset = PlayerSettingsManager.Instance.CurrentSettings.audioOffset;

            while (hitQueue.Count > 0)
            {
                HitEvent hitEvent = hitQueue.Dequeue();

                // 1. 🌟 时空穿梭算法 (完美还原了你文档里的设计)
                // 计算这个按键事件从被物理按下，到此刻在 Update 里被抽出来，在排队通道里“躺”了多久(毫秒)
                double delayTimeMs = (currentOsTime - hitEvent.osClickTime) * 1000.0;
                
                // 倒推该手指按下时的精确音乐时间！
                int finalHitTimeMs = (int)(currentSongTime - delayTimeMs + globalOffset);

                // 2. 查字典：翻译按键！
                Vector2Int gridPos = keyMappingConfig.GetGridByKey(hitEvent.keyName);

                // 3. 开关通电！如果是有效坐标 (玩家没瞎按非游戏键)
                // 3. 开关通电！如果是有效坐标 (玩家没瞎按非游戏键)
                if (gridPos.x != -1)
                {
                    TrackSlot targetTrack = PlayfieldManager.Instance.TrackGrid[gridPos.x][gridPos.y];
                    
                    // 🌟 唤醒裁判！给这个赛道注入灵魂时间戳！
                    targetTrack.lastHitTime = finalHitTimeMs;

                    // ==========================================
                    // 🌟 新增：极度硬核的终端输入监控报告！
                    // ==========================================
                    Debug.Log($"<color=#00FF00>[InputMonitor] ✔️有效点击！</color> " +
                              $"按键: <b>[{hitEvent.keyName.ToUpper()}]</b> -> " +
                              $"赛道: <b>(行{gridPos.x}, 列{gridPos.y})</b> -> " +
                              $"注入 lastHitTime: <b>{finalHitTimeMs} ms</b>");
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