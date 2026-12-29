// ============================================================
// 战斗模拟器 · GDI+ 主窗体 —— MainForm
// 绘制战斗地图网格 / 单位（英雄方形+头像图片，士兵圆形）/ HP 条 / 飘字，
// 不做技能特效。控制区：seed、英雄下拉选择、随机阵容、开始/暂停/重置、速度。
// 防闪烁：画布用自定义 CanvasPanel 开启 OptimizedDoubleBuffer。
// ============================================================
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CommonConfig;
using UnityEngine;
using SDColor = System.Drawing.Color;

// 双缓冲画布：UserPaint + AllPaintingInWmPaint + OptimizedDoubleBuffer 消除重绘闪烁
public class CanvasPanel : Panel
{
    public CanvasPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
}

public class MainForm : Form
{
    private BattleSim _battle;
    private Timer _timer;

    // 控件
    private TextBox _seedBox;
    private NumericUpDown _soldierBox;    // 每侧小兵数量（默认 0）
    private ComboBox _heroBox;            // 英雄下拉（id+名字）
    private ComboBox _levelBox;           // 加入英雄时的等级 1~5
    private Button _toABtn, _toBBtn;      // 添加到甲/乙
    private Button _removeABtn, _removeBBtn;
    private ListBox _teamAList, _teamBList;
    private Button _randomABtn, _randomBBtn;
    private Button _startBtn, _pauseBtn, _resetBtn;
    private ComboBox _speedBox;
    private Label _statusLabel;
    private CanvasPanel _canvas;
    private RichTextBox _logBox;   // 最右侧战斗日志（技能施放/伤害，按阵营着色）
    private MenuStrip _menu;       // 顶部菜单（批量模拟入口）

    // TabControl：Tab1 选择英雄/配置，Tab2 战况（每格子单位实时属性 + Buff）
    private TabControl _tabs;
    private TabPage _tabSetup;
    private TabPage _tabBattle;
    private ListView _statusView;

    private int _skillLogIdx;      // 技能日志已消费游标
    private int _hitLogIdx;        // 伤害日志已消费游标

    private float _speed = 0.5f;   // 默认 0.5x（原 1x 过快，减半）
    private float _stepAcc;        // 速度累计器：支持 0.5x 等非整数档
    private int _statusTick;       // 战况表刷新节流计数（每 5 帧刷一次，且仅在战况 Tab 激活时）
    private bool _paused = true;
    private bool _battleDone;

    // 世界 → 画面缩放
    private float _scale = 8f;
    private PointF _viewCenter;

    // 英雄头像缓存（Textures/Skins/{Icon}.jpg）
    private static readonly string SkinDir = Path.GetFullPath(Path.Combine(
        AppDomain.CurrentDomain.BaseDirectory, @"..\..\..\..\..\Assets\Resources\Textures\Skins\"));
    private readonly Dictionary<string, Image> _iconCache = new Dictionary<string, Image>();
    private readonly Font _dmgFont = new Font("Arial", 19, FontStyle.Bold);   // 伤害飘字字体
    private readonly Font _skillFont = new Font("Microsoft YaHei", 17, FontStyle.Bold); // 技能名飘字字体

    // 下拉项：显示 "id 名字 LvX"，Tag 存 heroId
    private class HeroItem
    {
        public int Id;
        public string Name;
        public int Level = 1;   // 英雄等级 1~5，默认 1
        public override string ToString() { return Id + " " + Name + " Lv" + Level; }
    }

    public MainForm()
    {
        Text = "战斗模拟器";
        Width = 1360;
        Height = 900;
        _battle = new BattleSim();

        BuildMenu();                 // 顶部菜单，占用顶部高度，故下方内容整体下移菜单高度
        Height = 900 + _menu.Height;

        BuildUi();
        LoadLineup();   // 启动读取上次保存的双方阵容与等级（无存档则用默认阵容）
        _tabs.SelectedIndexChanged += (_s, _e) => { if (_tabs.SelectedIndex == 1) RefreshStatusView(); };
        this.FormClosing += (_s, _e) => SaveLineup();
        _timer = new Timer { Interval = 16 };
        _timer.Tick += (_s, _e) => Tick();
        _timer.Start();

        _canvas.Paint += OnPaintCanvas;
        _canvas.Resize += (_s, _e) => _canvas.Invalidate();
    }

    // ---------- UI ----------
    // 顶部菜单：批量模拟（无界面连打 N 轮，输出各武将/各物品胜率报告到日志文件）
    private void BuildMenu()
    {
        _menu = new MenuStrip { Dock = DockStyle.Top };
        var simMenu = new ToolStripMenuItem("模拟");
        simMenu.DropDownItems.Add("批量模拟战斗…", null, (s, e) => OpenBatchSim());
        _menu.Items.Add(simMenu);
        MainMenuStrip = _menu;
        Controls.Add(_menu);
    }

    // 打开批量模拟参数窗口；期间暂停主界面战斗循环，避免与批量模拟抢占随机/时间等静态状态
    private void OpenBatchSim()
    {
        _timer.Stop();
        try
        {
            using (var dlg = new BatchSimForm())
                dlg.ShowDialog(this);
        }
        finally
        {
            _timer.Start();
        }
    }

    private void BuildUi()
    {
        int left = 10, top = 8, h = 26;
        const int listHeight = 170;    // 甲乙阵容列表高度
        const int tabContentH = 216;   // Tab 内容区高度（选阵两行：选择控件 + 阵容列表）
        Label lbl;

        // 顶部 TabControl：选阵 / 战况；下方画布 + 日志
        _tabs = new TabControl { Left = left, Top = 6 + _menu.Height, Width = ClientSize.Width - 2 * left, Height = tabContentH + 24 };
        _tabSetup = new TabPage("选择英雄");
        _tabBattle = new TabPage("战况");
        _tabs.TabPages.Add(_tabSetup);
        _tabs.TabPages.Add(_tabBattle);
        Controls.Add(_tabs);

        // ---- Tab2 战况：每格子单位的实时属性 + Buff 列表 ----
        _statusView = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            BackColor = SDColor.FromArgb(24, 30, 42),
            ForeColor = SDColor.LightGray,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            Font = new Font("Microsoft YaHei", 9),
            BorderStyle = BorderStyle.None,
        };
        foreach (var col in new[]
        {
            ("名字", 140), ("阵营", 46), ("生命", 96), ("攻击", 60), ("AP", 56),
            ("护甲", 60), ("魔抗", 60), ("射程", 60), ("攻速", 66), ("蓝回复", 66), ("等级", 46), ("BUFF", 320),
        })
            _statusView.Columns.Add(new ColumnHeader { Text = col.Item1, Width = col.Item2 });
        EnableDoubleBuffer(_statusView);
        _tabBattle.Controls.Add(_statusView);

        // ---- Tab1 选择英雄：原顶部配置区 ----
        // seed
        lbl = new Label { Text = "seed:", Left = left, Top = top + 5, Width = 40 };
        _tabSetup.Controls.Add(lbl);
        _seedBox = new TextBox { Text = "1", Left = left + 45, Top = top, Width = 60 };
        _tabSetup.Controls.Add(_seedBox);

        // 每侧小兵数量
        lbl = new Label { Text = "小兵:", Left = left + 125, Top = top + 5, Width = 40 };
        _tabSetup.Controls.Add(lbl);
        _soldierBox = new NumericUpDown { Left = left + 165, Top = top, Width = 60, Minimum = 0, Maximum = 10, Value = 0 };
        _tabSetup.Controls.Add(_soldierBox);

        // 英雄下拉选择
        lbl = new Label { Text = "选择英雄:", Left = left + 250, Top = top + 5, Width = 70 };
        _tabSetup.Controls.Add(lbl);
        _heroBox = new ComboBox { Left = left + 320, Top = top, Width = 420, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var hid in HeroConfig.ConfigList
                     .Where(c => ConfigManager.IsHeroCard((int)c.Id))
                     .Select(c => new HeroItem { Id = (int)c.Id, Name = c.Name })
                     .OrderBy(x => x.Id))
            _heroBox.Items.Add(hid);
        if (_heroBox.Items.Count > 0)
            _heroBox.SelectedIndex = 0;
        _tabSetup.Controls.Add(_heroBox);

        // 加入英雄的等级（1~5，默认1）
        lbl = new Label { Text = "Lv:", Left = left + 760, Top = top + 5, Width = 26 };
        _tabSetup.Controls.Add(lbl);
        _levelBox = new ComboBox { Left = left + 786, Top = top, Width = 54, DropDownStyle = ComboBoxStyle.DropDownList };
        _levelBox.Items.AddRange(new object[] { "1", "2", "3", "4", "5" });
        _levelBox.SelectedIndex = 0;
        _tabSetup.Controls.Add(_levelBox);

        _toABtn = new Button { Text = "→甲", Left = left + 860, Top = top, Width = 52 };
        _toABtn.Click += (_s, _e) => AddToTeam(_teamAList);
        _tabSetup.Controls.Add(_toABtn);
        _toBBtn = new Button { Text = "→乙", Left = left + 918, Top = top, Width = 52 };
        _toBBtn.Click += (_s, _e) => AddToTeam(_teamBList);
        _tabSetup.Controls.Add(_toBBtn);
        _randomABtn = new Button { Text = "随机甲", Left = left + 982, Top = top, Width = 70 };
        _randomABtn.Click += (_s, _e) => { FillRandom(_teamAList); };
        _tabSetup.Controls.Add(_randomABtn);
        _randomBBtn = new Button { Text = "随机乙", Left = left + 1058, Top = top, Width = 70 };
        _randomBBtn.Click += (_s, _e) => { FillRandom(_teamBList); };
        _tabSetup.Controls.Add(_randomBBtn);
        top += h + 4;

        // 甲/乙阵容列表：按 Tab 内容宽度均分左右两列
        int contentW = ClientSize.Width - 2 * left;
        int half = (contentW - 20) / 2;
        int listW = half - 75 - 66;
        int blockB = left + half + 20;

        // 甲阵容列表
        lbl = new Label { Text = "甲(英雄):", Left = left, Top = top + 5, Width = 70 };
        _tabSetup.Controls.Add(lbl);
        _teamAList = new ListBox { Left = left + 75, Top = top, Width = listW, Height = listHeight };
        _teamAList.Items.AddRange(ParseHeroList("101001,101002,103007"));
        _tabSetup.Controls.Add(_teamAList);
        _removeABtn = new Button { Text = "移除", Left = left + 75 + listW + 6, Top = top, Width = 60 };
        _removeABtn.Click += (_s, _e) => RemoveSelected(_teamAList);
        _tabSetup.Controls.Add(_removeABtn);

        // 乙阵容列表
        lbl = new Label { Text = "乙(英雄):", Left = blockB, Top = top + 5, Width = 70 };
        _tabSetup.Controls.Add(lbl);
        _teamBList = new ListBox { Left = blockB + 75, Top = top, Width = listW, Height = listHeight };
        _teamBList.Items.AddRange(ParseHeroList("102001,102002,102003"));
        _tabSetup.Controls.Add(_teamBList);
        _removeBBtn = new Button { Text = "移除", Left = blockB + 75 + listW + 6, Top = top, Width = 60 };
        _removeBBtn.Click += (_s, _e) => RemoveSelected(_teamBList);
        _tabSetup.Controls.Add(_removeBBtn);
        top += listHeight + 4;

        // 公用控制按钮（放 Tab 外，任何页都可用）：开始/暂停/重置/速度/状态
        int ctrlTop = _tabs.Bottom + 4;
        _startBtn = new Button { Text = "开始", Left = left, Top = ctrlTop, Width = 70 };
        _startBtn.Click += (_s, _e) => StartBattle();
        Controls.Add(_startBtn);

        _pauseBtn = new Button { Text = "暂停", Left = left + 76, Top = ctrlTop, Width = 70 };
        _pauseBtn.Click += (_s, _e) =>
        {
            _paused = !_paused;
            _pauseBtn.Text = _paused ? "继续" : "暂停";
        };
        Controls.Add(_pauseBtn);

        _resetBtn = new Button { Text = "重置", Left = left + 152, Top = ctrlTop, Width = 70 };
        _resetBtn.Click += (_s, _e) => ResetBattle();
        Controls.Add(_resetBtn);

        lbl = new Label { Text = "速度:", Left = left + 235, Top = ctrlTop + 5, Width = 45 };
        Controls.Add(lbl);
        _speedBox = new ComboBox { Left = left + 280, Top = ctrlTop, Width = 60, DropDownStyle = ComboBoxStyle.DropDownList };
        _speedBox.Items.AddRange(new object[] { "0.5x", "1x", "2x", "4x" });
        _speedBox.SelectedIndex = 0;
        _speedBox.SelectedIndexChanged += (_s, _e) =>
        {
            _speed = new[] { 0.5f, 1f, 2f, 4f }[_speedBox.SelectedIndex];
        };
        Controls.Add(_speedBox);

        _statusLabel = new Label { Left = left + 360, Top = ctrlTop + 5, AutoSize = true, ForeColor = SDColor.Gray };
        Controls.Add(_statusLabel);

        // 画布（左侧战场）+ 右侧日志窗口
        const int logW = 380;
        int canvasTop = ctrlTop + h + 8;
        int canvasW = Math.Max(400, ClientSize.Width - 2 * left - 16 - logW - 16);
        _canvas = new CanvasPanel { Left = left, Top = canvasTop, Width = canvasW, Height = ClientSize.Height - canvasTop - 16 };
        _canvas.BackColor = SDColor.FromArgb(30, 36, 52);
        Controls.Add(_canvas);

        _logBox = new RichTextBox
        {
            Left = left + canvasW + 16,
            Top = canvasTop,
            Width = logW,
            Height = ClientSize.Height - canvasTop - 16,
            ReadOnly = true,
            Multiline = true,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            BackColor = SDColor.FromArgb(20, 24, 34),
            ForeColor = SDColor.LightGray,
            WordWrap = false,
            DetectUrls = false,
            Font = new Font("Microsoft YaHei", 9),
            BorderStyle = BorderStyle.FixedSingle,
        };
        Controls.Add(_logBox);
    }

    // 刷新"战况"Tab：逐行列出全部单位的实时属性与 Buff（甲蓝/乙红；死亡单位整行变灰；护盾 Buff 显示护盾剩余值）
    private void RefreshStatusView()
    {
        if (_statusView == null || ReferenceEquals(_battle, null) || _battle.World == null)
            return;
        var list = _battle.World.chessList;
        if (list == null)
            return;
        _statusView.BeginUpdate();
        _statusView.Items.Clear();
        foreach (var ch in list)
        {
            if (ch == null)
                continue;
            bool dead = ch.hp <= 0;   // 死亡单位整行变灰，仍保留显示
            string name = ch.isHero
                ? (ch.heroId > 0 && HeroConfig.HasConfig(ch.heroId) ? HeroConfig.GetConfig(ch.heroId).Name : "英雄#" + ch.heroId)
                : "士兵#" + ch.soldierId;
            string side = ch.side == 1 ? "甲" : "乙";
            string hp = ch.hp + "/" + ch.maxHp;
            string range = ch.attackRange.ToString("0");
            string aspd = ch.attackSpeed.ToString("0.##");
            string mpr = ch.mpRegen.ToString("0.##");

            // Buff 列表：BuffConfig.GetConfig(b.id).Name + 剩余秒数；护盾 Buff(BuffShield) 括号内显示护盾剩余值
            var buffSb = new System.Text.StringBuilder();
            float now = Time.time;
            if (ch.buffs != null)
            {
                foreach (var b in ch.buffs)
                {
                    if (b == null)
                        continue;
                    string bname = "?" + b.id;
                    var bcfg = BuffConfig.GetConfig(b.id);
                    if (bcfg != null) bname = bcfg.Name;
                    if (b is BuffShield)
                        buffSb.Append(bname).Append("(").Append(((BuffShield)b).GetHp().ToString("0")).Append(") ");
                    else
                        buffSb.Append(bname).Append("(").Append((b.endTime - now).ToString("0")).Append("s) ");
                }
            }

            var item = new ListViewItem(name);
            item.SubItems.Add(side);
            item.SubItems.Add(hp);
            item.SubItems.Add(ch.atk.ToString());
            item.SubItems.Add(ch.ap.ToString());
            item.SubItems.Add(ch.armor.ToString());
            item.SubItems.Add(ch.magicRes.ToString());
            item.SubItems.Add(range);
            item.SubItems.Add(aspd);
            item.SubItems.Add(mpr);
            item.SubItems.Add(ch.level.ToString());
            item.SubItems.Add(buffSb.ToString().TrimEnd());
            item.ForeColor = dead ? SDColor.Gray
                : (ch.side == 1 ? SDColor.FromArgb(120, 180, 255) : SDColor.FromArgb(255, 150, 120));
            _statusView.Items.Add(item);
        }
        _statusView.EndUpdate();
    }

    // 把下拉选中的英雄（按当前等级）加到对应阵容（去重，最多 5 个）
    private void AddToTeam(ListBox team)
    {
        if (_heroBox.SelectedItem is HeroItem src)
        {
            var item = new HeroItem { Id = src.Id, Name = src.Name, Level = _levelBox.SelectedIndex + 1 };
            if (team.Items.Cast<HeroItem>().Any(x => x.Id == item.Id))
                return;
            if (team.Items.Count >= 5)
            {
                _statusLabel.Text = "阵容最多 5 个英雄";
                return;
            }
            team.Items.Add(item);
            SaveLineup();
        }
    }

    private void RemoveSelected(ListBox team)
    {
        if (team.SelectedIndex >= 0)
        {
            team.Items.RemoveAt(team.SelectedIndex);
            SaveLineup();
        }
    }

    private void FillRandom(ListBox team)
    {
        team.Items.Clear();
        team.Items.AddRange(BuildRandomLineup());
        SaveLineup();
    }

    // 从 "id,id" 字符串构造 HeroItem 列表（默认阵容初始化用）
    private HeroItem[] ParseHeroList(string text)
    {
        var list = new List<HeroItem>();
        foreach (var part in text.Split(','))
        {
            if (int.TryParse(part.Trim(), out int id) && ConfigManager.IsHeroCard(id))
            {
                var cfg = HeroConfig.GetConfig(id);
                if (cfg != null)
                    list.Add(new HeroItem { Id = id, Name = cfg.Name });
            }
        }
        return list.ToArray();
    }

    private HeroItem[] BuildRandomLineup()
    {
        var all = HeroConfig.ConfigList
            .Where(h => ConfigManager.IsHeroCard((int)h.Id))
            .Select(h => new HeroItem { Id = (int)h.Id, Name = h.Name })
            .Distinct()
            .OrderBy(x => SysRandom.Range(0, 1000))   // 伪随机洗牌
            .Take(5)
            .ToArray();
        return all;
    }

    // ---------- 战斗控制 ----------
    public void SetSeed(int seed) { _seedBox.Text = seed.ToString(); }
    public void SetTeamA(List<int> ids) { FillTeam(_teamAList, ids); }
    public void SetTeamB(List<int> ids) { FillTeam(_teamBList, ids); }

    private void FillTeam(ListBox team, List<int> ids)
    {
        team.Items.Clear();
        foreach (var id in ids)
        {
            if (ConfigManager.IsHeroCard(id))
            {
                var cfg = HeroConfig.GetConfig(id);
                if (cfg != null)
                    team.Items.Add(new HeroItem { Id = id, Name = cfg.Name });
            }
        }
    }

    private List<int> TeamIds(ListBox team)
    {
        return team.Items.Cast<HeroItem>().Select(x => x.Id).ToList();
    }

    private void StartBattle()
    {
        if (!int.TryParse(_seedBox.Text, out int seed))
            seed = 1;

        var teamA = TeamLeveled(_teamAList);
        var teamB = TeamLeveled(_teamBList);
        if (teamA.Count == 0)
        {
            MessageBox.Show("阵容甲不能为空，请通过下拉选择英雄", "提示");
            return;
        }

        int soldierCount = (int)_soldierBox.Value;
        _battle.Setup(teamA, teamB, soldierCount);
        _battle.Start(seed);
        _stepAcc = 0;
        _statusTick = 0;
        _paused = false;
        _battleDone = false;
        _pauseBtn.Text = "暂停";
        _statusLabel.Text = "战斗进行中… 甲" + teamA.Count + "+" + soldierCount + "兵 vs 乙"
            + teamB.Count + "+" + soldierCount + "兵";
        _statusLabel.ForeColor = SDColor.LimeGreen;
        _logBox.Clear();
        _skillLogIdx = 0;
        _hitLogIdx = 0;
        SaveLineup();
        RefreshStatusView();
        if (_tabs != null) _tabs.SelectedIndex = 1;   // 进入战斗后切到"战况"Tab
        _canvas.Invalidate();
    }

    // 阵容（含等级）列表
    private List<(int id, int lv)> TeamLeveled(ListBox team)
    {
        return team.Items.Cast<HeroItem>().Select(x => (x.Id, x.Level)).ToList();
    }

    // ================= 阵容持久化：下线保存、启动读取 =================
    private string LineupSavePath
    {
        get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lineup_save.txt"); }
    }

    // 启动读取：存在存档则替换默认阵容（同时带等级），返回是否读取到内容
    private bool LoadLineup()
    {
        try
        {
            if (!File.Exists(LineupSavePath))
                return false;
            foreach (var ln in File.ReadAllLines(LineupSavePath))
            {
                bool isA = ln.StartsWith("A:");
                bool isB = ln.StartsWith("B:");
                if (!isA && !isB)
                    continue;
                var tgt = isA ? _teamAList : _teamBList;
                tgt.Items.Clear();
                foreach (var seg in ln.Substring(2).Split(','))
                {
                    if (string.IsNullOrWhiteSpace(seg))
                        continue;
                    var pp = seg.Split(':');
                    if (pp.Length != 2)
                        continue;
                    if (int.TryParse(pp[0], out int id) && int.TryParse(pp[1], out int lv)
                        && ConfigManager.IsHeroCard(id))
                    {
                        var cfg = HeroConfig.GetConfig(id);
                        if (cfg == null)
                            continue;
                        tgt.Items.Add(new HeroItem { Id = id, Name = cfg.Name, Level = Math.Max(1, Math.Min(5, lv)) });
                    }
                }
            }
            return _teamAList.Items.Count > 0 || _teamBList.Items.Count > 0;
        }
        catch (Exception ex)
        {
            GameLog.Warn("读取阵容档案失败: " + ex.Message);
            return false;
        }
    }

    // 保存双方阵容与等级（UTF-8 无 BOM）
    private void SaveLineup()
    {
        try
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("A:").Append(string.Join(",", _teamAList.Items.Cast<HeroItem>().Select(x => x.Id + ":" + x.Level))).AppendLine();
            sb.Append("B:").Append(string.Join(",", _teamBList.Items.Cast<HeroItem>().Select(x => x.Id + ":" + x.Level)));
            File.WriteAllText(LineupSavePath, sb.ToString(), new System.Text.UTF8Encoding(false));
            _statusLabel.Text = "阵容已保存";
            _statusLabel.ForeColor = SDColor.Gray;
        }
        catch (Exception ex)
        {
            GameLog.Warn("保存阵容档案失败: " + ex.Message);
        }
    }

    private void ResetBattle()
    {
        _battle = new BattleSim();
        _stepAcc = 0;
        _paused = true;
        _battleDone = false;
        _statusTick = 0;
        _pauseBtn.Text = "暂停";
        _statusLabel.Text = "已重置，点击开始";
        _statusLabel.ForeColor = SDColor.Gray;
        if (_logBox != null) _logBox.Clear();
        _skillLogIdx = 0;
        _hitLogIdx = 0;
        if (_tabs != null) _tabs.SelectedIndex = 0;   // 重置后回到"选择英雄"Tab
        RefreshStatusView();
        _canvas.Invalidate();
    }

    private void Tick()
    {
        if (_paused || _battleDone || _battle == null)
            return;
        // 速度累计器：支持 0.5x 等非整数档位（每 16ms 帧累积，满 1 步则推进一次 0.05s）
        _stepAcc += _speed;
        while (_stepAcc >= 1f)
        {
            _stepAcc -= 1f;
            _battle.Step(0.05f);
            if (_battle.IsFinished)
            {
                _battleDone = true;
                _statusLabel.Text = "战斗结束：" + (_battle.IsDraw ? "平局" : (_battle.HasWin ? "甲胜" : "乙胜"))
                    + "（时长 " + _battle.BattleTime.ToString("F1") + "s）";
                _statusLabel.ForeColor = SDColor.Orange;
                Utf8Console.WriteLine(_battle.GetResultSummary());
                if (BattleTabActive) RefreshStatusView();   // 结束帧强制刷新最终状态
                break;
            }
        }
        FlushLog();
        RefreshStatusViewThrottled();
        _canvas.Invalidate();
    }

    // 战况表节流刷新：只有当"战况"Tab 激活、且累计够 5 帧才重绘，避免整帧持续 Clear/重建导致卡顿+闪烁
    private bool BattleTabActive { get { return _tabs != null && _tabs.SelectedIndex == 1; } }
    private void RefreshStatusViewThrottled()
    {
        _statusTick++;
        if (!BattleTabActive || _statusTick % 5 != 0)
            return;
        RefreshStatusView();
    }

    // 开启列表控件的双缓冲（ListView 默认不开，频繁刷新会闪烁）
    private static void EnableDoubleBuffer(Control c)
    {
        var prop = typeof(Control).GetProperty("DoubleBuffered",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (prop != null)
            prop.SetValue(c, true, null);
    }

    // ---------- 战斗日志（右侧窗口） ----------

    // 增量追加：把自上次消费游标以来的技能施放/伤害事件写入日志，每次限 120 条防卡顿
    private void FlushLog()
    {
        if (_logBox == null || _battle == null)
            return;

        var skills = _battle.World.SkillFx;
        int s = _skillLogIdx;
        int endS = Math.Min(skills.Count, s + 120);
        for (; s < endS; s++)
        {
            var f = skills[s];
            AppendLogLine(f.side, string.Format("[{0:F1}] {1} 释放 [ {2} ]", f.time, f.heroName, f.name));
        }
        _skillLogIdx = s;

        var hits = _battle.HitFx;
        int h = _hitLogIdx;
        int endH = Math.Min(hits.Count, h + 120);
        for (; h < endH; h++)
        {
            var f = hits[h];
            string atk = string.IsNullOrEmpty(f.attackerName) ? "敌方" : f.attackerName;
            string line;
            string verb = !string.IsNullOrEmpty(f.skillName) ? "释放[ " + f.skillName + " ]" : "攻击";
            if (f.shieldAbsorb > 0)
            {
                // 盾降低与实际受伤区分：护盾吸收了 shieldAbsorb，剩余造成 damage
                if (f.damage > 0)
                    line = string.Format("[{0:F1}] {1} {2} {3}，盾吸收 {4}，造成 {5} 伤害",
                        f.time, atk, verb, f.heroName, f.shieldAbsorb, f.damage);
                else
                    line = string.Format("[{0:F1}] {1} {2} {3}，被护盾抵挡 {4} 伤害",
                        f.time, atk, verb, f.heroName, f.shieldAbsorb);
            }
            else
            {
                line = string.Format("[{0:F1}] {1} {2} {3}，造成 {4} 伤害",
                    f.time, atk, verb, f.heroName, f.damage);
            }
            AppendLogLine(f.attackerSide, line);
        }
        _hitLogIdx = h;
    }

    // 追加一行日志：甲(side1) 蓝、乙(side2) 红；超 500 行裁剪顶部
    private void AppendLogLine(int side, string text)
    {
        _logBox.SelectionStart = _logBox.TextLength;
        _logBox.SelectionLength = 0;
        _logBox.SelectionColor = side == 1
            ? SDColor.FromArgb(120, 180, 255)
            : SDColor.FromArgb(255, 150, 120);
        _logBox.AppendText(text + "\r\n");

        if (_logBox.Lines.Length > 500)
        {
            string[] lines = _logBox.Lines;
            var tail = new string[Math.Min(200, lines.Length)];
            int keep = tail.Length;
            Array.Copy(lines, lines.Length - keep, tail, 0, keep);
            _logBox.Lines = tail;
        }
        _logBox.SelectionStart = _logBox.TextLength;
        _logBox.ScrollToCaret();
    }

    // ---------- 绘制 ----------
    private void OnPaintCanvas(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_canvas.BackColor);
        if (_battle == null || _battle.World == null)
            return;

        _viewCenter = new PointF(_canvas.Width / 2f, _canvas.Height / 2f + 20);
        // 左右战斗：战场 z 向跨度 ±56（112），x 向跨度 ±26（52）
        _scale = Math.Min(_canvas.Width / 112f, _canvas.Height / 52f);

        DrawGrids(g);
        DrawUnits(g);
        DrawFriendLines(g);
        DrawMissiles(g);
        DrawHitFx(g);
        DrawSkillFx(g);

        // 飘字（淡出）
        var texts = _battle.World.battleTexts;
        float now = Time.time;
        foreach (var t in texts)
        {
            float life = t.expireTime - now;
            if (life <= 0)
                continue;
            var sp = WorldToScreen(t.worldPos);
            float alpha = Math.Max(0, life);
            int a = (int)(Math.Min(1f, alpha) * 255);
            using (var brush = new SolidBrush(SDColor.FromArgb(a, ToColor(t.color))))
            {
                g.DrawString(t.text, new Font("Arial", 10), brush, sp);
            }
        }
    }

    private void DrawGrids(Graphics g)
    {
        using (var pen = new Pen(SDColor.FromArgb(60, 60, 80), 1))
        {
            float half = 26f * _scale;
            int cells = 6;
            for (int i = 0; i <= cells; i++)
            {
                float off = -half + i * (half * 2 / cells);
                g.DrawLine(pen, _viewCenter.X - half, _viewCenter.Y + off, _viewCenter.X + half, _viewCenter.Y + off);
                g.DrawLine(pen, _viewCenter.X + off, _viewCenter.Y - half, _viewCenter.X + off, _viewCenter.Y + half);
            }
        }
    }

    // 加载英雄头像（Textures/Skins/{Icon}.jpg），带缓存；失败返回 null
    private Image LoadIcon(string name)
    {
        if (string.IsNullOrEmpty(name))
            return null;
        if (_iconCache.TryGetValue(name, out var cached))
            return cached;
        Image img = null;
        string path = Path.Combine(SkinDir, name + ".jpg");
        if (File.Exists(path))
        {
            try { img = Image.FromFile(path); } catch { img = null; }
        }
        _iconCache[name] = img;
        return img;
    }

    // 好友(武将)关系连线：同侧英雄对间存在好友关系则画粗线，颜色按 HeroFriendConfig.LineColor（表里配的颜色），默认暗灰
    private void DrawFriendLines(Graphics g)
    {
        if (ReferenceEquals(_battle, null) || _battle.World == null)
            return;
        var list = _battle.World.chessList;
        if (list == null)
            return;
        int n = list.Count;
        for (int i = 0; i < n; i++)
        {
            var a = list[i];
            if (a == null || !a.isHero || a.hp <= 0)
                continue;
            for (int j = i + 1; j < n; j++)
            {
                var b = list[j];
                if (b == null || !b.isHero || b.hp <= 0 || a.side != b.side)
                    continue;
                if (ConfigManager.GetFriendLevel(a.heroId, b.heroId) <= 0)
                    continue;
                var color = ParseFriendLineColor(ConfigManager.GetFriendLineColor(a.heroId, b.heroId));
                var p1 = WorldToScreen(a.transform.position);
                var p2 = WorldToScreen(b.transform.position);
                using (var pen = new Pen(color, 4f))
                    g.DrawLine(pen, p1, p2);
            }
        }
    }

    // 解析好友表 LineColor（HTML 色值 #RRGGBB / #AARRGGBB），未配置用 SysColor.FriendLine.DefaultLine（半透明）
    private static SDColor ParseFriendLineColor(string colorStr)
    {
        if (!string.IsNullOrEmpty(colorStr) && colorStr.StartsWith("#") && colorStr.Length >= 7)
        {
            try
            {
                int r = Convert.ToInt32(colorStr.Substring(1, 2), 16);
                int gr = Convert.ToInt32(colorStr.Substring(3, 2), 16);
                int bl = Convert.ToInt32(colorStr.Substring(5, 2), 16);
                int al = colorStr.Length >= 9 ? Convert.ToInt32(colorStr.Substring(7, 2), 16) : 200;
                return SDColor.FromArgb(al, r, gr, bl);
            }
            catch { }
        }
        var def = SysColor.FriendLine.DefaultLine;
        return SDColor.FromArgb(200, (int)(def.r * 255), (int)(def.g * 255), (int)(def.b * 255));
    }

    private void DrawUnits(Graphics g)
    {
        // 侧1(甲)在上方，侧2(乙)在下方；英雄方形+头像，士兵圆形
        foreach (var chess in _battle.World.chessList)
        {
            if (chess == null || chess.hp <= 0)
                continue;
            var sp = WorldToScreen(chess.transform.position);
            var col = chess.side == 1 ? SDColor.FromArgb(80, 160, 255) : SDColor.FromArgb(255, 120, 90);

            using (var brush = new SolidBrush(col))
            using (var border = new Pen(SDColor.Black, 1))
            {
                if (chess.isHero)
                {
                    float s = 44f;   // 方形边长（头像大一倍）
                    var rect = new RectangleF(sp.X - s / 2, sp.Y - s / 2, s, s);
                    var img = LoadIcon(chess.chessName);
                    if (img != null)
                        g.DrawImage(img, rect);
                    else
                        g.FillRectangle(brush, rect.X, rect.Y, rect.Width, rect.Height);
                    // 英雄外框用己方阵营色（甲蓝/乙红），2px
                    using (var sideBorder = new Pen(col, 2f))
                        g.DrawRectangle(sideBorder, (int)rect.X, (int)rect.Y, (int)rect.Width, (int)rect.Height);
                }
                else
                {
                    float r = 7f;
                    g.FillEllipse(brush, sp.X - r, sp.Y - r, r * 2, r * 2);
                    g.DrawEllipse(border, sp.X - r, sp.Y - r, r * 2, r * 2);
                }
            }

            // HP 条
            float rate = chess.maxHp > 0 ? (float)chess.hp / chess.maxHp : 0;
            float bw = chess.isHero ? 44f : 14f, bh = 3;
            float hpY = chess.isHero ? sp.Y - 26 : sp.Y - 13;
            using (var bg = new SolidBrush(SDColor.FromArgb(60, 60, 60)))
            using (var fg = new SolidBrush(SDColor.FromArgb(80, 220, 120)))
            using (var border = new Pen(SDColor.Black, 1))
            {
                g.FillRectangle(bg, sp.X - bw / 2, hpY, bw, bh);
                g.FillRectangle(fg, sp.X - bw / 2, hpY, bw * Math.Max(0, rate), bh);
                g.DrawRectangle(border, sp.X - bw / 2, hpY, bw, bh);
            }
            // 技能蓝条：取首个有 MP 上限(MpCost)的主动技能充能比例，显示在血条正下方
            float mpMax = 0f, mpNow = 0f;
            if (chess.skills != null)
            {
                foreach (var sk in chess.skills)
                {
                    if (sk == null) continue;
                    if (!SkillConfig.HasConfig(sk.skillId)) continue;
                    var scfg = SkillConfig.GetConfig(sk.skillId);
                    if (scfg == null || scfg.MpCost <= 0) continue;
                    mpMax = scfg.MpCost; mpNow = sk.mp;
                    break;
                }
            }
            if (mpMax > 0f)
            {
                float mpRate = Math.Max(0f, Math.Min(1f, mpNow / mpMax));
                float mpY = hpY + bh + 1;
                using (var mbg = new SolidBrush(SDColor.FromArgb(60, 60, 60)))
                using (var mfg = new SolidBrush(SDColor.FromArgb(90, 160, 255)))
                using (var mb = new Pen(SDColor.Black, 1))
                {
                    g.FillRectangle(mbg, sp.X - bw / 2, mpY, bw, bh);
                    g.FillRectangle(mfg, sp.X - bw / 2, mpY, bw * mpRate, bh);
                    g.DrawRectangle(mb, sp.X - bw / 2, mpY, bw, bh);
                }
            }
            // 护盾显示：有护盾(BuffShield)时在单位上画高透明度的白色填充圆
            if (chess.GetShieldValue() > 0)
            {
                float sr = chess.isHero ? 26f : 12f;
                using (var shieldBrush = new SolidBrush(SDColor.FromArgb(70, 255, 255, 255)))
                {
                    g.FillEllipse(shieldBrush, sp.X - sr, sp.Y - sr, sr * 2, sr * 2);
                }
            }
        }
    }

    // 绘制导弹：空心小圆圈（无特效）
    private void DrawMissiles(Graphics g)
    {
        using (var pen = new Pen(SDColor.FromArgb(255, 210, 120), 1.5f))
        {
            foreach (var m in LiveRegistry.Missiles)
            {
                if (m == null || m.gameObject == null)
                    continue;
                var sp = WorldToScreen(m.transform.position);
                float r = 4f;
                g.DrawEllipse(pen, sp.X - r, sp.Y - r, r * 2, r * 2);
            }
        }
    }

    // 绘制受击反馈：失血伤害数字飘字 + 血滴爆散 + 受击单位身上高亮描边环
    private void DrawHitFx(Graphics g)
    {
        float now = Time.time;
        SDColor blood = SDColor.FromArgb(235, 40, 40);
        var alive = _battle.World.chessList;
        foreach (var f in _battle.HitFx)
        {
            float age = now - f.time;
            if (age < 0f || age > 1.0f)
                continue;

            // 1) 失血飘字：从受击点朝攻击方方向横飘并淡出（攻击方在左侧则向左、右侧则向右）
            if (age < 0.8f)
            {
                float tt = age / 0.8f;
                var sp = WorldToScreen(f.pos);
                float offsetX = f.dirZ * tt * 30f;   // 朝攻击方水平飘
                float rise = tt * 12f;               // 轻微上浮
                int a = (int)((1f - tt) * 255);
                // 真实伤害紫字，其余红字（伤害类型由 Chess 伤害结算统一记录）
                var dmgColor = f.isReal ? SDColor.FromArgb(a, 205, 90, 255) : SDColor.FromArgb(a, 255, 70, 60);
                using (var b = new SolidBrush(dmgColor))
                    g.DrawString("-" + f.damage, _dmgFont, b, sp.X - 12 + offsetX, sp.Y - 24 - rise);
            }

            // 2) 血滴爆散：命中位置向四周喷射多个血点，随寿命外扩、下落、淡出
            int drops = 12;
            for (int j = 0; j < drops; j++)
            {
                double ang = ((f.id * 31 + j * 57) % 360) * Math.PI / 180.0;
                float tt = age / 0.55f;          // 血滴寿命 0.55s
                if (tt > 1f)
                    continue;
                float cx = spCenterX(f.pos), cy = spCenterY(f.pos);
                float dist = tt * 13f;                   // 外扩距离
                float px = (float)(cx + Math.Cos(ang) * dist);
                float py = (float)(cy + Math.Sin(ang) * dist + tt * tt * 9f); // 受重力下落
                float rr = Math.Max(1f, 3.5f * (1f - tt));
                int a = (int)((1f - tt) * 255);
                using (var b = new SolidBrush(SDColor.FromArgb(a, blood.R, 60, blood.B)))
                    g.FillEllipse(b, px - rr, py - rr, rr * 2, rr * 2);
            }

            // 3) 受击临时图形：命中单位身上一个不断扩大的高亮描边圆环
            if (age < 0.4f)
            {
                Chess ch = null;
                foreach (var c in alive)
                {
                    if (c != null && c.id == f.id && c.hp > 0) { ch = c; break; }
                }
                if (ch != null)
                {
                    var sp = WorldToScreen(ch.transform.position);
                    float tt = age / 0.4f;
                    float ringR = (ch.isHero ? 26f : 12f) * (1f + 0.8f * tt);
                    int a = (int)((1f - tt) * 255);
                    using (var pen = new Pen(SDColor.FromArgb(a, 255, 110, 110), 3f))
                        g.DrawEllipse(pen, sp.X - ringR, sp.Y - ringR, ringR * 2, ringR * 2);
                }
            }
        }
    }

    private float spCenterX(Vector3 wpos) { return _viewCenter.X + wpos.z * _scale; }
    private float spCenterY(Vector3 wpos) { return _viewCenter.Y - wpos.x * _scale; }

    // 绘制技能名飘字：施放者头上飘出技能名，向上淡出
    private void DrawSkillFx(Graphics g)
    {
        float now = Time.time;
        foreach (var f in _battle.World.SkillFx)
        {
            float age = now - f.time;
            if (age < 0f || age > 1.4f)
                continue;
            var sp = WorldToScreen(f.pos);
            float tt = age / 1.4f;
            float rise = tt * 34f;
            int a = (int)((1f - tt) * 255);
            using (var b = new SolidBrush(SDColor.FromArgb(a, 255, 225, 90)))
            {
                var sz = g.MeasureString(f.name, _skillFont);
                g.DrawString(f.name, _skillFont, b, sp.X - sz.Width / 2f, sp.Y - 30f - rise);
            }
        }
    }

    private PointF WorldToScreen(Vector3 wpos)
    {
        // 左右战斗：世界 z → 屏幕 x（side1 在左、side2 在右），世界 x → 屏幕 y
        float sx = _viewCenter.X + wpos.z * _scale;
        float sy = _viewCenter.Y - wpos.x * _scale;
        return new PointF(sx, sy);
    }

    private static SDColor ToColor(UnityEngine.Color c)
    {
        return SDColor.FromArgb(
            (int)(Math.Min(1f, c.r) * 255),
            (int)(Math.Min(1f, c.g) * 255),
            (int)(Math.Min(1f, c.b) * 255));
    }
}
