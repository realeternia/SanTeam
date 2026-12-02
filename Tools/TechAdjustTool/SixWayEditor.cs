using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TechAdjustTool
{
    /// <summary>
    /// 六方向前后关系编辑器：按科技树交错网格（横向 220、纵向 180、错位 110）取六个相邻格。
    /// 每个方向点击循环切换：无 → 去 → 回 → 无；没有相邻节点的边界方向不可调。
    /// 去 = 本节点是前置（箭头指向邻格）；回 = 邻格是前置（箭头指向本节点）。
    /// </summary>
    public sealed class SixWayEditor : Panel
    {
        private enum DirState
        {
            None,
            Out,
            In
        }

        private sealed class Slot
        {
            public string Name;
            public int Dx;
            public int Dy;
            public Button Button;
            public TechNode Neighbor;
            public DirState State;
        }

        private static readonly Color OutBack = ColorTranslator.FromHtml("#1F3A28");
        private static readonly Color OutText = ColorTranslator.FromHtml("#8BE0A8");
        private static readonly Color OutBorder = ColorTranslator.FromHtml("#3AAE57");
        private static readonly Color InBack = ColorTranslator.FromHtml("#1D2C44");
        private static readonly Color InText = ColorTranslator.FromHtml("#9CC0FF");
        private static readonly Color InBorder = ColorTranslator.FromHtml("#3F7BE0");
        private static readonly Color NoneBack = ColorTranslator.FromHtml("#22272F");
        private static readonly Color NoneText = ColorTranslator.FromHtml("#8B93A1");
        private static readonly Color NoneBorder = ColorTranslator.FromHtml("#2B313A");
        private static readonly Color EdgeBack = ColorTranslator.FromHtml("#191D22");
        private static readonly Color EdgeText = ColorTranslator.FromHtml("#565E6B");
        private static readonly Color EdgeBorder = ColorTranslator.FromHtml("#22272F");

        private readonly List<Slot> slots = new List<Slot>();
        private readonly ToolTip tip = new ToolTip();
        private readonly Label centerLabel;

        private TechStore store;
        private TechNode node;

        public event Action Changed;

        public SixWayEditor()
        {
            BackColor = Theme.Card;
            DoubleBuffered = true;
            Width = 330;
            Height = 190;

            AddSlot("西北", -110, 180, 28, 2);
            AddSlot("东北", 110, 180, 210, 2);
            AddSlot("西", -220, 0, 0, 52);
            AddSlot("东", 220, 0, 238, 52);
            AddSlot("西南", -110, -180, 28, 102);
            AddSlot("东南", 110, -180, 210, 102);

            centerLabel = new Label();
            centerLabel.AutoSize = false;
            centerLabel.Location = new Point(101, 52);
            centerLabel.Size = new Size(128, 36);
            centerLabel.TextAlign = ContentAlignment.MiddleCenter;
            centerLabel.BackColor = ColorTranslator.FromHtml("#171B21");
            centerLabel.ForeColor = Theme.Muted;
            centerLabel.Font = Theme.Small;
            centerLabel.BorderStyle = BorderStyle.FixedSingle;
            centerLabel.AutoEllipsis = true;
            centerLabel.Text = "本节点";
            Controls.Add(centerLabel);

            var legend = new Label();
            legend.AutoSize = false;
            legend.Location = new Point(0, 144);
            legend.Size = new Size(330, 46);
            legend.ForeColor = Theme.Faint;
            legend.Font = Theme.Small;
            legend.Text = "去 = 本节点为前置，箭头指向邻格；回 = 邻格为前置，箭头指向本节点。\n"
                + "点击循环：无 → 去 → 回 → 无；边界方向不可调。";
            Controls.Add(legend);

            SetData(null, null);
        }

        private void AddSlot(string name, int dx, int dy, int x, int y)
        {
            var slot = new Slot();
            slot.Name = name;
            slot.Dx = dx;
            slot.Dy = dy;

            var button = new Button();
            button.Size = new Size(92, 36);
            button.Location = new Point(x, y);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.Font = Theme.Small;
            button.Tag = slot;
            button.Text = name + " · 无";
            button.Click += OnSlotClick;

            slot.Button = button;
            slots.Add(slot);
            Controls.Add(button);
        }

        public void SetData(TechStore techStore, TechNode techNode)
        {
            store = techStore;
            node = techNode;

            if (node == null || store == null)
            {
                centerLabel.Text = "本节点";
                tip.SetToolTip(centerLabel, "");
                foreach (Slot slot in slots)
                {
                    slot.Neighbor = null;
                    slot.State = DirState.None;
                    UpdateSlot(slot);
                }
                return;
            }

            centerLabel.Text = string.Format("{0} · {1}", node.Id, node.Name);
            tip.SetToolTip(centerLabel, node.Name);

            foreach (Slot slot in slots)
            {
                slot.Neighbor = FindNeighbor(node, slot.Dx, slot.Dy);
                slot.State = DirState.None;
                if (slot.Neighbor != null)
                {
                    if (slot.Neighbor.HasPrerequisite(node.Id))
                        slot.State = DirState.Out;
                    else if (node.HasPrerequisite(slot.Neighbor.Id))
                        slot.State = DirState.In;
                }
                UpdateSlot(slot);
            }
        }

        private TechNode FindNeighbor(TechNode current, int dx, int dy)
        {
            int x = current.PosX + dx;
            int y = current.PosY + dy;
            foreach (TechNode other in store.Nodes)
            {
                if (other.Id != current.Id && other.PosX == x && other.PosY == y)
                    return other;
            }
            return null;
        }

        private void UpdateSlot(Slot slot)
        {
            Button button = slot.Button;
            if (slot.Neighbor == null)
            {
                button.Enabled = false;
                button.Text = slot.Name + " · 边界";
                button.BackColor = EdgeBack;
                button.ForeColor = EdgeText;
                button.FlatAppearance.BorderColor = EdgeBorder;
                tip.SetToolTip(button, "边界位置，没有相邻节点");
                return;
            }

            button.Enabled = true;
            string stateText = slot.State == DirState.Out ? "去" : slot.State == DirState.In ? "回" : "无";
            button.Text = slot.Name + " · " + stateText;

            if (slot.State == DirState.Out)
            {
                button.BackColor = OutBack;
                button.ForeColor = OutText;
                button.FlatAppearance.BorderColor = OutBorder;
                tip.SetToolTip(button, string.Format("{0}：{1}\n本节点是前置（箭头指向 {1}）", slot.Name, slot.Neighbor.Name));
            }
            else if (slot.State == DirState.In)
            {
                button.BackColor = InBack;
                button.ForeColor = InText;
                button.FlatAppearance.BorderColor = InBorder;
                tip.SetToolTip(button, string.Format("{0}：{1}\n{1} 是前置（箭头指向本节点）", slot.Name, slot.Neighbor.Name));
            }
            else
            {
                button.BackColor = NoneBack;
                button.ForeColor = NoneText;
                button.FlatAppearance.BorderColor = NoneBorder;
                tip.SetToolTip(button, string.Format("{0}：{1}\n无前后关系，点击可设为「去」", slot.Name, slot.Neighbor.Name));
            }
        }

        private void OnSlotClick(object sender, EventArgs e)
        {
            if (store == null || node == null)
                return;
            var button = sender as Button;
            var slot = button != null ? button.Tag as Slot : null;
            if (slot == null || slot.Neighbor == null)
                return;

            DirState next = slot.State == DirState.None ? DirState.Out
                : slot.State == DirState.Out ? DirState.In
                : DirState.None;

            TechNode other = slot.Neighbor;
            bool dirtyNode = RemovePrerequisite(node, other.Id);
            bool dirtyOther = RemovePrerequisite(other, node.Id);

            if (next == DirState.Out)
                dirtyOther |= AddPrerequisite(other, node.Id);
            else if (next == DirState.In)
                dirtyNode |= AddPrerequisite(node, other.Id);

            if (dirtyNode)
                store.MarkDirty(node.Id);
            if (dirtyOther)
                store.MarkDirty(other.Id);

            SetData(store, node);

            if (Changed != null)
                Changed();
        }

        private static bool RemovePrerequisite(TechNode target, int preId)
        {
            List<int> ids = target.GetPrerequisiteIds();
            if (!ids.Remove(preId))
                return false;
            target.Prerequisites = TechStore.JoinIds(ids);
            return true;
        }

        private static bool AddPrerequisite(TechNode target, int preId)
        {
            if (target.Id == preId)
                return false;
            List<int> ids = target.GetPrerequisiteIds();
            if (ids.Contains(preId))
                return false;
            ids.Add(preId);
            target.Prerequisites = TechStore.JoinIds(ids);
            return true;
        }
    }
}
