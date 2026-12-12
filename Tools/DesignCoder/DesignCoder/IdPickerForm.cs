using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DesignCoder
{
    /// <summary>可勾选的配置项：Id + 名字 + 附加说明（如好友组的拥有武将）。</summary>
    public class IdPickerItem
    {
        public int Id;
        public string Name;
        public string Detail;
    }

    /// <summary>
    /// 配置项多选面板（PlayerConfig 的 LikeJob/LikeForce/LikeFriend 用）：
    /// 按 Id/名字列出候选配置项，勾选后确定返回勾选的 Id 列表（表格里显示名字，存储仍是 Id）。
    /// 好友组额外显示“拥有武将”列，只列品质4/5的英雄。
    /// </summary>
    public sealed class IdPickerForm : Form
    {
        private readonly ListView listView;
        private readonly List<IdPickerItem> items;

        /// <summary>勾选返回的 Id 列表（按候选配置顺序）</summary>
        public List<int> SelectedIds { get; private set; }

        /// <param name="detailTitle">附加说明列的标题，null 或空表示不显示该列</param>
        public IdPickerForm(string title, List<IdPickerItem> items, List<int> currentIds, string detailTitle)
        {
            this.items = items ?? new List<IdPickerItem>();
            var current = new HashSet<int>(currentIds ?? new List<int>());
            SelectedIds = new List<int>();

            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            Size = new Size(660, 680);
            MinimumSize = new Size(420, 360);
            Font = new Font("微软雅黑", 9F);
            BackColor = Color.FromArgb(30, 30, 30);
            ForeColor = Color.FromArgb(220, 220, 220);

            var tipLabel = new Label();
            tipLabel.Dock = DockStyle.Top;
            tipLabel.Height = 30;
            tipLabel.TextAlign = ContentAlignment.MiddleLeft;
            tipLabel.Padding = new Padding(10, 0, 0, 0);
            tipLabel.BackColor = Color.FromArgb(52, 52, 56);
            tipLabel.ForeColor = Color.FromArgb(220, 220, 220);
            tipLabel.Text = string.Format("勾选要加入的项目（可多选），共 {0} 项；确定后写回表格（表格显示名字，存储 Id）", this.items.Count);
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

            var btnAll = AddBottomButton(bottom, "全选", 10);
            btnAll.Click += delegate
            {
                foreach (ListViewItem lvi in listView.Items)
                    lvi.Checked = true;
            };

            var btnNone = AddBottomButton(bottom, "全不选", 106);
            btnNone.Click += delegate
            {
                foreach (ListViewItem lvi in listView.Items)
                    lvi.Checked = false;
            };

            listView = new ListView();
            listView.Dock = DockStyle.Fill;
            listView.View = View.Details;
            listView.CheckBoxes = true;
            listView.FullRowSelect = true;
            listView.GridLines = true;
            listView.HideSelection = false;
            listView.MultiSelect = false;
            listView.BackColor = Color.FromArgb(37, 37, 38);
            listView.ForeColor = Color.FromArgb(220, 220, 220);
            listView.Columns.Add("Id", 70, HorizontalAlignment.Left);
            listView.Columns.Add("名字", 150, HorizontalAlignment.Left);

            bool showDetail = !string.IsNullOrEmpty(detailTitle);
            if (showDetail)
                listView.Columns.Add(detailTitle, 380, HorizontalAlignment.Left);

            foreach (IdPickerItem item in this.items)
            {
                var lvi = new ListViewItem(item.Id.ToString());
                lvi.SubItems.Add(item.Name ?? "");
                if (showDetail)
                    lvi.SubItems.Add(item.Detail ?? "");
                lvi.Tag = item;
                lvi.Checked = current.Contains(item.Id);
                listView.Items.Add(lvi);
            }
            Controls.Add(listView);
            listView.BringToFront();

            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }

        private static Button AddBottomButton(Panel parent, string text, int x)
        {
            var btn = new Button();
            btn.Text = text;
            btn.Size = new Size(90, 28);
            btn.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            btn.Location = new Point(x, 8);
            parent.Controls.Add(btn);
            return btn;
        }

        private void btnOk_Click(object sender, EventArgs e)
        {
            SelectedIds = new List<int>();
            foreach (ListViewItem lvi in listView.Items)
            {
                if (!lvi.Checked) continue;
                IdPickerItem item = lvi.Tag as IdPickerItem;
                if (item == null) continue;
                SelectedIds.Add(item.Id);
            }
            DialogResult = DialogResult.OK;
        }
    }
}
