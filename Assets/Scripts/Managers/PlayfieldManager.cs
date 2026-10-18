using UnityEngine;
using Keynova.Config;
using Keynova.Gameplay; // 🌟 新增：必须引入这个命名空间才能找到 TrackSlot

namespace Keynova.Managers
{
    public class PlayfieldManager : MonoBehaviour
    {
        public static PlayfieldManager Instance { get; private set; }

        [Header("场地配置")]
        public GameObject keyPrefab;

        // 【核心容器升级】：不再是光秃秃的 Transform，而是充满力量的 TrackSlot！
        // 🌟 完美映射：TrackGrid[GridX][GridY] -> [行][列]
        public TrackSlot[][] TrackGrid { get; private set; }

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
            GeneratePlayfield();
        }

        private void GeneratePlayfield()
        {
            if (keyPrefab == null) return;
            
            var config = PlayerSettingsManager.Instance.themeConfig;
            
            // 融合系统与玩家的最终宽度
            float finalKeyWidth = PlayerSettingsManager.Instance.GetFinalKeyWidth(); 
            float keyHeight = finalKeyWidth * config.keyLWRatio;
            float unitX = finalKeyWidth + config.keyGap;
            float unitY = keyHeight + config.keyGap;

            // 🌟 容器类型全部升级为 TrackSlot
            // 初始化二维数组，容量多加 1，实现从下标 1 开始访问
            TrackGrid = new TrackSlot[6][];
            TrackGrid[1] = new TrackSlot[13]; // 第1行：12列，容量设为13
            TrackGrid[2] = new TrackSlot[12]; // 第2行：11列，容量设为12
            TrackGrid[3] = new TrackSlot[11]; // 第3行：10列，容量设为11
            TrackGrid[4] = new TrackSlot[10]; // 第4行：9列，容量设为10
            TrackGrid[5] = new TrackSlot[2];  // 第5行：空格键单列，容量设为2

            int[] rowCounts = { 0, 12, 11, 10, 9 }; // 0号位占位符

            // 1. 生成 1~4 行
            // 🌟 r 即 Row (也是我们的 GridX)
            for (int r = 1; r <= 4; r++)
            {
                int count = rowCounts[r];
                float yPos = (GameConstants.ROW_START_OFFSET_Y - (r - 1)) * unitY; 

                // 🌟 c 即 Column (也是我们的 GridY)
                for (int c = 1; c <= count; c++)
                {
                    float xPos = ((c - 1) - count / 2.0f + 0.5f) * unitX;
                    // 生成时，把 r(GridX) 和 c(GridY) 传给赛道！
                    TrackGrid[r][c] = CreateTrackSlot(xPos, yPos, finalKeyWidth, keyHeight, $"Track_{r}_{c}", r, c);
                }
            }

            // 2. 生成空格键 (第5行，第1列)
            float spaceWidth = GameConstants.SPACE_KEY_WIDTH_MULT * unitX - config.keyGap;
            float spaceY = GameConstants.SPACE_KEY_Y_MULT * unitY;
            // 空格键的坐标是 GridX=5, GridY=1
            TrackGrid[5][1] = CreateTrackSlot(0f, spaceY, spaceWidth, keyHeight, "Track_5_1_Space", 5, 1);

            Debug.Log("<color=#00FF00>[Playfield] 强力轨道(TrackSlot)容器树构建完毕！完美支持 [行][列] 直接索引访问。</color>");
        }

        /// <summary>
        /// 创建轨道容器，挂载 TrackSlot 并注入坐标灵魂
        /// </summary>
        private TrackSlot CreateTrackSlot(float x, float y, float width, float height, string name, int gridX, int gridY)
        {
            // 1. 创建纯净的轨道空物体
            GameObject trackObj = new GameObject(name);
            trackObj.transform.SetParent(this.transform);
            trackObj.transform.localPosition = new Vector3(x, y, 0f);

            // 🌟 2. 挂载极其核心的 TrackSlot 脚本，并完成初始化！
            TrackSlot slot = trackObj.AddComponent<TrackSlot>();
            slot.Initialize(gridX, gridY);

            // 3. 实例化视觉按键，作为轨道的子物体
            GameObject keyObj = Instantiate(keyPrefab, trackObj.transform);
            keyObj.transform.localPosition = Vector3.zero; // 贴合轨道中心
            keyObj.transform.localScale = new Vector3(width, height, PlayerSettingsManager.Instance.themeConfig.keyThickness);
            
            // 返回被赋魂的 TrackSlot
            return slot; 
        }
    }
}
