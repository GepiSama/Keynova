using UnityEngine;
using Keynova.Data;
using Keynova.Managers;
using Keynova.Config;

namespace Keynova.Gameplay
{
    // ==========================================
    // 🌟 1. 基类：所有音符的共同祖先
    // ==========================================
    public class NoteEntity : MonoBehaviour
    {
        [Header("核心数据绑定")]  
        public NoteData Data { get; protected set; } 
        public TrackSlot Track { get; set; }         

        protected float currentSpeed;
        protected float targetZ;
        protected float currentZ; 
        
        public bool HasJudged { get; protected set; } 

        public virtual void Initialize(NoteData data)
        {
            Data = data;
            HasJudged = false;
            currentSpeed = PlayerSettingsManager.Instance.GetFinalFallSpeed();
            targetZ = PlayerSettingsManager.Instance.themeConfig.judgeLineZ;
        }

        protected virtual void Update()
        {
            if (Data == null) return;
            UpdateNoteView();
            TimeOutMiss();
        }

        protected virtual void UpdateNoteView()
        {
            if (Conductor.Instance == null) return;

            float currentTime = Conductor.Instance.SongPositionInMilliseconds;
            currentZ = targetZ + (Data.Timing - currentTime) * currentSpeed;
            transform.localPosition = new Vector3(0f, 0f, currentZ);
        }

        protected virtual void TimeOutMiss()
        {
            if (Conductor.Instance == null) return;

            float currentTime = Conductor.Instance.SongPositionInMilliseconds;
            if(currentTime >= Data.Timing + 10000) 
            {
                Recycle();
            } 
        }

        protected virtual void NotHitView() { /* 变灰等视觉处理 */ }
        protected virtual void HitView() { /* 高亮等视觉处理 */ }

        public virtual void NoteJudge(JudgmentType judgment)
        {
            if (HasJudged) return; 
            HasJudged = true;
            
            if (judgment != JudgmentType.Miss)
            {
                // 呼叫裁判局生成特效
                HitVFXUtil.PlayHitEffect(judgment, Track.transform.position);
                ScoreManager.Instance.AddScore(Data, judgment);
                Recycle();
            } 
            else
            {
                ScoreManager.Instance.CurrentCombo = 0;
                NotHitView();
            }
        }

        public virtual void Recycle()
        {
            Destroy(gameObject); 
        }
    }

}
