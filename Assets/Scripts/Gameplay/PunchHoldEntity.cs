using UnityEngine;
using Keynova.Data;
using Keynova.Managers;
using Keynova.Config;

namespace Keynova.Gameplay
{
    
    public class PunchHoldEntity : HoldEntity, IPunchable
    {
        public PunchGroup CurrentPunchGroup { get; set; }

        public override void Initialize(NoteData data)
        {
            base.Initialize(data); 
            CurrentPunchGroup = null; 
        }

        public override void NoteJudge(JudgmentType judgment)
        {
            if (JudgedCount >= totalCount) return;
            // 头判才上报组委会
            if (JudgedCount == 0 && CurrentPunchGroup != null)
            {
                CurrentPunchGroup.ReportHit(this, judgment);
            }
            base.NoteJudge(judgment);
        }
    }
}