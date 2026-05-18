using UnityEngine;
using Keynova.Data;
using Keynova.Managers;
using Keynova.Config;

namespace Keynova.Gameplay
{
    // ==========================================
    // 数学判定工具类
    // ==========================================
    public static class JudgeUtil
    {
        public static JudgmentType EvaluateHitJudgement(NoteData note, int timestamp)
        {
            int timeDiff = timestamp - note.Timing;
            NoteProfile profile = PlayerSettingsManager.Instance.NoteProfileConfig.GetProfile(note.Type);

            if (profile.PerfectP.IsHit(timeDiff)) return JudgmentType.PerfectP;
            if (profile.Perfect.IsHit(timeDiff)) return JudgmentType.Perfect;
            if (profile.Good.IsHit(timeDiff)) return JudgmentType.Good;

            return JudgmentType.Miss;
        }

        public static bool IsWithinHitWindow(NoteEntity noteEntity, int timeStamp)
        {
            int timeDiff = timeStamp - noteEntity.Data.Timing;
            NoteProfile profile = PlayerSettingsManager.Instance.NoteProfileConfig.GetProfile(noteEntity.Data.Type);

            bool isInStandardWindow = profile.PerfectP.IsHit(timeDiff) || 
                                      profile.Perfect.IsHit(timeDiff) || 
                                      profile.Good.IsHit(timeDiff);

            if (isInStandardWindow) return true;

            if (noteEntity is HoldEntity hold)
            {
                if (timeStamp <= hold.Data.EndTiming && timeDiff >=0)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool CanBeBestNote(TrackSlot track, NoteEntity noteEntity)
        {
            if (track.markedHitTime == -1 && track.markedNoteTime == -1) return true;

            int physicalDiff = Mathf.Abs(track.markedHitTime - track.lastHitTime);
            int logicalDiff = Mathf.Abs(track.markedNoteTime - noteEntity.Data.Timing);

            if (NoteUtil.IsUnjudgedHoldBody(noteEntity, track.lastHitTime))
            {
                logicalDiff = 0;
                physicalDiff = 0;
            }

            

            if (physicalDiff <= GameConstants.FAT_FINGER_LIMIT && logicalDiff <= GameConstants.MAX_CHORD_INTERVAL) 
                return true;

            if (physicalDiff > GameConstants.FAT_FINGER_LIMIT) 
                return true;

            return false;
        }
    }

    // ==========================================
    // 音符状态工具类 (🌟 修复括号嵌套问题)
    // ==========================================
    public static class NoteUtil
    {
        public static bool IsPunchType(NoteType type)
        {
            return type == NoteType.Punch || type == NoteType.PunchHold;
        }

        public static int GetMaxBackWindow(NoteEntity note)
        {
            NoteProfile profile = PlayerSettingsManager.Instance.NoteProfileConfig.GetProfile(note.Data.Type);
            int max = 0;
            if (profile.PerfectP.Enabled) max = Mathf.Max(max, profile.PerfectP.Back);
            if (profile.Perfect.Enabled)  max = Mathf.Max(max, profile.Perfect.Back);
            if (profile.Good.Enabled)     max = Mathf.Max(max, profile.Good.Back);
            return max;
        }

        public static bool IsNoteOutTime(NoteEntity note, int dpsTime) 
        { 
            if (note is HoldEntity hold) 
            {
                return dpsTime > hold.Data.EndTiming;
            }
            return dpsTime > note.Data.Timing + GetMaxBackWindow(note);
        }

        public static bool IsHoldHeadOutTime(HoldEntity hold, int dpsTime) 
        {
            return dpsTime > hold.Data.Timing + GetMaxBackWindow(hold);
        }

        public static bool IsUnjudgedHoldBody(NoteEntity note, int timeStamp)
        {
            if (note is HoldEntity hold)
            {
                int maxBackWindow = GetMaxBackWindow(hold);
                
                // 制作人极简法则：只要你还在 Pending 队列里没死，并且时间已经过了头部的判定容差！
                // (不需要查 isHolding，也不需要查 JudgedCount，因为只要在 Pending 里就代表没被激活过)
                return timeStamp > hold.Data.Timing + maxBackWindow && 
                       timeStamp <= hold.Data.EndTiming;
            }
            return false;
        }
    }
}