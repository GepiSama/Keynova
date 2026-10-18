using System.Collections.Generic;
using UnityEngine;
using Keynova.Data;
using Keynova.Config;
using Keynova.Gameplay;

namespace Keynova.Managers
{
    /// <summary>
    /// 轨道状态大管家：专职处理运行时的轨道逻辑与轨道间通信
    /// </summary>
    public class TrackManager : MonoBehaviour
    {
        public static TrackManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        // ==========================================
        // 🌟 轨道间通信与状态修改
        // ==========================================

        /// <summary>
        /// 判定成功后，向相邻轨道广播物理与逻辑时间标记 (双重防胖手指标记)
        /// </summary>
        public void BroadcastMarkToNeighbors(TrackSlot sourceTrack, NoteData noteData)
        {
            // 1. 获取该轨道的所有合法物理邻居
            List<Vector2Int> adjCoords = AdjacentKeyDictionary.GetAdjacentKeys(sourceTrack.GridX, sourceTrack.GridY); 
            
            foreach (var adj in adjCoords)
            {
                // 2. 从场地球场管理器中精准抓取邻居的 TrackSlot 容器
                TrackSlot adjTrack = PlayfieldManager.Instance.TrackGrid[adj.x][adj.y];
                
                // 3. 注入“防误触疫苗”：
                // 告诉邻居：“我刚才在这个物理时间，打掉了这个逻辑时间的音符，你们如果在这个时间点附近被按了，别抢我的功劳/别算错音符！”
                adjTrack.markedNoteTime = noteData.Timing;
                adjTrack.markedHitTime = sourceTrack.lastHitTime;
            }
        }
        
        // （未来如果你想把 TrackGrid 的维护权从 PlayfieldManager 移交过来，
        // 或者增加“轨道变色闪烁”、“轨道封锁”之类的玩法，都可以写在这个类里）
    }
}
