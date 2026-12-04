using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TechAdjustTool
{
    /// <summary>科技调整器主窗体：左侧节点列表、中间科技树画布、右侧属性编辑。</summary>
    public sealed class MainForm : Form
    {
        private static readonly Color TopBg = ColorTranslator.FromHtml("#181C22");

        private readonly Label lblPath;
        private readonly Label lblStatus;
        private readonly Label lblTips;
        private readonly TextBox txtSearch;
        private readonly ListBox lstNodes;
        private readonly TechGraphView graph;
        private readonly NodeInspector inspector;
        private readonly CheckBox chkLink;

        private TechStore store;
        private bool suppressListEvent;

        public MainForm()
        {
            Text = "科技调整器 - 科技表编辑";
            Size = new Size(1600, 1000);
            MinimumSize = new Size(1100, 720);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Base;

            // ---------- 顶部 ----------
            var top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 66;
            top.BackColor = TopBg;

            var title = new Label();
            title.AutoSize = true;
            title.Text = "科技调整器";
            title.Font = new Font("Microsoft YaHei UI", 14f, FontStyle.Bold);
            title.ForeColor = Theme.Accent;
            title.Location = new Point(18, 10);
            top.Controls.Add(title);

            lblPath = new Label();
            lblPath.AutoSize = false;
            lblPath.ForeColor = Theme.Faint;
            lblPath.Font = Theme.Small;
            lblPath.Location = new Point(20, 40);
            lblPath.Size = new Size(880, 18);
            lblPath.Text = "";
            top.Controls.Add(lblPath);

            var rightBar = new FlowLayoutPanel();
            rightBar.Dock = DockStyle.Right;
            rightBar.Width = 620;
            rightBar.FlowDirection = FlowDirection.RightToLeft;
            rightBar.WrapContents = false;
            rightBar.Padding = new Padding(0, 16, 10, 0);
            rightBar.BackColor = TopBg;

            var btnSave = new Button();
            btnSave.Text = "保存修改";
            btnSave.Size = new Size(104, 32);
            btnSave.FlatStyle = FlatStyle.Flat;
            btnSave.FlatAppearance.BorderColor = Theme.Accent;
            btnSave.BackColor = ColorTranslator.FromHtml("#3A3323");
            btnSave.ForeColor = ColorTranslator.FromHtml("#FFDD9A");
            btnSave.Margin = new Padding(8, 0, 0, 0);
            btnSave.Click += (s, e) => SaveChanges();
            rightBar.Controls.Add(btnSave);

            var btnReload = new Button();
            btnReload.Text = "重新加载";
            btnReload.Size = new Size(96, 32);
            btnReload.FlatStyle = FlatStyle.Flat;
            btnReload.FlatAppearance.BorderColor = Theme.Line;
            btnReload.BackColor = Theme.Card;
            btnReload.ForeColor = Theme.Muted;
            btnReload.Margin = new Padding(8, 0, 0, 0);
            btnReload.Click += (s, e) => ReloadAll(true, GetSelectedId());
            rightBar.Controls.Add(btnReload);

            var btnFit = new Button();
            btnFit.Text = "适应窗口";
            btnFit.Size = new Size(96, 32);
            btnFit.FlatStyle = FlatStyle.Flat;
            btnFit.FlatAppearance.BorderColor = Theme.Line;
            btnFit.BackColor = Theme.Card;
            btnFit.ForeColor = Theme.Muted;
            btnFit.Margin = new Padding(8, 0, 0, 0);
            btnFit.Click += (s, e) => graph.FitToView();
            rightBar.Controls.Add(btnFit);

            chkLink = new CheckBox();
            chkLink.Text = "连线模式";
            chkLink.Size = new Size(100, 32);
            chkLink.ForeColor = Theme.Text;
            chkLink.BackColor = TopBg;
            chkLink.Margin = new Padding(8, 0, 0, 0);
            chkLink.CheckedChanged += (s, e) =>
            {
                graph.LinkMode = chkLink.Checked;
                SetStatus(chkLink.Checked ? "连线模式已开启：先点前置节点，再点目标节点" : "连线模式已关闭");
            };
            rightBar.Controls.Add(chkLink);

            top.Controls.Add(rightBar);

            // ---------- 底部 ----------
            var bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 32;
            bottom.BackColor = TopBg;

            lblStatus = new Label();
            lblStatus.AutoSize = false;
            lblStatus.Dock = DockStyle.Left;
            lblStatus.Width = 760;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblStatus.Padding = new Padding(16, 0, 0, 0);
            lblStatus.Font = Theme.Base;
            lblStatus.ForeColor = Theme.Muted;
            lblStatus.Text = "";
            bottom.Controls.Add(lblStatus);

            lblTips = new Label();
            lblTips.AutoSize = false;
            lblTips.Dock = DockStyle.Fill;
            lblTips.TextAlign = ContentAlignment.MiddleRight;
            lblTips.Padding = new Padding(0, 0, 16, 0);
            lblTips.Font = Theme.Small;
            lblTips.ForeColor = Theme.Faint;
            lblTips.Text = "滚轮缩放 · 拖动空白平移 · 双击空白适应 · 拖动节点到另一个节点可交换配置（Id/坐标/前置不变）";
            bottom.Controls.Add(lblTips);

            // ---------- 左侧节点列表 ----------
            var left = new Panel();
            left.Dock = DockStyle.Left;
            left.Width = 260;
            left.BackColor = Theme.Card;
            left.Padding = new Padding(12, 10, 12, 10);

            var lblNodes = new Label();
            lblNodes.AutoSize = false;
            lblNodes.Dock = DockStyle.Top;
            lblNodes.Height = 26;
            lblNodes.Text = "节点列表";
            lblNodes.Font = Theme.Title;
            lblNodes.ForeColor = Theme.Text;
            left.Controls.Add(lblNodes);

            txtSearch = new TextBox();
            txtSearch.Dock = DockStyle.Top;
            txtSearch.BackColor = ColorTranslator.FromHtml("#161A20");
            txtSearch.ForeColor = Theme.Text;
            txtSearch.BorderStyle = BorderStyle.FixedSingle;
            txtSearch.Font = Theme.Base;
            txtSearch.PlaceholderText = "搜索 Id / 名称 / 分支";
            txtSearch.TextChanged += (s, e) => RefreshNodeList(true);
            left.Controls.Add(txtSearch);

            var spacer = new Panel();
            spacer.Dock = DockStyle.Top;
            spacer.Height = 8;
            spacer.BackColor = Theme.Card;
            left.Controls.Add(spacer);

            lstNodes = new ListBox();
            lstNodes.Dock = DockStyle.Fill;
            lstNodes.DrawMode = DrawMode.OwnerDrawFixed;
            lstNodes.ItemHeight = 38;
            lstNodes.BorderStyle = BorderStyle.None;
            lstNodes.BackColor = Theme.Bg;
            lstNodes.ForeColor = Theme.Text;
            lstNodes.Font = Theme.Base;
            lstNodes.IntegralHeight = false;
            lstNodes.DrawItem += DrawNodeItem;
            lstNodes.SelectedIndexChanged += OnListSelectionChanged;
            left.Controls.Add(lstNodes);

            // 停靠顺序：先 fill，再左右，再上下
            graph = new TechGraphView();
            graph.Dock = DockStyle.Fill;
            graph.NodeSelected += OnGraphNodeSelected;
            graph.NodeDataChanged += OnGraphNodeDataChanged;
            graph.StatusMessage += SetStatus;

            var right = new Panel();
            right.Dock = DockStyle.Right;
            right.Width = 380;
            right.BackColor = Theme.Card;

            inspector = new NodeInspector();
            inspector.Dock = DockStyle.Fill;
            inspector.NodeChanged += OnInspectorChanged;
            right.Controls.Add(inspector);

            Controls.Add(graph);
            Controls.Add(left);
            Controls.Add(right);
            Controls.Add(bottom);
            Controls.Add(top);

            ReloadAll(false, 0);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            graph.FitToView();
        }

        private int GetSelectedId()
        {
            TechNode node = lstNodes.SelectedItem as TechNode;
            return node != null ? node.Id : 0;
        }

        private void ReloadAll(bool confirmDiscard, int keepId)
        {
            if (confirmDiscard && store != null && store.IsDirty)
            {
                if (MessageBox.Show(this, "当前有未保存的修改，重新加载会丢弃它们，是否继续？",
                        "确认", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    return;
            }

            TechStore loaded;
            try
            {
                string root = ConfigIO.LocateRoot();
                if (string.IsNullOrEmpty(root))
                {
                    MessageBox.Show(this, "未找到仓库根目录（需包含 Assets/Resources/Scripts/Configs）。",
                        "加载失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                loaded = ConfigIO.Load(root);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "加载配置失败：" + ex.Message, "加载失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            store = loaded;
            lblPath.Text = store.ConfigPath;
            graph.SetStore(store);
            inspector.SetStore(store);
            txtSearch.Text = "";
            RefreshNodeList(false);

            TechNode select = store.Get(keepId);
            if (select == null)
                select = store.Get(7001);
            if (select == null && store.Nodes.Count > 0)
                select = store.Nodes[0];
            ApplySelection(select);
            UpdateStatus();
        }

        private void RefreshNodeList(bool preserveSelection)
        {
            if (store == null)
                return;

            int keepId = GetSelectedId();
            string keyword = txtSearch.Text.Trim();

            var items = new List<TechNode>();
            foreach (TechNode node in store.Nodes)
            {
                if (keyword.Length == 0 ||
                    node.Id.ToString().Contains(keyword) ||
                    node.Name.Contains(keyword) ||
                    node.Category.Contains(keyword))
                    items.Add(node);
            }

            suppressListEvent = true;
            lstNodes.BeginUpdate();
            lstNodes.Items.Clear();
            foreach (TechNode node in items)
                lstNodes.Items.Add(node);

            int selectIndex = -1;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Id == keepId)
                {
                    selectIndex = i;
                    break;
                }
            }
            if (selectIndex < 0 && store.Nodes.Count > 0)
            {
                TechNode selected = graph.SelectedNode;
                if (selected != null)
                {
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (items[i].Id == selected.Id)
                        {
                            selectIndex = i;
                            break;
                        }
                    }
                }
            }
            lstNodes.SelectedIndex = selectIndex;
            lstNodes.EndUpdate();
            suppressListEvent = false;
        }

        private void ApplySelection(TechNode node)
        {
            graph.SelectNode(node);
            inspector.SetNode(node);
            SelectInList(node);
        }

        private void SelectInList(TechNode node)
        {
            if (node == null || lstNodes.Items.Count == 0)
                return;
            suppressListEvent = true;
            for (int i = 0; i < lstNodes.Items.Count; i++)
            {
                TechNode item = lstNodes.Items[i] as TechNode;
                if (item != null && item.Id == node.Id)
                {
                    lstNodes.SelectedIndex = i;
                    break;
                }
            }
            suppressListEvent = false;
        }

        private void OnListSelectionChanged(object sender, EventArgs e)
        {
            if (suppressListEvent)
                return;
            TechNode node = lstNodes.SelectedItem as TechNode;
            if (node == null)
                return;
            graph.SelectNode(node);
            inspector.SetNode(node);
            UpdateStatus();
        }

        private void OnGraphNodeSelected(TechNode node)
        {
            inspector.SetNode(node);
            SelectInList(node);
            UpdateStatus();
        }

        private void OnGraphNodeDataChanged(TechNode node)
        {
            inspector.RefreshPosition();
            if (inspector.CurrentNode == node)
                inspector.ReloadFromNode();
            inspector.RefreshRelations();
            lstNodes.Invalidate();
            UpdateStatus();
        }

        private void OnInspectorChanged()
        {
            graph.Invalidate();
            lstNodes.Invalidate();
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            if (store == null)
            {
                lblStatus.Text = "未加载";
                return;
            }
            if (store.IsDirty)
            {
                lblStatus.ForeColor = Theme.Accent;
                lblStatus.Text = string.Format("未保存：{0} 个节点已修改 · 共 {1} 个节点",
                    store.DirtyIds.Count, store.Nodes.Count);
            }
            else
            {
                lblStatus.ForeColor = Theme.Muted;
                lblStatus.Text = string.Format("已保存 · 共 {0} 个节点", store.Nodes.Count);
            }
        }

        private void SetStatus(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                UpdateStatus();
                return;
            }
            lblStatus.ForeColor = Theme.Text;
            lblStatus.Text = message;
        }

        private void DrawNodeItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lstNodes.Items.Count)
                return;
            TechNode node = lstNodes.Items[e.Index] as TechNode;
            if (node == null)
                return;

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color back = selected ? ColorTranslator.FromHtml("#2E3642") : Theme.Bg;
            using (var brush = new SolidBrush(back))
                e.Graphics.FillRectangle(brush, e.Bounds);

            using (var strip = new SolidBrush(node.Shape == 2 ? Theme.Equipment : Theme.CategoryColor(node.Category)))
                e.Graphics.FillRectangle(strip, new Rectangle(e.Bounds.X, e.Bounds.Y + 3, 4, e.Bounds.Height - 6));

            Color nameColor = selected ? Color.White : Theme.Text;
            using (var brush = new SolidBrush(nameColor))
                e.Graphics.DrawString(node.Id + "  " + node.Name, Theme.Bold, brush,
                    e.Bounds.X + 12, e.Bounds.Y + 3);

            string meta = string.Format("{0} · {1}", CategoryText(node.Category),
                node.Shape == 2 ? "图纸" : "学会属性");
            using (var brush = new SolidBrush(Theme.Muted))
                e.Graphics.DrawString(meta, Theme.Small, brush, e.Bounds.X + 12, e.Bounds.Y + 20);
        }

        private static string CategoryText(string category)
        {
            switch (category)
            {
                case "Melee": return "近战";
                case "Defense": return "防御";
                case "Archer": return "弓箭";
                case "Mage": return "法师";
                case "Soldier": return "士兵";
                case "Support": return "辅助";
                case "Core": return "核心";
                default: return string.IsNullOrEmpty(category) ? "未分类" : category;
            }
        }

        private void SaveChanges()
        {
            if (store == null)
                return;
            if (!store.IsDirty)
            {
                MessageBox.Show(this, "没有需要保存的修改。", "保存", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<string> errors = ConfigIO.Validate(store);
            if (errors.Count > 0)
            {
                var lines = new List<string>();
                int max = Math.Min(errors.Count, 20);
                for (int i = 0; i < max; i++)
                    lines.Add("· " + errors[i]);
                if (errors.Count > max)
                    lines.Add(string.Format("… 共 {0} 个问题", errors.Count));
                MessageBox.Show(this, "保存前校验未通过：\n\n" + string.Join("\n", lines.ToArray()),
                    "校验失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show(this,
                    string.Format("将把 {0} 个节点的修改写入：\n{1}\n\n是否继续？",
                        store.DirtyIds.Count, store.ConfigPath),
                    "保存修改", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            int keepId = GetSelectedId();
            try
            {
                int written = ConfigIO.Save(store);
                ReloadAll(false, keepId);
                MessageBox.Show(this, string.Format("已写入 {0} 行科技节点。", written),
                    "保存成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "写入失败：" + ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (store != null && store.IsDirty)
            {
                if (MessageBox.Show(this, "还有未保存的修改，确定要退出吗？",
                        "确认退出", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    e.Cancel = true;
            }
        }
    }
}
