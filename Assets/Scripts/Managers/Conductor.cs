using UnityEngine;
using UnityEngine.Networking; // 引入网络/本地请求命名空间
using System.IO;              // 引入文件操作命名空间
using System.Collections;     // 引入协程命名空间
using Keynova.Config;

namespace Keynova.Managers
{
    /// <summary>
    /// 全局时间调度中心 (支持外部 MP3 异步加载)
    /// </summary>
    public class Conductor : MonoBehaviour
    {
        public static Conductor Instance { get; private set; }

        [Header("音频组件")]
        public AudioSource musicSource;

        // 记录音乐开始播放那一瞬间的声卡 DSP 时间
        private float dspSongStartTime; 

        // 【核心暴漏变量】：当前音乐播放到了多少毫秒
        public float SongPositionInMilliseconds { get; private set; }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        private void Start()
        {
            // 游戏启动时，不再直接播放，而是开启协程去加载外部音频
            StartCoroutine(LoadExternalAudioAndStart());
        }

        /// <summary>
        /// 核心逻辑：异步读取硬盘文件并解码为音频对象
        /// </summary>
        private IEnumerator LoadExternalAudioAndStart()
        {
            // 1. 构造音频文件绝对路径
            // Application.dataPath 在编辑器中是 Assets，打包后是 Keynova_Data
            // 加上 "/../" 退回到与 Assets 或 .exe 同级的根目录
            string songFolderPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Song"));
            string audioPath = Path.Combine(songFolderPath, "TestSong.mp3");

            // 2. 文件与文件夹存在性校验
            if (!File.Exists(audioPath))
            {
                Debug.LogError($"<color=#FF0000>[Conductor] 找不到音频文件：{audioPath}</color>");
                
                // 贴心设计：如果连 Song 文件夹都没有，顺手帮玩家建一个
                if (!Directory.Exists(songFolderPath))
                {
                    Directory.CreateDirectory(songFolderPath);
                    Debug.Log($"[Conductor] 已自动在根目录创建 [Song] 文件夹，请将 TestSong.mp3 放入后重新运行。");
                }
                
                yield break; // 文件不存在，彻底终止协程，不执行后续播放
            }

            // 3. 构造 Unity 专用的本地文件 URI 协议
            string uri = "file:///" + audioPath.Replace("\\", "/");

            // 4. 发起异步请求 (AudioType.MPEG 对应 .mp3 文件，如果是 .ogg 请改成 AudioType.OGGVORBIS)
            using (UnityWebRequest www = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.MPEG))
            {
                Debug.Log($"[Conductor] 正在装载外部音频...");
                
                // 等待音频在后台慢慢解码，这一步不会卡死游戏主线程
                yield return www.SendWebRequest();

                if (www.result == UnityWebRequest.Result.ConnectionError || www.result == UnityWebRequest.Result.ProtocolError)
                {
                    Debug.LogError($"[Conductor] 音频加载失败: {www.error}");
                }
                else
                {
                    // 5. 成功提取音频片段，塞给游戏播放器
                    AudioClip clip = DownloadHandlerAudioClip.GetContent(www);
                    musicSource.clip = clip;
                    Debug.Log($"<color=#00FF00>[Conductor] 外部音频 (TestSong.mp3) 加载成功！准备发车！</color>");

                    // 6. 音频就绪后，按照原定计划，延迟指定时间后开始播放音乐和铺面
                    Invoke(nameof(StartMusic), PlayerSettingsManager.Instance.themeConfig.musicStartDelay);
                }
            }
        }

        public void StartMusic()
        {
            // 双重保护，没声音就不强行启动时间轴了
            if (musicSource == null || musicSource.clip == null) return;

            // 锚定声卡时钟并播放
            dspSongStartTime = (float)AudioSettings.dspTime;
            musicSource.Play();
            
            Debug.Log("[Conductor] 极简引擎启动，DSP 时钟已锚定。");
        }

        private void Update()
        {
            if (musicSource.isPlaying)
            {
                // 纯粹的 DSP 时间差计算，没有多余的补偿逻辑
                SongPositionInMilliseconds = (float)((AudioSettings.dspTime - dspSongStartTime) * 1000.0);
            }
        }
    }
}