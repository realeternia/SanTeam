using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace SkillBaseTool
{
    /// <summary>技能编辑面板（弹窗内使用）：模板 / 目标选取 / 特殊效果 / 表现 分栏勾选，右侧竖列已选模块与价格。</summary>
    public sealed class ScoreView : UserControl
    {
        /// <summary>目标筛选类组件的分类名（单独成栏）。</summary>
        private const string TargetCategory = "目标筛选";
        /// <summary>纯表现类组件（弹道/命中特效强化，不计分）的分类名（单独成栏）。</summary>
        private const string PresentationCategory = "表现";
        /// <summary>左侧编辑区宽度（三栏：目标选取 / 特殊效果 / 表现）。</summary>
        private const int LeftWidth = 1040;
        /// <summary>组件列表行底色：普通选中 / 已勾选 / 已勾选且选中。</summary>
        private static readonly Color RowSelectedBg = ColorTranslator.FromHtml("#2B3440");
        private static readonly Color RowCheckedBg = ColorTranslator.FromHtml("#233A52");
        private static readonly Color RowCheckedSelectedBg = ColorTranslator.FromHtml("#2E4C69");

        private readonly DataStore store;
        private readonly SkillRow skill;
        private bool suppress;

        private ComboBox cboTemplate;
        private TextBox txtSearchSelect;
        private TextBox txtSearchEffect;
        private TextBox txtSearchPresent;
        private ListBox clbSelect;
        private ListBox clbEffect;
        private ListBox clbPresent;
        private ListBox clbDetail;
        private Label lblSkillInfo;
        private Label lblTotal;
        private Label lblParts;
        private Label lblDetailTitle;
        private RichTextBox txtHints;
        /// <summary>已勾选的组件名（ListBox 不支持 owner-draw 勾选状态，勾选状态自行维护）。</summary>
        private readonly HashSet<string> checkedNames = new HashSet<string>();
        /// <summary>切换模板后待写回的 Type / 脚本（null 表示未切换或该模板无绑定）。</summary>
        private string pendingType;
        private string pendingScript;
        private bool templateChanged;
        /// <summary>组件名 → 当前配置中引用它的技能数（按 Lv1 行统计，一个技能只计一次）。</summary>
        private readonly Dictionary<string, int> moduleUsage = new Dictionary<string, int>();

        public ScoreView(DataStore data, SkillRow target)
        {
            store = data;
            skill = target;
            BuildModuleUsage();
            BackColor = Theme.Bg;
            BuildUi();
            FillTemplates();
            RebuildComponents(skill.Modules);
        }

        /// <summary>统计每个组件当前被多少技能引用，供选择列表右侧展示。</summary>
        private void BuildModuleUsage()
        {
            moduleUsage.Clear();
            foreach (var row in store.Skills)
            {
                if (row.Lv != 1)
                    continue;
                foreach (string name in row.Modules)
                {
                    if (string.IsNullOrEmpty(name))
                        continue;
                    int n;
                    moduleUsage.TryGetValue(name, out n);
                    moduleUsage[name] = n + 1;
                }
            }
        }

        private void BuildUi()
        {
            var left = new Panel { Dock = DockStyle.Left, Width = LeftWidth, BackColor = Theme.Card, Padding = new Padding(12) };

            var leftTop = new Panel { Dock = DockStyle.Top, Height = 124, BackColor = Theme.Card };
            lblSkillInfo = new Label
            {
                Text = "技能：" + skill.Display + " · " + skill.Type + " · " + skill.ScriptName,
                Font = Theme.Bold,
                ForeColor = Theme.Text,
                AutoSize = false,
                Location = new Point(0, 0),
                Size = new Size(LeftWidth - 40, 20),
            };

            var lblTpl = new Label
            {
                Text = "技能模板（颜色=品质，右侧=价格）",
                Font = Theme.Small,
                ForeColor = Theme.Muted,
                Location = new Point(0, 28),
                AutoSize = true,
            };
            cboTemplate = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Card2,
                ForeColor = Theme.Text,
                Font = Theme.Base,
                Location = new Point(0, 48),
                Size = new Size(LeftWidth - 40, 26),
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 22,
            };
            cboTemplate.DrawItem += DrawTemplateItem;
            cboTemplate.SelectedIndexChanged += (s, e) => { if (!suppress) OnTemplateChanged(); };

            leftTop.Controls.AddRange(new Control[] { lblSkillInfo, lblTpl, cboTemplate });

            var panes = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Theme.Card,
                Padding = new Padding(0),
            };
            panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24f));
            panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            panes.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            panes.Controls.Add(BuildPane("目标选取", "目标筛选组件（勾选后写入 Modules；×N=已被 N 个技能引用）",
                out clbSelect, out txtSearchSelect), 0, 0);
            panes.Controls.Add(BuildPane("特殊效果", "状态 / 增伤 / 士兵 / 特殊机制 / 数值与节奏组件（×N=已被 N 个技能引用）",
                out clbEffect, out txtSearchEffect), 1, 0);
            panes.Controls.Add(BuildPane("表现", "弹道 / 命中特效强化等纯表现组件（不计分、不影响结算；×N=引用数）",
                out clbPresent, out txtSearchPresent), 2, 0);

            var leftBottom = new Panel { Dock = DockStyle.Bottom, Height = 70, BackColor = Theme.Card };
            lblTotal = new Label
            {
                Text = "0",
                Font = Theme.Num,
                ForeColor = Theme.Accent,
                Location = new Point(0, 2),
                Size = new Size(200, 40),
            };
            lblParts = new Label
            {
                Text = "",
                Font = Theme.Small,
                ForeColor = Theme.Muted,
                Location = new Point(0, 44),
                Size = new Size(LeftWidth - 40, 18),
            };
            leftBottom.Controls.AddRange(new Control[] { lblTotal, lblParts });

            left.Controls.Add(panes);
            left.Controls.Add(leftBottom);
            left.Controls.Add(leftTop);

            var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(14) };
            var rightTop = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Theme.Bg };
            lblDetailTitle = new Label
            {
                Text = "已选模块 / 价格明细",
                Font = Theme.Bold,
                ForeColor = Theme.Text,
                AutoSize = true,
                Location = new Point(0, 6),
            };
            rightTop.Controls.Add(lblDetailTitle);

            clbDetail = new ListBox
            {
                Dock = DockStyle.Top,
                Height = 300,
                BackColor = Theme.RowBg,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.None,
                Font = Theme.Base,
                IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 30,
                HorizontalScrollbar = false,
            };
            clbDetail.DrawItem += DrawDetailItem;

            txtHints = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.RowBg,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.None,
                Font = Theme.Base,
                ReadOnly = true,
                DetectUrls = false,
                ScrollBars = RichTextBoxScrollBars.Vertical,
            };
            right.Controls.Add(txtHints);
            right.Controls.Add(clbDetail);
            right.Controls.Add(rightTop);

            Controls.Add(right);
            Controls.Add(left);
        }

        /// <summary>构建单个组件选择栏（标题 + 说明 + 搜索 + 可勾选列表）。</summary>
        private Panel BuildPane(string title, string hint, out ListBox list, out TextBox search)
        {
            var pane = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Padding = new Padding(0, 4, 8, 0) };
            var lblTitle = new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 22,
                Font = Theme.Bold,
                ForeColor = Theme.Text,
            };
            var lblHint = new Label
            {
                Text = hint,
                Dock = DockStyle.Top,
                Height = 18,
                Font = Theme.Small,
                ForeColor = Theme.Muted,
            };
            var box = new TextBox
            {
                Dock = DockStyle.Top,
                BackColor = Theme.Card2,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.Base,
            };
            var listBox = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.RowBg,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.None,
                Font = Theme.Base,
                IntegralHeight = false,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 26,
                HorizontalScrollbar = false,
            };
            listBox.DrawItem += DrawComponentItem;
            listBox.MouseDown += ToggleComponentAt;
            box.TextChanged += (s, e) => ApplyFilter();

            pane.Controls.Add(listBox);
            pane.Controls.Add(box);
            pane.Controls.Add(lblHint);
            pane.Controls.Add(lblTitle);

            list = listBox;
            search = box;
            return pane;
        }

        private void FillTemplates()
        {
            suppress = true;
            cboTemplate.Items.Clear();
            cboTemplate.Items.Add("(无模板)");
            int selected = 0;
            foreach (var t in store.Templates.OrderBy(x => x.Id))
            {
                int idx = cboTemplate.Items.Add(t);
                if (t.Name == skill.TemplateName)
                    selected = idx;
            }
            cboTemplate.SelectedIndex = selected;
            suppress = false;
        }

        private void DrawTemplateItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0)
                return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var bg = new SolidBrush(selected ? ColorTranslator.FromHtml("#2B3440") : Theme.Card2))
                e.Graphics.FillRectangle(bg, e.Bounds);

            var tpl = cboTemplate.Items[e.Index] as TemplateRow;
            if (tpl == null)
            {
                TextRenderer.DrawText(e.Graphics, "(无模板)", Theme.Base, e.Bounds, Theme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                return;
            }
            Color color = Theme.QualityColor(tpl.Quality);
            var leftRect = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 170, e.Bounds.Height);
            var rightRect = new Rectangle(e.Bounds.Right - 164, e.Bounds.Y, 160, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, tpl.Name, Theme.Base, leftRect, color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, "Q" + tpl.Quality + "  价格 " + tpl.Score.ToString("0.##"),
                Theme.Small, rightRect, color, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        }

        private void DrawComponentItem(object sender, DrawItemEventArgs e)
        {
            var list = sender as ListBox;
            if (list == null || e.Index < 0)
                return;
            var comp = list.Items[e.Index] as ComponentRow;
            if (comp == null)
                return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            bool check = checkedNames.Contains(comp.Name);
            // 打勾的行整行底色高亮，选中态再亮一档
            Color rowBg = check
                ? (selected ? RowCheckedSelectedBg : RowCheckedBg)
                : (selected ? RowSelectedBg : Theme.RowBg);
            using (var bg = new SolidBrush(rowBg))
                e.Graphics.FillRectangle(bg, e.Bounds);

            Color color = Theme.QualityColor(comp.Quality);
            string leftText = (check ? "☑ " : "☐ ") + comp.Name;
            var leftRect = new Rectangle(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 146, e.Bounds.Height);
            var countRect = new Rectangle(e.Bounds.Right - 140, e.Bounds.Y, 50, e.Bounds.Height);
            var priceRect = new Rectangle(e.Bounds.Right - 88, e.Bounds.Y, 82, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, leftText, Theme.Base, leftRect, color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            int used;
            moduleUsage.TryGetValue(comp.Name, out used);
            TextRenderer.DrawText(e.Graphics, "×" + used, Theme.Small, countRect, UsageColor(used),
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
            DrawPrice(e.Graphics, comp.Score, priceRect, Theme.Bold);
        }

        /// <summary>引用次数配色：0 灰、1-3 白、4-6 绿、7-10 黄、10 以上红。</summary>
        private static Color UsageColor(int count)
        {
            if (count <= 0)
                return Theme.Faint;
            if (count <= 3)
                return Theme.Text;
            if (count <= 6)
                return Theme.Ok;
            if (count <= 10)
                return Theme.Warn;
            return Theme.Danger;
        }

        /// <summary>已选模块明细：名字按品质染色，价格右对齐加粗放大。</summary>
        private void DrawDetailItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0)
                return;
            var comp = clbDetail.Items[e.Index] as ComponentRow;
            if (comp == null)
                return;
            using (var bg = new SolidBrush(e.Index % 2 == 0 ? Theme.RowBg : Theme.RowAlt))
                e.Graphics.FillRectangle(bg, e.Bounds);

            Color color = Theme.QualityColor(comp.Quality);
            var nameRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 240, e.Bounds.Height);
            var catRect = new Rectangle(nameRect.Right, e.Bounds.Y, 90, e.Bounds.Height);
            var priceRect = new Rectangle(e.Bounds.Right - 134, e.Bounds.Y, 120, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, comp.Name, Theme.Bold, nameRect, color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, comp.Category, Theme.Small, catRect, Theme.Faint,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
            DrawPrice(e.Graphics, comp.Score, priceRect, Theme.Title);
        }

        private static void DrawPrice(Graphics g, double score, Rectangle rect, Font font)
        {
            Color color = score < 0 ? Theme.Ok : Theme.PriceColor(score);
            string text = (score >= 0 ? "+" : "") + score.ToString("0.##");
            TextRenderer.DrawText(g, text, font, rect, color,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        }

        private void RebuildComponents(IEnumerable<string> presetChecked)
        {
            if (presetChecked != null)
            {
                checkedNames.Clear();
                foreach (string name in presetChecked)
                {
                    if (!string.IsNullOrEmpty(name))
                        checkedNames.Add(name);
                }
            }
            ApplyFilter();
            clbSelect.Invalidate();
            clbEffect.Invalidate();
            clbPresent.Invalidate();
            Recalc();
        }

        /// <summary>按各自搜索词刷新三栏列表（目标筛选 / 特殊效果 / 表现）。</summary>
        private void ApplyFilter()
        {
            FillList(clbSelect, txtSearchSelect.Text, c => c.Category == TargetCategory);
            FillList(clbEffect, txtSearchEffect.Text, c => c.Category != TargetCategory && c.Category != PresentationCategory);
            FillList(clbPresent, txtSearchPresent.Text, c => c.Category == PresentationCategory);
            clbSelect.Invalidate();
            clbEffect.Invalidate();
            clbPresent.Invalidate();
        }

        private void FillList(ListBox list, string keyword, Func<ComponentRow, bool> inPane)
        {
            string q = (keyword ?? "").Trim();
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var c in store.Components.OrderBy(x => x.Id))
            {
                if (!inPane(c))
                    continue;
                if (q.Length > 0 && c.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                    && c.Category.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                list.Items.Add(c);
            }
            list.EndUpdate();
        }

        /// <summary>单击整行切换勾选（两个组件栏共用）。</summary>
        private void ToggleComponentAt(object sender, MouseEventArgs e)
        {
            var list = sender as ListBox;
            if (list == null)
                return;
            int idx = list.IndexFromPoint(e.Location);
            if (idx < 0 || idx >= list.Items.Count)
                return;
            var comp = list.Items[idx] as ComponentRow;
            if (comp == null)
                return;
            if (!checkedNames.Remove(comp.Name))
                checkedNames.Add(comp.Name);
            list.Invalidate();
            Recalc();
        }

        private List<string> CheckedNames()
        {
            return store.Components.Where(c => checkedNames.Contains(c.Name)).Select(c => c.Name).ToList();
        }

        private string SelectedTemplate()
        {
            var tpl = cboTemplate.SelectedItem as TemplateRow;
            return tpl == null ? null : tpl.Name;
        }

        /// <summary>切换模板时联动 Type / 脚本：顶部预览立即更新，确定时随模板一起写回五级。</summary>
        private void OnTemplateChanged()
        {
            templateChanged = true;
            string type, script;
            if (SkillGen.TryGetTemplateBinding(store, SelectedTemplate(), skill.Type, out type, out script))
            {
                pendingType = type;
                pendingScript = script;
            }
            else
            {
                pendingType = null;
                pendingScript = null;
            }
            UpdateSkillInfo();
            Recalc();
        }

        private void UpdateSkillInfo()
        {
            string type = string.IsNullOrEmpty(pendingType) ? skill.Type : pendingType;
            string script = string.IsNullOrEmpty(pendingScript) ? skill.ScriptName : pendingScript;
            lblSkillInfo.Text = "技能：" + skill.Display + " · " + type + " · " + script;
        }

        private void Recalc()
        {
            var result = SkillGen.Evaluate(store, skill, SelectedTemplate(), CheckedNames());
            lblTotal.Text = result.Total.ToString("0.##");
            lblTotal.ForeColor = Theme.PriceColor(result.Total);
            lblParts.Text = string.Format("模板 {0:0.##}  +  组件 {1:0.##}（>10 黄 / >13 红）",
                result.TemplateScore, result.ComponentScore);

            var picked = store.Components.Where(c => checkedNames.Contains(c.Name)).OrderBy(x => x.Id).ToList();
            lblDetailTitle.Text = string.Format("已选模块 {0} 个 · 组件价 {1:0.##} · 总价 {2:0.##}",
                picked.Count, result.ComponentScore, result.Total);
            lblDetailTitle.ForeColor = Theme.PriceColor(result.Total);

            clbDetail.BeginUpdate();
            clbDetail.Items.Clear();
            foreach (var comp in picked)
                clbDetail.Items.Add(comp);
            clbDetail.EndUpdate();
            clbDetail.Invalidate();

            txtHints.Clear();
            foreach (string line in result.Hints)
            {
                txtHints.SelectionStart = txtHints.TextLength;
                txtHints.SelectionColor = line.Contains("⚠") ? Theme.Warn : Theme.Text;
                txtHints.AppendText(line + Environment.NewLine);
            }
        }

        /// <summary>写回当前技能的 Template / Modules（同 Sname 五级一起）；切换过模板时同步 Type / ScriptName。</summary>
        public int ApplyToSkill()
        {
            string tpl = SelectedTemplate() ?? "";
            var mods = CheckedNames();
            bool rebind = templateChanged && !string.IsNullOrEmpty(pendingType) && !string.IsNullOrEmpty(pendingScript);
            var rows = store.Skills.Where(s => s.Sname == skill.Sname).ToList();
            foreach (var row in rows)
            {
                // 取消勾选的组件：同步清掉它写进 Strength2 / TargetType 的残留键与标签
                if (row.Modules != null && row.Modules.Length > 0)
                    SkillGen.RemoveComponentEffects(store, row, row.Modules.Where(m => !mods.Contains(m)), mods);

                row.TemplateName = tpl;
                row.Modules = mods.ToArray();
                if (rebind)
                {
                    row.Args[Col.Type] = CfgUtil.Quote(pendingType);
                    row.Args[Col.ScriptName] = CfgUtil.Quote(pendingScript);
                }
            }
            ConfigIO.SaveSkillRows(store, rows.Select(r => r.Id));
            return rows.Count;
        }
    }
}
