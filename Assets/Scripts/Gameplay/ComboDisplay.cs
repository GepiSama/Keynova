using UnityEngine;
using TMPro;
using Keynova.Managers;

namespace Keynova.UI
{
    /// <summary>
    /// 全局连击数显示器 (自带心跳爆点动效)
    /// </summary>
    public class ComboDisplay : MonoBehaviour
    {
        private TextMeshProUGUI comboText;
        private int lastCombo = -1;

        [Header("打击感配置")]
        [Tooltip("每次击中时瞬间放大的倍数")]
        public float popScale = 1.3f; 
        
        [Tooltip("放大后回弹到原大小的速度")]
        public float shrinkSpeed = 15f;
        
        [Tooltip("连击达到多少才开始显示？(通常音游是3)")]
        public int showComboThreshold = 3;

        private void Start()
        {
            comboText = GetComponent<TextMeshProUGUI>();
            comboText.text = ""; // 开局先隐藏自己
        }

        private void Update()
        {
            if (ScoreManager.Instance == null || comboText == null) return;

            int currentCombo = ScoreManager.Instance.CurrentCombo;

            // 1. 状态拦截：只有当连击数发生变化时，才更新文字和触发动效
            if (currentCombo != lastCombo)
            {
                lastCombo = currentCombo;

                // 分支 A：连击断了 (Miss了，归零)
                if (currentCombo == 0)
                {
                    comboText.text = ""; // 瞬间隐藏
                }
                // 分支 B：连击达标，正常显示
                else if (currentCombo >= showComboThreshold)
                {
                    // 🌟 TMP 神级富文本排版：主数字很大，下面的 COMBO 字眼缩小一半！
                    comboText.text = $"{currentCombo}\n<size=40%>COMBO</size>";
                    
                    // 🌟 动效触发：瞬间把 Transform 撑大！
                    transform.localScale = Vector3.one * popScale;
                }
            }

            // 2. 核心顺滑回弹：如果当前比原大小 (1,1,1) 大，就每一帧平滑缩回去
            if (transform.localScale.x > 1f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one, Time.deltaTime * shrinkSpeed);
            }
        }
    }
}