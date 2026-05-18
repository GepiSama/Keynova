using System;
using System.Collections.Generic;

namespace Keynova.Data
{
    /// <summary>
    /// 整首歌曲的谱面根节点数据 (对应JSON文件的最外层)
    /// </summary>
    [Serializable]
    public class ChartData
    {
        /// <summary>
        /// 歌曲变速点集合 (必须加 public 才能被外部 JSON 库解析！)
        /// 命名首字母大写，符合 C# public 字段的命名规范
        /// </summary>
        public List<TimingPoint> TimingPoints = new List<TimingPoint>();
        
        /// <summary>
        /// 音符对象集合 (包含 Tap, Hold, Punch 等所有游玩物件)
        /// </summary>
        public List<NoteData> HitObjects = new List<NoteData>();
        
        // 🌟 新增：由 ChartLoader 在解析时算好，供 ScoreManager 提取
        public int TotalBasicWeight = 0;
        public int TotalBonusWeight = 0;
    }
}