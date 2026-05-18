using System.Collections.Generic;
using UnityEngine;
using Keynova.Data;

namespace Keynova.Gameplay
{
    public class PunchGroup
    {
        public int Timing { get; private set; } 
        public List<NoteEntity> Members { get; private set; } = new List<NoteEntity>();
        public int RequiredHits => Mathf.CeilToInt(Members.Count / 2.0f);
        public int CurrentHits { get; private set; } = 0;

        public bool IsHalfReached => (CurrentHits >= RequiredHits);
        public bool IsSettled { get; private set; } = false;

        public JudgmentType WorstJudgment { get; private set; } = JudgmentType.PerfectP;

        public PunchGroup(int timing) { Timing = timing; }

        public void AddMember(NoteEntity entity)
        {
            Members.Add(entity);
            if(entity is IPunchable p) p.CurrentPunchGroup = this; 
        }

        public void ReportHit(NoteEntity hitEntity, JudgmentType hitJudgment)
        {
            if (IsSettled) return;
            CurrentHits++;
            if ((int)hitJudgment > (int)WorstJudgment) WorstJudgment = hitJudgment;
        }

        public void MarkSettled() { IsSettled = true; }
    }
}