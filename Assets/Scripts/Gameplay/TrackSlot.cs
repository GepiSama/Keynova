using System.Collections.Generic;
using UnityEngine;

namespace Keynova.Gameplay
{
    public class TrackSlot : MonoBehaviour
    {
        [Header("轨道坐标")]
        public int GridX { get; private set; }
        public int GridY { get; private set; }

        [Header("输入与防误触状态")]
        public int lastHitTime = -1;
        public int markedHitTime = -1;
        public int markedNoteTime = -1;

        [Header("🌟 大一统双容器 🌟")]
        // 所有待判定的音符 (Tap, Drag, Hold头, Punch) 都在这里排队
        public List<NoteEntity> PendingNotes{ get; private set; } = new List<NoteEntity>();
        // 只有被成功激活按压的 Hold/PunchHold 才会升维进入这里
        public List<HoldEntity> ActivatedHolds { get; private set; } = new List<HoldEntity>();

        public void Initialize(int x, int y)
        {
            GridX = x;
            GridY = y;
            Clear(); 
        }

        public void Clear()
        {
            PendingNotes.Clear();
            ActivatedHolds.Clear();
            lastHitTime = -1;
            markedHitTime = -1;
            markedNoteTime = -1;
        }
    }
}