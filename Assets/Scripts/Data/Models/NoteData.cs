using System;

namespace Keynova.Data
{
    [Serializable]
    public class NoteData
    {
        public int ID;          
        public NoteType Type;   
        public int Timing;      
        public int GridX;       
        public int GridY;       
        public int HitSound;    
        public bool IsBreak;    

        public int JudgePointGap;
        // 🌟 统一使用 EndTiming，默认为 -1 代表不是长条
        public int EndTiming = -1; 
    }
}