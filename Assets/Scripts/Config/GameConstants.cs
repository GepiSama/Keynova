using System.Collections.Generic;

namespace Keynova.Config
{
    public static class GameConstants
    {
        // 音符生命周期
        public const float NOTE_DESPAWN_Z = -80f; 
        
        // 判定与防误触常量 (新增)
        public const int FAT_FINGER_LIMIT = 12;      // 标记有效期 (ms)，用于清除过期的胖手指标记
        public const int MAX_CHORD_INTERVAL = 10;       // 最大键间隔时间戳 (ms)，判定相邻多押的容差上限
        public const int MAX_JUDGE_DELAY = 150;         // 最大判定延迟 (ms)，用于音符进入队列的预留
        
        // 场地生成排版算法常量
        public const float ROW_START_OFFSET_Y = 1.5f;   // 第一行的Y轴基准偏移
        public const float SPACE_KEY_Y_MULT = -2.5f;    // 空格键的Y轴下沉倍数
        public const float SPACE_KEY_WIDTH_MULT = 8f;   // 空格键占据的标准单元格宽度倍数
        public const int TRACK_TOTAL_ROWS = 5;
        public static IReadOnlyList<int> TRACK_ROW_COUNTS { get; } = new int[] { 0, 12, 11, 10, 9, 1 };
    }
}