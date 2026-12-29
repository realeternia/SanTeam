// ============================================================
// 战斗模拟器 · 批量模拟参数窗口 —— BatchSimForm
// 由主窗体菜单打开：输入剧本/双方武将数量/小兵数量/小兵等级/羁绊开关/运行轮数/是否随机装备，
// 点"开始战斗"后无界面连打并把各武将、各物品胜率报告输出到日志文件。
// ============================================================
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CommonConfig;

public class BatchSimForm : Form
{
    // 剧本下拉项：显示 "Id 剧本名"，Tag 存剧本Id（Id=-1 为全剧本）
    private class ScenarioItem
    {
        public int Id;
        public string Name;
        public override string ToString() { return Id < 0 ? Name : Id + " " + Name; }
    }

    private ComboBox _scenarioBox;
    private NumericUpDown _heroCountBox;
    private NumericUpDown _soldierCountBox;
    private NumericUpDown _soldierLevelBox;
    private NumericUpDown[] _qualityLevelBoxes;
    private CheckBox _factionChk, _friendChk, _jobChk, _equipChk;
    private NumericUpDown _roundsBox;
    private Button _startBtn, _openBtn;
    private Label _status;
    private string _lastReport;

    public BatchSimForm()
    {
        Text = "批量模拟战斗";
        Width = 600;
        Height = 660;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BuildUi();
    }

    private void BuildUi()
    {
        const int left = 16, rowH = 34;
        Label lbl;

        // ---- 剧本与阵容 ----
        var lineupGroup = new GroupBox { Text = "剧本与阵容", Left = left, Top = 12, Width = 556, Height = 180 };
        Controls.Add(lineupGroup);
        int y = 24;

        lbl = new Label { Text = "剧本:", Left = 14, Top = y + 5, Width = 110 };
        lineupGroup.Controls.Add(lbl);
        _scenarioBox = new ComboBox { Left = 130, Top = y, Width = 410, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var cfg in ScenarioConfig.ConfigList.OrderBy(c => c.Id))
            _scenarioBox.Items.Add(new ScenarioItem { Id = cfg.Id, Name = cfg.Name });
        // 全剧本：所有英雄参战，品质/阵营取各剧本最高品质
        _scenarioBox.Items.Add(new ScenarioItem { Id = HeroScenario.AllScenariosId, Name = "全剧本（所有英雄·取各剧本最高品质）" });
        if (_scenarioBox.Items.Count > 0)
            _scenarioBox.SelectedIndex = 0;
        lineupGroup.Controls.Add(_scenarioBox);
        y += rowH;

        lbl = new Label { Text = "每侧武将数量(1~6):", Left = 14, Top = y + 5, Width = 130 };
        lineupGroup.Controls.Add(lbl);
        _heroCountBox = new NumericUpDown { Left = 150, Top = y, Width = 80, Minimum = 1, Maximum = 6, Value = 6 };
        lineupGroup.Controls.Add(_heroCountBox);
        y += rowH;

        lbl = new Label { Text = "每侧小兵数量(0~20):", Left = 14, Top = y + 5, Width = 140 };
        lineupGroup.Controls.Add(lbl);
        _soldierCountBox = new NumericUpDown { Left = 150, Top = y, Width = 80, Minimum = 0, Maximum = 20, Value = 4 };
        lineupGroup.Controls.Add(_soldierCountBox);
        lbl = new Label { Text = "（全部近战小兵，占最前排）", Left = 240, Top = y + 5, Width = 300, ForeColor = Color.Gray };
        lineupGroup.Controls.Add(lbl);
        y += rowH;

        lbl = new Label { Text = "小兵等级(1~30):", Left = 14, Top = y + 5, Width = 130 };
        lineupGroup.Controls.Add(lbl);
        _soldierLevelBox = new NumericUpDown { Left = 150, Top = y, Width = 80, Minimum = 1, Maximum = 30, Value = 6 };
        lineupGroup.Controls.Add(_soldierLevelBox);

        // ---- 品质等级（默认取 SimConfig，可在此修改） ----
        var qualityGroup = new GroupBox { Text = "品质等级（品质1~5，小数按概率进位，可修改）", Left = left, Top = 202, Width = 556, Height = 76 };
        Controls.Add(qualityGroup);
        _qualityLevelBoxes = new NumericUpDown[SimConfig.QualityHeroLevels.Length];
        for (int i = 0; i < _qualityLevelBoxes.Length; i++)
        {
            int x = 20 + i * 104;
            lbl = new Label { Text = "Q" + (i + 1) + ":", Left = x, Top = 33, Width = 30 };
            qualityGroup.Controls.Add(lbl);
            var box = new NumericUpDown
            {
                Left = x + 30, Top = 28, Width = 62,
                DecimalPlaces = 1, Increment = 0.1m, Minimum = 1m, Maximum = 5m,
                Value = Math.Max(1m, Math.Min(5m, (decimal)SimConfig.QualityHeroLevels[i])),
            };
            _qualityLevelBoxes[i] = box;
            qualityGroup.Controls.Add(box);
        }

        // ---- 羁绊加成 ----
        var bonusGroup = new GroupBox { Text = "羁绊加成（开启后按该类型成组抽阵容，默认全关）", Left = left, Top = 288, Width = 556, Height = 74 };
        Controls.Add(bonusGroup);
        _factionChk = new CheckBox { Text = "国家", Left = 20, Top = 28, Width = 100 };
        _friendChk = new CheckBox { Text = "好友", Left = 150, Top = 28, Width = 100 };
        _jobChk = new CheckBox { Text = "职业", Left = 280, Top = 28, Width = 100 };
        bonusGroup.Controls.Add(_factionChk);
        bonusGroup.Controls.Add(_friendChk);
        bonusGroup.Controls.Add(_jobChk);

        // ---- 运行设置 ----
        var runGroup = new GroupBox { Text = "运行设置", Left = left, Top = 372, Width = 556, Height = 158 };
        Controls.Add(runGroup);

        lbl = new Label { Text = "运行轮数:", Left = 14, Top = 33, Width = 90 };
        runGroup.Controls.Add(lbl);
        _roundsBox = new NumericUpDown { Left = 110, Top = 28, Width = 100, Minimum = 1, Maximum = 100000, Value = 100 };
        runGroup.Controls.Add(_roundsBox);

        _equipChk = new CheckBox { Text = "随机给装备（每个武将一件 400 段道具）", Left = 14, Top = 66, Width = 520 };
        runGroup.Controls.Add(_equipChk);

        _startBtn = new Button { Text = "开始战斗", Left = 14, Top = 104, Width = 120, Height = 32 };
        _startBtn.Click += (s, e) => StartBatch();
        runGroup.Controls.Add(_startBtn);

        _openBtn = new Button { Text = "打开报告", Left = 146, Top = 104, Width = 110, Height = 32, Enabled = false };
        _openBtn.Click += (s, e) => OpenReport();
        runGroup.Controls.Add(_openBtn);

        _status = new Label { Left = left + 4, Top = 542, Width = 548, Height = 60, ForeColor = Color.Gray };
        Controls.Add(_status);
    }

    private void InitializeComponent()
    {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(BatchSimForm));
            this.SuspendLayout();
            // 
            // BatchSimForm
            // 
            this.ClientSize = new System.Drawing.Size(284, 261);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.Name = "BatchSimForm";
            this.ResumeLayout(false);

    }

    // 开始批量模拟（无界面连打，后台线程执行，避免卡住窗体）
    private async void StartBatch()
    {
        var opt = new BatchSimRunner.Options
        {
            HeroCount = (int)_heroCountBox.Value,
            SoldierCount = (int)_soldierCountBox.Value,
            SoldierLevel = (int)_soldierLevelBox.Value,
            ScenarioId = _scenarioBox.SelectedItem is ScenarioItem si ? si.Id : 1,
            QualityHeroLevels = _qualityLevelBoxes.Select(b => (float)b.Value).ToArray(),
            EnableFaction = _factionChk.Checked,
            EnableFriend = _friendChk.Checked,
            EnableJob = _jobChk.Checked,
            Rounds = (int)_roundsBox.Value,
            RandomEquip = _equipChk.Checked,
        };

        SetRunning(true);
        _openBtn.Enabled = false;
        _status.ForeColor = Color.Gray;
        _status.Text = "模拟运行中…";

        string path = null;
        try
        {
            path = await Task.Run(() => BatchSimRunner.Run(opt, ReportProgress));
        }
        catch (Exception ex)
        {
            GameLog.Error("批量模拟异常: " + ex);
            MessageBox.Show(this, "模拟失败: " + ex.Message, "错误");
        }

        SetRunning(false);
        if (!string.IsNullOrEmpty(path))
        {
            _lastReport = path;
            _openBtn.Enabled = true;
            _status.ForeColor = Color.Green;
            _status.Text = "完成，报告已输出：" + path;
        }
        else
        {
            _status.ForeColor = Color.OrangeRed;
            _status.Text = "未生成报告（请检查英雄池/参数）";
        }
    }

    // 后台线程进度回调（切回 UI 线程更新）
    private void ReportProgress(int done, int total)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        try
        {
            BeginInvoke(new Action(() => { _status.Text = "模拟运行中… " + done + "/" + total + " 轮"; }));
        }
        catch
        {
            // 窗体已关闭，忽略
        }
    }

    private void SetRunning(bool running)
    {
        _scenarioBox.Enabled = !running;
        _heroCountBox.Enabled = !running;
        _soldierCountBox.Enabled = !running;
        _soldierLevelBox.Enabled = !running;
        foreach (var box in _qualityLevelBoxes)
            box.Enabled = !running;
        _factionChk.Enabled = !running;
        _friendChk.Enabled = !running;
        _jobChk.Enabled = !running;
        _roundsBox.Enabled = !running;
        _equipChk.Enabled = !running;
        _startBtn.Enabled = !running;
    }

    private void OpenReport()
    {
        if (string.IsNullOrEmpty(_lastReport) || !File.Exists(_lastReport))
            return;
        try
        {
            Process.Start(_lastReport);
        }
        catch (Exception ex)
        {
            GameLog.Warn("打开报告失败: " + ex.Message);
        }
    }
}
