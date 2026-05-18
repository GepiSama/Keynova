using UnityEngine;

namespace Keynova.Config
{
    /// <summary>
    /// 系统默认配置表 (ScriptableObject)，负责定义游戏基准属性
    /// </summary>
    [CreateAssetMenu(fileName = "DefaultGameTheme", menuName = "Keynova/Game Theme Config")]
    public class GameThemeConfig : ScriptableObject
    {
        [Header("玩法基准设定")]
        public float baseFallSpeed = 0.02f;
        public float judgeLineZ = 0f;

        [Header("场地视觉规范")]
        public float baseKeyWidth = 1.0f;
        public float keyLWRatio = 1.0f;
        public float keyGap = 0.05f;
        public float keyThickness = 0.2f;

        [Header("流程控制时间")]
        public float musicStartDelay = 1f;
        public float noteSpawnDelay = 0.5f;
    }
}