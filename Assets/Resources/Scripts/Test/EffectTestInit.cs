using System.Collections;
using System.Collections.Generic;
using System.IO;
using CommonConfig;
using UnityEngine;

/// <summary>
/// 特效测试场景初始化：按 EffectConfig 遍历，把所有特效与导弹平铺创建出来。
/// 特效原地静止展示；导弹做左右往复摆动，方便观察拖尾。
/// 场景启动后自动逐个特效录制帧动画（特效总时长内采样），保存到项目根目录下的截图目录。
/// </summary>
public class EffectTestInit : MonoBehaviour
{
    [Header("网格布局")]
    [Tooltip("网格中心（X/Z 为地面坐标，Y 为高度，比地面高 5）")]
    public Vector3 gridCenter = new Vector3(24.2f+387, 5f, 36.8f+199);
    [Tooltip("每行摆放数量")]
    public int columnCount = 13;
    [Tooltip("X 方向格子间距")]
    public float spacingX = 10f;
    [Tooltip("Z 方向格子间距（行距）")]
    public float spacingZ = 10f;

    [Header("导弹摆动")]
    [Tooltip("左右摆动幅度")]
    public float swingAmplitude = 4f;
    [Tooltip("左右摆动速度")]
    public float swingSpeed = 1.5f;

    [Header("截图")]
    [Tooltip("场景启动后是否自动逐个特效截图")]
    public bool autoScreenshot = true;
    [Tooltip("截图保存目录（相对项目根目录，空则存到 persistentDataPath/EffectScreenshots）")]
    public string screenshotDir = "EffectScreenshots";
    [Tooltip("全部特效创建完成后等待多少秒再开始截图（留出粒子扩散时间）")]
    public float captureStartDelay = 2f;
    [Tooltip("每个特效录制的帧数：在特效总时长内均匀采样，拼成循环帧动画（文件名 特效名_00.png、特效名_01.png…）")]
    public int captureFrameCount = 10;
    [Tooltip("按距离发射的拖尾类特效静止时不出粒子，录制前会先平移这段距离（世界单位）")]
    public float captureWarmupDistance = 8f;
    [Tooltip("截图宽度")]
    public int captureWidth = 256;
    [Tooltip("截图高度")]
    public int captureHeight = 256;
    [Tooltip("截图相机取景方向（从世界原点指向相机）")]
    public Vector3 captureViewDirection = new Vector3(0f, 0.35f, -1f);
    [Tooltip("截图背景色")]
    public Color captureBackground = new Color(0.08f, 0.08f, 0.1f, 1f);
    [Tooltip("放大系数：越大特效在画面里越大（1=按包围盒取景，>1 放大）")]
    public float captureZoom = 1.5f;
    [Tooltip("暗背景下几乎看不到内容时，改用该亮背景整段重录（暗色半透明烟雾类特效在暗底上看不清）")]
    public Color captureAltBackground = new Color(0.7f, 0.7f, 0.72f, 1f);
    [Tooltip("截图专用层（临时把待截图特效切到该层，只让截图相机看到它，默认 31）")]
    public int captureLayer = 31;

    // 暗背景下内容像素少于此值时，认为特效在暗底上看不清，改用亮背景重录
    private const int AltBackgroundContentPixels = 30;
    // 录制窗口最短时长（秒）：时长很短的特效也留出足够时间采满帧数
    private const float MinCaptureDuration = 0.6f;
    // 录制元数据：记录源 prefab 与每张截图文件的最后修改时间，未变更时跳过重录
    // 版本号变更会强制全部重录（v2：取景恢复为与单帧截图一致；v3：收缩可见窗口、去全黑帧）
    private const int RecordMetaVersion = 3;
    private const string RecordMetaFileName = "_record_meta.json";

    // 录制元数据根节点
    [System.Serializable]
    private class RecordMeta
    {
        public int version;
        public int frameCount;
        public int width;
        public int height;
        public List<RecordMetaItem> items = new List<RecordMetaItem>();
    }

    // 单个特效的录制元数据
    [System.Serializable]
    private class RecordMetaItem
    {
        public string shotName;
        public string sourcePath;   // 源 prefab 资源路径（Assets 相对）
        public long sourceTime;     // 源 prefab 最后修改时间（UTC ticks）
        public float scale;
        public string tint;
        public List<RecordMetaFile> files = new List<RecordMetaFile>();
    }

    // 单张截图的文件名与最后修改时间
    [System.Serializable]
    private class RecordMetaFile
    {
        public string name;
        public long time;           // 截图文件最后修改时间（UTC ticks）
    }

    // 对比参数用 NonSerialized，避免旧场景/旧组件里残留的序列化值（例如旧的 11）覆盖代码里的默认值，
    // 导致修改 compareLaneSpacing 等参数看起来无效；这些参数直接由下方代码初始值驱动。
    [Header("弹道表现对比")]
    [Tooltip("对比队形中心相对网格中心的偏移（稍微抬高，避免与网格特效重叠）")]
    [System.NonSerialized] public Vector3 compareCenterOffset = new Vector3(0f, 18f, 0f);
    [Tooltip("相邻变体在 Z 方向的间距（横向并排对比）")]
    [System.NonSerialized] public float compareLaneSpacing = CompareDefaultLaneSpacing;
    [Tooltip("起飞点相对对比中心的 X 偏移（沿 +X 方向飞）")]
    [System.NonSerialized] public float compareStartOffsetX = -70f;
    [Tooltip("单程飞行距离（沿 +X）")]
    [System.NonSerialized] public float compareFlyDistance = 140f;
    [Tooltip("单程飞行时长（秒）")]
    [System.NonSerialized] public float compareFlyDuration = 2.5f;
    [Tooltip("一轮飞完回到起点前的停顿（秒）")]
    [System.NonSerialized] public float comparePause = 0.8f;

    // 导弹对比变体标签：原版 + 弹道放大50% / 放大100% / 残影 / 空气扰动 / 左右扭动 / 双生 / 三生 / 双生旋转 / 双生对称扭动
    private static readonly string[] MissileCompareVariantNames = { "原版", "放大50%", "放大100%", "残影", "空气扰动", "左右扭动", "双生", "三生", "双生旋转", "双生对称扭动" };
    // 命中特效（非导弹）对比变体标签：原版 + 命中放大50% / 冲击波 / 分裂 / 双生 / 垂直双生 / 旋转 / 震动 / 闪光
    private static readonly string[] HitCompareVariantNames = { "原版", "放大50%", "冲击波", "分裂", "双生", "垂直双生", "旋转", "震动", "闪光" };
    // 命中特效循环预览的重播间隔（秒）
    private const float HitCompareLoopInterval = 1.6f;
    // 对比参数默认值：旧场景未序列化这些后加字段时会按 0 加载，启动时用这些默认值兜底，保证 Inspector/代码参数生效
    private const float CompareDefaultLaneSpacing = 18f;
    private const float CompareDefaultStartOffsetX = -70f;
    private const float CompareDefaultFlyDistance = 140f;
    private const float CompareDefaultFlyDuration = 2.5f;
    private const float CompareDefaultPause = 0.8f;
    private static readonly Vector3 CompareDefaultCenterOffset = new Vector3(0f, 18f, 0f);
    // 左上角对比面板区域（像素），Update 点选特效时避开该区域
    private const float ComparePanelLeft = 16f;
    private const float ComparePanelTop = 16f;
    private const float ComparePanelWidth = 640f;
    private const float ComparePanelHeight = 196f;
    // 对比面板专用样式（放大字号与按钮，便于在 EffectTest 场景里看清）
    private GUIStyle comparePanelStyle;
    private GUIStyle compareTextStyle;
    private GUIStyle compareButtonStyle;
    private GUIStyle compareLaneLabelStyle;

    // 场景内创建的全部特效/导弹条目（含截图用信息）
    private readonly List<EffectItem> createdItems = new List<EffectItem>();
    // 截图期间冻结导弹摆动，避免目标跑出取景范围
    private bool capturing;
    // 当前选定的特效（点击场景中的特效条目选择）
    private EffectItem selectedItem;
    // 当前对比中的特效名（对比循环中显示，避免选择变化导致文案错位）
    private string compareItemName = "";
    // 对比预览的飞行通道（导弹）或原地爆开通道（命中特效）
    private readonly List<CompareLane> compareLanes = new List<CompareLane>();
    // 当前对比使用的变体标签（按选定条目是导弹还是命中特效切换）
    private string[] compareVariantNames = MissileCompareVariantNames;
    // 对比预览飞行协程
    private Coroutine compareCoroutine;

    // 单个对比变体的飞行通道
    private class CompareLane
    {
        public GameObject root;
        public MissilePresentation presentation;
        public HitEffectPresentation hitPresentation;
        public Vector3 start;
        public Vector3 end;
        // 命中特效对比：原地爆开，不沿 X 飞行
        public bool isHit;
    }

    private void Start()
    {
        EnsureCompareDefaults();
        ConfigManager.Init();

        // 按 EffectConfig 收集：先全部导弹、再全部特效（同一配置的导弹与特效分开摆放），各组内按 name 字母排序
        var missiles = new List<EffectItem>();
        var effects = new List<EffectItem>();
        foreach (var cfg in EffectConfig.ConfigList)
        {
            if (!string.IsNullOrEmpty(cfg.MissilePath))
            {
                // 同一配置同时有特效与导弹时，导弹文件名加后缀区分，避免同名覆盖
                string shotName = string.IsNullOrEmpty(cfg.EffPath) ? cfg.Name : cfg.Name + "_Missile";
                missiles.Add(new EffectItem("Prefabs/" + cfg.MissilePath, true, cfg.MissileScale, cfg.TintColor, cfg.Name, shotName));
            }
        }
        foreach (var cfg in EffectConfig.ConfigList)
        {
            if (!string.IsNullOrEmpty(cfg.EffPath))
                effects.Add(new EffectItem("Prefabs/" + cfg.EffPath, false, cfg.Scale, cfg.TintColor, cfg.Name, cfg.Name));
        }
        missiles.Sort(CompareByName);
        effects.Sort(CompareByName);

        var items = new List<EffectItem>(missiles.Count + effects.Count);
        items.AddRange(missiles);
        items.AddRange(effects);

        int total = items.Count;
        int rows = Mathf.CeilToInt((float)total / columnCount);
        int cols = Mathf.Min(columnCount, total);

        for (int i = 0; i < total; i++)
        {
            int col = i % columnCount;
            int row = i / columnCount;
            // 以 gridCenter 为中心向四周展开
            Vector3 pos = gridCenter + new Vector3(
                (col - (cols - 1) * 0.5f) * spacingX,
                0f,
                (row - (rows - 1) * 0.5f) * spacingZ);
            var go = CreateItem(items[i].path, pos, items[i].scale, items[i].tint);
            items[i].go = go;
            items[i].basePos = pos;
            if (items[i].isMissile && go != null)
                StartCoroutine(Swing(go, pos, swingAmplitude, swingSpeed));
        }

        createdItems.Clear();
        createdItems.AddRange(items);

        GameLog.Info("EffectTestInit 创建特效/导弹共 " + total + " 个");

        if (autoScreenshot && total > 0)
            StartCoroutine(CaptureAllEffects());
    }

    // 待创建的特效/导弹条目
    private class EffectItem
    {
        public string path;
        public bool isMissile;
        public float scale;
        public string tint;
        public string name;
        // 截图文件名（不含扩展名）
        public string shotName;
        // 创建后的实例
        public GameObject go;
        // 创建时的网格基准位置（摆动前的落位，点选用）
        public Vector3 basePos;

        public EffectItem(string path, bool isMissile, float scale, string tint, string name, string shotName)
        {
            this.path = path;
            this.isMissile = isMissile;
            this.scale = scale;
            this.tint = tint;
            this.name = name;
            this.shotName = shotName;
        }
    }

    // 按 name 字母排序
    private static int CompareByName(EffectItem a, EffectItem b)
    {
        return string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase);
    }

    private GameObject CreateItem(string resPath, Vector3 pos, float scale, string tintHex)
    {
        var prefab = Resources.Load<GameObject>(resPath);
        if (prefab == null)
        {
            GameLog.Warn("EffectTestInit 资源不存在: " + resPath);
            return null;
        }
        var go = Instantiate(prefab, pos, prefab.transform.rotation);
        // 缩放读 EffectConfig.Scale（当前配置统一为 5）
        go.transform.localScale = Vector3.one * scale;
        // 统一挂在 EffectTestInit 下，保持世界位置
        go.transform.SetParent(transform, true);
        // 配置了变色时自动挂染色脚本
        if (!string.IsNullOrEmpty(tintHex))
        {
            if (EffectTintColor.TryParseHex(tintHex, out var color))
            {
                var tint = go.GetComponent<EffectTintColor>();
                if (tint == null)
                    tint = go.AddComponent<EffectTintColor>();
                tint.SetTint(color);
            }
            else
            {
                GameLog.Warn("EffectTestInit 变色配置无效: " + resPath + " TintColor=" + tintHex);
            }
        }
        // 测试时循环播放，便于持续观察；同时把粒子缩放模式切到 Hierarchy，
        // 否则 prefab 多为 ScalingMode=Local（只认自身 localScale），根节点的 Scale/MissileScale 缩放对子节点粒子无效
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.scalingMode = ParticleSystemScalingMode.Hierarchy;
            // MainModule 的 setter 直接写回原生粒子系统，无需写回 main 属性
            var main = ps.main;
            main.loop = true;
            ps.Play();
        }
        return go;
    }

    // 截图前重启特效内的全部粒子系统，让爆发类特效从起始阶段重新播放
    private static void RestartParticles(GameObject go)
    {
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            // Stop 后再 Play 才会把时间轴回到 0（仅 Clear+Play 不会重置循环相位，
            // 一次性爆发/按爆发点发射的特效可能被清空后等不到下一次发射）
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(true);
        }
        // 拖尾渲染器不会自己清空，残留的旧轨迹会干扰取景
        foreach (var trail in go.GetComponentsInChildren<TrailRenderer>(true))
            trail.Clear();
    }

    // 单帧录制结果
    private class ShotFrame
    {
        public byte[] png;
        // 与背景明显不同的像素数（内容量）
        public int content;
    }

    // 一段帧动画的录制结果（统一取景 + 全部帧）
    private class SequenceResult
    {
        public bool hasBounds;
        public Bounds bounds;
        // 探测阶段各采样时刻的内容量：用来把录制窗口收缩到特效真正可见的区间
        public int[] sampleContent;
        public readonly List<ShotFrame> frames = new List<ShotFrame>();
    }

    // 录制总时长：取特效内粒子系统一个循环的时长（多个发射器取最长），并保证最短录制窗口
    private static float GetCaptureDuration(GameObject go)
    {
        float duration = 0f;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            duration = Mathf.Max(duration, ps.main.duration);
        return Mathf.Max(MinCaptureDuration, duration);
    }

    // 在总时长内均匀采样：取各帧中点，避免首尾恰好是空帧
    private static float[] GetSampleTimes(float duration, int frameCount)
    {
        int count = Mathf.Max(2, frameCount);
        var times = new float[count];
        for (int i = 0; i < count; i++)
            times[i] = duration * (i + 0.5f) / count;
        return times;
    }

    // 在 [start, end] 内均匀采样（含首尾），用于录制真正可见的区间
    private static float[] GetInclusiveSampleTimes(float start, float end, int frameCount)
    {
        int count = Mathf.Max(2, frameCount);
        var times = new float[count];
        float span = Mathf.Max(0f, end - start);
        for (int i = 0; i < count; i++)
            times[i] = start + span * i / (count - 1);
        return times;
    }

    // 依据探测到的各采样时刻内容量，把录制窗口收缩到特效真正可见的区间，避免大量全黑帧
    private static void GetActiveWindow(SequenceResult probe, float duration, int frameCount, out float start, out float end)
    {
        start = 0f;
        end = duration;
        if (probe.sampleContent == null)
            return;

        float[] times = GetSampleTimes(duration, frameCount);
        int count = Mathf.Min(probe.sampleContent.Length, times.Length);
        int first = -1;
        int last = -1;
        for (int i = 0; i < count; i++)
        {
            if (probe.sampleContent[i] <= 0)
                continue;
            if (first < 0)
                first = i;
            last = i;
        }
        if (first < 0)
            return;

        // 两端各留 1/4 采样步长，规避随机种子导致的起止抖动
        float step = duration / frameCount;
        start = Mathf.Clamp(times[first] - step * 0.25f, 0f, duration);
        end = Mathf.Clamp(times[last] + step * 0.25f, 0f, duration);

        // 可见区间太短时真实帧率下采不到足够不同的画面，向两侧扩到最小窗口（多出的空帧会被剔除）
        float minSpan = Mathf.Min(duration, Mathf.Max(step * 2f, 0.3f));
        if (end - start < minSpan)
        {
            float center = (start + end) * 0.5f;
            start = Mathf.Clamp(center - minSpan * 0.5f, 0f, Mathf.Max(0f, duration - minSpan));
            end = start + minSpan;
        }
    }

    // 探测取景：按总时长走一遍，合并各采样时刻的包围盒作为统一取景，并记录各时刻的内容量
    private IEnumerator ProbeSequence(Camera cam, RenderTexture rt, Texture2D tex, EffectItem item, Vector3 originPos, bool move, float duration, int frameCount, Color background, SequenceResult result)
    {
        result.hasBounds = false;
        result.sampleContent = new int[Mathf.Max(2, frameCount)];
        if (item.go == null)
            yield break;

        cam.backgroundColor = background;
        float[] times = GetSampleTimes(duration, frameCount);
        float elapsed = 0f;
        int index = 0;
        while (index < times.Length && item.go != null)
        {
            elapsed += Time.deltaTime;
            // 平移预热：按距离发射的粒子（拖尾类）只有移动时才出粒子
            if (move)
                item.go.transform.position = originPos + Vector3.right * (captureWarmupDistance * Mathf.Clamp01(elapsed / duration));

            while (index < times.Length && elapsed >= times[index])
            {
                if (TryGetEffectBounds(item.go, out var bounds))
                {
                    if (result.hasBounds)
                        result.bounds.Encapsulate(bounds);
                    else
                    {
                        result.bounds = bounds;
                        result.hasBounds = true;
                    }
                }
                // 用当前并集取景渲染一次，统计该时刻的内容量，供收缩录制窗口使用
                if (result.hasBounds)
                {
                    FrameCaptureCamera(cam, result.bounds.center, result.bounds.extents.magnitude, item.scale);
                    RenderToTexture(cam, rt, tex);
                    result.sampleContent[index] = MeasureFrame(tex, background);
                }
                index++;
            }
            yield return null;
        }
        if (move && item.go != null)
            item.go.transform.position = originPos;
    }

    // 逐帧录制：整段动画共用同一取景，避免逐帧按各自包围盒取景导致画面忽大忽小
    private IEnumerator CaptureSequence(Camera cam, RenderTexture rt, Texture2D tex, EffectItem item, Vector3 originPos, bool move, float startTime, float endTime, int frameCount, Vector3 center, float radius, Color background, SequenceResult result)
    {
        cam.backgroundColor = background;
        result.frames.Clear();
        if (item.go == null)
            yield break;

        FrameCaptureCamera(cam, center, radius, item.scale);

        float[] times = GetInclusiveSampleTimes(startTime, endTime, frameCount);
        float elapsed = 0f;
        int index = 0;
        while (index < times.Length && item.go != null)
        {
            elapsed += Time.deltaTime;
            // 平移预热：在整个窗口内把目标从原点移动到 captureWarmupDistance
            if (move)
                item.go.transform.position = originPos + Vector3.right * (captureWarmupDistance * Mathf.Clamp01((elapsed - startTime) / Mathf.Max(0.01f, endTime - startTime)));

            while (index < times.Length && elapsed >= times[index])
            {
                RenderToTexture(cam, rt, tex);
                var frame = new ShotFrame();
                frame.content = MeasureFrame(tex, background);
                frame.png = tex.EncodeToPNG();
                result.frames.Add(frame);
                index++;
            }
            yield return null;
        }
        if (move && item.go != null)
            item.go.transform.position = originPos;
    }

    // 去掉全黑帧（纯背景），避免动图里出现多张全黑
    private static void RemoveEmptyFrames(List<ShotFrame> frames)
    {
        frames.RemoveAll(frame => frame.content == 0);
    }

    // 特效名_00 → 特效名；不是帧文件命名则原样返回
    private static string StripFrameSuffix(string fileBase)
    {
        int underscore = fileBase.LastIndexOf('_');
        if (underscore <= 0 || fileBase.Length - underscore - 1 < 2)
            return fileBase;
        string suffix = fileBase.Substring(underscore + 1);
        for (int i = 0; i < suffix.Length; i++)
        {
            if (suffix[i] < '0' || suffix[i] > '9')
                return fileBase;
        }
        return fileBase.Substring(0, underscore);
    }

    // 清理目录中不属于当前特效列表的历史 png（旧命名遗留的单张截图或旧帧）
    private static int CleanStaleScreenshots(string dir, List<EffectItem> items)
    {
        var current = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
            current.Add(SanitizeFileName(item.shotName));

        int removed = 0;
        foreach (string file in Directory.GetFiles(dir, "*.png"))
        {
            if (current.Contains(StripFrameSuffix(Path.GetFileNameWithoutExtension(file))))
                continue;
            try
            {
                File.Delete(file);
                removed++;
            }
            catch (System.Exception e)
            {
                GameLog.Warn("EffectTestInit 清理历史截图失败: " + file + " (" + e.Message + ")");
            }
        }
        return removed;
    }

    // 整段动画的内容量取各帧最大值（任意一帧有内容就不算拍空）
    private static int GetMaxContent(List<ShotFrame> frames)
    {
        int max = 0;
        foreach (var frame in frames)
            max = Mathf.Max(max, frame.content);
        return max;
    }

    // 写出帧动画：特效名_00.png、特效名_01.png…；返回实际写出的文件路径
    private static List<string> WriteFrames(string dir, string shotName, List<ShotFrame> frames)
    {
        string baseName = SanitizeFileName(shotName);
        var written = new List<string>();
        if (frames.Count == 0)
            return written;

        // 清理该特效上次遗留的帧文件（帧数变少时避免旧帧残留），只删“基名_纯数字.png”
        foreach (string existing in Directory.GetFiles(dir, baseName + "_*.png"))
        {
            string name = Path.GetFileNameWithoutExtension(existing);
            if (name.Length <= baseName.Length + 1)
                continue;
            string suffix = name.Substring(baseName.Length + 1);
            bool allDigits = suffix.Length >= 2;
            for (int i = 0; i < suffix.Length && allDigits; i++)
                allDigits = suffix[i] >= '0' && suffix[i] <= '9';
            if (!allDigits)
                continue;
            try
            {
                File.Delete(existing);
            }
            catch (System.Exception e)
            {
                GameLog.Warn("EffectTestInit 删除旧帧失败: " + existing + " (" + e.Message + ")");
            }
        }

        for (int i = 0; i < frames.Count; i++)
        {
            if (frames[i].png == null)
                continue;
            string path = Path.Combine(dir, baseName + "_" + i.ToString("00") + ".png");
            try
            {
                File.WriteAllBytes(path, frames[i].png);
                written.Add(path);
            }
            catch (System.Exception e)
            {
                GameLog.Error("EffectTestInit 截图保存失败: " + path + " (" + e.Message + ")");
            }
        }
        return written;
    }

    // 源 prefab 的 Assets 相对路径
    private static string GetPrefabAssetPath(EffectItem item)
    {
        return "Assets/Resources/" + item.path + ".prefab";
    }

    // 源 prefab 的最后修改时间（UTC ticks）；取不到时为 0，表示不跳过
    private static long GetPrefabTimeUtcTicks(EffectItem item)
    {
        string assetPath = Path.Combine(Application.dataPath, "Resources", item.path + ".prefab");
        return File.Exists(assetPath) ? File.GetLastWriteTimeUtc(assetPath).Ticks : 0;
    }

    // 源 prefab 与上次截图都没变、缩放/染色也一致、且已录到有效帧时，可以跳过重录
    private static bool CanSkipItem(RecordMetaItem entry, EffectItem item, string dir)
    {
        if (entry == null || string.IsNullOrEmpty(entry.shotName))
            return false;
        if (!string.Equals(entry.sourcePath ?? "", GetPrefabAssetPath(item), System.StringComparison.OrdinalIgnoreCase))
            return false;
        if (Mathf.Abs(entry.scale - item.scale) > 0.0001f)
            return false;
        if (!string.Equals(entry.tint ?? "", item.tint ?? "", System.StringComparison.Ordinal))
            return false;

        long sourceTime = GetPrefabTimeUtcTicks(item);
        if (sourceTime == 0 || sourceTime != entry.sourceTime)
            return false;

        // 结果为空（没有帧文件）时必须重录
        if (entry.files == null || entry.files.Count == 0)
            return false;
        foreach (var file in entry.files)
        {
            if (file == null || string.IsNullOrEmpty(file.name))
                return false;
            string path = Path.Combine(dir, file.name);
            if (!File.Exists(path))
                return false;
            if (File.GetLastWriteTimeUtc(path).Ticks != file.time)
                return false;
        }
        return true;
    }

    // 用刚写出的截图文件生成一条录制元数据（含每个文件的最后修改时间）
    private static RecordMetaItem BuildMetaItem(EffectItem item, List<string> writtenFiles)
    {
        var entry = new RecordMetaItem();
        entry.shotName = item.shotName;
        entry.sourcePath = GetPrefabAssetPath(item);
        entry.sourceTime = GetPrefabTimeUtcTicks(item);
        entry.scale = item.scale;
        entry.tint = item.tint ?? "";
        entry.files = new List<RecordMetaFile>(writtenFiles.Count);
        foreach (string file in writtenFiles)
        {
            var metaFile = new RecordMetaFile();
            metaFile.name = Path.GetFileName(file);
            metaFile.time = File.GetLastWriteTimeUtc(file).Ticks;
            entry.files.Add(metaFile);
        }
        return entry;
    }

    private static RecordMeta LoadRecordMeta(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            return JsonUtility.FromJson<RecordMeta>(File.ReadAllText(path));
        }
        catch (System.Exception e)
        {
            GameLog.Warn("EffectTestInit 解析录制元数据失败，本次全部重录: " + path + " (" + e.Message + ")");
            return null;
        }
    }

    private static void SaveRecordMeta(string path, RecordMeta meta)
    {
        try
        {
            File.WriteAllText(path, JsonUtility.ToJson(meta, true));
        }
        catch (System.Exception e)
        {
            GameLog.Error("EffectTestInit 保存录制元数据失败: " + path + " (" + e.Message + ")");
        }
    }

    // 用截图相机渲染一帧到 RenderTexture，并读回 Texture2D
    private static void RenderToTexture(Camera cam, RenderTexture rt, Texture2D tex)
    {
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0f, 0f, tex.width, tex.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
    }

    // 统计与背景色差异明显的像素数（内容量），用于判断这一帧是否拍到了内容
    private static int MeasureFrame(Texture2D tex, Color bg)
    {
        int bgR = Mathf.RoundToInt(bg.r * 255f);
        int bgG = Mathf.RoundToInt(bg.g * 255f);
        int bgB = Mathf.RoundToInt(bg.b * 255f);
        const int visibleThreshold = 24;
        var pixels = tex.GetPixels32();
        int w = tex.width;
        int h = tex.height;
        int count = 0;
        // 隔像素采样即可，无需全图统计
        for (int y = 0; y < h; y += 2)
        {
            int row = y * w;
            for (int x = 0; x < w; x += 2)
            {
                var c = pixels[row + x];
                int d = Mathf.Max(Mathf.Abs(c.r - bgR), Mathf.Max(Mathf.Abs(c.g - bgG), Mathf.Abs(c.b - bgB)));
                if (d > visibleThreshold)
                    count++;
            }
        }
        return count;
    }

    // 逐个特效录制：把目标临时切到独立层，用只认该层的截图相机渲染到 RenderTexture，
    // 在特效总时长内均匀采样录制帧动画，存为 特效名_00.png、特效名_01.png…
    private IEnumerator CaptureAllEffects()
    {
        yield return new WaitForSeconds(captureStartDelay);

        string dir = GetScreenshotDir();
        if (!Directory.Exists(dir))
        {
            try
            {
                Directory.CreateDirectory(dir);
            }
            catch (System.Exception e)
            {
                GameLog.Error("EffectTestInit 创建截图目录失败: " + dir + " (" + e.Message + ")");
                yield break;
            }
        }
        GameLog.Info("EffectTestInit 开始逐个特效截图，目录: " + dir);

        int layer = Mathf.Clamp(captureLayer, 0, 31);
        int width = Mathf.Max(16, captureWidth);
        int height = Mathf.Max(16, captureHeight);
        int frameCount = Mathf.Max(2, captureFrameCount);
        var camGo = new GameObject("EffectCaptureCamera");
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false;                       // 只手动 Render，不参与屏幕渲染
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = captureBackground;
        cam.cullingMask = 1 << layer;              // 只渲染临时切到该层的目标特效
        cam.fieldOfView = 35f;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.aspect = width / (float)height;

        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        rt.Create();
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        var originalLayers = new List<KeyValuePair<GameObject, int>>();

        // 读取上次录制元数据：源 prefab 与截图文件都没变、且录制参数一致时跳过
        string metaPath = Path.Combine(dir, RecordMetaFileName);
        var newMeta = new RecordMeta();
        newMeta.version = RecordMetaVersion;
        newMeta.frameCount = frameCount;
        newMeta.width = width;
        newMeta.height = height;
        newMeta.items = new List<RecordMetaItem>();
        var oldEntries = new Dictionary<string, RecordMetaItem>(System.StringComparer.OrdinalIgnoreCase);
        var oldMeta = LoadRecordMeta(metaPath);
        bool metaCompatible = oldMeta != null && oldMeta.version == RecordMetaVersion
            && oldMeta.frameCount == frameCount && oldMeta.width == width && oldMeta.height == height;
        if (metaCompatible && oldMeta.items != null)
        {
            foreach (var entry in oldMeta.items)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.shotName))
                    oldEntries[entry.shotName] = entry;
            }
        }

        capturing = true;
        int done = 0;
        int skipped = 0;
        int totalFrames = 0;
        foreach (var item in createdItems)
        {
            if (item.go == null)
                continue;

            // 未变更的特效直接跳过，避免重复录制
            RecordMetaItem oldEntry;
            oldEntries.TryGetValue(item.shotName, out oldEntry);
            if (CanSkipItem(oldEntry, item, dir))
            {
                newMeta.items.Add(oldEntry);
                skipped++;
                continue;
            }

            // 记录并临时切换层级，让背景/地面/其他特效不出现在截图里
            originalLayers.Clear();
            foreach (var t in item.go.GetComponentsInChildren<Transform>(true))
            {
                originalLayers.Add(new KeyValuePair<GameObject, int>(t.gameObject, t.gameObject.layer));
                t.gameObject.layer = layer;
            }

            Vector3 originalPos = item.go.transform.position;
            float duration = GetCaptureDuration(item.go);
            var result = new SequenceResult();

            // 阶段1：重启粒子后静止探测取景与可见时长，覆盖特效完整的发展过程
            RestartParticles(item.go);
            yield return ProbeSequence(cam, rt, tex, item, originalPos, false, duration, frameCount, captureBackground, result);

            // 阶段2：拖尾类特效（按距离发射）静止时不出粒子，平移预热后再探测
            bool move = !result.hasBounds;
            if (move)
            {
                RestartParticles(item.go);
                yield return ProbeSequence(cam, rt, tex, item, originalPos, true, duration, frameCount, captureBackground, result);
            }

            // 没有可用包围盒时按配置缩放给个固定取景兜底
            Bounds framing = result.hasBounds
                ? result.bounds
                : new Bounds(originalPos, Vector3.one * (Mathf.Max(1f, item.scale) * 2f));

            // 按探测到的可见区间收缩录制窗口，避免大量全黑帧
            float startTime;
            float endTime;
            GetActiveWindow(result, duration, frameCount, out startTime, out endTime);

            // 暗背景整段录制（统一取景，避免逐帧缩放跳动）
            RestartParticles(item.go);
            yield return CaptureSequence(cam, rt, tex, item, originalPos, move, startTime, endTime, frameCount,
                framing.center, framing.extents.magnitude, captureBackground, result);

            // 暗背景上看不清（暗色半透明烟雾类），换亮背景整段重录
            if (GetMaxContent(result.frames) < AltBackgroundContentPixels)
            {
                RestartParticles(item.go);
                yield return CaptureSequence(cam, rt, tex, item, originalPos, move, startTime, endTime, frameCount,
                    framing.center, framing.extents.magnitude, captureAltBackground, result);
            }

            if (item.go != null)
                item.go.transform.position = originalPos;

            // 去掉纯背景的全黑帧，保证动图里最多只有一帧全黑（全是空帧时由下方兜底拍一张）
            RemoveEmptyFrames(result.frames);

            List<string> written = WriteFrames(dir, item.shotName, result.frames);
            if (written.Count == 0)
            {
                // 兜底：仍然没有任何可渲染内容，按配置缩放给个固定取景拍一张，便于排查
                GameLog.Warn("EffectTestInit 未取到渲染包围盒，使用默认取景: " + item.shotName);
                cam.backgroundColor = captureBackground;
                FrameCaptureCamera(cam, originalPos, Mathf.Max(1f, item.scale) * 2f, item.scale);
                RenderToTexture(cam, rt, tex);
                string path = Path.Combine(dir, SanitizeFileName(item.shotName) + "_00.png");
                try
                {
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    written.Add(path);
                }
                catch (System.Exception e)
                {
                    GameLog.Error("EffectTestInit 截图保存失败: " + path + " (" + e.Message + ")");
                }
            }

            if (written.Count > 0)
            {
                done++;
                totalFrames += written.Count;
                // 结果为空（走了兜底单帧）时不写元数据，下次仍会重录
                if (result.frames.Count > 0)
                {
                    // 记录本次录制的源 prefab 与截图修改时间，并立即落盘（中断也能保住已完成的部分）
                    newMeta.items.Add(BuildMetaItem(item, written));
                    SaveRecordMeta(metaPath, newMeta);
                }
            }

            // 还原层级
            foreach (var pair in originalLayers)
            {
                if (pair.Key != null)
                    pair.Key.layer = pair.Value;
            }
            yield return null;
        }
        capturing = false;

        // 清理已不在当前特效列表中的历史截图（旧命名遗留），避免选择面板里出现没有帧动画的条目
        if (createdItems.Count > 0)
        {
            int removed = CleanStaleScreenshots(dir, createdItems);
            if (removed > 0)
                GameLog.Info("EffectTestInit 清理历史截图 " + removed + " 张");
        }

        cam.targetTexture = null;
        Object.Destroy(rt);
        Object.Destroy(tex);
        Object.Destroy(camGo);
        SaveRecordMeta(metaPath, newMeta);
        GameLog.Info("EffectTestInit 特效帧动画录制完成，共 " + done + " 个特效、" + totalFrames + " 帧，跳过 " + skipped + " 个未变更，目录: " + dir);
    }

    // 汇总特效实例下所有可见 Renderer 的世界包围盒
    private static bool TryGetEffectBounds(GameObject go, out Bounds bounds)
    {
        bounds = new Bounds(go.transform.position, Vector3.one);
        bool has = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy)
                continue;
            // 无粒子的粒子系统包围盒为 0，跳过以免把取景中心拉到原点
            if (r.bounds.size.sqrMagnitude < 0.0001f)
                continue;
            if (has)
                bounds.Encapsulate(r.bounds);
            else
            {
                bounds = r.bounds;
                has = true;
            }
        }
        return has;
    }

    // 让透视相机从固定方向框住目标球；radius 上限参考配置缩放，避免个别超大的包围盒把特效拍得极小（与单帧截图取景一致）
    private void FrameCaptureCamera(Camera cam, Vector3 center, float boundsRadius, float scaleRef)
    {
        float maxRadius = Mathf.Max(1.5f, scaleRef * 2.5f);
        float radius = Mathf.Clamp(Mathf.Min(boundsRadius, maxRadius), 1.5f, 64f);
        // 放大系数：半径越小，特效在画面里越大
        radius /= Mathf.Max(0.1f, captureZoom);
        Vector3 dir = captureViewDirection.sqrMagnitude > 0.0001f
            ? captureViewDirection.normalized
            : new Vector3(0f, 0.35f, -1f).normalized;

        float dist = radius / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) + radius;
        cam.transform.position = center - dir * dist;
        cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        cam.nearClipPlane = Mathf.Max(0.05f, dist - radius * 2f);
        cam.farClipPlane = dist + radius * 4f;
    }

    // 截图目录：配置了相对路径则落在项目根目录下，否则存 persistentDataPath
    private string GetScreenshotDir()
    {
        if (string.IsNullOrEmpty(screenshotDir))
            return Path.Combine(Application.persistentDataPath, "EffectScreenshots");
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        return Path.GetFullPath(Path.Combine(projectRoot, screenshotDir));
    }

    // 去掉文件名非法字符，避免特效名里的 / : 等导致保存失败
    private static string SanitizeFileName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "unnamed";
        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new System.Text.StringBuilder(name.Length);
        foreach (char c in name)
            sb.Append(System.Array.IndexOf(invalid, c) >= 0 ? '_' : c);
        return sb.ToString();
    }

    // 左键点击场景中的特效进行选定（避开左上角对比面板）
    private void Update()
    {
        if (!Input.GetMouseButtonDown(0) || IsPointerOverComparePanel())
            return;
        TrySelectItemUnderPointer();
    }

    // 兜底对比参数默认值：场景里尚未序列化这些字段时会按 0 读入，导致间距/飞行参数看起来无效
    private void EnsureCompareDefaults()
    {
        if (compareLaneSpacing <= 0f)
            compareLaneSpacing = CompareDefaultLaneSpacing;
        if (compareCenterOffset == Vector3.zero)
            compareCenterOffset = CompareDefaultCenterOffset;
        if (compareStartOffsetX == 0f)
            compareStartOffsetX = CompareDefaultStartOffsetX;
        if (compareFlyDistance <= 0f)
            compareFlyDistance = CompareDefaultFlyDistance;
        if (compareFlyDuration <= 0f)
            compareFlyDuration = CompareDefaultFlyDuration;
        if (comparePause < 0f)
            comparePause = CompareDefaultPause;
    }

    // 初始化对比面板样式：大字号文本 + 大按钮，提升在场景中的辨识度
    private void EnsureCompareStyles()
    {
        if (compareTextStyle != null)
            return;
        comparePanelStyle = new GUIStyle(GUI.skin.box);
        comparePanelStyle.padding = new RectOffset(18, 18, 14, 14);

        compareTextStyle = new GUIStyle(GUI.skin.label);
        compareTextStyle.fontSize = 24;
        compareTextStyle.fontStyle = FontStyle.Bold;
        compareTextStyle.wordWrap = false;

        compareButtonStyle = new GUIStyle(GUI.skin.button);
        compareButtonStyle.fontSize = 26;
        compareButtonStyle.fontStyle = FontStyle.Bold;
        compareButtonStyle.fixedHeight = 56f;
        compareButtonStyle.wordWrap = false;

        compareLaneLabelStyle = new GUIStyle(GUI.skin.label);
        compareLaneLabelStyle.fontSize = 30;
        compareLaneLabelStyle.fontStyle = FontStyle.Bold;
        compareLaneLabelStyle.alignment = TextAnchor.MiddleCenter;
    }

    // 左上角对比面板：显示当前选定的特效，点击按钮让 8 个变体同向飞行对比
    private void OnGUI()
    {
        EnsureCompareStyles();
        GUILayout.BeginArea(new Rect(ComparePanelLeft, ComparePanelTop, ComparePanelWidth, ComparePanelHeight), comparePanelStyle);
        string selectedText = selectedItem != null
            ? "选定特效：" + selectedItem.name + (selectedItem.isMissile ? "（导弹）" : "（特效）")
            : "选定特效：未选择（左键点击场景中的特效）";
        GUILayout.Label(selectedText, compareTextStyle);
        string buttonText = selectedItem != null && !selectedItem.isMissile
            ? "开始对比命中强化（9 个变体原地爆开）"
            : "开始对比表现（10 个变体同向飞行）";
        if (GUILayout.Button(buttonText, compareButtonStyle))
            StartCompare();
        if (compareLanes.Count > 0)
            GUILayout.Label("对比中：" + compareItemName, compareTextStyle);
        GUILayout.EndArea();

        DrawCompareLabels();
    }

    // 判断鼠标是否落在对比面板区域内，避免点按钮时误触发场景选特效
    private bool IsPointerOverComparePanel()
    {
        Vector3 mp = Input.mousePosition;
        float guiY = Screen.height - mp.y;
        return mp.x >= ComparePanelLeft && mp.x <= ComparePanelLeft + ComparePanelWidth
            && guiY >= ComparePanelTop && guiY <= ComparePanelTop + ComparePanelHeight;
    }

    // 屏幕射线与网格平面求交，选中距离点击点最近的特效条目
    private void TrySelectItemUnderPointer()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            GameLog.Warn("EffectTestInit 未找到主相机，无法点选特效");
            return;
        }
        var ray = cam.ScreenPointToRay(Input.mousePosition);
        var plane = new Plane(Vector3.up, gridCenter);
        if (!plane.Raycast(ray, out float enter))
            return;
        Vector3 hit = ray.GetPoint(enter);

        EffectItem nearest = null;
        float bestSqr = float.MaxValue;
        foreach (var item in createdItems)
        {
            if (item.go == null)
                continue;
            float dx = hit.x - item.basePos.x;
            float dz = hit.z - item.basePos.z;
            float sqr = dx * dx + dz * dz;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                nearest = item;
            }
        }

        float radius = Mathf.Min(spacingX, spacingZ) * 0.45f;
        if (nearest == null || bestSqr > radius * radius)
            return;
        selectedItem = nearest;
        GameLog.Info("EffectTestInit 选定特效：" + nearest.name + "（" + nearest.path + "）");
    }

    // 生成 5 个同向飞行的对比变体：原版、放大50%、放大100%、残影、空气扰动
    private void StartCompare()
    {
        if (selectedItem == null)
        {
            GameLog.Warn("EffectTestInit 请先左键点击场景中的特效，再点击对比按钮");
            return;
        }

        EnsureCompareDefaults();
        ClearCompare();

        var prefab = Resources.Load<GameObject>(selectedItem.path);
        if (prefab == null)
        {
            GameLog.Warn("EffectTestInit 对比预览资源不存在: " + selectedItem.path);
            return;
        }

        Color tintColor = default(Color);
        if (!string.IsNullOrEmpty(selectedItem.tint) && EffectTintColor.TryParseHex(selectedItem.tint, out var parsedTint))
            tintColor = parsedTint;

        if (selectedItem.isMissile)
            StartMissileCompare(prefab, tintColor);
        else
            StartHitCompare(prefab, tintColor);

        compareItemName = selectedItem.name;
        compareCoroutine = StartCoroutine(FlyCompareLanes());
        GameLog.Info("EffectTestInit 开始表现对比：" + selectedItem.name + "，" + compareVariantNames.Length + " 个变体（"
            + (selectedItem.isMissile ? "导弹同向飞行" : "命中特效原地爆开") + "）");
    }

    // 导弹对比：原版 + 放大 / 残影 / 空气扰动 / 左右扭动 / 双生 / 三生 / 双生旋转 / 双生对称扭动，同向飞行
    private void StartMissileCompare(GameObject prefab, Color tintColor)
    {
        compareVariantNames = MissileCompareVariantNames;
        var center = gridCenter + compareCenterOffset;
        var flightDir = Vector3.right;
        float startX = center.x + compareStartOffsetX;
        float endX = startX + compareFlyDistance;
        int count = compareVariantNames.Length;
        for (int i = 0; i < count; i++)
        {
            float z = center.z + (i - (count - 1) * 0.5f) * compareLaneSpacing;
            Vector3 start = new Vector3(startX, center.y, z);
            Vector3 end = new Vector3(endX, center.y, z);

            var root = new GameObject("Compare_" + compareVariantNames[i]);
            root.transform.SetParent(transform, false);
            root.transform.position = start;
            root.transform.rotation = Quaternion.LookRotation(flightDir);
            root.transform.localScale = Vector3.one;

            float scaleRate = 1f;
            if (i == 1)
                scaleRate = 1.5f;
            else if (i == 2)
                scaleRate = 2f;
            float worldScale = selectedItem.scale * scaleRate;

            var visual = CreateItem(selectedItem.path, start, worldScale, selectedItem.tint);
            if (visual != null)
            {
                // CreateItem 默认挂在 EffectTestInit 下，这里改挂到飞行根节点并使其朝向 +X
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = prefab.transform.rotation;
                visual.transform.localScale = Vector3.one * worldScale;
            }

            var lane = new CompareLane { root = root, start = start, end = end };
            if (i >= 3)
            {
                var presentation = root.AddComponent<MissilePresentation>();
                lane.presentation = presentation;
                switch (i)
                {
                    case 3:
                        presentation.SetupAfterimages(visual);
                        break;
                    case 4:
                        presentation.SetupAirDistortion(visual, worldScale, tintColor);
                        break;
                    case 5:
                        presentation.SetupWiggle(visual, worldScale);
                        break;
                    case 6:
                        presentation.SetupMultiModels(visual, worldScale, 2);
                        break;
                    case 7:
                        presentation.SetupMultiModels(visual, worldScale, 3);
                        break;
                    case 8:
                        // 双生旋转：两个球一边前进一边绕共同中心公转
                        presentation.SetupMultiModels(visual, worldScale, 2);
                        presentation.SetupOrbit(visual);
                        break;
                    default:
                        // 双生对称扭动：左右副本反向偏移、反向偏航
                        presentation.SetupMultiModels(visual, worldScale, 2);
                        presentation.SetupWiggle(visual, worldScale);
                        break;
                }
            }
            compareLanes.Add(lane);
        }
    }

    // 命中特效对比：原版 + 命中放大 / 冲击波 / 分裂 / 双生 / 垂直双生 / 旋转 / 震动 / 闪光，原地循环爆开
    private void StartHitCompare(GameObject prefab, Color tintColor)
    {
        compareVariantNames = HitCompareVariantNames;
        var center = gridCenter + compareCenterOffset;
        int count = compareVariantNames.Length;
        for (int i = 0; i < count; i++)
        {
            float z = center.z + (i - (count - 1) * 0.5f) * compareLaneSpacing;
            Vector3 start = new Vector3(center.x, center.y, z);

            var root = new GameObject("CompareHit_" + compareVariantNames[i]);
            root.transform.SetParent(transform, false);
            root.transform.position = start;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            float scaleRate = 1f;
            if (i == 1)
                scaleRate = 1.5f;
            float worldScale = selectedItem.scale * scaleRate;

            var visual = CreateItem(selectedItem.path, start, worldScale, selectedItem.tint);
            if (visual != null)
            {
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = prefab.transform.rotation;
                visual.transform.localScale = Vector3.one * worldScale;
            }

            var lane = new CompareLane { root = root, start = start, end = start, isHit = true };
            if (i >= 2)
            {
                var presentation = root.AddComponent<HitEffectPresentation>();
                lane.hitPresentation = presentation;
                switch (i)
                {
                    case 2:
                        presentation.SetupShockwave(visual, worldScale, tintColor);
                        break;
                    case 3:
                        presentation.SetupSplit(visual, worldScale);
                        break;
                    case 4:
                        presentation.SetupMultiModels(visual, worldScale, 2);
                        break;
                    case 5:
                        presentation.SetupVerticalTwin(visual, worldScale);
                        break;
                    case 6:
                        presentation.SetupSpin(visual);
                        break;
                    case 7:
                        presentation.SetupShake(visual, worldScale);
                        break;
                    default:
                        presentation.SetupFlash(visual, worldScale, tintColor);
                        break;
                }
            }
            compareLanes.Add(lane);
        }
    }

    // 清理上一次的对比变体
    private void ClearCompare()
    {
        if (compareCoroutine != null)
        {
            StopCoroutine(compareCoroutine);
            compareCoroutine = null;
        }
        foreach (var lane in compareLanes)
        {
            if (lane.root != null)
                Destroy(lane.root);
        }
        compareLanes.Clear();
    }

    // 导弹对比变体同步沿 +X 直线飞行，飞完停顿后回到起点循环；命中特效对比变体原地循环爆开
    private IEnumerator FlyCompareLanes()
    {
        if (compareLanes.Count > 0 && compareLanes[0].isHit)
        {
            while (true)
            {
                RestartHitCompareLanes();
                yield return new WaitForSeconds(HitCompareLoopInterval);
                if (compareLanes.Count == 0)
                    yield break;
            }
        }
        while (true)
        {
            float elapsed = 0f;
            while (elapsed < compareFlyDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, compareFlyDuration));
                foreach (var lane in compareLanes)
                {
                    if (lane.root == null)
                        continue;
                    lane.root.transform.position = Vector3.Lerp(lane.start, lane.end, t);
                }
                yield return null;
            }

            yield return new WaitForSeconds(Mathf.Max(0f, comparePause));
            if (compareLanes.Count == 0)
                yield break;
            foreach (var lane in compareLanes)
            {
                if (lane.root == null)
                    continue;
                lane.root.transform.position = lane.start;
                if (lane.presentation != null)
                    lane.presentation.ResetTrail();
            }
        }
    }

    // 重启所有命中特效对比变体的爆开表现（残影等延迟由 HitEffectPresentation 驱动）
    private void RestartHitCompareLanes()
    {
        foreach (var lane in compareLanes)
        {
            if (lane.root == null)
                continue;
            if (lane.hitPresentation != null)
                lane.hitPresentation.Restart();
            else
                RestartParticles(lane.root);
        }
    }

    // 在对比变体上方绘制名称标签，便于区分各效果
    private void DrawCompareLabels()
    {
        var cam = Camera.main;
        if (cam == null || compareLanes.Count == 0)
            return;
        for (int i = 0; i < compareLanes.Count; i++)
        {
            var root = compareLanes[i].root;
            if (root == null)
                continue;
            Vector3 spot = cam.WorldToScreenPoint(root.transform.position + Vector3.up * 8f);
            if (spot.z <= 0f)
                continue;
            GUI.Label(new Rect(spot.x - 150f, Screen.height - spot.y - 46f, 300f, 46f), compareVariantNames[i], compareLaneLabelStyle);
        }
    }

    // 导弹左右往复摆动，露出拖尾
    private IEnumerator Swing(GameObject go, Vector3 basePos, float amplitude, float speed)
    {
        while (go != null)
        {
            // 截图期间冻结，避免目标持续移动导致取景偏移
            if (!capturing)
            {
                float t = Time.time * speed;
                go.transform.position = basePos + new Vector3(Mathf.Sin(t) * amplitude, 0f, 0f);
            }
            yield return null;
        }
    }

}
