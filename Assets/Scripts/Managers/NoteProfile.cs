using System;
using UnityEngine;

namespace Keynova.Data
{
    
    [Serializable]
    public struct NoteProfile
    {
        [Tooltip("音符类型")]
        public NoteType NoteType;

        [Header("计分规则")]
        [Tooltip("该音符的分值权重 (如 2 或 1)")]
        public int ScoreWeight;

        [Header("判定区间配置")]
        public JudgeTier PerfectP;
        public JudgeTier Perfect;
        public JudgeTier Good;
        
        public JudgeTier GetTier(JudgmentType type)
        {
            return type switch
            {
                JudgmentType.PerfectP => PerfectP,
                JudgmentType.Perfect  => Perfect,
                JudgmentType.Good     => Good,
                _                     => default // Miss 情况返回默认值，倍率均为 0
            };
        }

        // [Header("视觉与特效")]
        // public GameObject HitEffect; 
        // public Color NoteColor;
    }
    /// <summary>
    /// 单个判定级别的区间配置 (解决前后容差不对称的问题)
    /// </summary>
    [Serializable]
    public struct JudgeTier
    {
        [Tooltip("是否启用该判定 (对应你文档中的 NULL。如果不勾选，则该音符没有这个判定)")]
        public bool Enabled;

        [Tooltip("提前击打的最大容差 (Front/Early, 毫秒正数)")]
        public int Front;

        [Tooltip("延后击打的最大容差 (Back/Late, 毫秒正数)")]
        public int Back;
        
        [Header("分数倍率配置")]
        [Tooltip("基础分倍率 (Basic Score Multiplier，如 1, 0.5)")]
        public float BasicScoreMultiplier;

        [Tooltip("奖励分倍率 (Bonus Score Multiplier，如 1, 0.5, 0.3)")]
        public float BonusScoreMultiplier;

        /// <summary>
        /// 核心校验算法：判断实际时间差是否落在这个区间内
        /// </summary>
        /// <param name="timeDiff">实际时间 - 理论时间 (负数=按早了，正数=按晚了)</param>
        public bool IsHit(int timeDiff)
        {
            if (!Enabled) return false;
            // 假设 Front=100, Back=30。如果 timeDiff 是 -50(早按)，满足 -100 <= -50 <= 30。
            return timeDiff >= -Front && timeDiff <= Back;
        }
    }

    /// <summary>
    /// 单个音符的所有判定级别集合
    /// </summary>
    [Serializable]
    public struct NoteJudgeSetting
    {
        public NoteType NoteType;
        
        [Header("Perfect+ (PerfectP) 区间")]
        public JudgeTier PerfectP;
        
        
        [Header("Perfect 区间")]
        public JudgeTier Perfect;
        
        [Header("Good/Great 区间")]
        public JudgeTier Good; 
    }
    
}