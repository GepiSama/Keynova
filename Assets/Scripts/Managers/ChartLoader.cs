using System;
using System.IO; // 🌟 必须引入 IO 命名空间来读取文件
using UnityEngine;
using Newtonsoft.Json;
using Keynova.Data;

namespace Keynova.Managers
{
    /// <summary>
    /// 谱面加载管理器，负责将外部 JSON 谱面反序列化为内存对象
    /// </summary>
    public class ChartLoader : MonoBehaviour
    {
        // 供 ScoreManager 随时访问的单例
        public static ChartLoader Instance { get; private set; }
        
        // 对外暴露当前加载好的谱面数据
        public ChartData CurrentChart { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }
        
        private void Start()
        {
            // 游戏启动时，尝试从外部加载谱面
            LoadChart();
        }

        public void LoadChart()
        {
            // 1. 构造外部谱面文件的绝对路径
            // Application.dataPath 退回一级，加上 "Chart" 文件夹
            string chartFolderPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Chart"));
            string chartPath = Path.Combine(chartFolderPath, "TestChart.json");

            // 2. 检查文件是否存在
            if (!File.Exists(chartPath))
            {
                Debug.LogError($"<color=#FF0000>[ChartLoader] 找不到外部谱面文件：{chartPath}</color>");
                
                // 贴心设计：如果连 Chart 文件夹都没有，顺手建一个
                if (!Directory.Exists(chartFolderPath))
                {
                    Directory.CreateDirectory(chartFolderPath);
                    Debug.Log($"[ChartLoader] 已自动在根目录创建 [Chart] 文件夹，请将 TestChart.json 放入后重新运行。");
                }
                return;
            }

            try
            {
                // 3. 极速读取纯文本
                string jsonContent = File.ReadAllText(chartPath);

                // 4. 核心反序列化：将字符串转化为 ChartData 对象
                CurrentChart = JsonConvert.DeserializeObject<ChartData>(jsonContent);
                
                // 5. 计算谱面总权重
                CalculateChartWeights();
                
                // 打印成功日志
                Debug.Log($"<color=#00FF00>[ChartLoader] 外部谱面 (TestChart.json) 加载成功！</color>");
                Debug.Log($"读取到 {CurrentChart.TimingPoints.Count} 个变速点，以及 {CurrentChart.HitObjects.Count} 个游戏音符。");
            }
            catch (Exception e)
            {
                // 捕获任何因为 JSON 格式写错（比如少个逗号）导致的崩溃
                Debug.LogError($"<color=#FF0000>[ChartLoader] 外部谱面解析失败！</color> 请检查 JSON 语法。错误信息:\n{e.Message}");
            }
        }

        private void CalculateChartWeights()
        {
            CurrentChart.TotalBasicWeight = 0;
            CurrentChart.TotalBonusWeight = 0;

            foreach (var note in CurrentChart.HitObjects)
            {
                // 1. 获取该类型音符的基础权重档案
                NoteProfile profile = PlayerSettingsManager.Instance.NoteProfileConfig.GetProfile(note.Type);
                
                // 2. 计算它总共会触发多少次判定 (Tick)
                int tickCount = 1; // 默认短音符只判定 1 次

                // 判断是否为长条家族
                if (note.Type == NoteType.Hold || note.Type == NoteType.PunchHold)
                {
                    int safeGap = Mathf.Max(1, note.JudgePointGap); 
                    
                    if (note.EndTiming > note.Timing) 
                    {
                        tickCount = (note.EndTiming - note.Timing - 1) / safeGap + 1;
                    }
                }
        
                // 3. 累加基础权重
                CurrentChart.TotalBasicWeight += profile.ScoreWeight * tickCount;

                // 4. 累加奖励权重
                if (note.IsBreak)
                {
                    CurrentChart.TotalBonusWeight += profile.ScoreWeight * tickCount;
                }
            }
            
            Debug.Log($"[ChartLoader] 权重计算完毕！总基础权重: {CurrentChart.TotalBasicWeight}");
        }
    }
}
