using UnityEngine;
using Keynova.Config;
using System.IO;

namespace Keynova.Managers
{
    /// <summary>
    /// 配置计算总线：负责融合系统默认参数与玩家本地参数
    /// </summary>
    public class PlayerSettingsManager : MonoBehaviour
    {
        public static PlayerSettingsManager Instance { get; private set; }

        [Header("系统配置源")]
        [Tooltip("请拖入在 Project 面板中创建的 GameThemeConfig.asset 文件")]
        public GameThemeConfig themeConfig;
        
        [Header("音符静态配置源")]
        [Tooltip("拖入 DefaultNoteProfile.asset")]
        public NoteProfileConfig NoteProfileConfig; // 统一用这一个！

        public PlayerSettings CurrentSettings { get; private set; }

        private string SavePath => Path.Combine(Application.persistentDataPath, "Keynova_PlayerSettings.json");
        
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            // 重复 Awake 且已经初始化过时直接返回，避免重复读盘。
            if (Instance == this && CurrentSettings != null)
                return;

            Instance = this;
            LoadSettings();

            if (NoteProfileConfig != null)
            {
                NoteProfileConfig.InitializeCache();
            }
            else
            {
                Debug.LogError("[SettingsManager] 警告：没有挂载判定配置文件！");
            }
        }

        private void LoadSettings()
        {
            if (File.Exists(SavePath))
            {
                CurrentSettings = JsonUtility.FromJson<PlayerSettings>(File.ReadAllText(SavePath));
            }
            else
            {
                CurrentSettings = new PlayerSettings(); // 文件不存在则给默认值 1.0
                SaveSettings();
            }
            Debug.Log($"<color=#00FFFF>[SettingsManager] 玩家配置已加载。当前流速倍率: {CurrentSettings.speedMultiplier}x</color>");
        }

        public void SaveSettings()
        {
            File.WriteAllText(SavePath, JsonUtility.ToJson(CurrentSettings, true));
        }

        // ================== 核心解耦计算函数 f(System, Player) ==================

        public float GetFinalFallSpeed()
        {
            return themeConfig.baseFallSpeed * CurrentSettings.speedMultiplier;
        }

        public float GetFinalKeyWidth()
        {
            return themeConfig.baseKeyWidth * CurrentSettings.keySizeScale;
        }
    }
}
