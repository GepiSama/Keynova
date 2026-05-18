using System;

namespace Keynova.Config
{
    /// <summary>
    /// 玩家本地偏好设置数据
    /// </summary>
    [Serializable]
    public class PlayerSettings
    {
        public float speedMultiplier = 1.0f; // 玩家自定义流速倍率 (如 1.5x)
        public float keySizeScale = 1.0f;    // 玩家自定义按键UI缩放比例
        public float audioOffset = 0f;       // 音频延迟补偿 (毫秒，正数代表声音提前)
    }
}