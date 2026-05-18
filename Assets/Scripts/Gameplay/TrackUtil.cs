using System.Collections.Generic;
using UnityEngine;
using Keynova.Config;
using Keynova.Managers;

namespace Keynova.Gameplay
{
    /// <summary>
    /// 轨道状态查询工具类：隔离输入系统与判定系统的边界
    /// </summary>
    public static class TrackUtil
    {
        /// <summary>
        /// 精准检测：某行某列当前是否处于“被持续按住”的状态
        /// </summary>
        public static bool IsHoldingByGridXY(int gridX, int gridY)
        {
            return InputManager.Instance.IsKeyHeld(gridX, gridY);
        }

        /// <summary>
        /// 宽容检测 (防误触/宽泛按压)：只要自己或者任何一个邻居被按住了，就返回 true！
        /// </summary>
        public static bool IsTrackOrAdjacentHeld(int gridX, int gridY)
        {
            // 1. 先查本轨道有没有被按住
            if (IsHoldingByGridXY(gridX, gridY)) return true;

            // 2. 本轨道没按住？没关系，查查所有的邻居！
            List<Vector2Int> adjCoords = AdjacentKeyDictionary.GetAdjacentKeys(gridX, gridY);
            foreach (var adj in adjCoords)
            {
                if (IsHoldingByGridXY(adj.x, adj.y)) return true;
            }

            // 3. 连邻居都没按，那是真没按了
            return false;
        }
    }
}