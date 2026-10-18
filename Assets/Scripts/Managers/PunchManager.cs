using System.Collections.Generic;
using UnityEngine;
using Keynova.Data;
using Keynova.Config;
using Keynova.Managers;

namespace Keynova.Gameplay
{
    /// <summary>
    /// Punch 管理器：负责流式泛洪建组与双指针判定窗口维护
    /// </summary>
    public class PunchManager : MonoBehaviour
    {
        public static PunchManager Instance { get; private set; }

        [Header("双指针判定窗口")]
        // 全局所有的 Punch 组列表 (按时间顺序排列)
        public List<PunchGroup> ActiveGroups = new List<PunchGroup>();

        // 左开右闭区间指针：(leftIndex, rightIndex] 代表当前处于判定活跃状态的组
        private int leftIndex = -1;
        private int rightIndex = -1;

        [Header("流式分组缓冲区")]
        private List<NoteEntity> currentTimingBuffer = new List<NoteEntity>();
        private int currentBufferTiming = -1;
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        // ========================================================
        // 阶段一：流式 BFS 泛洪分组 (由分发系统调用)
        // ========================================================

        /// <summary>
        /// 将一个 Punch 音符送入缓冲区。如果检测到时间戳变化，则自动 Flush
        /// </summary>
        public void AddPunchNote(NoteEntity entity)
        {
            // 当时间戳发生变化时，立刻对缓冲区内的上一批同时间音符进行 BFS 泛洪建组
            if (currentBufferTiming != -1 && entity.Data.Timing != currentBufferTiming)
            {
                FlushBufferToGroups();
            }

            currentBufferTiming = entity.Data.Timing;
            currentTimingBuffer.Add(entity);
        }

        /// <summary>
        /// 核心算法：将缓冲区内的离散音符通过相邻关系合并为多个 PunchGroup
        /// </summary>
        public void FlushBufferToGroups()
        {
            if (currentTimingBuffer.Count == 0) return;

            // 1. 初始化临时网格，用于 BFS 搜索 (1~5行，最大12+列)
            NoteEntity[,] grid = new NoteEntity[6, 15]; 
            bool[,] tag = new bool[6, 15];

            // 2. 将当前批次的 Punch 音符铺入网格
            foreach (var entity in currentTimingBuffer)
            {
                grid[entity.Data.GridX, entity.Data.GridY] = entity;
            }

            int timing = currentBufferTiming;

            // 3. 嵌套循环扫描网格，寻找连通块 (BFS)
            for (int r = 1; r <= GameConstants.TRACK_TOTAL_ROWS; r++) 
            {
                int colLimit = GameConstants.TRACK_ROW_COUNTS[r]; //
                for (int c = 1; c <= colLimit; c++) 
                {
                    // 发现未标记的 Punch 音符，即为一个新连通块的起点
                    if (grid[r, c] != null && tag[r, c] == false)
                    {
                        PunchGroup newGroup = new PunchGroup(timing);
                        Queue<Vector2Int> queue = new Queue<Vector2Int>();

                        queue.Enqueue(new Vector2Int(r, c)); 
                        tag[r, c] = true;

                        // BFS 蔓延
                        while (queue.Count > 0)
                        {
                            Vector2Int curr = queue.Dequeue();
                            NoteEntity currEntity = grid[curr.x, curr.y];

                            newGroup.AddMember(currEntity); 

                            // 🌟 关键：调用我们刚写好的空间导航字典！
                            List<Vector2Int> neighbors = AdjacentKeyDictionary.GetAdjacentKeys(curr.x, curr.y);

                            foreach (var nb in neighbors)
                            {
                                // 安全校验与连通判定
                                if (grid[nb.x, nb.y] != null && tag[nb.x, nb.y] == false)
                                {
                                    tag[nb.x, nb.y] = true;
                                    queue.Enqueue(nb);
                                }
                            }
                        }

                        // 连通块探索完毕，加入全局待判定列表
                        ActiveGroups.Add(newGroup); 
                    }
                }
            }

            // 清空缓冲区，等待下一个时间戳
            currentTimingBuffer.Clear();
        }

        // ========================================================
        // 阶段二：双指针窗口维护
        // ========================================================
        /// <summary>
        /// 纯粹的窗口维护：只负责移动左右指针，并把掉出左边界的组“静默放生”
        /// </summary>
        public void UpdateSlidingWindow(int dpsTime)
        { 
            // 1. 扩展右指针：将即将到来的组纳入窗口
            while (rightIndex + 1 < ActiveGroups.Count && 
                   ActiveGroups[rightIndex + 1].Timing <= dpsTime + 50) 
            {
                rightIndex++;
            }
            
            // 2. 收缩左指针：将彻底超时的组踢出窗口
            while (leftIndex + 1 <= rightIndex && 
                   ActiveGroups[leftIndex + 1].Timing < dpsTime - GameConstants.MAX_JUDGE_DELAY) 
            {
                PunchGroup outGroup = ActiveGroups[leftIndex + 1];
                
                // 🌟 踢出窗口时，如果还没结算，说明它彻底被漏掉了，就地放生
                if (!outGroup.IsSettled)
                {
                    outGroup.MarkSettled(); 
                }
                
                leftIndex++;
            }
        }
        /// <summary>
        /// 纯粹的业务结算：只负责遍历当前窗口内的组，判断是否撞线及格
        /// </summary>
        public void SettlePunchGroupInWindow(int dpsTime) // 🌟 重点：补上这个 dpsTime 参数！
        {
            // 轮询当前窗口内 (leftIndex, rightIndex] 的活跃组
            for (int i = leftIndex + 1; i <= rightIndex; i++)
            {
                PunchGroup group = ActiveGroups[i];
                if (group.IsSettled) continue;

                // 🌟 撞线时刻！逻辑时间超过判定线 (-20ms 容差)
                if (dpsTime >= group.Timing - 20)
                {
                    if (group.IsHalfReached)
                    {
                        // 达标了，呼叫裁判局执行升华！
                        JudgementManager.Instance.ExecutePunchGroupSuccess(group);
                    }
                    else if (dpsTime >= group.Timing + NoteUtil.GetMaxBackWindow(group.Members[0])) 
                    {
                        // 没达标，直接放生，把命交给音符自己的 TimeOutMiss
                        group.MarkSettled();
                        Debug.Log($"<color=#FF4444>[PunchManager] 💔 组 {group.Timing} 撞线失败，静默放生！</color>");
                    }
                }
            }
        }
    }
}
