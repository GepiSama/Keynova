using System.Collections.Generic;
using UnityEngine;

namespace Keynova.Config
{
    /// <summary>
    /// 相邻按键字典 (静态查表库)
    /// 基于交错网格 (Staggered Grid) 几何规律在内存中自动生成
    /// </summary>
    public static class AdjacentKeyDictionary
    {
        // 核心字典缓存
        public static readonly Dictionary<Vector2Int, List<Vector2Int>> Map = new Dictionary<Vector2Int, List<Vector2Int>>();

        // 静态构造函数：在程序第一次调用这个类时，会自动执行且只执行一次！
        static AdjacentKeyDictionary()
        {
            InitializeMap();
        }

        private static void InitializeMap()
        {
            // 针对 1~4 行使用交错网格算法生成 (第5行空格键特殊处理)
            for (int r = 1; r <= GameConstants.TRACK_TOTAL_ROWS; r++)
            {
                int colCount = GameConstants.TRACK_ROW_COUNTS[r];
                for (int c = 1; c <= colCount; c++)
                {
                    Vector2Int current = new Vector2Int(r, c);
                    List<Vector2Int> neighbors = new List<Vector2Int>();

                    // 根据你的错位排版设计，提取出的六个物理相邻方向
                    Vector2Int[] potentialNeighbors = new Vector2Int[]
                    {
                        new Vector2Int(r, c - 1),     // 左侧
                        new Vector2Int(r, c + 1),     // 右侧
                        new Vector2Int(r - 1, c),     // 左上方
                        new Vector2Int(r - 1, c + 1), // 右上方
                        new Vector2Int(r + 1, c - 1), // 左下方
                        new Vector2Int(r + 1, c)      // 右下方
                    };

                    foreach (var nb in potentialNeighbors)
                    {
                        // 边界安全校验：确保推算出的邻居没有越界
                        // (注：这里将行限制在 1~4，排除了第 5 行，因为第 5 行不参与上方网格的连通)
                        if (nb.x >= 1 && nb.x <= 4 && nb.y >= 1 && nb.y <= GameConstants.TRACK_ROW_COUNTS[nb.x])
                        {
                            neighbors.Add(nb);
                        }
                    }

                    Map[current] = neighbors;
                }
            }

            // 特殊处理第 5 行 (空格键)：严格遵循你文档中的设计，它是一个独立的孤岛
            Map[new Vector2Int(5, 1)] = new List<Vector2Int>();

            Debug.Log("<color=#00FFFF>[Config] 相邻按键拓扑字典生成完毕！</color>");
        }

        /// <summary>
        /// 提供给 PunchManager 和 JudgeSystem 调用的标准查询接口
        /// </summary>
        public static List<Vector2Int> GetAdjacentKeys(int r, int c)
        {
            Vector2Int key = new Vector2Int(r, c);
            if (Map.TryGetValue(key, out List<Vector2Int> neighbors))
            {
                return neighbors;
            }
            
            // 如果查不到（比如传入了非法坐标），安全返回空列表，防止引发空指针异常
            return new List<Vector2Int>();
        }
    }
}