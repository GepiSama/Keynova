using System.Collections.Generic;
using UnityEngine;
using Keynova.Data;
using Keynova.Config;
using Keynova.Gameplay;

namespace Keynova.Managers
{
    public class JudgementManager : MonoBehaviour
    {
        public static JudgementManager Instance { get; private set; }
        
        // 🌟 性能之神：把局部数组提成全局缓存，终结每帧 GC！
        private bool[,] visitedHoldsBuffer = new bool[10, 20];

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void Update()
        {
            if (PlayfieldManager.Instance == null || PlayfieldManager.Instance.TrackGrid == null) return;
            if (Conductor.Instance == null) return;

            int dpsTime = (int)Conductor.Instance.SongPositionInMilliseconds;

            if (PunchManager.Instance != null) PunchManager.Instance.UpdateSlidingWindow(dpsTime);

            GlobalGarbageCollection(dpsTime);
            
            Judge(dpsTime);

            if (PunchManager.Instance != null) PunchManager.Instance.SettlePunchGroupInWindow(dpsTime);
        }

        private void GlobalGarbageCollection(int dpsTime)
        {
            for (int r = 1; r <= GameConstants.TRACK_TOTAL_ROWS; r++)
            {
                int colLimit = GameConstants.TRACK_ROW_COUNTS[r];
                for (int c = 1; c <= colLimit; c++)
                {
                    TrackSlot track = PlayfieldManager.Instance.TrackGrid[r][c];
                    CleanUpList(track.PendingNotes, dpsTime); 

                }
            }
        }

        private void CleanUpList(List<NoteEntity> list, int dpsTime)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var top = list[i];
                if (top == null) { list.RemoveAt(i); i--; continue; }
                if (top.Data.Timing > dpsTime) break;
                if (top is DragEntity drag)
                {
                    if (NoteUtil.IsNoteOutTime(drag, dpsTime))
                    {
                        drag.NoteJudge(JudgmentType.Miss); 
                        list.RemoveAt(i); i--;
                    }
                    else
                    {
                        if (JudgeUtil.IsWithinHitWindow(drag, dpsTime))
                        {
                            if (TrackUtil.IsTrackOrAdjacentHeld(drag.Data.GridX, drag.Data.GridY))
                            {
                                drag.NoteJudge(JudgmentType.PerfectP);
                                list.RemoveAt(i); i--;
                            }
                        }
                    }
                    
                } else 
                if (top is HoldEntity hold)
                {
                    ClearOutTimeJudgePoint(hold, dpsTime);
                    if (NoteUtil.IsHoldHeadOutTime(hold, dpsTime) && hold.JudgedCount == 0)
                    {
                        hold.NoteJudge(JudgmentType.Miss);
                    }
                    if (NoteUtil.IsNoteOutTime(hold, dpsTime)) 
                    {
                        list.RemoveAt(i); i--;
                    }
                }
                else 
                {
                    if (NoteUtil.IsNoteOutTime(top, dpsTime))
                    {
                        top.NoteJudge(JudgmentType.Miss); 
                        list.RemoveAt(i); i--;
                    }
                }
            }
        }

        private void ClearOutTimeJudgePoint(HoldEntity hold, int dpsTime) 
        {
            while (hold.nextJudgePoint != -1 && dpsTime > hold.nextJudgePoint + hold.backWindow)
            {
                hold.NoteJudge(JudgmentType.Miss);
                hold.GenerateNextJudgePoint();
            }
        }

        private void Judge(int dpsTime)
        {
            List<TrackSlot> activeTracks = GetSortedActiveTracks();

            foreach (var track in activeTracks)
            {
                NoteEntity bestNote = null;
                TrackSlot targetTrack = null;
                int minTimeDiff = int.MaxValue; 
                bool isFatFinger = false; 

                EvaluateTrackQueue(track, track, dpsTime, ref bestNote, ref targetTrack, ref minTimeDiff, ref isFatFinger);

                List<Vector2Int> adjCoords = AdjacentKeyDictionary.GetAdjacentKeys(track.GridX, track.GridY); 
                foreach (var adj in adjCoords)
                {
                    TrackSlot adjTrack = PlayfieldManager.Instance.TrackGrid[adj.x][adj.y];
                    EvaluateTrackQueue(adjTrack, track, dpsTime, ref bestNote, ref targetTrack, ref minTimeDiff, ref isFatFinger);
                }

                if (bestNote == null && isFatFinger)
                {
                    track.lastHitTime = -1; 
                    continue; 
                }

                if (bestNote != null)
                {
                    JudgmentType finalJudge = JudgeUtil.EvaluateHitJudgement(bestNote.Data, track.lastHitTime);
                    bool isLenientCatch = NoteUtil.IsUnjudgedHoldBody(bestNote, track.lastHitTime);

                    if (finalJudge != JudgmentType.Miss || isLenientCatch)
                    {
                        targetTrack.PendingNotes.Remove(bestNote);

                        if (isLenientCatch)
                        {
                            HoldEntity hold = (HoldEntity)bestNote;
                            hold.isHolding = true; 
                            targetTrack.ActivatedHolds.Add(hold); 
                            Debug.Log($"<color=#FF8800>[JudgeResult] 🎵 长条 {bestNote.Data.ID} 身体接盘成功！</color>");
                        }
                        else
                        {
                            bestNote.NoteJudge(finalJudge); 
                            if (bestNote is HoldEntity hold)
                            {
                                hold.isHolding = true; 
                                targetTrack.ActivatedHolds.Add(hold);
                            }
                        }
                        TrackManager.Instance.BroadcastMarkToNeighbors(track, bestNote.Data);
                    }
                }
                track.lastHitTime = -1;
            }
            
            ProcessAllActiveHolds(dpsTime);
        }

        private void EvaluateTrackQueue(TrackSlot trackToEvaluate, TrackSlot sourceTrack, int dpsTime, 
                                        ref NoteEntity bestNote, ref TrackSlot targetTrack, 
                                        ref int minTimeDiff, ref bool isFatFinger)
        {
            if (trackToEvaluate.PendingNotes.Count > 0)
            {
                var top = trackToEvaluate.PendingNotes[0];
                if (JudgeUtil.IsWithinHitWindow(top, sourceTrack.lastHitTime))
                {
                    if (JudgeUtil.CanBeBestNote(sourceTrack, top)) 
                    {
                        int currentNoteTiming = top.Data.Timing;
                        if (NoteUtil.IsUnjudgedHoldBody(top, sourceTrack.lastHitTime))
                        {
                            currentNoteTiming = sourceTrack.lastHitTime; 
                        }

                        int currentDiff = Mathf.Abs(currentNoteTiming - sourceTrack.lastHitTime);
                        if (currentDiff < minTimeDiff)
                        {
                            bestNote = top; targetTrack = trackToEvaluate; minTimeDiff = currentDiff;
                        }
                        isFatFinger = false;
                    }
                    else { isFatFinger = true; }
                }
            }
        }

        public void ProcessAllActiveHolds(int dpsTime)
        {
            System.Array.Clear(visitedHoldsBuffer, 0, visitedHoldsBuffer.Length); // 🌟 O(1)清空

            for (int r = 1; r <= GameConstants.TRACK_TOTAL_ROWS; r++)
            {
                int colLimit = GameConstants.TRACK_ROW_COUNTS[r];
                for (int c = 1; c <= colLimit; c++)
                {
                    TrackSlot track = PlayfieldManager.Instance.TrackGrid[r][c];

                    if (track.ActivatedHolds.Count > 0 && !visitedHoldsBuffer[r, c])
                    {
                        List<TrackSlot> connectedTracks = new List<TrackSlot>();
                        Queue<Vector2Int> queue = new Queue<Vector2Int>();

                        queue.Enqueue(new Vector2Int(r, c));
                        visitedHoldsBuffer[r, c] = true;

                        while (queue.Count > 0)
                        {
                            var curr = queue.Dequeue();
                            TrackSlot currTrack = PlayfieldManager.Instance.TrackGrid[curr.x][curr.y];
                            connectedTracks.Add(currTrack);

                            var neighbors = AdjacentKeyDictionary.GetAdjacentKeys(curr.x, curr.y);
                            foreach (var nb in neighbors)
                            {
                                if (!visitedHoldsBuffer[nb.x, nb.y])
                                {
                                    TrackSlot nbTrack = PlayfieldManager.Instance.TrackGrid[nb.x][nb.y];
                                    if (nbTrack.ActivatedHolds.Count > 0)
                                    {
                                        visitedHoldsBuffer[nb.x, nb.y] = true; 
                                        queue.Enqueue(nb);
                                    }
                                }
                            }
                        }

                        int requiredHits = Mathf.CeilToInt(connectedTracks.Count / 2.0f);
                        int actualHeldCount = 0;

                        foreach (var t in connectedTracks)
                        {
                            if (TrackUtil.IsTrackOrAdjacentHeld(t.GridX, t.GridY)) actualHeldCount++;
                        }

                        bool isGroupPhysicallyHeld = actualHeldCount >= requiredHits;

                        foreach (var t in connectedTracks)
                        {
                            for (int i = t.ActivatedHolds.Count - 1; i >= 0; i--)
                            {
                                HoldEntity hold = t.ActivatedHolds[i];

                                if (hold == null)
                                {
                                    t.ActivatedHolds.RemoveAt(i);
                                    continue;
                                }

                                bool isFinished = EvaluateHoldTicks(hold, dpsTime, isGroupPhysicallyHeld);

                                if (isFinished) t.ActivatedHolds.RemoveAt(i);
                            }
                        }
                    }
                }
            }
        }

        private bool EvaluateHoldTicks(HoldEntity hold, int dpsTime, bool isPhysicallyHeld)
        {
            while (hold.nextJudgePoint != -1)
            {
                // 1. 如果当前的游标(豆子)还在未来，直接跳出，等时间流逝
                if (dpsTime < hold.nextJudgePoint - hold.frontWindow) 
                {
                    break; 
                }

                // 2. 如果游标已经彻底过期（玩家在这期间松手了，没按住）
                if (dpsTime > hold.nextJudgePoint + hold.backWindow)
                {
                    // 游标推进！这就是你说的“暂时的几个不判定”
                    // 随便它 Miss 也好，不处理也罢，关键是游标必须往前走，绝对不能卡死！
                    hold.NoteJudge(JudgmentType.Miss); 
                    hold.GenerateNextJudgePoint(); 
                    continue; // 继续查下一个豆子，直到追上当前时间
                }

                // 3. 游标正好在判定区间内！
                if (isPhysicallyHeld)
                {
                    if (hold.JudgedCount == 1)
                    {
                        Debug.Log(
                            $"<color=#00FFFF>[Hold] {hold.Data.ID} body start " +
                            $"at {dpsTime}ms (next={hold.nextJudgePoint}ms)</color>");
                    }

                    // 玩家按住了，给分！特效爆！游标往前走！
                    hold.NoteJudge(JudgmentType.PerfectP); 
                    hold.GenerateNextJudgePoint(); 
                    continue; 
                }

                // 4. 在区间内，但是玩家手正松开着：跳出循环，等玩家按，或者等它过期
                break;
            }

            bool finished =
                hold.JudgedCount >= hold.totalCount || hold.nextJudgePoint == -1;

            if (finished)
            {
                Debug.Log(
                    $"<color=#00FFFF>[Hold] {hold.Data.ID} finished " +
                    $"at {dpsTime}ms ({hold.JudgedCount}/{hold.totalCount})</color>");
            }

            return finished;
        }

        public void ExecutePunchGroupSuccess(PunchGroup group)
        {
            foreach (var member in group.Members)
            {
                // 🌟 防身分/防鞭尸核心逻辑：
                // 如果它已经被销毁 (null)，或者它的头部已经被玩家单点处理过了，直接放过！
                bool isAlreadyHandled = member == null || 
                                        (member is HoldEntity h ? h.JudgedCount > 0 : member.HasJudged);
                
                if (isAlreadyHandled) continue;

                TrackSlot targetTrack = PlayfieldManager.Instance.TrackGrid[member.Data.GridX][member.Data.GridY];
                targetTrack.PendingNotes.Remove(member);
                
                member.NoteJudge(group.WorstJudgment);

                if (member is HoldEntity hold)
                {
                    hold.isHolding = true; 
                    targetTrack.ActivatedHolds.Add(hold);
                }
            }
            group.MarkSettled(); 
        }

        private List<TrackSlot> GetSortedActiveTracks()
        {
            List<TrackSlot> activeTracks = new List<TrackSlot>();
            for (int r = 1; r <= GameConstants.TRACK_TOTAL_ROWS; r++)
            {
                for (int c = 1; c <= GameConstants.TRACK_ROW_COUNTS[r]; c++)
                {
                    TrackSlot track = PlayfieldManager.Instance.TrackGrid[r][c];
                    if (track.lastHitTime != -1) activeTracks.Add(track);
                }
            }
            activeTracks.Sort((a, b) => a.lastHitTime.CompareTo(b.lastHitTime));
            return activeTracks;
        }
    }
}
