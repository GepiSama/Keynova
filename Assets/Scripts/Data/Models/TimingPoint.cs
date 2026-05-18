using System;

namespace Keynova.Data
{
    /// <summary>
    /// 歌曲变速点/控制点数据 (用于处理变BPM的曲目)
    /// </summary>
    [Serializable]
    public class TimingPoint
    {
        /// <summary>
        /// 该BPM生效的起始绝对时间 (毫秒 ms)
        /// </summary>
        public int StartTiming;

        /// <summary>
        /// 当前时间段的BPM值 (使用float支持小数BPM，防止节拍累积误差)
        /// </summary>
        public float BPM; 
    }
}