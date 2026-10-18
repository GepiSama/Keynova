using UnityEngine;
using Keynova.Data;
using Keynova.Config;
using Keynova.Gameplay; 

namespace Keynova.Managers
{
    public class NoteSpawner : MonoBehaviour
    {
        public static NoteSpawner Instance { get; private set; }

        public ChartLoader chartLoader;
        
        public GameObject tapPrefab;
        public GameObject dragPrefab;
        public GameObject holdPrefab; 
        public GameObject punchPrefab;
        // 🌟 修正为与 switch 匹配的名字
        public GameObject punchHoldPrefab; 
        
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            Invoke(nameof(SpawnAllNotes), PlayerSettingsManager.Instance.themeConfig.noteSpawnDelay);
        }

        private void SpawnAllNotes()
        {
            var config = PlayerSettingsManager.Instance.themeConfig;
            ChartData chart = chartLoader.CurrentChart;
            if (chart == null || chart.HitObjects.Count == 0) return;

            chart.HitObjects.Sort((a, b) => a.Timing.CompareTo(b.Timing));
            bool hasPunchThisSong = false;

            foreach (NoteData noteData in chart.HitObjects)
            {
                if (noteData.GridX < 1 || noteData.GridX > GameConstants.TRACK_TOTAL_ROWS || noteData.GridY < 1 || noteData.GridY > GameConstants.TRACK_ROW_COUNTS[noteData.GridX]) continue;

                TrackSlot targetTrack = PlayfieldManager.Instance.TrackGrid[noteData.GridX][noteData.GridY];
                if (targetTrack == null) continue;

                GameObject prefabToSpawn = GetPrefabForNoteType(noteData.Type);
                if (prefabToSpawn == null) continue;
                
                GameObject noteObj = Instantiate(prefabToSpawn, targetTrack.transform, false);
                noteObj.GetComponent<NoteEntity>().Track = targetTrack;
                
                if (targetTrack.transform.childCount > 0)
                {
                    Vector3 realTrackScale = targetTrack.transform.GetChild(0).localScale;
                    noteObj.transform.localScale = new Vector3(realTrackScale.x, realTrackScale.y, config.keyThickness);
                }
                else
                {
                    noteObj.transform.localScale = new Vector3(config.baseKeyWidth, config.baseKeyWidth * config.keyLWRatio, config.keyThickness);
                }
                
                NoteEntity entity = noteObj.GetComponent<NoteEntity>();
                entity.Initialize(noteData);

                targetTrack.PendingNotes.Add(entity);
                entity.Track = targetTrack;

                if (IsPunchNote(noteData.Type))
                {
                    PunchManager.Instance.AddPunchNote(entity);
                    hasPunchThisSong = true;
                }
            }

            if (hasPunchThisSong && PunchManager.Instance != null)
            {
                PunchManager.Instance.FlushBufferToGroups();
            }   
        }
        
        private GameObject GetPrefabForNoteType(NoteType type)
        {
            switch (type)
            {
                case NoteType.Tap:           return tapPrefab;
                case NoteType.Drag:          return dragPrefab;
                case NoteType.Hold:       return holdPrefab;
                case NoteType.Punch:         return punchPrefab;
                case NoteType.PunchHold:     return punchHoldPrefab; // 🌟 名字统一
                default: return tapPrefab;
            }
        }

        private bool IsPunchNote(NoteType type)
        {
            return type == NoteType.Punch || type == NoteType.PunchHold;
        }
    }
}
