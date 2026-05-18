using UnityEngine;
using Keynova.Data;
using System.Collections.Generic;

namespace Keynova.Config
{
    [CreateAssetMenu(fileName = "DefaultNoteProfile", menuName = "Keynova/Note Profile Config")]
    public class NoteProfileConfig : ScriptableObject
    {
        public List<NoteProfile> Profiles = new List<NoteProfile>();

        private Dictionary<NoteType, NoteProfile> _cache;

        public void InitializeCache()
        {
            _cache = new Dictionary<NoteType, NoteProfile>();
            foreach (var profile in Profiles)
            {
                if (!_cache.ContainsKey(profile.NoteType))
                {
                    _cache.Add(profile.NoteType, profile);
                }
            }
        }

        public NoteProfile GetProfile(NoteType type)
        {
            if (_cache != null && _cache.TryGetValue(type, out NoteProfile profile))
            {
                return profile;
            }
            Debug.LogError($"[配置读取] 缺少 {type} 的档案配置！");
            return default;
        }
    }
}