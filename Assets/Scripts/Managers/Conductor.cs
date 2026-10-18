using UnityEngine;
using UnityEngine.Networking; // 引入网络/本地请求命名空间
using System.IO;              // 引入文件操作命名空间
using System.Collections;     // 引入协程命名空间
using Keynova.Config;
using Stopwatch = System.Diagnostics.Stopwatch;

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
        private double dspSongStartTime;

        // 与 DSP 起点对应的 QPC tick，用于把 1024 样本的 DSP 台阶插值成连续毫秒
        private long qpcSongStartTimestamp;
        private double clockCorrectionMs;
        private bool songClockRunning;

        // 【核心暴漏变量】：当前音乐播放到了多少毫秒
        public float SongPositionInMilliseconds { get; private set; }

        // 高精度版本：由 QPC 插值，并用 DSP 时钟缓慢校正
        public double SongPositionInMillisecondsPrecise { get; private set; }

        private void Awake()
        {
            // 热重载/重复 Awake 时 Instance 可能仍指向当前对象。
            // 只有“另一个实例”才应该被销毁，绝不能让当前 Conductor 自杀。
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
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

            // 给音频系统留出调度余量，避免 Play() 在下一个 buffer 才真正开始。
            const double scheduleLeadSeconds = 0.1;

            double dspNow = AudioSettings.dspTime;
            double scheduledStartDsp = dspNow + scheduleLeadSeconds;

            // 把音频起点精确锚定到 DSP 时间轴；实际输出延迟由 audioOffset 校准。
            musicSource.PlayScheduled(scheduledStartDsp);

            dspSongStartTime = scheduledStartDsp;
            qpcSongStartTimestamp =
                Stopwatch.GetTimestamp() +
                (long)(scheduleLeadSeconds * Stopwatch.Frequency);

            clockCorrectionMs = 0;
            SongPositionInMillisecondsPrecise = 0;
            SongPositionInMilliseconds = 0;
            songClockRunning = true;

            Debug.Log(
                $"[Conductor] 高精度时钟启动：DSP 调度点 {scheduledStartDsp:F6}s，" +
                $"QPC lead {scheduleLeadSeconds * 1000.0:F1}ms");
        }

        private void Update()
        {
            if (!songClockRunning || musicSource == null) return;

            double qpcElapsedMs =
                (Stopwatch.GetTimestamp() - qpcSongStartTimestamp) * 1000.0 /
                Stopwatch.Frequency;

            if (qpcElapsedMs < 0) qpcElapsedMs = 0;

            double dspElapsedMs =
                (AudioSettings.dspTime - dspSongStartTime) * 1000.0;

            if (dspElapsedMs < 0) dspElapsedMs = 0;

            // DSP 时间是 1024 样本一档；用 QPC 插值，并让 DSP 做慢校正，
            // 这样既没有 21ms 台阶，也不会和声卡时钟长期漂移。
            if (musicSource.isPlaying || dspElapsedMs > 0)
            {
                double error =
                    dspElapsedMs - (qpcElapsedMs + clockCorrectionMs);

                clockCorrectionMs += error * 0.02;
            }

            double preciseMs = qpcElapsedMs + clockCorrectionMs;
            if (preciseMs < 0) preciseMs = 0;

            SongPositionInMillisecondsPrecise = preciseMs;
            SongPositionInMilliseconds = (float)preciseMs;
        }
    }
}
