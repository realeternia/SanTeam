using System;
using System.Drawing;
using System.Windows.Forms;

namespace SkillBaseTool
{
    public sealed class MainForm : Form
    {
        private DataStore store;
        private Label lblPath;
        private Label lblStatus;
        private GenerateView generateView;
        private CompareView compareView;
        private TreemapView templateView;
        private TreemapView componentView;

        public MainForm()
        {
            Text = "技能模板 / SkillBase 工具";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1875, 1200);
            MinimumSize = new Size(1500, 950);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Base;

            BuildUi();
            Reload();
        }

        private void BuildUi()
        {
            var top = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Theme.Card, Padding = new Padding(16, 10, 16, 8) };
            var title = new Label
            {
                Text = "技能模板工具",
                Font = Theme.TitleBig,
                ForeColor = Theme.Text,
                AutoSize = true,
                Location = new Point(16, 14),
            };
            lblPath = new Label
            {
                Text = "",
                Font = Theme.Small,
                ForeColor = Theme.Faint,
                AutoSize = false,
                Location = new Point(160, 20),
                Size = new Size(1050, 20),
            };
            var btnReload = new Button
            {
                Text = "重新加载配置",
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Card2,
                ForeColor = Theme.Text,
                Size = new Size(120, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(top.Width - 136, 14),
            };
            btnReload.FlatAppearance.BorderColor = Theme.Line;
            btnReload.Click += (s, e) => Reload();
            top.Controls.AddRange(new Control[] { title, lblPath, btnReload });
            top.Resize += (s, e) =>
            {
                btnReload.Left = top.Width - btnReload.Width - 16;
                lblPath.Width = Math.Max(120, btnReload.Left - lblPath.Left - 12);
            };

            var tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.Bold };
            generateView = new GenerateView(Reload) { Dock = DockStyle.Fill };
            compareView = new CompareView() { Dock = DockStyle.Fill };
            templateView = new TreemapView(TreemapView.Mode.Template) { Dock = DockStyle.Fill };
            componentView = new TreemapView(TreemapView.Mode.Component) { Dock = DockStyle.Fill };
            // 对比页「保存所有」直接复用生成页的「应用」逻辑
            compareView.ApplyAll = generateView.ApplyStaged;
            // 对比页「重新对比」刷新待应用表后同步刷新生成页的统计/状态
            compareView.Restaged = () =>
            {
                if (store != null)
                    generateView.Bind(store);
            };
            // ①③④ 页签的剧本过滤共用同一份选中状态，切换后统一刷新
            generateView.ScenarioChanged = OnScenarioChanged;
            templateView.ScenarioChanged = OnScenarioChanged;
            componentView.ScenarioChanged = OnScenarioChanged;

            var pageGen = new TabPage("① 模板化 / 待应用") { BackColor = Theme.Bg };
            var pageCompare = new TabPage("② 待应用对比") { BackColor = Theme.Bg };
            var pageTemplate = new TabPage("③ 模板视角") { BackColor = Theme.Bg };
            var pageComponent = new TabPage("④ 组件视角") { BackColor = Theme.Bg };
            pageGen.Controls.Add(generateView);
            pageCompare.Controls.Add(compareView);
            pageTemplate.Controls.Add(templateView);
            pageComponent.Controls.Add(componentView);
            tabs.TabPages.AddRange(new[] { pageGen, pageCompare, pageTemplate, pageComponent });
            tabs.SelectedIndexChanged += (s, e) =>
            {
                if (tabs.SelectedIndex == 1)
                    compareView.EnsureBuilt();
            };

            var status = new Panel { Dock = DockStyle.Bottom, Height = 26, BackColor = Theme.Card, Padding = new Padding(16, 4, 16, 0) };
            lblStatus = new Label { Dock = DockStyle.Fill, Text = "", Font = Theme.Small, ForeColor = Theme.Muted };

            Controls.Add(tabs);
            Controls.Add(status);
            Controls.Add(top);
            status.Controls.Add(lblStatus);
        }

        private void InitializeComponent()
        {

        }

        /// <summary>①③④ 页签切换剧本后统一刷新（保持各页签下拉与数据一致）。</summary>
        private void OnScenarioChanged()
        {
            if (store == null)
                return;
            generateView.Bind(store);
            templateView.Bind(store);
            componentView.Bind(store);
        }

        private void Reload()
        {
            try
            {
                string root = ConfigIO.FindRoot();
                if (root == null)
                {
                    MessageBox.Show(this, "未找到 Assets/Resources/Scripts/Configs，请把工具放在工程 Tools 目录下运行。",
                        "读取失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                int scenario = store != null ? store.Scenario : DataStore.ScenarioAll;
                store = ConfigIO.Load(root);
                if (scenario < 0 || scenario > store.ScenarioNames.Count)
                    scenario = DataStore.ScenarioAll;
                store.SetScenario(scenario);
                lblPath.Text = "工程：" + root;
                generateView.Bind(store);
                compareView.Bind(store);
                templateView.Bind(store);
                componentView.Bind(store);
                lblStatus.Text = string.Format("已加载 技能 {0} 行 / 模板 {1} 条 / 组件 {2} 条 / 待应用 {3} 行 / 英雄 {4} 条",
                    store.Skills.Count, store.Templates.Count, store.Components.Count, store.BaseRows.Count, store.HeroScenarioQuality.Count);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "读取配置失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
