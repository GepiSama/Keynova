using UnityEngine;
using Keynova.Data;
using Keynova.Managers;
using Keynova.Config;

namespace Keynova.Gameplay
{
    
    public class HoldEntity : NoteEntity
    {
        public bool isHolding;
        public int nextJudgePoint;
        public int totalCount;
        public int frontWindow;
        public int backWindow;
        
        public int JudgedCount { get; private set; } 

        public override void Initialize(NoteData data)
        {
            base.Initialize(data); 

            JudgedCount = 0;
            nextJudgePoint = data.Timing;
            isHolding = false;
            frontWindow = 15;
            
            // 🌟 终极护盾：防止谱面配置失误导致 Unity 卡死！
            int safeGap = Mathf.Max(1, data.JudgePointGap); 
            
            backWindow = Mathf.Max(300, safeGap);
            totalCount = (Data.EndTiming - Data.Timing - 1) / safeGap + 1;
            float initialLength = (Data.EndTiming - Data.Timing) * currentSpeed;
            transform.localScale = new Vector3(transform.localScale.x, transform.localScale.y, initialLength);
            GenerateNextJudgePoint();
        }
        
        public void GenerateNextJudgePoint() 
        {
            int safeGap = Mathf.Max(1, Data.JudgePointGap); // 🌟 安全步长
            if(nextJudgePoint == -1 || nextJudgePoint + safeGap >= Data.EndTiming) 
            {
                nextJudgePoint = -1;
                return;
            }
            nextJudgePoint += safeGap;
        }

        protected override void UpdateNoteView()
        {
            if (Conductor.Instance == null) return;

            float currentTime = Conductor.Instance.SongPositionInMilliseconds;
            
            if(isHolding)
            {
                transform.localPosition = new Vector3(0f, 0f, targetZ);
                float currentLength = Mathf.Max(0f, (Data.EndTiming - currentTime) * currentSpeed);
                transform.localScale = new Vector3(transform.localScale.x, transform.localScale.y, currentLength);
                
                if(TrackUtil.IsTrackOrAdjacentHeld(Track.GridX, Track.GridY)) {
                    HitView();
                } else {
                    NotHitView();
                }
            }
            else 
            {
                if(JudgedCount >= 1) {
                    NotHitView();
                }
                base.UpdateNoteView();
            }
        }

        protected override void TimeOutMiss()
        {
            if (Conductor.Instance == null) return;

            float currentTime = Conductor.Instance.SongPositionInMilliseconds;
            if(isHolding) {
                // 给 JudgementManager 留出处理最后一个判定点的时间，
                // 不要刚过 EndTiming 就抢在判定循环之前销毁对象。
                if(currentTime > Data.EndTiming + 1000f) Recycle();
            } else {
                if(currentTime > Data.EndTiming + 10000) Recycle();
            }
        }

        public override void NoteJudge(JudgmentType judgment)
        {
            if (JudgedCount >= totalCount) return; 
            JudgedCount++;

            if (judgment != JudgmentType.Miss)
            {
                HitVFXUtil.PlayHitEffect(judgment, Track.transform.position);
                ScoreManager.Instance.AddScore(Data, judgment);
                

            }
            else
            {
                ScoreManager.Instance.CurrentCombo = 0;
            }
        }
    }

}
