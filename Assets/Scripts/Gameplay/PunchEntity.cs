using UnityEngine;
using Keynova.Data;
using Keynova.Managers;
using Keynova.Config;

namespace Keynova.Gameplay
{
    
    public class PunchEntity : NoteEntity, IPunchable
    {
        public PunchGroup CurrentPunchGroup { get; set; }

        public override void Initialize(NoteData data)
        {
            base.Initialize(data);
            CurrentPunchGroup = null;
        }

        public override void NoteJudge(JudgmentType judgment)
        {
            if (HasJudged) return;
            if (CurrentPunchGroup != null) CurrentPunchGroup.ReportHit(this, judgment);
            base.NoteJudge(judgment);
        }
    }

    
}