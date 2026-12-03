using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TechAdjustTool
{
    /// <summary>右侧属性面板：编辑当前选中节点的全部科技表字段（改动即时写回内存模型）。</summary>
    public sealed class NodeInspector : Panel
    {
        private static readonly string[] EffectAttrs =
        {
            "", "atk", "ap", "hp", "armor", "magicres", "atkspeed",
            "crit", "mpRegen", "movespeed", "hpRegen"
        };

        /// <summary>全量职业短名（未知分支时回退使用，保证旧数据仍可编辑）。</summary>
        private static readonly string[] AllJobs =
        {
            "锤", "枪", "戟", "马", "车", "弓", "弩", "炮", "士", "盾",
            "扇", "相", "鼓", "琴", "医", "棋", "工", "王"
        };

        private static readonly string[] Categories = { "Melee", "Defense", "Archer", "Mage", "Soldier", "Support", "Core" };

        /// <summary>分支 -> 该分支可选的职业短名（与 StudentTalentConfig 的分支划分一致）。</summary>
        private static readonly Dictionary<string, string[]> CategoryJobs = new Dictionary<string, string[]>
        {
            { "Melee", new[] { "锤", "枪", "戟", "马", "车" } },
            { "Defense", new[] { "士", "盾", "王" } },
            { "Archer", new[] { "弓", "弩", "炮" } },
            { "Mage", new[] { "扇", "相", "棋", "工" } },
            { "Support", new[] { "鼓", "琴", "医" } },
            { "Soldier", new string[0] },
            { "Core", new string[0] }
        };
        /// <summary>属性键 -> 中文短名（用于圆形节点自动命名）。</summary>
        private static readonly Dictionary<string, string> AttrNames = new Dictionary<string, string>
        {
            {"atk", "攻击"}, {"ap", "法强"}, {"hp", "生命"}, {"armor", "护甲"}, {"magicres", "魔抗"},
            {"hpRegen", "回血"}, {"atkspeed", "攻速"}, {"crit", "暴击"}, {"mpRegen", "回蓝"}, {"movespeed", "移速"}
        };
        /// <summary>按百分比展示数值的属性。</summary>
        private static readonly HashSet<string> PercentAttrs = new HashSet<string> { "atkspeed", "crit", "movespeed" };

        private TechStore store;
        private TechNode node;
        private bool loading;

        private readonly Label lblHeader;
        private readonly TextBox txtName;
        private readonly TextBox txtDes;
        private readonly ComboBox cboShape;
        private readonly ComboBox cboCategory;
        private readonly NumericUpDown numCost;
        private readonly ComboBox cboEffectAttr;
        private readonly ComboBox cboTargetType;
        private readonly ComboBox cboTargetValue;
        private readonly NumericUpDown numValue;
        private readonly NumericUpDown numItemId;
        private readonly ComboBox cboItem;
        private readonly SixWayEditor sixWay;
        private readonly NumericUpDown numPosX;
        private readonly NumericUpDown numPosY;
        private readonly Label lblDownstream;

        public event Action NodeChanged;

        public NodeInspector()
        {
            DoubleBuffered = true;
            BackColor = Theme.Card;
            AutoScroll = true;
            Padding = new Padding(0);

            int y = 12;
            lblHeader = new Label();
            lblHeader.AutoSize = false;
            lblHeader.Location = new Point(14, y);
            lblHeader.Size = new Size(330, 30);
            lblHeader.Font = Theme.Title;
            lblHeader.ForeColor = Theme.Text;
            lblHeader.Text = "未选择节点";
            Controls.Add(lblHeader);
            y += 40;

            y = AddCaption("名称", y);
            txtName = MakeText();
            Place(txtName, y);
            y += 30;

            y = AddCaption("效果说明", y);
            txtDes = MakeText();
            txtDes.Multiline = true;
            txtDes.ScrollBars = ScrollBars.Vertical;
            txtDes.Height = 62;
            Place(txtDes, y);
            y += 68;

            y = AddCaption("形状", y);
            cboShape = MakeCombo(false);
            cboShape.Items.AddRange(new object[] { "1 · 圆形属性", "2 · 方形装备" });
            Place(cboShape, y);
            y += 30;

            y = AddCaption("分支（决定节点颜色）", y);
            cboCategory = MakeCombo(false);
            cboCategory.Items.AddRange(Categories);
            Place(cboCategory, y);
            y += 30;

            y = AddCaption("学习消耗科技点（点亮一次）", y);
            numCost = MakeNum(0, 999999);
            Place(numCost, y);
            y += 30;

            y = AddCaption("属性键（方形留空）", y);
            cboEffectAttr = MakeCombo(true);
            cboEffectAttr.Items.AddRange(EffectAttrs);
            Place(cboEffectAttr, y);
            y += 30;

            y = AddCaption("作用对象", y);
            cboTargetType = MakeCombo(false);
            cboTargetType.Items.AddRange(new object[] { "0 · 全体武将", "1 · 指定职业", "2 · 士兵" });
            Place(cboTargetType, y);
            y += 30;

            y = AddCaption("职业短名（全体留空，按分支过滤）", y);
            cboTargetValue = MakeCombo(true);
            RebuildTargetValueItems(null);
            Place(cboTargetValue, y);
            y += 30;

            y = AddCaption("学会后数值（攻速/暴击按百分比填）", y);
            numValue = MakeNum(0, 999999);
            Place(numValue, y);
            y += 30;

            y = AddCaption("装备道具 Id（方形必填）", y);
            numItemId = MakeNum(0, 999999999);
            Place(numItemId, y);
            y += 30;

            y = AddCaption("装备下拉（选择后自动改名字与描述）", y);
            cboItem = MakeCombo(false);
            Place(cboItem, y);
            y += 30;

            y = AddCaption("前后关系（六个方向）", y);
            sixWay = new SixWayEditor();
            sixWay.Location = new Point(14, y);
            Controls.Add(sixWay);
            y += 198;

            y = AddCaption("布局 X（UI 单位）", y);
            numPosX = MakeNum(-999999, 999999);
            Place(numPosX, y);
            y += 30;

            y = AddCaption("布局 Y（UI 单位）", y);
            numPosY = MakeNum(-999999, 999999);
            Place(numPosY, y);
            y += 30;

            lblDownstream = new Label();
            lblDownstream.AutoSize = false;
            lblDownstream.Location = new Point(14, y);
            lblDownstream.Size = new Size(330, 52);
            lblDownstream.Font = Theme.Small;
            lblDownstream.ForeColor = Theme.Muted;
            Controls.Add(lblDownstream);
            y += 58;

            var hint = new Label();
            hint.AutoSize = false;
            hint.Location = new Point(14, y);
            hint.Size = new Size(330, 74);
            hint.Font = Theme.Small;
            hint.ForeColor = Theme.Faint;
            hint.Text = "提示：六方向按钮直接切换相邻格的前后关系与箭头朝向；"
                + "节点在画布上固定不可拖动，坐标请直接修改下方布局 X/Y。"
                + "非相邻关系可在画布右键连线删除。";
            Controls.Add(hint);

            BindEvents();
            SetEditingEnabled(false);
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public TechNode CurrentNode
        {
            get { return node; }
        }

        public void SetStore(TechStore value)
        {
            store = value;
            cboItem.Items.Clear();
            if (value != null)
            {
                foreach (ItemInfo item in value.EquipmentItems)
                    cboItem.Items.Add(item);
            }
            SetNode(null);
        }

        public void SetNode(TechNode value)
        {
            node = value;
            ReloadFromNode();
        }

        /// <summary>用节点当前数据刷新所有控件。</summary>
        public void ReloadFromNode()
        {
            loading = true;
            try
            {
                if (node == null)
                {
                    lblHeader.Text = "未选择节点";
                    ClearControls();
                    lblDownstream.Text = "";
                    SetEditingEnabled(false);
                    sixWay.SetData(store, null);
                    return;
                }

                SetEditingEnabled(true);
                lblHeader.Text = string.Format("{0} · {1}", node.Id, node.Name);
                txtName.Text = node.Name;
                txtDes.Text = node.Des;
                cboShape.SelectedIndex = node.Shape == 2 ? 1 : 0;

                EnsureCategory(node.Category);
                cboCategory.SelectedItem = node.Category;
                // 职业短名下拉只列当前分支的职业，避免选到其它分支
                RebuildTargetValueItems(node.Category);

                numCost.Value = Clamp(numCost, node.Cost);

                cboEffectAttr.Text = node.EffectAttr;
                cboTargetType.SelectedIndex = node.TargetType >= 0 && node.TargetType <= 2 ? node.TargetType : 0;
                cboTargetValue.Text = node.TargetValue;
                numValue.Value = Clamp(numValue, node.Value);
                numItemId.Value = Clamp(numItemId, node.ItemId);
                SelectItem(node.ItemId);
                numPosX.Value = Clamp(numPosX, node.PosX);
                numPosY.Value = Clamp(numPosY, node.PosY);
                sixWay.SetData(store, node);

                UpdateDownstream();
            }
            finally
            {
                loading = false;
            }
        }

        /// <summary>只同步坐标控件，避免打断其它输入框。</summary>
        public void RefreshPosition()
        {
            if (node == null)
                return;
            loading = true;
            numPosX.Value = Clamp(numPosX, node.PosX);
            numPosY.Value = Clamp(numPosY, node.PosY);
            loading = false;
            sixWay.SetData(store, node);
        }

        /// <summary>刷新“下游节点”提示。</summary>
        public void RefreshRelations()
        {
            UpdateDownstream();
        }

        private void UpdateDownstream()
        {
            if (store == null || node == null)
            {
                lblDownstream.Text = "";
                return;
            }
            List<TechNode> down = store.GetDownstream(node.Id);
            if (down.Count == 0)
            {
                lblDownstream.Text = "下游（以本节点为前置）：无";
                return;
            }
            var names = new List<string>();
            foreach (TechNode t in down)
                names.Add(t.Name + "(" + t.Id + ")");
            lblDownstream.Text = "下游（以本节点为前置）：\n" + string.Join("、", names.ToArray());
        }

        private void BindEvents()
        {
            txtName.TextChanged += (s, e) => Apply(n => n.Name = txtName.Text);
            txtDes.TextChanged += (s, e) => Apply(n => n.Des = txtDes.Text);
            cboShape.SelectedIndexChanged += (s, e) =>
            {
                Apply(n =>
                {
                    n.Shape = cboShape.SelectedIndex == 1 ? 2 : 1;
                    AutoNameCircle(n);
                });
                SyncNameDesText();
            };
            cboCategory.SelectedIndexChanged += (s, e) => ChangeCategory(cboCategory.SelectedItem as string ?? "");
            numCost.ValueChanged += (s, e) => Apply(n => n.Cost = (int)numCost.Value);
            cboEffectAttr.TextChanged += (s, e) =>
            {
                Apply(n =>
                {
                    n.EffectAttr = cboEffectAttr.Text;
                    AutoNameCircle(n);
                });
                SyncNameDesText();
            };
            cboTargetType.SelectedIndexChanged += (s, e) =>
            {
                Apply(n =>
                {
                    n.TargetType = cboTargetType.SelectedIndex < 0 ? 0 : cboTargetType.SelectedIndex;
                    AutoNameCircle(n);
                });
                SyncNameDesText();
            };
            cboTargetValue.TextChanged += (s, e) =>
            {
                Apply(n =>
                {
                    n.TargetValue = cboTargetValue.Text;
                    AutoNameCircle(n);
                });
                SyncNameDesText();
            };
            numValue.ValueChanged += (s, e) =>
            {
                Apply(n =>
                {
                    n.Value = (int)numValue.Value;
                    AutoNameCircle(n);
                });
                SyncNameDesText();
            };
            numItemId.ValueChanged += (s, e) => Apply(n => n.ItemId = (int)numItemId.Value);
            cboItem.SelectedIndexChanged += OnItemSelected;
            numPosX.ValueChanged += (s, e) => Apply(n => n.PosX = (int)numPosX.Value);
            numPosY.ValueChanged += (s, e) => Apply(n => n.PosY = (int)numPosY.Value);
            sixWay.Changed += OnSixWayChanged;
        }

        private void OnSixWayChanged()
        {
            if (store == null || node == null)
                return;
            lblHeader.Text = string.Format("{0} · {1}", node.Id, node.Name);
            UpdateDownstream();
            if (NodeChanged != null)
                NodeChanged();
        }

        /// <summary>切换分支：按新分支重建职业短名下拉，并清掉不属于该分支的旧职业。</summary>
        private void ChangeCategory(string category)
        {
            if (loading || node == null)
                return;

            string keep = IsJobAllowed(category, node.TargetValue) ? node.TargetValue : "";

            loading = true;
            RebuildTargetValueItems(category);
            cboTargetValue.Text = keep;
            loading = false;

            Apply(n =>
            {
                n.Category = category;
                n.TargetValue = keep;
                AutoNameCircle(n);
            });
            SyncNameDesText();
        }

        /// <summary>按分支重建“职业短名”下拉：首项为空（全体/士兵），其后只列该分支的职业。</summary>
        private void RebuildTargetValueItems(string category)
        {
            string[] jobs;
            if (!CategoryJobs.TryGetValue(category ?? "", out jobs))
                jobs = AllJobs;

            cboTargetValue.BeginUpdate();
            try
            {
                cboTargetValue.Items.Clear();
                cboTargetValue.Items.Add("");
                cboTargetValue.Items.AddRange(jobs);
            }
            finally
            {
                cboTargetValue.EndUpdate();
            }
        }

        /// <summary>职业短名是否属于该分支；空值与未知分支不限制。</summary>
        private static bool IsJobAllowed(string category, string job)
        {
            if (string.IsNullOrEmpty(job))
                return true;
            string[] jobs;
            if (!CategoryJobs.TryGetValue(category ?? "", out jobs))
                return true;
            return Array.IndexOf(jobs, job) >= 0;
        }

        /// <summary>圆形节点：按当前属性/作用对象/数值自动生成名字与描述。</summary>
        private static void AutoNameCircle(TechNode n)
        {
            if (n.Shape != 1)
                return;
            string attr;
            if (string.IsNullOrEmpty(n.EffectAttr) || !AttrNames.TryGetValue(n.EffectAttr, out attr))
                return;

            string value = n.Value + (PercentAttrs.Contains(n.EffectAttr) ? "%" : "");
            if (n.TargetType == 1)
            {
                if (string.IsNullOrEmpty(n.TargetValue))
                    return;
                n.Name = n.TargetValue + "·" + attr;
                n.Des = n.TargetValue + "职业武将" + attr + " +" + value;
            }
            else if (n.TargetType == 2)
            {
                n.Name = "士兵·" + attr;
                n.Des = "士兵" + attr + " +" + value;
            }
            else
            {
                n.Name = "全体·" + attr;
                n.Des = "全体武将" + attr + " +" + value;
            }
        }

        /// <summary>把自动生成的名字/描述同步到输入框，避免打断当前输入。</summary>
        private void SyncNameDesText()
        {
            if (loading || node == null)
                return;
            loading = true;
            txtName.Text = node.Name;
            txtDes.Text = node.Des;
            loading = false;
        }

        /// <summary>按 ItemId 选中下拉项；找不到则清空选择。</summary>
        private void SelectItem(int itemId)
        {
            cboItem.SelectedIndex = -1;
            for (int i = 0; i < cboItem.Items.Count; i++)
            {
                ItemInfo info = cboItem.Items[i] as ItemInfo;
                if (info != null && info.Id == itemId)
                {
                    cboItem.SelectedIndex = i;
                    return;
                }
            }
        }

        /// <summary>选择装备后，直接同步科技节点的道具 Id、名字与描述。</summary>
        private void OnItemSelected(object sender, EventArgs e)
        {
            if (loading || node == null)
                return;
            ItemInfo item = cboItem.SelectedItem as ItemInfo;
            if (item == null)
                return;

            Apply(n =>
            {
                n.ItemId = item.Id;
                n.Name = item.Name + "图纸";
                n.Des = "解锁后可在局内带入" + item.Name + "(" + item.Des + ")";
            });
            ReloadFromNode();
        }

        private void Apply(Action<TechNode> mutate)
        {
            if (loading || node == null)
                return;

            mutate(node);
            if (store != null)
                store.MarkDirty(node.Id);

            lblHeader.Text = string.Format("{0} · {1}", node.Id, node.Name);
            UpdateDownstream();

            if (NodeChanged != null)
                NodeChanged();
        }

        private void EnsureCategory(string category)
        {
            if (string.IsNullOrEmpty(category))
                return;
            if (!cboCategory.Items.Contains(category))
                cboCategory.Items.Add(category);
        }

        private void ClearControls()
        {
            txtName.Text = "";
            txtDes.Text = "";
            cboShape.SelectedIndex = -1;
            cboCategory.SelectedIndex = -1;
            numCost.Value = numCost.Minimum;
            cboEffectAttr.Text = "";
            cboTargetType.SelectedIndex = -1;
            cboTargetValue.Text = "";
            numValue.Value = numValue.Minimum;
            numItemId.Value = numItemId.Minimum;
            cboItem.SelectedIndex = -1;
            numPosX.Value = Clamp(numPosX, 0);
            numPosY.Value = Clamp(numPosY, 0);
        }

        private void SetEditingEnabled(bool enabled)
        {
            txtName.Enabled = enabled;
            txtDes.Enabled = enabled;
            cboShape.Enabled = enabled;
            cboCategory.Enabled = enabled;
            numCost.Enabled = enabled;
            cboEffectAttr.Enabled = enabled;
            cboTargetType.Enabled = enabled;
            cboTargetValue.Enabled = enabled;
            numValue.Enabled = enabled;
            numItemId.Enabled = enabled;
            cboItem.Enabled = enabled;
            sixWay.Enabled = enabled;
            numPosX.Enabled = enabled;
            numPosY.Enabled = enabled;
        }

        private int AddCaption(string text, int y)
        {
            var label = new Label();
            label.AutoSize = false;
            label.Location = new Point(14, y);
            label.Size = new Size(330, 17);
            label.Font = Theme.Small;
            label.ForeColor = Theme.Muted;
            label.Text = text;
            Controls.Add(label);
            return y + 18;
        }

        private void Place(Control control, int y)
        {
            control.Location = new Point(14, y);
            Controls.Add(control);
        }

        private static TextBox MakeText()
        {
            return new TextBox
            {
                Width = 330,
                BackColor = ColorTranslator.FromHtml("#161A20"),
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.Base
            };
        }

        private static ComboBox MakeCombo(bool editable)
        {
            var combo = new ComboBox
            {
                Width = 330,
                DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = ColorTranslator.FromHtml("#161A20"),
                ForeColor = Theme.Text,
                Font = Theme.Base
            };
            return combo;
        }

        private static NumericUpDown MakeNum(int min, int max)
        {
            return new NumericUpDown
            {
                Width = 330,
                Minimum = min,
                Maximum = max,
                BackColor = ColorTranslator.FromHtml("#161A20"),
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.Base
            };
        }

        private static decimal Clamp(NumericUpDown num, int value)
        {
            if (value < num.Minimum)
                return num.Minimum;
            if (value > num.Maximum)
                return num.Maximum;
            return value;
        }
    }
}
