using System.Collections.Generic;
using UnityEngine;

namespace Keynova.Config
{
    [CreateAssetMenu(fileName = "DefaultKeyMapping", menuName = "Keynova/Key Mapping Config")]
    public class KeyMappingConfig : ScriptableObject
    {
        [System.Serializable]
        public class KeyRow
        {
            [Tooltip("该行的按键列表。严格遵循 1-based 下标，第 0 个元素请留空！")]
            public List<string> Keys = new List<string>();
        }

        [Header("正向映射：轨道坐标 -> 键盘按键")]
        [Tooltip("严格遵循 1-based 下标，第 0 行请留空！")]
        public List<KeyRow> GridToKeyMapping = new List<KeyRow>();

        // 🌟 反向映射缓存：键盘按键 -> 轨道坐标 (r, c)
        private Dictionary<string, Vector2Int> _keyToGridCache;

        public void InitializeCache()
        {
            _keyToGridCache = new Dictionary<string, Vector2Int>(System.StringComparer.OrdinalIgnoreCase);

            for (int r = 1; r < GridToKeyMapping.Count; r++)
            {
                List<string> rowKeys = GridToKeyMapping[r].Keys;
                for (int c = 1; c < rowKeys.Count; c++)
                {
                    string keyName = rowKeys[c];
                    if (!string.IsNullOrEmpty(keyName))
                    {
                        // 假设 Vector2Int 的 x 存行(r)，y 存列(c)。如果你习惯 x存列 y存行，请自行调换
                        _keyToGridCache[keyName] = new Vector2Int(r, c);
                    }
                }
            }
            Debug.Log($"<color=#00FFFF>[Config] 按键映射字典生成完毕！共缓存了 {_keyToGridCache.Count} 个有效按键。</color>");
        }

        public Vector2Int GetGridByKey(string keyName)
        {
            if (_keyToGridCache != null && _keyToGridCache.TryGetValue(keyName, out Vector2Int gridPos))
            {
                return gridPos;
            }
            return new Vector2Int(-1, -1);
        }

        // ==========================================
        // 🌟 新增：坐标 -> 按键名的安全查询接口！
        // ==========================================
        /// <summary>
        /// 提供给 HoldBody 判定的接口：传入网格坐标，返回物理按键名
        /// </summary>
        public string GetKeyNameByGridXY(int gridX, int gridY)
        {
            // 在你的坐标系里，gridY 通常对应行 (Row)，gridX 对应列 (Col)
            int r = gridX;
            int c = gridY;

            // 第一重安全锁：行越界保护
            if (r > 0 && r < GridToKeyMapping.Count)
            {
                List<string> rowKeys = GridToKeyMapping[r].Keys;
                
                // 第二重安全锁：列越界保护
                if (c > 0 && c < rowKeys.Count)
                {
                    string keyName = rowKeys[c];
                    
                    // 确保拿到的是有效的按键字符，转换为小写供 Unity Input 使用
                    if (!string.IsNullOrEmpty(keyName))
                    {
                        return keyName.ToLower(); 
                    }
                }
            }
            // Debug.Log("KeyMapping not found" + gridX + "," + gridY);
            // 查不到或者越界，返回 null
            return null;
        }
    }
}