using UnityEngine;
using Keynova.Data;
using Keynova.Config;
using System;

namespace Keynova.Managers
{
    /// <summary>
    /// 全局分数引擎：负责逻辑层的精准计算
    /// </summary>
    public class ScoreManager : MonoBehaviour
    {
        public static ScoreManager Instance { get; private set; }

        public const double MAX_BASIC_SCORE = 100000000.0;
        public const double MAX_BONUS_SCORE = 1000000.0;

        public int CurrentCombo = 0;
        public int MaxCombo = 0;
        
        // 逻辑层的真实分值 (Source of Truth)
        private double targetScoreDouble = 0; 
        
        // 对外暴露当前的真实目标分数
        public int CurrentScore => (int)Math.Round(targetScoreDouble);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        public void AddScore(NoteData note, JudgmentType judgment)
        {
            if (judgment == JudgmentType.Miss)
            {
                CurrentCombo = 0;
                return;
            }
            
            CurrentCombo++;
            if (CurrentCombo > MaxCombo) MaxCombo = CurrentCombo;

            ChartData chart = ChartLoader.Instance.CurrentChart;
            NoteProfile profile = PlayerSettingsManager.Instance.NoteProfileConfig.GetProfile(note.Type);
            JudgeTier tier = profile.GetTier(judgment);

            // 计算基础分
            if (chart.TotalBasicWeight > 0)
            {
                double unitBasicScore = MAX_BASIC_SCORE / chart.TotalBasicWeight;
                targetScoreDouble += unitBasicScore * profile.ScoreWeight * tier.BasicScoreMultiplier;
            }

            // 计算奖励分
            if (note.IsBreak && chart.TotalBonusWeight > 0)
            {
                double unitBonusScore = MAX_BONUS_SCORE / chart.TotalBonusWeight;
                targetScoreDouble += unitBonusScore * profile.ScoreWeight * tier.BonusScoreMultiplier;
            }
        }
    }
}
