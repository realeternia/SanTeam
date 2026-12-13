// ============================================================
// 选牌模拟器 · WinForm 主窗体 —— MainForm
// 输入模拟回合数（默认 30），点“开始模拟”后复用游戏真实 AI/商店源码，
// 无头驱动 8 名 AI 玩家逐回合买牌；过程中买入/卖出记录实时输出到日志窗口并落盘。
// 模拟在后台线程执行，日志通过 BeginInvoke 回到 UI 线程刷新，避免界面卡死。
// ============================================================
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

public class MainForm : Form
{
    private NumericUpDown _roundBox;
    private Button _startBtn;
    private Button _openLogBtn;
    private RichTextBox _logBox;
    private Label _statusLabel;
    private LineupChart _chart;

    private volatile bool _running;
    private string _lastLogFile;

    public MainForm()
    {
        Text = "选牌模拟器";
        Width = 900;
        Height = 720;
        BuildUi();
    }

    private void BuildUi()
    {
        int left = 12, top = 12, h = 26;

        var lbl = new Label { Text = "模拟轮次:", Left = left, Top = top + 5, Width = 70, AutoSize = true };
        Controls.Add(lbl);

        _roundBox = new NumericUpDown
        {
            Left = left + 75,
            Top = top,
            Width = 70,
            Minimum = 1,
            Maximum = 100,   // 配置表 GameRoundConfig 上限 100
            Value = 30,
        };
        Controls.Add(_roundBox);

        _startBtn = new Button { Text = "开始模拟", Left = left + 160, Top = top, Width = 90 };
        _startBtn.Click += (_s, _e) => StartSim();
        Controls.Add(_startBtn);

        _openLogBtn = new Button { Text = "打开日志目录", Left = left + 258, Top = top, Width = 110, Enabled = false };
        _openLogBtn.Click += (_s, _e) => OpenLogDir();
        Controls.Add(_openLogBtn);

        _statusLabel = new Label
        {
            Left = left + 380,
            Top = top + 5,
            AutoSize = true,
            ForeColor = Color.Gray,
            Text = "就绪：输入轮次后点击“开始模拟”",
        };
        Controls.Add(_statusLabel);

        top += h + 6;

        // 上阵价值折线图：每名玩家一条线，横轴回合、纵轴上阵价值（价格×卡等级）
        _chart = new LineupChart
        {
            Left = left,
            Top = top,
            Width = ClientSize.Width - 2 * left,
            Height = 200,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        Controls.Add(_chart);

        top += _chart.Height + 8;

        _logBox = new RichTextBox
        {
            Left = left,
            Top = top,
            Width = ClientSize.Width - 2 * left,
            Height = ClientSize.Height - top - 16,
            ReadOnly = true,
            Multiline = true,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            BackColor = Color.FromArgb(20, 24, 34),
            ForeColor = Color.LightGray,
            WordWrap = false,
            DetectUrls = false,
            Font = new Font("Microsoft YaHei", 9),
            BorderStyle = BorderStyle.FixedSingle,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
        };
        Controls.Add(_logBox);
    }

    private void StartSim()
    {
        if (_running)
            return;

        int rounds = (int)_roundBox.Value;
        _running = true;
        _startBtn.Enabled = false;
        _roundBox.Enabled = false;
        _openLogBtn.Enabled = false;
        _logBox.Clear();
        _chart.Clear();
        _statusLabel.Text = "模拟中…";
        _statusLabel.ForeColor = Color.LimeGreen;

        var sim = new CardPickSim { Rounds = rounds };
        sim.InitLogFile(LogDir);
        _lastLogFile = sim.LogFilePath;
        sim.OnLog = line => AppendLog(line);
        sim.OnRichLog = line => AppendRichLog(line);
        sim.OnRoundStats = stat => UpdateChart(stat);
        sim.OnFinished = (ok, msg) => FinishSim(ok, msg);

        var thread = new Thread(() => sim.Run()) { IsBackground = true, Name = "CardPickSim" };
        thread.Start();
    }

    private void FinishSim(bool ok, string message)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        BeginInvoke((Action)(() =>
        {
            _running = false;
            _startBtn.Enabled = true;
            _roundBox.Enabled = true;
            _openLogBtn.Enabled = _lastLogFile != null;
            _statusLabel.Text = message;
            _statusLabel.ForeColor = ok ? Color.LimeGreen : Color.OrangeRed;
        }));
    }

    private void AppendLog(string line)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        BeginInvoke((Action)(() =>
        {
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.SelectionLength = 0;
            _logBox.SelectionColor = _logBox.ForeColor;
            _logBox.AppendText(line + "\r\n");
            TrimLog();
        }));
    }

    // 品质着色日志（阵容）：逐段设置颜色后再追加文字，段间不换行
    private void AppendRichLog(CardPickSim.LogLine line)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        BeginInvoke((Action)(() =>
        {
            foreach (var seg in line.Segments)
            {
                _logBox.SelectionStart = _logBox.TextLength;
                _logBox.SelectionLength = 0;
                _logBox.SelectionColor = seg.Quality > 0 ? ToDrawingColor(SysColor.GetQualityColor(seg.Quality)) : _logBox.ForeColor;
                _logBox.AppendText(seg.Text);
            }
            _logBox.SelectionColor = _logBox.ForeColor;
            _logBox.AppendText("\r\n");
            TrimLog();
        }));
    }

    // UnityEngine.Color（品质色）转 WinForms 颜色
    private static Color ToDrawingColor(UnityEngine.Color c)
    {
        return Color.FromArgb((int)(c.r * 255f), (int)(c.g * 255f), (int)(c.b * 255f));
    }

    // 裁剪顶部避免长跑后文本框过大，并滚动到底部
    private void TrimLog()
    {
        if (_logBox.Lines.Length > 5000)
        {
            string[] lines = _logBox.Lines;
            int keep = 2000;
            var tail = new string[keep];
            Array.Copy(lines, lines.Length - keep, tail, 0, keep);
            _logBox.Lines = tail;
        }
        _logBox.SelectionStart = _logBox.TextLength;
        _logBox.ScrollToCaret();
    }

    // 折线图更新（模拟在后台线程，切回 UI 线程再刷新）
    private void UpdateChart(CardPickSim.RoundStat stat)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        BeginInvoke((Action)(() => _chart.Append(stat)));
    }

    private void OpenLogDir()
    {
        try
        {
            if (_lastLogFile != null && File.Exists(_lastLogFile))
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + _lastLogFile + "\"");
            else
                System.Diagnostics.Process.Start("explorer.exe", "\"" + LogDir + "\"");
        }
        catch (Exception e)
        {
            MessageBox.Show("打开日志目录失败：" + e.Message, "提示");
        }
    }

    // 模拟器目录下 Logs/（与 GameLog 输出目录一致）
    private static string LogDir
    {
        get { return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\Logs")); }
    }
}

// ============================================================
// 上阵价值折线图：每名玩家一条线（横轴回合，纵轴 价格×卡等级 总和）
// 由 CardPickSim.OnRoundStats 每回合喂一次数据，自绘（不依赖 Chart 控件）
// ============================================================
public class LineupChart : Panel
{
    private readonly List<CardPickSim.RoundStat> _data = new List<CardPickSim.RoundStat>();

    // 8 名玩家固定配色（深色背景下可区分）
    private static readonly Color[] Palette =
    {
        Color.FromArgb(79, 195, 247),   // P0 亮蓝
        Color.FromArgb(255, 138, 101),  // P1 橙
        Color.FromArgb(129, 199, 132),  // P2 绿
        Color.FromArgb(186, 104, 200),  // P3 紫
        Color.FromArgb(255, 213, 79),   // P4 黄
        Color.FromArgb(229, 115, 115),  // P5 红
        Color.FromArgb(100, 181, 246),  // P6 蓝
        Color.FromArgb(161, 136, 127),  // P7 棕
    };

    private readonly Font _axisFont = new Font("Microsoft YaHei", 8f);
    private readonly Font _legendFont = new Font("Microsoft YaHei", 8.5f, FontStyle.Bold);

    public LineupChart()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.FromArgb(16, 20, 28);
        BorderStyle = BorderStyle.FixedSingle;
    }

    public void Clear()
    {
        _data.Clear();
        Invalidate();
    }

    public void Append(CardPickSim.RoundStat stat)
    {
        if (stat == null || stat.Values == null)
            return;
        _data.Add(stat);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        const int padLeft = 48, padRight = 14, padTop = 34, padBottom = 24;
        var plot = new Rectangle(padLeft, padTop,
            Math.Max(10, Width - padLeft - padRight),
            Math.Max(10, Height - padTop - padBottom));

        int playerCount = 0;
        int maxValue = 0;
        foreach (var st in _data)
        {
            if (st.Values.Length > playerCount)
                playerCount = st.Values.Length;
            foreach (int v in st.Values)
            {
                if (v > maxValue)
                    maxValue = v;
            }
        }
        if (playerCount == 0)
            playerCount = 8;
        double step = NiceStep(Math.Max(1, maxValue) / 4.0);
        double axisMax = step * 4;

        DrawLegend(g, playerCount);

        using (var gridPen = new Pen(Color.FromArgb(44, 52, 66)))
        using (var borderPen = new Pen(Color.FromArgb(70, 78, 92)))
        {
            // Y 轴刻度与水平网格
            for (int i = 0; i <= 4; i++)
            {
                int y = plot.Bottom - (int)Math.Round(plot.Height * i / 4.0);
                if (i > 0)
                    g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                string label = ((int)Math.Round(step * i)).ToString();
                var size = g.MeasureString(label, _axisFont);
                g.DrawString(label, _axisFont, Brushes.Gray, plot.Left - size.Width - 6, y - size.Height / 2f);
            }
            g.DrawRectangle(borderPen, plot);

            if (_data.Count == 0)
            {
                const string hint = "等待模拟数据…（每回合结束刷新一次）";
                var hs = g.MeasureString(hint, _axisFont);
                g.DrawString(hint, _axisFont, Brushes.DimGray,
                    plot.Left + (plot.Width - hs.Width) / 2f,
                    plot.Top + (plot.Height - hs.Height) / 2f);
                return;
            }

            // X 轴回合刻度（最多约 10 个）
            int tickStep = Math.Max(1, (int)Math.Ceiling(_data.Count / 10.0));
            for (int i = 0; i < _data.Count; i += tickStep)
            {
                int x = XOf(i, plot);
                g.DrawLine(gridPen, x, plot.Top, x, plot.Bottom);
                string label = _data[i].Round.ToString();
                var size = g.MeasureString(label, _axisFont);
                g.DrawString(label, _axisFont, Brushes.Gray, x - size.Width / 2f, plot.Bottom + 4);
            }

            // 每名玩家一条折线，末点画圆点
            for (int p = 0; p < playerCount; p++)
            {
                var color = Palette[p % Palette.Length];
                using (var pen = new Pen(color, 1.8f))
                {
                    Point? prev = null;
                    for (int i = 0; i < _data.Count; i++)
                    {
                        var vals = _data[i].Values;
                        if (p >= vals.Length)
                        {
                            prev = null;
                            continue;
                        }
                        var pt = new Point(XOf(i, plot), YOf(vals[p], plot, axisMax));
                        if (prev.HasValue)
                            g.DrawLine(pen, prev.Value, pt);
                        prev = pt;
                        if (i == _data.Count - 1)
                        {
                            using (var dot = new SolidBrush(color))
                                g.FillEllipse(dot, pt.X - 2.5f, pt.Y - 2.5f, 5f, 5f);
                        }
                    }
                }
            }
        }
    }

    private void DrawLegend(Graphics g, int playerCount)
    {
        float x = 8;
        float y = 5;
        var latest = _data.Count > 0 ? _data[_data.Count - 1].Values : null;
        for (int p = 0; p < playerCount; p++)
        {
            string text = "P" + p + (latest != null && p < latest.Length ? " " + latest[p] : string.Empty);
            var size = g.MeasureString(text, _legendFont);
            float itemWidth = 12 + size.Width + 12;
            if (x + itemWidth > Width - 8)
            {
                x = 8;
                y += 16;
            }
            using (var brush = new SolidBrush(Palette[p % Palette.Length]))
                g.FillRectangle(brush, x, y + 3, 9, 9);
            g.DrawString(text, _legendFont, Brushes.Gainsboro, x + 12, y);
            x += itemWidth;
        }
    }

    private int XOf(int index, Rectangle plot)
    {
        if (plot.Width <= 0)
            return plot.Left;
        double ratio = _data.Count <= 1 ? 0.5 : index / (double)(_data.Count - 1);
        return plot.Left + (int)Math.Round(plot.Width * ratio);
    }

    private static int YOf(int value, Rectangle plot, double axisMax)
    {
        if (axisMax <= 0)
            return plot.Bottom;
        double ratio = value / axisMax;
        return plot.Bottom - (int)Math.Round(plot.Height * ratio);
    }

    private static double NiceStep(double raw)
    {
        if (raw <= 0)
            return 1;
        double pow = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double m = raw / pow;
        double nice = m <= 1 ? 1 : m <= 2 ? 2 : m <= 5 ? 5 : 10;
        return nice * pow;
    }
}
