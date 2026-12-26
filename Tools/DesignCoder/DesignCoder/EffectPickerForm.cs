using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace DesignCoder
{
    /// <summary>
    /// 特效引用统计：主计数按类型取自不同表，ExtraCounts 为 JobConfig/SoldierConfig 的额外命中数。
    /// </summary>
    public class EffectUsageStats
    {
        public Dictionary<string, int> SkillCounts;    // 技能 SelfEffect/HitEffect/AreaEffect 引用技能数（同 Sname 只算一次）
        public Dictionary<string, int> MissileCounts;  // 技能 HitEffect 引用技能数（导弹页签）
        public Dictionary<string, int> BuffCounts;     // BuffConfig.BuffEffect 引用行数（Buff 页签）
        public Dictionary<string, int> ExtraCounts;    // JobConfig/SoldierConfig.HitEffect 引用行数（黄色标签）
    }

    /// <summary>
    /// 特效截图选择面板：分“导弹 / 自身 / 目标型 / 范围型 / 光环 / Buff”六个页签，按行列显示 EffectScreenshots 目录下的特效截图。
    /// 导弹看截图文件名 _Missile 后缀，其余按 EffectConfig.Area（自身/目标/范围/光环/Buff）分页签。
    /// 负面特效红框、正面特效绿框，伤害类黄框，选中项紫色呼吸边框；缩略图左上显示资源路径，
    /// 右上显示引用计数（导弹取 SkillConfig.HitEffect，Buff 取 BuffConfig.BuffEffect，其余取技能特效字段），
    /// 左下黄色标签显示 JobConfig/SoldierConfig.HitEffect 的额外命中数；目标型页签中 EffectConfig 配置了 MissilePath 的条目右下显示 missile 角标；
    /// 导弹与目标型页签中带黄标的条目排在最前。
    /// 顶部提供字符串筛选框，按特效名/配置值/资源路径实时过滤各页签条目并刷新页签计数。
    /// 缩略图下方特效名按可用宽度自适应缩小字号，尽量完整显示。
    /// 双击缩略图或点“确定”返回选中的特效名（EffectConfig.Name，即技能配置里存的值）。
    /// </summary>
    public class EffectPickerForm : Form
    {
        private const int ThumbSize = 90;      // 缩略图（比初版缩小 30%）
        private const int ItemPad = 9;
        private const int NameHeight = 18;
        private const int ItemWidth = ThumbSize + ItemPad * 2 + 6;
        private const int ItemHeight = ThumbSize + ItemPad * 2 + NameHeight;
        private const int BadgeWidth = 34;

        private const int TabMissile = 0;
        private const int TabSelf = 1;
        private const int TabTarget = 2;
        private const int TabArea = 3;
        private const int TabAura = 4;
        private const int TabBuff = 5;
        // 帧动画播放间隔（毫秒）：10 帧约 1 秒一轮，循环播放
        private const int FrameInterval = 100;
        private static readonly string[] TabTitles = { "导弹", "自身", "目标型", "范围型", "光环", "Buff" };
        // 各页签主色（与 EffectConfig.Area 的枚举配色一致）
        private static readonly Color[] TabColors =
        {
            Color.FromArgb(85, 91, 96),    // 导弹：灰
            Color.FromArgb(47, 125, 78),   // 自身：绿
            Color.FromArgb(53, 95, 143),   // 目标：蓝
            Color.FromArgb(160, 100, 40),  // 范围：橙
            Color.FromArgb(76, 156, 149),  // 光环：青
            Color.FromArgb(107, 74, 143),  // Buff：紫
        };

        private static readonly Color PanelBg = Color.FromArgb(37, 37, 38);
        private static readonly Color ItemBg = Color.FromArgb(45, 45, 48);
        private static readonly Color NegativeColor = Color.FromArgb(225, 70, 70);   // 负面：红框
        private static readonly Color PositiveColor = Color.FromArgb(70, 200, 100);  // 正面：绿框
        private static readonly Color DamageColor = Color.FromArgb(235, 200, 40);    // 伤害：黄框
        private static readonly Color SelectedColor = Color.FromArgb(178, 102, 255); // 选中：紫框（带呼吸）

        private readonly string effectConfigPath;
        private readonly string screenshotDir;
        private readonly string currentValue;
        private readonly EffectUsageStats usageStats;

        private readonly TabControl tabControl;
        private readonly TabPage[] tabPages = new TabPage[TabTitles.Length];
        private readonly FlowLayoutPanel[] tabPanels = new FlowLayoutPanel[TabTitles.Length];
        private readonly TextBox filterBox;
        private readonly Label tipLabel;
        private readonly List<EffectItemControl> itemControls = new List<EffectItemControl>();
        // 帧动画定时器：统一驱动所有缩略图切帧，循环播放
        private readonly Timer frameTimer = new Timer();
        // 选中项呼吸定时器：让紫色边框明暗脉冲，更容易找到当前选中
        private readonly Timer pulseTimer = new Timer();
        private float pulsePhase;
        private EffectItemControl selected;
        // 打开时默认选中的缩略图（等窗体显示后再切页签并滚动到可视区域）
        private EffectItemControl pendingDefault;

        // 缩略图后台加载：打开面板不再一次性解码全部截图，先当前页、先第一帧，其余逐步补齐
        private volatile int currentTabIndex;
        private volatile bool loadCancelled;
        private bool deferredLoadStarted;

        /// <summary>选中返回的特效名（EffectConfig.Name），未选择时为 null</summary>
        public string SelectedEffect { get; private set; }

        /// <param name="usageStats">特效引用统计（key 为 EffectConfig.Name），可为 null</param>
        public EffectPickerForm(string effectConfigPath, string screenshotDir, string currentValue,
            EffectUsageStats usageStats)
        {
            this.effectConfigPath = effectConfigPath;
            this.screenshotDir = screenshotDir;
            this.currentValue = currentValue ?? "";
            this.usageStats = usageStats;

            Text = "选择特效";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            // 初版 1120x800，各放大 30%，超出屏幕工作区时收窄
            var wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(1456, wa.Width - 40), Math.Min(1040, wa.Height - 40));
            BackColor = PanelBg;
            Font = new Font("微软雅黑", 9F);

            // 先加筛选栏再加提示条，Dock 顺序保证提示条在最上、筛选栏紧随其下
            var filterPanel = new Panel();
            filterPanel.Dock = DockStyle.Top;
            filterPanel.Height = 34;
            filterPanel.BackColor = Color.FromArgb(45, 45, 48);

            var filterLabel = new Label();
            filterLabel.Text = "筛选：";
            filterLabel.AutoSize = false;
            filterLabel.Size = new Size(52, 24);
            filterLabel.Location = new Point(8, 5);
            filterLabel.TextAlign = ContentAlignment.MiddleLeft;
            filterLabel.ForeColor = Color.FromArgb(220, 220, 220);
            filterPanel.Controls.Add(filterLabel);

            filterBox = new TextBox();
            filterBox.Location = new Point(62, 4);
            filterBox.Size = new Size(320, 24);
            filterBox.BackColor = Color.FromArgb(30, 30, 32);
            filterBox.ForeColor = Color.FromArgb(230, 230, 230);
            filterBox.BorderStyle = BorderStyle.FixedSingle;
            filterBox.TextChanged += FilterBox_TextChanged;
            filterPanel.Controls.Add(filterBox);
            Controls.Add(filterPanel);

            tipLabel = new Label();
            tipLabel.Dock = DockStyle.Top;
            tipLabel.Height = 30;
            tipLabel.ForeColor = Color.FromArgb(220, 220, 220);
            tipLabel.BackColor = Color.FromArgb(52, 52, 56);
            tipLabel.TextAlign = ContentAlignment.MiddleLeft;
            tipLabel.Padding = new Padding(10, 0, 0, 0);
            Controls.Add(tipLabel);

            var bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 44;
            bottom.BackColor = Color.FromArgb(52, 52, 56);
            Controls.Add(bottom);

            var btnOk = new Button();
            btnOk.Text = "确定";
            btnOk.Size = new Size(90, 28);
            btnOk.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            btnOk.Location = new Point(bottom.Width - 200, 8);
            btnOk.Click += btnOk_Click;
            bottom.Controls.Add(btnOk);

            var btnCancel = new Button();
            btnCancel.Text = "取消";
            btnCancel.Size = new Size(90, 28);
            btnCancel.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            btnCancel.Location = new Point(bottom.Width - 100, 8);
            btnCancel.DialogResult = DialogResult.Cancel;
            bottom.Controls.Add(btnCancel);

            tabControl = new TabControl();
            tabControl.Dock = DockStyle.Fill;
            tabControl.Font = new Font("微软雅黑", 10F);
            tabControl.BackColor = PanelBg;
            tabControl.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabControl.ItemSize = new Size(112, 32);
            tabControl.SizeMode = TabSizeMode.Fixed;
            tabControl.DrawItem += TabControl_DrawItem;
            for (int i = 0; i < tabPages.Length; i++)
            {
                var page = new TabPage(TabTitles[i]);
                page.UseVisualStyleBackColor = false;
                page.BackColor = ScaleColor(TabColors[i], 0.22f);

                var flow = new FlowLayoutPanel();
                flow.Dock = DockStyle.Fill;
                flow.AutoScroll = true;
                flow.WrapContents = true;
                flow.BackColor = ScaleColor(TabColors[i], 0.22f);
                flow.Padding = new Padding(8);
                page.Controls.Add(flow);

                tabPanels[i] = flow;
                tabPages[i] = page;
                tabControl.TabPages.Add(page);
            }
            Controls.Add(tabControl);
            tabControl.BringToFront();
            tabControl.SelectedIndexChanged += TabControl_SelectedIndexChanged;
            currentTabIndex = tabControl.SelectedIndex;

            CancelButton = btnCancel;
            KeyPreview = true;
            KeyDown += EffectPickerForm_KeyDown;

            LoadItems();

            // 缩略图建好后启动帧动画循环
            frameTimer.Interval = FrameInterval;
            frameTimer.Tick += FrameTimer_Tick;
            frameTimer.Start();

            // 选中项紫色边框呼吸
            pulseTimer.Interval = 40;
            pulseTimer.Tick += PulseTimer_Tick;
            pulseTimer.Start();
        }

        // 呼吸：正弦推进相位并只重绘选中项
        private void PulseTimer_Tick(object sender, EventArgs e)
        {
            pulsePhase += 0.15f;
            if (pulsePhase > (float)(Math.PI * 2))
                pulsePhase -= (float)(Math.PI * 2);
            if (selected == null) return;
            selected.Pulse = (float)((Math.Sin(pulsePhase) + 1) * 0.5);
            selected.Invalidate();
        }

        // 定时切帧并重绘（单帧截图不重绘）
        private void FrameTimer_Tick(object sender, EventArgs e)
        {
            foreach (var ctl in itemControls)
                ctl.AdvanceFrame();
        }

        // 页签自绘：按 Area 主色区分，选中页签更亮并带底部亮条
        private void TabControl_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= tabControl.TabPages.Count) return;

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color baseColor = TabColors[e.Index % TabColors.Length];
            Color bgColor = selected ? baseColor : ScaleColor(baseColor, 0.55f);

            var rect = e.Bounds;
            using (var brush = new SolidBrush(bgColor))
                e.Graphics.FillRectangle(brush, rect);

            if (selected)
            {
                using (var brush = new SolidBrush(ScaleColor(baseColor, 1.25f)))
                    e.Graphics.FillRectangle(brush, new Rectangle(rect.X, rect.Bottom - 3, rect.Width, 3));
            }

            using (var pen = new Pen(Color.FromArgb(25, 25, 28)))
                e.Graphics.DrawRectangle(pen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);

            var textRect = new Rectangle(rect.X + 4, rect.Y, rect.Width - 8, rect.Height - (selected ? 2 : 0));
            TextRenderer.DrawText(e.Graphics, tabControl.TabPages[e.Index].Text, tabControl.Font, textRect, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private static Color ScaleColor(Color color, float factor)
        {
            return Color.FromArgb(
                ClampColor(color.R * factor),
                ClampColor(color.G * factor),
                ClampColor(color.B * factor));
        }

        private static int ClampColor(float value)
        {
            return Math.Max(0, Math.Min(255, (int)value));
        }

        private void EffectPickerForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }

        private void LoadItems()
        {
            Dictionary<string, Dictionary<string, string>> effects;
            try
            {
                effects = LoadEffectConfig(effectConfigPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "解析 EffectConfig 失败：" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                effects = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            }

            if (!Directory.Exists(screenshotDir))
            {
                tipLabel.Text = "截图目录不存在：" + screenshotDir;
                return;
            }

            string[] files = Directory.GetFiles(screenshotDir, "*.png");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            // 帧动画文件名为 特效名_00.png、特效名_01.png…，按基名分组；有帧文件的优先用帧，忽略旧的同名单张截图
            var frameFiles = new Dictionary<string, List<KeyValuePair<int, string>>>(StringComparer.OrdinalIgnoreCase);
            var singleFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string fileBase = Path.GetFileNameWithoutExtension(file);
                int frameIndex;
                string baseName = SplitFrameFile(fileBase, out frameIndex);
                if (frameIndex < 0)
                {
                    singleFiles[baseName] = file;
                    continue;
                }
                List<KeyValuePair<int, string>> list;
                if (!frameFiles.TryGetValue(baseName, out list))
                {
                    list = new List<KeyValuePair<int, string>>();
                    frameFiles[baseName] = list;
                }
                list.Add(new KeyValuePair<int, string>(frameIndex, file));
            }

            var baseNames = new List<string>(frameFiles.Keys);
            foreach (string name in singleFiles.Keys)
            {
                if (!frameFiles.ContainsKey(name))
                    baseNames.Add(name);
            }
            baseNames.Sort(StringComparer.OrdinalIgnoreCase);

            // 各页签先收集条目，再统一加入面板（导弹/目标型页签需要把带黄标的排到最前）
            var tabItems = new List<EffectItemControl>[TabTitles.Length];
            for (int i = 0; i < tabItems.Length; i++)
                tabItems[i] = new List<EffectItemControl>();

            foreach (string baseName in baseNames)
            {
                bool isMissile = baseName.EndsWith("_Missile", StringComparison.OrdinalIgnoreCase);
                string effectName = isMissile ? baseName.Substring(0, baseName.Length - "_Missile".Length) : baseName;

                Dictionary<string, string> cfg;
                effects.TryGetValue(effectName, out cfg);

                string type = GetConfigValue(cfg, "Type");
                string area = GetConfigValue(cfg, "Area");
                // 基础截图（配色变体各有独立 Name）未登记时按同系列 Area 推断，避免自身型特效落到目标型页签
                if (string.IsNullOrEmpty(area) && !isMissile)
                    area = InferAreaFromSeries(effects, effectName);
                string resPath = isMissile ? GetConfigValue(cfg, "MissilePath") : GetConfigValue(cfg, "EffPath");
                if (string.IsNullOrEmpty(resPath))
                    resPath = baseName;

                var item = new EffectItem();
                item.Value = cfg != null ? GetConfigValue(cfg, "Name") : effectName;
                item.DisplayName = baseName;
                item.PathName = resPath;
                item.Area = area;
                item.IsMissileEffect = !isMissile && !string.IsNullOrWhiteSpace(GetConfigValue(cfg, "MissilePath"));
                item.BorderColor = GetBorderColor(type);
                item.TypeOrder = GetTypeOrder(type);
                item.Seq = itemControls.Count;
                item.TabIndex = isMissile ? TabMissile : GetAreaTab(area);
                item.Usage = GetUsageCount(isMissile, area, item.Value);
                item.ExtraUsage = GetCount(usageStats != null ? usageStats.ExtraCounts : null, item.Value);
                // 只记录帧文件路径，缩略图在面板显示后由后台线程逐张解码，避免打开瞬间卡顿
                item.FramePaths = GetFramePaths(baseName, frameFiles, singleFiles);

                var ctl = new EffectItemControl(item);
                ctl.Click += ItemControl_Click;
                ctl.DoubleClick += ItemControl_DoubleClick;
                item.OwnerControl = ctl;
                itemControls.Add(ctl);
                tabItems[item.TabIndex].Add(ctl);
            }

            for (int i = 0; i < tabPages.Length; i++)
            {
                List<EffectItemControl> list = tabItems[i];
                // 导弹/目标型页签：带黄标（JobConfig/SoldierConfig.HitEffect 引用）的条目优先；
                // 所有页签统一按 伤害 → 正面 → 负面 排序，同类型保持原名称顺序
                bool badgeFirst = (i == TabMissile || i == TabTarget);
                list.Sort((a, b) =>
                {
                    int pa = badgeFirst && a.Item.ExtraUsage > 0 ? 0 : 1;
                    int pb = badgeFirst && b.Item.ExtraUsage > 0 ? 0 : 1;
                    if (pa != pb) return pa.CompareTo(pb);
                    if (a.Item.TypeOrder != b.Item.TypeOrder) return a.Item.TypeOrder.CompareTo(b.Item.TypeOrder);
                    return a.Item.Seq.CompareTo(b.Item.Seq);
                });
                foreach (EffectItemControl ctl in list)
                    tabPanels[i].Controls.Add(ctl);
            }
            UpdateTabCounts();

            if (itemControls.Count == 0)
            {
                tipLabel.Text = "截图目录暂无图片：" + screenshotDir;
                return;
            }

            tipLabel.Text = string.Format("共 {0} 个特效（循环播放帧动画；红框=负面，绿框=正面，黄框=伤害；选中为紫色呼吸边框；“用N”=导弹取技能HitEffect、Buff取Buff表、其余取技能特效；黄标=职业/小兵HitEffect；missile=目标型带导弹路径）　　当前值：{1}",
                itemControls.Count, string.IsNullOrEmpty(currentValue) ? "（空）" : currentValue);

            SelectDefault();
        }

        // 筛选框文本变化：按关键字实时过滤各页签条目并刷新页签计数
        private void FilterBox_TextChanged(object sender, EventArgs e)
        {
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string keyword = filterBox.Text.Trim();
            bool filtering = keyword.Length > 0;
            foreach (EffectItemControl ctl in itemControls)
            {
                bool match = !filtering || MatchesKeyword(ctl.Item, keyword);
                if (ctl.FilterMatch == match) continue;
                ctl.FilterMatch = match;
                ctl.Visible = match;
            }

            // 选中项被筛掉时清空选中，避免“确定”返回一个当前看不见的条目
            if (selected != null && !selected.FilterMatch)
            {
                selected.IsSelected = false;
                selected.Pulse = 0f;
                selected.Invalidate();
                selected = null;
            }
            UpdateTabCounts();
        }

        private static bool MatchesKeyword(EffectItem item, string keyword)
        {
            return ContainsIgnoreCase(item.DisplayName, keyword)
                || ContainsIgnoreCase(item.Value, keyword)
                || ContainsIgnoreCase(item.PathName, keyword);
        }

        private static bool ContainsIgnoreCase(string text, string keyword)
        {
            return !string.IsNullOrEmpty(text)
                && text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // 页签标题显示当前筛选后可见的条目数
        private void UpdateTabCounts()
        {
            for (int i = 0; i < tabPages.Length; i++)
            {
                int visible = 0;
                foreach (EffectItemControl ctl in tabPanels[i].Controls)
                {
                    if (ctl.FilterMatch) visible++;
                }
                tabPages[i].Text = string.Format("{0} ({1})", TabTitles[i], visible);
            }
            tabControl.Invalidate();
        }

        // 拆帧动画文件名：特效名_00.png → (特效名, 0)；不是帧文件时返回原文件名、序号 -1
        private static string SplitFrameFile(string fileBase, out int frameIndex)
        {
            frameIndex = -1;
            int underscore = fileBase.LastIndexOf('_');
            // 至少两位纯数字才当作帧序号（帧文件名固定 特效名_00.png 格式）
            if (underscore <= 0 || fileBase.Length - underscore - 1 < 2)
                return fileBase;

            string suffix = fileBase.Substring(underscore + 1);
            for (int i = 0; i < suffix.Length; i++)
            {
                if (suffix[i] < '0' || suffix[i] > '9')
                    return fileBase;
            }
            frameIndex = int.Parse(suffix);
            return fileBase.Substring(0, underscore);
        }

        // 取一个特效的全部帧文件：有帧文件按序号排；否则退回旧的单张截图
        private static List<string> GetFramePaths(string baseName,
            Dictionary<string, List<KeyValuePair<int, string>>> frameFiles,
            Dictionary<string, string> singleFiles)
        {
            List<KeyValuePair<int, string>> numbered;
            if (frameFiles.TryGetValue(baseName, out numbered) && numbered.Count > 0)
            {
                numbered.Sort((a, b) => a.Key.CompareTo(b.Key));
                var paths = new List<string>(numbered.Count);
                foreach (var pair in numbered)
                    paths.Add(pair.Value);
                return paths;
            }

            string single;
            if (singleFiles.TryGetValue(baseName, out single))
                return new List<string> { single };
            return new List<string>();
        }

        private int GetUsageCount(bool isMissile, string area, string effectName)
        {
            if (usageStats == null || string.IsNullOrEmpty(effectName)) return 0;
            if (isMissile)
                return GetCount(usageStats.MissileCounts, effectName);
            if (string.Equals((area ?? "").Trim(), "Buff", StringComparison.OrdinalIgnoreCase))
                return GetCount(usageStats.BuffCounts, effectName);
            return GetCount(usageStats.SkillCounts, effectName);
        }

        private static int GetCount(Dictionary<string, int> counts, string effectName)
        {
            if (counts == null || string.IsNullOrEmpty(effectName)) return 0;
            int count;
            return counts.TryGetValue(effectName, out count) ? count : 0;
        }

        // 默认选中当前字符串对应的截图（同名特效优先取本体，其次导弹），并切到它所在的页签
        private void SelectDefault()
        {
            if (string.IsNullOrEmpty(currentValue)) return;

            EffectItemControl match = null;
            foreach (var ctl in itemControls)
            {
                if (!string.Equals(ctl.Item.Value, currentValue, StringComparison.OrdinalIgnoreCase)) continue;
                if (!ctl.Item.DisplayName.EndsWith("_Missile", StringComparison.OrdinalIgnoreCase))
                {
                    match = ctl;
                    break;
                }
                if (match == null) match = ctl;
            }
            if (match == null) return;

            pendingDefault = match;
            SelectItem(match);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // 窗体真正显示后才能可靠切页签/滚动，把默认选中的缩略图带到可视区域
            if (pendingDefault != null)
            {
                tabControl.SelectedIndex = pendingDefault.Item.TabIndex;
                tabPanels[pendingDefault.Item.TabIndex].ScrollControlIntoView(pendingDefault);
            }
            // 先把面板显示出来，再在后台逐张解码缩略图，避免打开瞬间卡住
            StartDeferredLoad();
        }

        private void TabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            currentTabIndex = tabControl.SelectedIndex;
        }

        // 启动后台加载线程：优先默认选中项 → 当前页第一帧 → 其它页第一帧 → 其余帧
        private void StartDeferredLoad()
        {
            if (deferredLoadStarted || itemControls.Count == 0) return;
            deferredLoadStarted = true;

            var thread = new System.Threading.Thread(DeferredLoadLoop);
            thread.IsBackground = true;
            thread.Priority = System.Threading.ThreadPriority.BelowNormal;
            thread.Name = "EffectThumbLoader";
            thread.Start();
        }

        private void DeferredLoadLoop()
        {
            while (!loadCancelled)
            {
                EffectItem item = PickNextFrameItem();
                if (item == null) break;

                int frameIndex = item.NextFrameToLoad;
                Bitmap bmp;
                try
                {
                    bmp = LoadThumbnail(item.FramePaths[frameIndex]);
                }
                catch
                {
                    // 单张图损坏时用透明占位，保证后续帧序号不错位
                    bmp = new Bitmap(ThumbSize, ThumbSize);
                }

                item.NextFrameToLoad = frameIndex + 1;

                if (loadCancelled)
                {
                    bmp.Dispose();
                    break;
                }
                PostFrame(item, bmp);
            }
        }

        // 选下一个要加载的帧：默认选中项最优先，其次当前页第一帧，再次其它页第一帧，最后是剩余帧
        private EffectItem PickNextFrameItem()
        {
            if (pendingDefault != null && HasPendingFrame(pendingDefault.Item))
                return pendingDefault.Item;

            int tab = currentTabIndex;
            EffectItem best = null;
            int bestPriority = int.MaxValue;

            foreach (var ctl in itemControls)
            {
                EffectItem item = ctl.Item;
                if (!HasPendingFrame(item)) continue;

                bool firstFrame = item.NextFrameToLoad == 0;
                int priority;
                if (item.TabIndex == tab)
                    priority = firstFrame ? 0 : 2;
                else
                    priority = firstFrame ? 1 : 3;

                if (priority < bestPriority || (priority == bestPriority && item.Seq < best.Seq))
                {
                    bestPriority = priority;
                    best = item;
                }
            }
            return best;
        }

        private static bool HasPendingFrame(EffectItem item)
        {
            return item.FramePaths != null && item.NextFrameToLoad < item.FramePaths.Count;
        }

        // 解码好的缩略图交回 UI 线程追加到该特效的帧列表
        private void PostFrame(EffectItem item, Bitmap bmp)
        {
            try
            {
                if (IsDisposed || Disposing || !IsHandleCreated)
                {
                    bmp.Dispose();
                    return;
                }
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed)
                    {
                        bmp.Dispose();
                        return;
                    }
                    if (item.Frames == null)
                        item.Frames = new List<Bitmap>(item.FramePaths.Count);
                    item.Frames.Add(bmp);
                    if (item.OwnerControl != null)
                        item.OwnerControl.Invalidate();
                }));
            }
            catch (InvalidOperationException)
            {
                // 句柄已销毁/窗体正在关闭：丢弃已解码的图
                bmp.Dispose();
            }
        }

        private static Dictionary<string, Dictionary<string, string>> LoadEffectConfig(string path)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return result;

            var data = ConfigData.Parse(File.ReadAllText(path, Encoding.UTF8));
            foreach (var row in data.Rows)
            {
                string name = GetConfigValue(row, "Name");
                if (string.IsNullOrEmpty(name)) continue;
                result[name] = row;
            }
            return result;
        }

        // 未登记的基础截图按名称最长可匹配前缀找同系列已登记行，取一致的 Area（自身/范围/光环/Buff/目标）
        private static string InferAreaFromSeries(Dictionary<string, Dictionary<string, string>> effects, string effectName)
        {
            if (effects == null || string.IsNullOrEmpty(effectName)) return "";

            string prefix = effectName;
            while (prefix.Length >= 4)
            {
                string matched = null;
                bool conflict = false;
                foreach (var pair in effects)
                {
                    if (!pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    string area = (GetConfigValue(pair.Value, "Area") ?? "").Trim();
                    if (area.Length == 0) continue;
                    if (matched == null) matched = area;
                    else if (!string.Equals(matched, area, StringComparison.Ordinal)) { conflict = true; break; }
                }
                if (matched != null && !conflict) return matched;
                prefix = prefix.Substring(0, prefix.Length - 1);
            }
            return "";
        }

        // 按 EffectConfig.Area 分页签：自身 → 自身、范围 → 范围型、光环 → 光环、Buff → Buff、其余归目标型
        private static int GetAreaTab(string area)
        {
            if (area == "自身") return TabSelf;
            if (area == "范围") return TabArea;
            if (area == "光环") return TabAura;
            if (area == "Buff") return TabBuff;
            return TabTarget;
        }

        private static string GetConfigValue(Dictionary<string, string> row, string field)
        {
            if (row == null || string.IsNullOrEmpty(field)) return "";
            string value;
            return row.TryGetValue(field, out value) ? value : "";
        }

        private static Color GetBorderColor(string type)
        {
            if (type == "负面") return NegativeColor;
            if (type == "正面" || type == "增益") return PositiveColor;
            return DamageColor;
        }

        // 页签内排序权重：伤害 → 正面 → 负面
        private static int GetTypeOrder(string type)
        {
            if (type == "伤害") return 0;
            if (type == "正面" || type == "增益") return 1;
            if (type == "负面") return 2;
            return 1;
        }

        private static Bitmap LoadThumbnail(string file)
        {
            using (var src = Image.FromFile(file))
            {
                var bmp = new Bitmap(ThumbSize, ThumbSize);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(src, new Rectangle(0, 0, ThumbSize, ThumbSize));
                }
                return bmp;
            }
        }

        private void ItemControl_Click(object sender, EventArgs e)
        {
            var ctl = sender as EffectItemControl;
            if (ctl != null) SelectItem(ctl);
        }

        private void ItemControl_DoubleClick(object sender, EventArgs e)
        {
            var ctl = sender as EffectItemControl;
            if (ctl == null) return;
            SelectItem(ctl);
            ApplyAndClose();
        }

        private void btnOk_Click(object sender, EventArgs e)
        {
            ApplyAndClose();
        }

        private void ApplyAndClose()
        {
            if (selected == null)
            {
                MessageBox.Show(this, "请先点击选择一张特效截图", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SelectedEffect = selected.Item.Value;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void SelectItem(EffectItemControl ctl)
        {
            if (selected != null && selected != ctl)
            {
                selected.IsSelected = false;
                selected.Pulse = 0f;
                selected.Invalidate();
            }
            selected = ctl;
            ctl.IsSelected = true;
            ctl.Pulse = 1f;
            ctl.Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                loadCancelled = true;
                frameTimer.Stop();
                frameTimer.Dispose();
                pulseTimer.Stop();
                pulseTimer.Dispose();
                foreach (var ctl in itemControls)
                {
                    if (ctl.Item == null || ctl.Item.Frames == null)
                        continue;
                    foreach (var frame in ctl.Item.Frames)
                        frame.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        private class EffectItem
        {
            public string Value;        // 写回配置的值（EffectConfig.Name）
            public string DisplayName;  // 截图文件名（帧动画为去掉 _00 序号后的基名）
            public string PathName;     // 左上显示的资源路径
            public string Area;         // EffectConfig.Area（用于分页签）
            public bool IsMissileEffect; // EffectConfig.MissilePath 非空（目标型页签右下显示 missile 角标）
            public Color BorderColor;
            public int TypeOrder;       // 排序权重：伤害 0 / 正面 1 / 负面 2
            public int Seq;             // 原名称顺序，用于同类型内保持稳定排序
            public List<string> FramePaths; // 待解码的帧文件（后台加载用）
            public int NextFrameToLoad;     // 后台线程已解码到的帧位置
            public List<Bitmap> Frames; // 已解码的帧动画（单张截图只有 1 帧），后台逐帧补齐
            public int FrameIndex;      // 当前播放到的帧
            public int TabIndex;        // 所属页签（导弹/目标型/范围型）
            public EffectItemControl OwnerControl; // 对应的缩略图控件
            public int Usage = 0;       // 主引用计数（导弹/Buff/技能按类型取不同表）
            public int ExtraUsage = 0;  // JobConfig/SoldierConfig 额外命中数（黄色标签）
        }

        private class EffectItemControl : Control
        {
            public readonly EffectItem Item;
            public bool IsSelected;
            // 呼吸相位（0~1），由外层定时器驱动
            public float Pulse;

            private readonly Font nameFont = new Font("微软雅黑", 8F);
            private readonly Font fittedNameFont;
            private readonly Font overlayFont = new Font("微软雅黑", 7F);
            // 是否命中当前筛选关键字（Visible 在窗体未显示前不可靠，计数用该标记）
            public bool FilterMatch = true;

            public EffectItemControl(EffectItem item)
            {
                Item = item;
                fittedNameFont = CreateFittedNameFont(Item.DisplayName, ItemWidth - 4);
                Size = new Size(ItemWidth, ItemHeight);
                BackColor = ItemBg;
                Margin = new Padding(4);
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            // 按名称宽度自适应缩小字号：从 8F 逐档减到 4F，直到能完整放入名称区域
            private Font CreateFittedNameFont(string text, int maxWidth)
            {
                const float minSize = 4F;
                for (float size = nameFont.Size; size >= minSize; size -= 0.5f)
                {
                    var font = new Font(nameFont.FontFamily, size, nameFont.Style, GraphicsUnit.Point);
                    Size measured = TextRenderer.MeasureText(text ?? "", font, new Size(10000, NameHeight),
                        TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    if (measured.Width <= maxWidth)
                        return font;
                    font.Dispose();
                }
                return new Font(nameFont.FontFamily, minSize, nameFont.Style, GraphicsUnit.Point);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    nameFont.Dispose();
                    fittedNameFont.Dispose();
                    overlayFont.Dispose();
                }
                base.Dispose(disposing);
            }

            // 当前帧（单张截图恒为第 0 帧）
            private Bitmap GetCurrentFrame()
            {
                if (Item.Frames == null || Item.Frames.Count == 0)
                    return null;
                return Item.Frames[Item.FrameIndex % Item.Frames.Count];
            }

            // 定时器驱动切到下一帧并重绘；单帧截图无需重绘
            public void AdvanceFrame()
            {
                if (Item.Frames == null || Item.Frames.Count <= 1)
                    return;
                Item.FrameIndex = (Item.FrameIndex + 1) % Item.Frames.Count;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(ItemBg);

                // 选中：紫色底 + 高亮呼吸边框
                if (IsSelected)
                {
                    using (var brush = new SolidBrush(Color.FromArgb(36 + (int)(54 * Pulse), SelectedColor)))
                        g.FillRectangle(brush, ClientRectangle);
                }

                var imgRect = new Rectangle(ItemPad + 3, ItemPad, ThumbSize, ThumbSize);
                Bitmap frame = GetCurrentFrame();
                if (frame != null)
                {
                    g.DrawImage(frame, imgRect);
                }
                else
                {
                    // 缩略图还没解码出来：先画占位，后台加载完成会自动重绘
                    using (var brush = new SolidBrush(Color.FromArgb(58, 58, 62)))
                        g.FillRectangle(brush, imgRect);
                    TextRenderer.DrawText(g, "…", overlayFont, imgRect, Color.FromArgb(120, 120, 120),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }

                using (var pen = new Pen(Item.BorderColor, 3f))
                {
                    g.DrawRectangle(pen, imgRect.X - 1, imgRect.Y - 1, imgRect.Width + 2, imgRect.Height + 2);
                }

                if (IsSelected)
                {
                    int alpha = 150 + (int)(105 * Pulse);
                    float width = 2f + 2f * Pulse;
                    using (var pen = new Pen(Color.FromArgb(alpha, SelectedColor), width))
                    {
                        int inset = (int)Math.Ceiling(width * 0.5f);
                        g.DrawRectangle(pen, inset, inset, Width - inset * 2 - 1, Height - inset * 2 - 1);
                    }
                }

                // 左上：资源路径（半透明黑底 + 省略号）；右上：引用计数
                var topRect = new Rectangle(imgRect.X + 1, imgRect.Y + 1, imgRect.Width - 2, 18);
                if (topRect.Width > BadgeWidth + 10)
                {
                    var badgeRect = new Rectangle(topRect.Right - BadgeWidth, topRect.Y, BadgeWidth, topRect.Height);
                    DrawOverlayText(g, Item.Usage.ToString(), badgeRect, ContentAlignment.MiddleRight, Item.Usage > 0);
                    topRect.Width -= BadgeWidth + 1;
                }
                DrawOverlayText(g, Item.PathName, topRect, ContentAlignment.MiddleLeft, false);

                // 底部：左侧黄色额外计数（Job/Soldier 命中），右侧目标型带导弹路径的条目显示 missile 角标
                var bottomRect = new Rectangle(imgRect.X + 1, imgRect.Bottom - 19, imgRect.Width - 2, 18);
                if (Item.ExtraUsage > 0)
                {
                    var extraRect = new Rectangle(bottomRect.X, bottomRect.Y, BadgeWidth, bottomRect.Height);
                    DrawOverlayText(g, Item.ExtraUsage.ToString(), extraRect, ContentAlignment.MiddleLeft, false,
                        Color.FromArgb(235, 198, 40), Color.FromArgb(35, 30, 10));
                    bottomRect.X += BadgeWidth + 1;
                    bottomRect.Width -= BadgeWidth + 1;
                }
                if (Item.TabIndex == TabTarget && Item.IsMissileEffect)
                    DrawOverlayText(g, "missile", bottomRect, ContentAlignment.MiddleRight, false,
                        Color.FromArgb(190, 55, 95, 160), Color.White);

                // 底部：截图文件名（使用按宽度自适应缩小后的字体）
                var nameRect = new Rectangle(2, imgRect.Bottom + 2, Width - 4, NameHeight - 2);
                TextRenderer.DrawText(g, Item.DisplayName, fittedNameFont, nameRect,
                    Color.FromArgb(215, 215, 215),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            private void DrawOverlayText(Graphics g, string text, Rectangle rect, ContentAlignment align, bool highlight,
                Color? backOverride = null, Color? textOverride = null)
            {
                if (string.IsNullOrEmpty(text)) return;

                Color backColor = backOverride ?? (highlight ? Color.FromArgb(190, 60, 130, 70) : Color.FromArgb(175, 0, 0, 0));
                using (var back = new SolidBrush(backColor))
                {
                    g.FillRectangle(back, rect);
                }

                var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                flags |= align == ContentAlignment.MiddleRight ? TextFormatFlags.Right : TextFormatFlags.Left;

                var textRect = new Rectangle(rect.X + 3, rect.Y, rect.Width - 6, rect.Height);
                TextRenderer.DrawText(g, text, overlayFont, textRect, textOverride ?? Color.White, flags);
            }
        }
    }
}
