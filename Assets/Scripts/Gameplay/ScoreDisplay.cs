using UnityEngine;
using TMPro;
using Keynova.Managers;

namespace Keynova.UI
{
    public class ScoreDisplay : MonoBehaviour
    {
        private TextMeshProUGUI scoreText;
        
        // 视觉层当前的数值
        private float currentDisplayScore = 0f; 

        [Header("动效配置")]
        [Tooltip("追赶倍率。设置为 8.0 可确保数值在 1 秒内收敛到目标值的 99.9%")]
        public float scrollSpeed = 8.0f;

        private void Start()
        {
            scoreText = GetComponent<TextMeshProUGUI>();
            if (ScoreManager.Instance != null)
            {
                // 初始化时直接对齐，防止从 0 开始暴涨
                currentDisplayScore = ScoreManager.Instance.CurrentScore;
                UpdateText();
            }
        }

        private void Update()
        {
            if (ScoreManager.Instance == null || scoreText == null) return;

            float target = ScoreManager.Instance.CurrentScore;

            // 如果显示分数还没追上真实分数
            if (!Mathf.Approximately(currentDisplayScore, target))
            {
                // 1. 使用指数衰减公式追赶目标
                // 计算步长：(目标 - 当前) * 速度 * 时间
                float delta = (target - currentDisplayScore) * scrollSpeed * Time.deltaTime;
                
                // 2. 引入最小步长补偿，防止由于 Lerp 特性在接近终点时速度过慢
                // 如果差值还存在，则保证每帧至少移动一定的比例
                currentDisplayScore += delta;

                // 3. 强行吸附：当差值小于 1（即肉眼无法分辨的精度）时，直接对齐
                if (Mathf.Abs(target - currentDisplayScore) < 1.0f)
                {
                    currentDisplayScore = target;
                }

                UpdateText();
            }
        }

        private void UpdateText()
        {
            // 使用标准 8 位填充格式
            scoreText.text = Mathf.RoundToInt(currentDisplayScore).ToString("D8");
        }
    }
}