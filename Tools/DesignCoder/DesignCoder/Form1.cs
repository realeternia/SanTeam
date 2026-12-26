using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace DesignCoder
{
    public partial class Form1 : Form
    {
        // 相对可执行文件目录定位 Configs，保证工具复制到任意目录（含 SanTeam 部署）都能找到配置
        private static readonly string ConfigDir = Path.GetFullPath(
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\..\..\..\Assets\Resources\Scripts\Configs"));
        // 特效配置表（特效字段选图面板要用它的 Type/Area/EffPath）
        private static readonly string EffectConfigPath = Path.Combine(ConfigDir, "EffectConfig_s.cs");
        // 技能配置表（选图面板统计特效被多少技能引用）
        private static readonly string SkillConfigPath = Path.Combine(ConfigDir, "SkillConfig_s.cs");
        // 技能模板表（校验 SkillConfig 的 Template 与 ScriptName 是否匹配）
        private static readonly string SkillTemplateConfigPath = Path.Combine(ConfigDir, "SkillTemplateConfig_s.cs");
        // Buff 配置表（Buff 页签的引用计数）
        private static readonly string BuffConfigPath = Path.Combine(ConfigDir, "BuffConfig_s.cs");
        // 职业/小兵配置表（HitEffect 命中时显示黄色额外计数）
        private static readonly string JobConfigPath = Path.Combine(ConfigDir, "JobConfig_s.cs");
        private static readonly string SoldierConfigPath = Path.Combine(ConfigDir, "SoldierConfig_s.cs");
        // 势力/好友组/英雄配置表（PlayerConfig 的 Like* 多选列显示名字、打开勾选面板用）
        private static readonly string ForceConfigPath = Path.Combine(ConfigDir, "ForceConfig_s.cs");
        private static readonly string HeroFriendConfigPath = Path.Combine(ConfigDir, "HeroFriendConfig_s.cs");
        private static readonly string HeroConfigPath = Path.Combine(ConfigDir, "HeroConfig_s.cs");
        // EffectTest 场景自动截图输出目录（项目根目录下）
        private static readonly string EffectScreenshotDir = Path.GetFullPath(
            Path.Combine(ConfigDir, @"..\..\..\..\EffectScreenshots"));
        // 技能脚本目录：特效字段按 ScriptName 在这里找对应脚本，判断脚本是否引用了该特效字段
        private static readonly string SkillScriptDir = Path.GetFullPath(
            Path.Combine(ConfigDir, @"..\Combat\Skill"));
        // 字段规则里带该标记的列按“特效字段”显示：格子右侧多一个选图按钮
        private const string EffectFieldRule = "effect";
        // 字段规则里带该标记的列按“品质:阵营短名”分两半上色（Scenario1~3）
        private const string QualitySideFieldRule = "qs";
        // 字段规则里带该标记的列按“配置项多选”显示（如 pick:job / pick:force / pick:friend）：
        // 表格显示名字、存储 Id，格子右侧多一个勾选按钮
        private const string PickFieldRule = "pick";
        private const int HeaderRowCount = 3;
        // 特效字段识别时沿继承链查找基类的最大深度（SkillCom* 中间基类通常 1~2 层）
        private const int SkillInheritMaxDepth = 4;
        // 数据区左侧冻结的列数（与顶部 3 行表头一起固定，横向滚动时保持可见）
        private const int FrozenDataColumnCount = 4;

        private ConfigData currentConfig;
        private string currentConfigName;   // 当前已加载的配置名（不带 _s 后缀），用于滚动位置缓存
        private string currentFilePath;
        private DataTable dataTable;
        private int sortedColumnIndex = -1;
        private bool sortAscending = true;
        private bool isLoading = false;
        private int selectedColumnIndex = -1;
        private int selectedRowIndex = -1;
        private int firstDataColIdx = -1;

        private Dictionary<string, ConfigData> loadedConfigs = new Dictionary<string, ConfigData>();
        private Dictionary<string, string> originalSources = new Dictionary<string, string>();
        private HashSet<string> modifiedConfigs = new HashSet<string>();
        private string copiedCellValue = null;
        // 特效字段“选”按钮的文字字体（缓存，避免每次绘制都新建字体；多选列共用）
        private Font effectButtonFont;
        // 多选列（pick:*）可选配置项缓存：key 为来源标记（job/force/friend）
        private readonly Dictionary<string, List<IdPickerItem>> pickItemCache = new Dictionary<string, List<IdPickerItem>>();
        // 技能脚本源码缓存（key: 脚本名）与“脚本是否引用某特效字段”判定缓存（key: 脚本名|字段名）
        private readonly Dictionary<string, string> scriptTextCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // EffectConfig.Name -> Area（特效字段 Area 校验用，EffectConfig 修改/切换时失效重建）
        private Dictionary<string, string> effectAreaMap;
        // EffectConfig.Name -> MissilePath（missile 组件与 HitEffect 导弹路径匹配校验用，EffectConfig 修改/切换时失效重建）
        private Dictionary<string, string> effectMissileMap;
        private readonly Dictionary<string, bool> effectRefCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        // SkillTemplateConfig.Name -> Script（SkillConfig 表脚本/模板一致性校验用，切换配置表时失效重建）
        private Dictionary<string, string> skillTemplateScriptMap;
        // 势力短名/势力名 -> 势力主色（来自 ForceConfig.Names / ForceConfig.Colorstr），懒加载缓存
        private bool forceColorsLoaded = false;
        private readonly Dictionary<string, Color> forceColorByName = new Dictionary<string, Color>();

        // 搜索状态：关键字变化时从表头下方重新开始，关键字不变时循环定位到下一个匹配
        private string lastSearchText = null;
        private int lastSearchRow = -1;
        private int lastSearchCol = -1;

        // 枚举列自动配色序列（按枚举值取色，可自行调整顺序/颜色；规则里显式写"值:标签:#颜色"可覆盖）
        private static readonly Color[] EnumPalette = new Color[]
        {
            Color.FromArgb(105, 105, 110),  // 0 灰
            Color.FromArgb(60, 125, 70),    // 1 绿
            Color.FromArgb(140, 120, 45),   // 2 黄
            Color.FromArgb(150, 95, 45),    // 3 橙
            Color.FromArgb(150, 65, 60),    // 4 红
            Color.FromArgb(60, 95, 150),    // 5 蓝
            Color.FromArgb(105, 75, 145),   // 6 紫
            Color.FromArgb(55, 125, 125),   // 7 青
        };

        // 各行/列滚动位置缓存，键为配置名
        private Dictionary<string, int> scrollRowCache = new Dictionary<string, int>();
        private Dictionary<string, int> scrollColCache = new Dictionary<string, int>();

        // 各行/列高亮位置缓存（键为配置名），切换表格后恢复
        private Dictionary<string, int> highlightColCache = new Dictionary<string, int>();
        private Dictionary<string, int> highlightRowCache = new Dictionary<string, int>();

        // 列筛选条件（Excel 式自动筛选）：字段名 -> 允许显示的单元格值集合；不存在表示该列不筛选
        private readonly Dictionary<string, HashSet<string>> columnFilters = new Dictionary<string, HashSet<string>>();
        // 表头第一行右侧筛选按钮区域的宽度
        private const int FilterButtonWidth = 18;

        // 表头右键菜单里的筛选项（运行时创建，避免改动 Designer）
        private ToolStripMenuItem menuFilterColumn;
        private ToolStripMenuItem menuClearFilterColumn;
        private ToolStripMenuItem menuClearAllFilters;

        public Form1()
        {
            InitializeComponent();
            this.KeyPreview = true;
            this.KeyDown += Form1_KeyDown;
            SetupFilterMenuItems();
            // SkillConfig 表：脚本与模板对不上的行背景标红
            dataGridView1.CellFormatting += dataGridView1_CellFormatting;
        }

        private void Form1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.S)
            {
                btnSave_Click(sender, e);
                e.Handled = true;
            }
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            RefreshFileList();
        }

        private void RefreshFileList()
        {
            listView1.Items.Clear();
            if (!Directory.Exists(ConfigDir)) return;

            var files = Directory.GetFiles(ConfigDir, "*_s.cs");
            foreach (var f in files)
            {
                string name = Path.GetFileNameWithoutExtension(f);
                if (name.EndsWith("_s")) name = name.Substring(0, name.Length - 2);
                listView1.Items.Add(name);
            }
        }

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            RefreshFileList();
        }

        private void listView1_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (listView1.SelectedItems.Count == 0) return;

            SaveCurrentEditingData();

            // 切换表前，缓存当前表格的滚动位置（按配置名区分）
            CacheCurrentScroll();
            // 同时记住当前表格高亮的行/列（按配置名区分）
            SaveHighlightState();

            string selectedName = listView1.SelectedItems[0].Text.TrimEnd('*');
            string filePath = Path.Combine(ConfigDir, selectedName + "_s.cs");

            if (!File.Exists(filePath)) return;

            currentFilePath = filePath;
            LoadConfigFile(filePath, selectedName);
        }

        private void SaveCurrentEditingData()
        {
            if (dataGridView1 == null || dataTable == null || currentConfig == null) return;
            
            dataGridView1.EndEdit();
            
            var cm = (CurrencyManager)BindingContext[dataTable];
            if (cm != null)
            {
                cm.EndCurrentEdit();
            }
            
            foreach (DataRow row in dataTable.Rows)
            {
                if (row["_RowTag_"] == DBNull.Value || string.IsNullOrEmpty(row["_RowTag_"] as string))
                {
                    row["_RowTag_"] = "Data";
                    MarkCurrentConfigModified();
                }
            }
            
            SyncDataTableToConfig();
        }

        private void LoadConfigFile(string filePath, string configName)
        {
            isLoading = true;
            try
            {
                currentConfigName = configName;
                effectAreaMap = null;
                effectMissileMap = null;
                // 模板表可能刚被编辑过，重建脚本映射
                skillTemplateScriptMap = null;
                // 切换配置时清空列筛选（筛选条件按表独立，避免串表）
                columnFilters.Clear();

                if (loadedConfigs.ContainsKey(configName) && modifiedConfigs.Contains(configName))
                {
                    currentConfig = loadedConfigs[configName];
                }
                else
                {
                    string source = File.ReadAllText(filePath, Encoding.UTF8);
                    currentConfig = ConfigData.Parse(source);
                    loadedConfigs[configName] = currentConfig;
                    originalSources[configName] = source;
                }
                
                sortedColumnIndex = -1;
                sortAscending = true;
                // 恢复该表上次高亮的行/列（无记录则 -1 即不高亮）
                RestoreHighlightState(configName);
                BuildDataTable();
                SetupDataGridView();
                ApplyColors();
            }
            finally
            {
                isLoading = false;
            }
        }

        private void BuildDataTable()
        {
            // 切换/重载配置后脚本引用判定需要重新读取
            scriptTextCache.Clear();
            effectRefCache.Clear();
            pickItemCache.Clear();
            forceColorsLoaded = false;
            forceColorByName.Clear();

            foreach (DataGridViewColumn col in dataGridView1.Columns)
                col.Frozen = false;
            dataGridView1.DataSource = null;

            dataTable = new DataTable();

            dataTable.Columns.Add("_RowTag_", typeof(string));
            foreach (var field in currentConfig.Fields)
            {
                dataTable.Columns.Add(field.Name, typeof(string));
            }

            var fieldNameRow = dataTable.NewRow();
            fieldNameRow["_RowTag_"] = "FieldName";
            var chineseNameRow = dataTable.NewRow();
            chineseNameRow["_RowTag_"] = "ChineseName";
            var typeRow = dataTable.NewRow();
            typeRow["_RowTag_"] = "Type";

            for (int i = 0; i < currentConfig.Fields.Count; i++)
            {
                var field = currentConfig.Fields[i];
                fieldNameRow[field.Name] = field.IsIndex ? "★" + field.Name : field.Name;
                chineseNameRow[field.Name] = field.ChineseName ?? field.Comment ?? "";
                typeRow[field.Name] = field.Type;
            }

            dataTable.Rows.Add(fieldNameRow);
            dataTable.Rows.Add(chineseNameRow);
            dataTable.Rows.Add(typeRow);

            foreach (var row in currentConfig.Rows)
            {
                var dataRow = dataTable.NewRow();
                dataRow["_RowTag_"] = "Data";
                foreach (var field in currentConfig.Fields)
                {
                    string val = row.ContainsKey(field.Name) ? row[field.Name] : "";
                    dataRow[field.Name] = val;
                }
                dataTable.Rows.Add(dataRow);
            }

            dataGridView1.DataSource = dataTable;
            ApplyRowFilter();
        }

        private void SetupDataGridView()
        {
            dataGridView1.Columns["_RowTag_"].Visible = false;

            typeof(DataGridView).InvokeMember("DoubleBuffered", 
                System.Reflection.BindingFlags.SetProperty | 
                System.Reflection.BindingFlags.Instance | 
                System.Reflection.BindingFlags.NonPublic, 
                null, dataGridView1, new object[] { true });

            dataGridView1.SuspendLayout();

            Font dataFont = new Font("微软雅黑", 10F);
            Font headerFont = new Font("微软雅黑", 10F, FontStyle.Bold);
            Color darkBg = Color.FromArgb(45, 45, 48);
            Color darkRow = Color.FromArgb(37, 37, 38);
            Color darkAltRow = Color.FromArgb(42, 42, 44);
            Color darkSelection = Color.FromArgb(0, 122, 204);
            Color textColor = Color.FromArgb(220, 220, 220);
            Color deepMorandiBlue = Color.FromArgb(70, 90, 115);
            Color idColumnBg = Color.FromArgb(35, 60, 95);
            Color idColumnFg = Color.FromArgb(140, 190, 255);

            dataGridView1.BackgroundColor = darkBg;
            dataGridView1.DefaultCellStyle.Font = dataFont;
            dataGridView1.DefaultCellStyle.BackColor = darkRow;
            dataGridView1.DefaultCellStyle.ForeColor = textColor;
            dataGridView1.DefaultCellStyle.SelectionBackColor = darkSelection;
            dataGridView1.DefaultCellStyle.SelectionForeColor = Color.White;
            dataGridView1.AlternatingRowsDefaultCellStyle.BackColor = darkAltRow;

            dataGridView1.ColumnHeadersVisible = false;
            dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dataGridView1.ColumnHeadersHeight = 28;
            dataGridView1.RowTemplate.Height = 26;

            firstDataColIdx = -1;
            for (int i = 0; i < currentConfig.Fields.Count; i++)
            {
                string colName = currentConfig.Fields[i].Name;
                string fieldType = currentConfig.Fields[i].Type.ToLower();
                if (dataGridView1.Columns.Contains(colName))
                {
                    dataGridView1.Columns[colName].HeaderText = colName;
                    dataGridView1.Columns[colName].DefaultCellStyle.Font = dataFont;
                    dataGridView1.Columns[colName].DefaultCellStyle.BackColor = darkRow;
                    dataGridView1.Columns[colName].DefaultCellStyle.ForeColor = textColor;

                    int defaultWidth = -1;
                    if (colName == "Id")
                    {
                        defaultWidth = 60;
                    }
                    else if (fieldType == "int" || fieldType == "float")
                    {
                        defaultWidth = 60;
                    }

                    var field = currentConfig.Fields.FirstOrDefault(f => f.Name == colName);
                    if (field != null && field.Width.HasValue && field.Width.Value > 0)
                    {
                        dataGridView1.Columns[colName].Width = field.Width.Value;
                    }
                    else if (defaultWidth > 0)
                    {
                        dataGridView1.Columns[colName].Width = defaultWidth;
                    }

                    if (colName == "Id" && firstDataColIdx < 0)
                    {
                        firstDataColIdx = dataGridView1.Columns[colName].Index;
                    }
                }
            }

            if (firstDataColIdx < 0 && currentConfig.Fields.Count > 0)
            {
                string firstFieldName = currentConfig.Fields[0].Name;
                if (dataGridView1.Columns.Contains(firstFieldName))
                    firstDataColIdx = dataGridView1.Columns[firstFieldName].Index;
            }

            if (firstDataColIdx >= 0)
            {
                dataGridView1.Columns[firstDataColIdx].DefaultCellStyle.BackColor = idColumnBg;
                dataGridView1.Columns[firstDataColIdx].DefaultCellStyle.Font = headerFont;
                dataGridView1.Columns[firstDataColIdx].DefaultCellStyle.ForeColor = idColumnFg;
            }

            // 冻结数据区前 4 列（按字段顺序取前 4 个可见列），与顶部表头一起固定
            int frozenCols = 0;
            for (int i = 0; i < currentConfig.Fields.Count && frozenCols < FrozenDataColumnCount; i++)
            {
                string frozenName = currentConfig.Fields[i].Name;
                if (!dataGridView1.Columns.Contains(frozenName)) continue;
                DataGridViewColumn frozenCol = dataGridView1.Columns[frozenName];
                if (!frozenCol.Visible) continue;
                frozenCol.Frozen = true;
                frozenCols++;
            }

            dataGridView1.AllowUserToResizeRows = false;
            dataGridView1.RowHeadersVisible = false;

            for (int i = 0; i < HeaderRowCount && i < dataGridView1.Rows.Count; i++)
            {
                dataGridView1.Rows[i].Frozen = true;
                dataGridView1.Rows[i].ReadOnly = true;
                dataGridView1.Rows[i].DefaultCellStyle.BackColor = deepMorandiBlue;
                dataGridView1.Rows[i].DefaultCellStyle.ForeColor = Color.White;
                dataGridView1.Rows[i].DefaultCellStyle.Font = headerFont;
                dataGridView1.Rows[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                dataGridView1.Rows[i].DefaultCellStyle.SelectionBackColor = deepMorandiBlue;
                dataGridView1.Rows[i].DefaultCellStyle.SelectionForeColor = Color.White;
            }

            dataGridView1.GridColor = Color.FromArgb(60, 60, 65);
            dataGridView1.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dataGridView1.EnableHeadersVisualStyles = false;
            dataGridView1.BorderStyle = BorderStyle.None;

            dataGridView1.ResumeLayout(false);

            RestoreScrollPosition();
        }

        // 缓存当前表格的滚动位置，键为配置名，供切换回来后恢复
        private void CacheCurrentScroll()
        {
            if (currentConfigName == null || dataGridView1 == null) return;
            if (dataGridView1.Rows.Count > HeaderRowCount)
                scrollRowCache[currentConfigName] = dataGridView1.FirstDisplayedScrollingRowIndex;
            scrollColCache[currentConfigName] = dataGridView1.FirstDisplayedScrollingColumnIndex;
        }

        // 恢复当前配置名对应的滚动位置；无缓存或越界则回退到首个数据行
        private void RestoreScrollPosition()
        {
            if (currentConfigName == null || dataGridView1 == null) return;

            int minRow = HeaderRowCount;
            int maxRow = Math.Max(minRow, dataGridView1.Rows.Count - 1);

            if (scrollRowCache.TryGetValue(currentConfigName, out int rowIdx))
                dataGridView1.FirstDisplayedScrollingRowIndex = Math.Min(Math.Max(minRow, rowIdx), maxRow);
            else
                dataGridView1.FirstDisplayedScrollingRowIndex = minRow;

            if (scrollColCache.TryGetValue(currentConfigName, out int colIdx))
            {
                // 缓存索引可能因列结构变更(删列)而指向隐藏列(如 _RowTag_)或冻结列，
                // FirstDisplayedScrollingColumnIndex 不能设置为不可见列，否则抛 InvalidOperationException
                int target = Math.Min(Math.Max(0, colIdx), dataGridView1.Columns.Count - 1);
                while (target > 0 && (!dataGridView1.Columns[target].Visible || dataGridView1.Columns[target].Frozen))
                    target--;
                if (dataGridView1.Columns[target].Visible && !dataGridView1.Columns[target].Frozen)
                    dataGridView1.FirstDisplayedScrollingColumnIndex = target;
            }
        }

        // 保存当前表格高亮的行/列（键为配置名），供切换回来恢复
        private void SaveHighlightState()
        {
            if (currentConfigName == null) return;
            highlightColCache[currentConfigName] = selectedColumnIndex;
            highlightRowCache[currentConfigName] = selectedRowIndex;
        }

        // 恢复指定配置名对应的高亮行/列；无记录时置 -1（不高亮）
        private void RestoreHighlightState(string configName)
        {
            if (configName == null) return;
            if (!highlightColCache.TryGetValue(configName, out selectedColumnIndex))
                selectedColumnIndex = -1;
            if (!highlightRowCache.TryGetValue(configName, out selectedRowIndex))
                selectedRowIndex = -1;
        }

        private void SyncDataTableToConfig()
        {
            if (currentConfig == null || dataTable == null) return;

            currentConfig.Rows.Clear();
            foreach (DataRow dr in dataTable.Rows)
            {
                string tag = dr["_RowTag_"] as string;
                if (tag != "Data") continue;

                var row = new Dictionary<string, string>();
                foreach (var field in currentConfig.Fields)
                {
                    row[field.Name] = dr[field.Name] == DBNull.Value ? "" : dr[field.Name].ToString();
                }
                currentConfig.Rows.Add(row);
            }
        }

        private void SyncCellMetasToConfig()
        {
            if (currentConfig == null) return;
            if (dataTable == null)
            {
                currentConfig.CellMetas.Clear();
                return;
            }

            // 筛选后显示行号与数据行号不一致，按 DataBoundItem 反查真实数据行号
            var visibleDataRows = new HashSet<int>();
            var metas = new List<CellMeta>();

            for (int rowIdx = HeaderRowCount; rowIdx < dataGridView1.Rows.Count; rowIdx++)
            {
                int dataRowIdx = GetDataRowIndexFromDisplayRow(rowIdx);
                if (dataRowIdx < 0) continue;
                visibleDataRows.Add(dataRowIdx);

                for (int colIdx = 0; colIdx < dataGridView1.Columns.Count; colIdx++)
                {
                    if (!dataGridView1.Columns[colIdx].Visible) continue;

                    var cell = dataGridView1.Rows[rowIdx].Cells[colIdx];
                    bool hasForeColor = cell.Style.ForeColor != Color.Empty && cell.Style.ForeColor != dataGridView1.DefaultCellStyle.ForeColor;
                    bool hasBackColor = cell.Style.BackColor != Color.Empty && cell.Style.BackColor != dataGridView1.DefaultCellStyle.BackColor;

                    if (hasForeColor || hasBackColor)
                    {
                        var cm = new CellMeta();
                        cm.Row = dataRowIdx - HeaderRowCount;
                        cm.Col = colIdx;
                        if (hasForeColor) cm.ForeColor = cell.Style.ForeColor.ToArgb();
                        if (hasBackColor) cm.BackColor = cell.Style.BackColor.ToArgb();
                        metas.Add(cm);
                    }
                }
            }

            // 被筛选隐藏的数据行保留原配色记录，避免整体覆盖时丢失
            var kept = currentConfig.CellMetas.Where(cm => !visibleDataRows.Contains(cm.Row + HeaderRowCount)).ToList();
            currentConfig.CellMetas.Clear();
            currentConfig.CellMetas.AddRange(kept);
            currentConfig.CellMetas.AddRange(metas);
        }

        private void SyncColumnWidthsToConfig()
        {
            if (currentConfig == null) return;

            foreach (var field in currentConfig.Fields)
            {
                if (dataGridView1.Columns.Contains(field.Name))
                {
                    int width = dataGridView1.Columns[field.Name].Width;
                    int defaultWidth = GetDefaultColumnWidth(field.Name, field.Type);
                    if (width != defaultWidth)
                    {
                        field.Width = width;
                    }
                    else
                    {
                        field.Width = null;
                    }
                }
            }
        }

        private int GetDefaultColumnWidth(string colName, string fieldType)
        {
            if (colName == "Id") return 50;
            fieldType = fieldType.ToLower();
            if (fieldType == "int" || fieldType == "float") return 50;
            return 100;
        }

        private void MarkCurrentConfigModified()
        {
            if (currentConfig == null || string.IsNullOrEmpty(currentFilePath)) return;
            
            string configName = Path.GetFileNameWithoutExtension(currentFilePath);
            if (configName.EndsWith("_s")) configName = configName.Substring(0, configName.Length - 2);
            
            modifiedConfigs.Add(configName);
            if (configName == "EffectConfig") { effectAreaMap = null; effectMissileMap = null; }
            UpdateListViewModifiedMarks();
        }

        private void UpdateListViewModifiedMarks()
        {
            for (int i = 0; i < listView1.Items.Count; i++)
            {
                string name = listView1.Items[i].Text.TrimEnd('*');
                if (modifiedConfigs.Contains(name))
                {
                    listView1.Items[i].Text = name + "*";
                }
                else
                {
                    listView1.Items[i].Text = name;
                }
            }
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            SaveCurrentEditingData();

            if (modifiedConfigs.Count == 0)
            {
                MessageBox.Show("没有需要保存的修改", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 保存前先检查是否有配置文件被外部修改，有则提示确认（融合外部修改）
            var externalNames = new List<string>();
            foreach (string configName in modifiedConfigs)
            {
                if (!loadedConfigs.ContainsKey(configName)) continue;
                string checkPath = Path.Combine(ConfigDir, configName + "_s.cs");
                if (!File.Exists(checkPath)) continue;
                try
                {
                    string baseSource;
                    string diskSource = File.ReadAllText(checkPath, Encoding.UTF8);
                    if (originalSources.TryGetValue(configName, out baseSource)
                        && !string.Equals(diskSource, baseSource, StringComparison.Ordinal))
                    {
                        externalNames.Add(configName);
                    }
                }
                catch
                {
                    // 读取失败交给后面保存流程报错
                }
            }
            if (externalNames.Count > 0)
            {
                var confirm = MessageBox.Show(
                    "检测到以下配置文件被外部修改过：\n" + string.Join("、", externalNames) +
                    "\n\n保存时会先加载外部修改，再把本工具的修改融合上去；同一单元格双方都改过时以外部为准。\n是否继续保存？",
                    "外部修改提示", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
                if (confirm != DialogResult.OK) return;
            }

            var savedNames = new List<string>();
            var mergedNames = new List<string>();
            var failedMessages = new List<string>();

            foreach (string configName in modifiedConfigs)
            {
                string filePath = Path.Combine(ConfigDir, configName + "_s.cs");
                if (!loadedConfigs.ContainsKey(configName)) continue;

                var config = loadedConfigs[configName];
                try
                {
                    string baseSource = null;
                    string diskSource = File.Exists(filePath) ? File.ReadAllText(filePath, Encoding.UTF8) : null;
                    bool hasExternalChange = diskSource != null
                        && originalSources.TryGetValue(configName, out baseSource)
                        && !string.Equals(diskSource, baseSource, StringComparison.Ordinal);

                    if (hasExternalChange)
                    {
                        // 文件被外部修改过：先加载磁盘内容作为 theirs，再把本工具的修改 diff 合并上去
                        ConfigData baseCfg = ConfigData.Parse(baseSource);
                        ConfigData theirsCfg = ConfigData.Parse(diskSource);
                        ConfigData mergedCfg = ConfigMerger.Merge(baseCfg, config, theirsCfg);
                        string mergedSource = mergedCfg.GenerateSource();
                        File.WriteAllText(filePath, mergedSource, Encoding.UTF8);
                        loadedConfigs[configName] = mergedCfg;
                        originalSources[configName] = mergedSource;
                        mergedNames.Add(configName);
                    }
                    else
                    {
                        string newSource = config.GenerateSource();
                        File.WriteAllText(filePath, newSource, Encoding.UTF8);
                        originalSources[configName] = newSource;
                    }
                    savedNames.Add(configName);
                }
                catch (Exception ex)
                {
                    failedMessages.Add(configName + "：" + ex.Message);
                }
            }

            foreach (string configName in savedNames)
                modifiedConfigs.Remove(configName);

            // 当前表格若合并了外部修改，用合并结果刷新界面
            if (currentConfigName != null && mergedNames.Contains(currentConfigName) && loadedConfigs.ContainsKey(currentConfigName))
            {
                currentConfig = loadedConfigs[currentConfigName];
                isLoading = true;
                try
                {
                    CacheCurrentScroll();
                    BuildDataTable();
                    SetupDataGridView();
                    ApplyColors();
                }
                finally
                {
                    isLoading = false;
                }
            }

            UpdateListViewModifiedMarks();

            if (failedMessages.Count > 0)
            {
                MessageBox.Show("以下配置保存失败（保留为未保存状态）：\n" + string.Join("\n", failedMessages),
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (mergedNames.Count > 0)
            {
                MessageBox.Show("保存成功（已合并外部修改：" + string.Join("、", mergedNames) + "）",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show("保存成功", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void btnNewRow_Click(object sender, EventArgs e)
        {
            if (dataTable == null) return;
            var row = dataTable.NewRow();
            row["_RowTag_"] = "Data";
            foreach (var field in currentConfig.Fields)
            {
                row[field.Name] = "";
            }
            int beforeCount = dataTable.DefaultView.Count;
            dataTable.Rows.Add(row);
            SyncDataTableToConfig();
            MarkCurrentConfigModified();
            // 筛选状态下新增行如果不满足条件会被隐藏，提示一下避免误以为没加上
            if (columnFilters.Count > 0 && dataTable.DefaultView.Count == beforeCount)
            {
                MessageBox.Show("新行不满足当前筛选条件，已被隐藏；清除筛选后即可看到。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void btnDeleteRow_Click(object sender, EventArgs e)
        {
            if (dataGridView1 == null || dataGridView1.SelectedRows.Count == 0) return;

            foreach (DataGridViewRow selRow in dataGridView1.SelectedRows)
            {
                if (selRow.Index >= HeaderRowCount && !selRow.IsNewRow)
                    dataGridView1.Rows.Remove(selRow);
            }
            SyncDataTableToConfig();
            MarkCurrentConfigModified();
        }

        // 复制当前整行选中（或当前单元格所在行）的数据，弹框输入新 Id 后按 Id 升序插入到对应位置
        private void btnCopyRow_Click(object sender, EventArgs e)
        {
            if (currentConfig == null || dataTable == null) return;

            dataGridView1.EndEdit();

            int displayRowIdx = selectedRowIndex;
            if (displayRowIdx < HeaderRowCount || displayRowIdx >= dataGridView1.Rows.Count || dataGridView1.Rows[displayRowIdx].IsNewRow)
                displayRowIdx = dataGridView1.CurrentCell != null ? dataGridView1.CurrentCell.RowIndex : -1;

            // 筛选后显示行号与数据行号不一致，先换算成真实数据行号
            int srcRowIdx = GetDataRowIndexFromDisplayRow(displayRowIdx);

            if (srcRowIdx < HeaderRowCount || srcRowIdx >= dataTable.Rows.Count ||
                (dataTable.Rows[srcRowIdx]["_RowTag_"] as string) != "Data")
            {
                MessageBox.Show("请先选中要复制的行（点击 Id 列可整行选中）", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!dataGridView1.Columns.Contains("Id"))
            {
                MessageBox.Show("当前配置没有 Id 列，无法复制行", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DataRow srcRow = dataTable.Rows[srcRowIdx];
            string srcId = srcRow["Id"] != DBNull.Value ? srcRow["Id"].ToString().Trim() : "";

            string input = ShowInputDialog("复制行", "请输入新行的 Id：", srcId);
            if (input == null) return;
            input = input.Trim();

            int newId;
            if (!int.TryParse(input, out newId))
            {
                MessageBox.Show("Id 必须是整数", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 校验 Id 是否已存在（config 以 Id 为键，重复会互相覆盖）
            foreach (DataRow dr in dataTable.Rows)
            {
                if ((dr["_RowTag_"] as string) != "Data") continue;
                int existId;
                if (int.TryParse(dr["Id"] != DBNull.Value ? dr["Id"].ToString().Trim() : "", out existId) && existId == newId)
                {
                    MessageBox.Show(string.Format("Id {0} 已存在", newId), "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            DataRow newRow = dataTable.NewRow();
            newRow["_RowTag_"] = "Data";
            foreach (var field in currentConfig.Fields)
            {
                newRow[field.Name] = srcRow[field.Name];
            }
            newRow["Id"] = input;

            // 找到第一个 Id 大于新 Id 的数据行，插到它前面；没有则追加到末尾
            int insertIdx = dataTable.Rows.Count;
            for (int i = HeaderRowCount; i < dataTable.Rows.Count; i++)
            {
                DataRow dr = dataTable.Rows[i];
                if ((dr["_RowTag_"] as string) != "Data") continue;

                int existId;
                if (int.TryParse(dr["Id"] != DBNull.Value ? dr["Id"].ToString().Trim() : "", out existId) && existId > newId)
                {
                    insertIdx = i;
                    break;
                }
            }

            dataTable.Rows.InsertAt(newRow, insertIdx);

            // 插入后同步平移单元格配色记录，避免后续行的颜色错位
            int insertedDataIdx = insertIdx - HeaderRowCount;
            foreach (var cm in currentConfig.CellMetas)
            {
                if (cm.Row >= insertedDataIdx) cm.Row++;
            }

            int displayInsertIdx = GetDisplayRowIndexFromDataRow(insertIdx);
            selectedRowIndex = displayInsertIdx;
            SyncDataTableToConfig();
            MarkCurrentConfigModified();
            dataGridView1.Invalidate();
            if (displayInsertIdx >= HeaderRowCount)
                GotoCell(displayInsertIdx, dataGridView1.Columns["Id"].Index);
        }

        private void btnBatchFill_Click(object sender, EventArgs e)
        {
            if (dataGridView1 == null || dataGridView1.SelectedCells.Count == 0)
            {
                MessageBox.Show("请先选中要填充的单元格", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string input = ShowInputDialog("批量填充", "请输入要填充的值：");
            if (input == null) return;

            foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
            {
                if (cell.RowIndex < HeaderRowCount) continue;
                if (cell.RowIndex >= 0 && cell.ColumnIndex >= 0)
                {
                    int fieldIdx = GetFieldIndexFromColumnIndex(cell.ColumnIndex);
                    if (fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count)
                    {
                        string fieldType = currentConfig.Fields[fieldIdx].Type;
                        if (!ValidateInput(input, fieldType))
                        {
                            MessageBox.Show(string.Format("值\"{0}\"不符合字段\"{1}\"的类型({2})", input, currentConfig.Fields[fieldIdx].Name, fieldType), "类型错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                    }
                }
            }

            foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
            {
                if (cell.RowIndex >= HeaderRowCount && cell.ColumnIndex >= 0)
                {
                    cell.Value = input;
                }
            }
            SyncDataTableToConfig();
            MarkCurrentConfigModified();
        }

        private void btnMultiply_Click(object sender, EventArgs e)
        {
            if (dataGridView1 == null || dataGridView1.SelectedCells.Count == 0)
            {
                MessageBox.Show("请先选中要成倍计算的单元格", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 检查选中的单元格是否都是 int 类型
            foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
            {
                if (cell.RowIndex < HeaderRowCount) continue;
                int fieldIdx = GetFieldIndexFromColumnIndex(cell.ColumnIndex);
                if (fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count)
                {
                    string fieldType = currentConfig.Fields[fieldIdx].Type.ToLower();
                    if (fieldType != "int")
                    {
                        MessageBox.Show(string.Format("成倍操作仅支持int类型字段，字段\"{0}\"的类型为{1}", currentConfig.Fields[fieldIdx].Name, currentConfig.Fields[fieldIdx].Type), "类型错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
            }

            string input = ShowInputDialog("成倍计算", "请输入倍数（浮点数，如0.7）：");
            if (input == null) return;

            float multiplier;
            if (!float.TryParse(input, out multiplier))
            {
                MessageBox.Show("请输入有效的浮点数", "输入错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            bool anyChanged = false;
            foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
            {
                if (cell.RowIndex < HeaderRowCount || cell.ColumnIndex < 0) continue;

                string cellValue = cell.Value != null ? cell.Value.ToString() : "0";
                int intVal;
                if (int.TryParse(cellValue, out intVal))
                {
                    int newVal = (int)Math.Round(intVal * multiplier);
                    cell.Value = newVal.ToString();
                    anyChanged = true;
                }
            }

            if (anyChanged)
            {
                SyncDataTableToConfig();
                MarkCurrentConfigModified();
            }
        }

        private int GetFieldIndexFromColumnIndex(int colIdx)
        {
            if (colIdx <= 0) return -1;
            string colName = dataGridView1.Columns[colIdx].Name;
            for (int i = 0; i < currentConfig.Fields.Count; i++)
            {
                if (currentConfig.Fields[i].Name == colName)
                    return i;
            }
            return -1;
        }

        // 字段规则里带 effect 标记的列按特效字段处理（格子右侧显示选图按钮）
        private bool IsEffectField(int fieldIdx)
        {
            if (currentConfig == null || fieldIdx < 0 || fieldIdx >= currentConfig.Fields.Count) return false;

            string rule = currentConfig.Fields[fieldIdx].FieldRule;
            if (string.IsNullOrEmpty(rule)) return false;

            foreach (string part in rule.Split(','))
            {
                if (part.Trim().Equals(EffectFieldRule, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // 字段规则里带 qs 标记的列按“品质:阵营短名”分两半上色（Scenario1~3）
        private bool IsQualitySideField(int fieldIdx)
        {
            if (currentConfig == null || fieldIdx < 0 || fieldIdx >= currentConfig.Fields.Count) return false;
            string rule = currentConfig.Fields[fieldIdx].FieldRule;
            if (string.IsNullOrEmpty(rule)) return false;
            foreach (string part in rule.Split(','))
            {
                if (part.Trim().Equals(QualitySideFieldRule, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // 字段规则里带 pick:来源 标记的列按“配置项多选”处理，返回来源标记（job/force/friend），未标记返回 null
        private string GetPickSource(int fieldIdx)
        {
            if (currentConfig == null || fieldIdx < 0 || fieldIdx >= currentConfig.Fields.Count) return null;
            string rule = currentConfig.Fields[fieldIdx].FieldRule;
            if (string.IsNullOrEmpty(rule)) return null;

            string prefix = PickFieldRule + ":";
            foreach (string part in rule.Split(','))
            {
                string item = part.Trim();
                if (!item.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                string source = item.Substring(prefix.Length).Trim().ToLowerInvariant();
                if (source.Length > 0) return source;
            }
            return null;
        }

        // 解析“品质:阵营短名”，如 3:蜀
        private static bool TrySplitQualitySide(string value, out int quality, out string sideName)
        {
            quality = 0;
            sideName = "";
            if (string.IsNullOrEmpty(value)) return false;
            int colon = value.IndexOf(':');
            if (colon <= 0 || colon >= value.Length - 1) return false;
            if (!int.TryParse(value.Substring(0, colon).Trim(), out quality)) return false;
            sideName = value.Substring(colon + 1).Trim();
            return sideName.Length > 0;
        }

        // 从字段规则解析品质色：qs,1:#C8C8C8,2:#1EFF00,3:#6EC6FF,4:#C8A0FF,5:#FFD700
        private Dictionary<int, Color> ParseQualityColors(string rule)
        {
            var map = new Dictionary<int, Color>();
            if (string.IsNullOrEmpty(rule)) return map;
            foreach (string part in rule.Split(','))
            {
                string item = part.Trim();
                if (item.Length == 0) continue;
                int colon = item.IndexOf(':');
                if (colon <= 0) continue;
                int quality;
                if (!int.TryParse(item.Substring(0, colon).Trim(), out quality)) continue;
                Color? color = TryParseColorString(item.Substring(colon + 1).Trim());
                if (color.HasValue) map[quality] = color.Value;
            }
            return map;
        }

        // 势力短名/势力名 -> 主色：优先用已加载的 ForceConfig（含未保存修改），否则读取配表文件
        private void EnsureForceColors()
        {
            if (forceColorsLoaded) return;
            forceColorsLoaded = true;
            forceColorByName.Clear();

            ConfigData forceData = null;
            if (loadedConfigs.ContainsKey("Force"))
            {
                forceData = loadedConfigs["Force"];
            }
            else
            {
                string path = Path.Combine(ConfigDir, "ForceConfig_s.cs");
                if (!File.Exists(path)) return;
                try
                {
                    forceData = ConfigData.Parse(File.ReadAllText(path, Encoding.UTF8));
                }
                catch
                {
                    return;
                }
            }

            foreach (var row in forceData.Rows)
            {
                string colorStr = row.ContainsKey("Colorstr") ? row["Colorstr"] : "";
                Color? color = TryParseColorString(colorStr);
                if (!color.HasValue) continue;
                string names = row.ContainsKey("Names") ? row["Names"] : "";
                string name = row.ContainsKey("Name") ? row["Name"] : "";
                if (!string.IsNullOrEmpty(names)) forceColorByName[names] = color.Value;
                if (!string.IsNullOrEmpty(name)) forceColorByName[name] = color.Value;
            }
        }

        // 剧本字段：左半格品质色 + 右半格势力色，中间分隔线，文字白字黑描边
        private void PaintQualitySideCell(DataGridViewCellPaintingEventArgs e, int quality, string sideName)
        {
            int fieldIdx = GetFieldIndexFromColumnIndex(e.ColumnIndex);
            string rule = fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count ? currentConfig.Fields[fieldIdx].FieldRule : "";
            Dictionary<int, Color> qualityColors = ParseQualityColors(rule);
            EnsureForceColors();

            Color qualityColor = qualityColors.ContainsKey(quality) ? qualityColors[quality] : Color.FromArgb(70, 70, 70);
            Color sideColor = forceColorByName.ContainsKey(sideName) ? forceColorByName[sideName] : Color.FromArgb(70, 70, 70);

            Rectangle bounds = e.CellBounds;
            int midX = bounds.Left + bounds.Width / 2;
            Rectangle leftRect = new Rectangle(bounds.Left, bounds.Top, midX - bounds.Left, bounds.Height);
            Rectangle rightRect = new Rectangle(midX, bounds.Top, bounds.Right - midX, bounds.Height);

            using (Brush leftBrush = new SolidBrush(qualityColor))
            {
                e.Graphics.FillRectangle(leftBrush, leftRect);
            }
            using (Brush rightBrush = new SolidBrush(sideColor))
            {
                e.Graphics.FillRectangle(rightBrush, rightRect);
            }

            if ((e.State & DataGridViewElementStates.Selected) == DataGridViewElementStates.Selected)
            {
                using (Brush selBrush = new SolidBrush(Color.FromArgb(110, e.CellStyle.SelectionBackColor)))
                {
                    e.Graphics.FillRectangle(selBrush, bounds);
                }
            }

            using (Pen midPen = new Pen(Color.FromArgb(120, 0, 0, 0)))
            {
                e.Graphics.DrawLine(midPen, midX, bounds.Top, midX, bounds.Bottom - 1);
            }

            string text = e.Value != null ? e.Value.ToString() : "";
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center })
            {
                Rectangle shadowRect = new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width, bounds.Height);
                e.Graphics.DrawString(text, e.CellStyle.Font, Brushes.Black, shadowRect, sf);
                e.Graphics.DrawString(text, e.CellStyle.Font, Brushes.White, bounds, sf);
            }

            bool isHighlighted = (e.RowIndex == selectedRowIndex) || (e.ColumnIndex == selectedColumnIndex);
            if (isHighlighted)
            {
                using (Pen hlPen = new Pen(Color.FromArgb(245, 235, 150), 2))
                {
                    e.Graphics.DrawRectangle(hlPen, new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1));
                }
            }

            using (Pen borderPen = new Pen(dataGridView1.GridColor))
            {
                e.Graphics.DrawRectangle(borderPen, new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1));
            }
        }

        // 格子右侧“选”按钮区域（特效字段/多选列共用，绘制与点击判定共用同一套计算）
        private static Rectangle GetCellPickerButtonBounds(Rectangle cellBounds)
        {
            const int buttonWidth = 22;
            const int margin = 3;
            int height = Math.Max(12, cellBounds.Height - margin * 2);
            return new Rectangle(cellBounds.Right - buttonWidth - margin, cellBounds.Y + margin, buttonWidth, height);
        }

        // 技能脚本里是否引用了该特效字段：脚本中直接出现字段名即视为引用
        // （如 skillCfg.HitEffect、skillCfg.SelfEffect、PlaySelfEffect()、PlayAreaEffect()）
        // 组件化脚本经常把特效播放放在基类（如 SkillComDamageArea 继承 SkillComDamageSingle，
        // SelfEffect/HitEffect 均由基类播放），因此沿中间基类向上查找；
        // 只到框架根类 Skill 为止——根类里的 PlaySelfEffect/PlayAreaEffect 工具方法不代表具体技能会播。
        private bool IsEffectReferencedByScript(int rowIdx, string fieldName)
        {
            string scriptName = GetRowCellText(rowIdx, "ScriptName");
            if (string.IsNullOrEmpty(scriptName)) return false;

            string cacheKey = scriptName + "|" + fieldName;
            bool cached;
            if (effectRefCache.TryGetValue(cacheKey, out cached)) return cached;

            bool referenced = ScriptChainReferences(scriptName, fieldName, 0);

            effectRefCache[cacheKey] = referenced;
            return referenced;
        }

        // 递归检查脚本自身及其中间基类是否出现字段名（深度受 SkillInheritMaxDepth 限制）
        private bool ScriptChainReferences(string scriptName, string fieldName, int depth)
        {
            if (string.IsNullOrEmpty(scriptName) || depth > SkillInheritMaxDepth) return false;

            string script = GetSkillScriptText(scriptName);
            if (!string.IsNullOrEmpty(script) && script.IndexOf(fieldName, StringComparison.Ordinal) >= 0)
                return true;

            string baseName = GetBaseClassName(script, scriptName);
            if (string.IsNullOrEmpty(baseName) || string.Equals(baseName, "Skill", StringComparison.OrdinalIgnoreCase))
                return false;
            return ScriptChainReferences(baseName, fieldName, depth + 1);
        }

        // 从脚本源码解析继承基类名：定位 `class X : Base`，优先匹配文件名同名类
        private static string GetBaseClassName(string script, string scriptName)
        {
            if (string.IsNullOrEmpty(script)) return null;

            string fallback = null;
            int idx = 0;
            while ((idx = script.IndexOf("class ", idx, StringComparison.Ordinal)) >= 0)
            {
                int nameStart = idx + 6;
                int pos = nameStart;
                while (pos < script.Length && (char.IsLetterOrDigit(script[pos]) || script[pos] == '_')) pos++;
                string name = script.Substring(nameStart, pos - nameStart);

                int colon = pos;
                while (colon < script.Length && char.IsWhiteSpace(script[colon])) colon++;
                idx = pos;
                if (colon >= script.Length || script[colon] != ':') continue;

                int baseStart = colon + 1;
                while (baseStart < script.Length && char.IsWhiteSpace(script[baseStart])) baseStart++;
                int baseEnd = baseStart;
                while (baseEnd < script.Length &&
                    (char.IsLetterOrDigit(script[baseEnd]) || script[baseEnd] == '_' || script[baseEnd] == '.'))
                    baseEnd++;
                if (baseEnd <= baseStart) continue;

                string baseName = script.Substring(baseStart, baseEnd - baseStart);
                if (string.Equals(name, scriptName, StringComparison.OrdinalIgnoreCase))
                    return baseName;
                if (fallback == null) fallback = baseName;
            }
            return fallback;
        }

        // 读取技能模板表 Name -> Script（懒加载，切换配置表时失效重建）
        private Dictionary<string, string> GetSkillTemplateScriptMap()
        {
            if (skillTemplateScriptMap != null) return skillTemplateScriptMap;

            skillTemplateScriptMap = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                if (File.Exists(SkillTemplateConfigPath))
                {
                    var tplData = ConfigData.Parse(File.ReadAllText(SkillTemplateConfigPath, Encoding.UTF8));
                    foreach (var row in tplData.Rows)
                    {
                        string name = row.ContainsKey("Name") ? (row["Name"] ?? "").Trim() : "";
                        string script = row.ContainsKey("Script") ? (row["Script"] ?? "").Trim() : "";
                        if (name.Length > 0)
                            skillTemplateScriptMap[name] = script;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("读取技能模板表失败[" + SkillTemplateConfigPath + "]：" + ex.Message);
            }
            return skillTemplateScriptMap;
        }

        // SkillConfig 表：Template 对应模板的 Script 与 ScriptName 不一致时返回 true（附原因）
        private bool TryGetScriptTemplateMismatch(int rowIdx, out string reason)
        {
            reason = null;
            if (currentConfig == null || currentConfig.ClassName != "SkillConfig") return false;
            if (rowIdx < HeaderRowCount) return false;

            string template = GetRowCellText(rowIdx, "Template").Trim();
            if (template.Length == 0) return false;

            string expectScript;
            if (!GetSkillTemplateScriptMap().TryGetValue(template, out expectScript) || expectScript.Length == 0)
                return false;

            string script = GetRowCellText(rowIdx, "ScriptName").Trim();
            if (string.Equals(expectScript, script, StringComparison.OrdinalIgnoreCase)) return false;

            reason = "模板「" + template + "」对应脚本 " + expectScript + "，与 ScriptName「" + script + "」不一致";
            return true;
        }

        // 脚本与模板对不上的数据行：整行背景标红（模板/脚本列悬停可看原因）
        private void dataGridView1_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            string reason;
            if (!TryGetScriptTemplateMismatch(e.RowIndex, out reason)) return;

            e.CellStyle.BackColor = Color.FromArgb(120, 40, 40);
            e.CellStyle.ForeColor = Color.FromArgb(255, 220, 220);
            e.CellStyle.SelectionBackColor = Color.FromArgb(160, 65, 65);

            if (e.ColumnIndex >= 0 && e.ColumnIndex < dataGridView1.Columns.Count)
            {
                string colName = dataGridView1.Columns[e.ColumnIndex].Name;
                if (colName == "Template" || colName == "ScriptName")
                    dataGridView1.Rows[e.RowIndex].Cells[e.ColumnIndex].ToolTipText = reason;
            }
        }

        // 读取技能脚本源码（按 ScriptName 匹配 Combat/Skill 下的同名脚本文件），首次读取后缓存
        private string GetSkillScriptText(string scriptName)
        {
            string text;
            if (scriptTextCache.TryGetValue(scriptName, out text)) return text;

            text = null;
            string path = Path.Combine(SkillScriptDir, scriptName + ".cs");
            if (File.Exists(path))
            {
                try
                {
                    text = File.ReadAllText(path, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("读取技能脚本失败[" + path + "]：" + ex.Message);
                }
            }
            scriptTextCache[scriptName] = text;
            return text;
        }

        // 取数据行单元格文本（列不存在或行越界时返回空）
        private string GetRowCellText(int rowIdx, string columnName)
        {
            if (dataGridView1 == null || rowIdx < 0 || rowIdx >= dataGridView1.Rows.Count) return "";
            if (!dataGridView1.Columns.Contains(columnName)) return "";
            object value = dataGridView1.Rows[rowIdx].Cells[columnName].Value;
            return value == null ? "" : value.ToString().Trim();
        }

        // 读取数据行数值列（允许 float 的 f 后缀），解析失败返回 0
        private float GetRowFloat(int rowIdx, string columnName)
        {
            string text = GetRowCellText(rowIdx, columnName).TrimEnd('f', 'F');
            if (text.Length == 0) return 0f;
            float value;
            return float.TryParse(text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out value) ? value : 0f;
        }

        // 必有命中特效的技能类型：这些类型的目标/受击单位都要有命中表现，HitEffect 不得为空。
        // 自增（目标是自身，由 SelfEffect 表现）、光环（每 tick 刷 Buff，逐跳播命中特效会闪烁）
        // 以及职业/连接/道具类技能不在此列。
        private static readonly string[] HitEffectRequiredTypes = new string[]
        {
            "单伤", "群伤", "召唤", "单控", "群控",
            "单增", "群增", "兵增", "单疗", "群疗"
        };

        // HitEffect 漏配校验：技能类型必须有命中特效 + 脚本链确实会读 HitEffect + 当前值为空
        private bool IsHitEffectMissing(int rowIdx, string fieldName, string effectName)
        {
            if (fieldName != "HitEffect") return false;
            if (!string.IsNullOrWhiteSpace(effectName)) return false;

            string skillType = GetRowCellText(rowIdx, "Type");
            if (Array.IndexOf(HitEffectRequiredTypes, skillType) < 0) return false;

            // 只对脚本会播命中特效的技能提示；用 SelfEffect 等其他字段表现的脚本不误报
            return IsEffectReferencedByScript(rowIdx, fieldName);
        }

        private string GetHitEffectMissingReason(int rowIdx)
        {
            string skillType = GetRowCellText(rowIdx, "Type");
            return "技能类型「" + skillType + "」必须有命中特效，但 HitEffect 为空："
                + "请按脚本行为补「目标」类特效（伤害类型补伤害/目标、控制补负面/目标、增益/治疗补正面/目标）";
        }

        // 特效 Area 校验：SelfEffect 需为自身（光环技能为光环），HitEffect 需为目标，AreaEffect 需为范围
        private bool IsEffectAreaMismatch(int rowIdx, string fieldName, string effectName)
        {
            if (string.IsNullOrWhiteSpace(effectName)) return false;
            string expected = GetExpectedEffectArea(rowIdx, fieldName);
            if (expected == null) return false;

            Dictionary<string, string> areaMap = GetEffectAreaMap();
            if (areaMap == null || areaMap.Count == 0) return false;

            string area;
            if (!areaMap.TryGetValue(effectName.Trim(), out area)) return true;   // 未登记的特效也提示
            return !string.Equals((area ?? "").Trim(), expected, StringComparison.Ordinal);
        }

        private string GetExpectedEffectArea(int rowIdx, string fieldName)
        {
            if (fieldName == "HitEffect") return "目标";
            if (fieldName == "AreaEffect") return "范围";
            if (fieldName == "SelfEffect")
            {
                string skillType = GetRowCellText(rowIdx, "Type");
                return skillType == "光环" ? "光环" : "自身";
            }
            return null;
        }

        private Dictionary<string, string> GetEffectAreaMap()
        {
            if (effectAreaMap != null) return effectAreaMap;

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            ConfigData cfg = ResolveConfigForStats("EffectConfig", EffectConfigPath);
            if (cfg != null)
            {
                foreach (var row in cfg.Rows)
                {
                    string name, area;
                    if (!row.TryGetValue("Name", out name) || string.IsNullOrWhiteSpace(name)) continue;
                    row.TryGetValue("Area", out area);
                    map[name.Trim()] = (area ?? "").Trim();
                }
            }
            effectAreaMap = map;
            return map;
        }

        private Dictionary<string, string> GetEffectMissileMap()
        {
            if (effectMissileMap != null) return effectMissileMap;

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            ConfigData cfg = ResolveConfigForStats("EffectConfig", EffectConfigPath);
            if (cfg != null)
            {
                foreach (var row in cfg.Rows)
                {
                    string name, missile;
                    if (!row.TryGetValue("Name", out name) || string.IsNullOrWhiteSpace(name)) continue;
                    row.TryGetValue("MissilePath", out missile);
                    map[name.Trim()] = (missile ?? "").Trim();
                }
            }
            effectMissileMap = map;
            return map;
        }

        // 技能是否带 missile 组件（SkillConfig.TargetType 逗号分隔的多项标记）
        private bool RowHasMissileFlag(int rowIdx)
        {
            string targetType = GetRowCellText(rowIdx, "TargetType");
            if (string.IsNullOrWhiteSpace(targetType)) return false;
            foreach (string token in targetType.Split(new[] { ',', '，', ';', '；', '|', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (string.Equals(token.Trim(), "missile", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // 弹道校验：技能是否带 missile 组件，必须与 HitEffect 对应的 EffectConfig 是否配置 MissilePath 一致。
        // 有组件却用了没有 MissilePath 的特效，或没组件却用了带 MissilePath 的特效（远程未配组件、近战 range<10 误用导弹特效）都提示
        private bool IsMissileHitEffectMismatch(int rowIdx, string fieldName, string effectName)
        {
            if (currentConfig == null || currentConfig.ClassName != "SkillConfig") return false;
            if (fieldName != "HitEffect") return false;

            Dictionary<string, string> missileMap = GetEffectMissileMap();
            if (missileMap == null || missileMap.Count == 0) return false;   // EffectConfig 未加载时不误报

            bool hasFlag = RowHasMissileFlag(rowIdx);
            string name = (effectName ?? "").Trim();
            string missilePath;
            bool effectHasMissile = name.Length > 0 && missileMap.TryGetValue(name, out missilePath)
                && !string.IsNullOrWhiteSpace(missilePath);
            return hasFlag != effectHasMissile;
        }

        // 淡红色提示的原因说明（鼠标悬停时显示）
        private string GetEffectAreaMismatchReason(int rowIdx, string fieldName, string effectName)
        {
            string expected = GetExpectedEffectArea(rowIdx, fieldName);
            if (expected == null || string.IsNullOrWhiteSpace(effectName)) return null;

            string area;
            if (!GetEffectAreaMap().TryGetValue(effectName.Trim(), out area))
                return "特效「" + effectName + "」未在 EffectConfig 登记，字段 " + fieldName + " 期望「" + expected + "」分类";

            return "特效「" + effectName + "」Area=" + (area ?? "") + "，与字段 " + fieldName + " 期望的「" + expected + "」分类不一致";
        }

        // 黄色提示的原因说明（鼠标悬停时显示）
        private string GetMissileHitEffectMismatchReason(int rowIdx, string effectName)
        {
            string name = (effectName ?? "").Trim();
            if (RowHasMissileFlag(rowIdx))
            {
                if (name.Length == 0)
                    return "技能带 missile 组件，但 HitEffect 为空：导弹没有可用的命中特效配置";

                Dictionary<string, string> missileMap = GetEffectMissileMap();
                if (!missileMap.ContainsKey(name))
                    return "技能带 missile 组件，但特效「" + name + "」未在 EffectConfig 登记";

                return "技能带 missile 组件（TargetType 含 missile），但特效「" + name + "」的 MissilePath 为空："
                    + "导弹飞行物会回退成该命中特效本体。请给 EffectConfig 配置导弹特效，或去掉技能的 missile 组件";
            }

            float range = GetRowFloat(rowIdx, "Range");
            if (range < 10f)
                return "近战技能（Range=" + range.ToString("0.##") + " < 10）使用了带导弹路径的特效「" + name
                    + "」：近战技能不应使用导弹特效，请换用 MissilePath 为空的普通目标特效";

            return "远程技能未带 missile 组件（TargetType 不含 missile），却使用了带导弹路径的特效「" + name
                + "」：请给技能加 missile 组件（弹道），或换用 MissilePath 为空的普通目标特效";
        }

        // 特效字段格子：左侧显示特效名字符串，右侧画“选”按钮，点击后打开截图选择面板
        // 脚本引用了该特效字段时（SkillConfig.ScriptName 对应脚本里出现字段名）整格背景标绿
        private void PaintEffectFieldCell(DataGridViewCellPaintingEventArgs e)
        {
            if (effectButtonFont == null)
                effectButtonFont = new Font("微软雅黑", 8F);

            int fieldIdx = GetFieldIndexFromColumnIndex(e.ColumnIndex);
            string fieldName = fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count ? currentConfig.Fields[fieldIdx].Name : "";
            string text = e.Value != null ? e.Value.ToString() : "";
            // Area 与字段/技能类型不匹配 → 淡红色背景提示
            bool areaMismatch = IsEffectAreaMismatch(e.RowIndex, fieldName, text);
            // 技能 missile 组件与 HitEffect 的导弹路径不一致（含远程没配组件却用导弹特效、近战 range<10 误用导弹特效）→ 黄色背景提示
            bool missileMismatch = IsMissileHitEffectMismatch(e.RowIndex, fieldName, text);
            // 本该有命中特效的技能 HitEffect 为空 → 红色背景提示（漏配）
            bool hitMissing = IsHitEffectMissing(e.RowIndex, fieldName, text);
            // 配置了特效、且 ScriptName 对应脚本里引用了该特效字段 → 标绿（空值不标，避免满屏绿）
            bool referenced = text.Trim().Length > 0 && !string.IsNullOrEmpty(fieldName)
                && IsEffectReferencedByScript(e.RowIndex, fieldName);

            bool isHighlighted = (e.RowIndex == selectedRowIndex) || (e.ColumnIndex == selectedColumnIndex);
            Color bgColor;
            Color fgColor;
            if (missileMismatch)
            {
                // 黄色：技能 missile 组件与 HitEffect 的导弹路径不一致（悬停可看原因）
                bgColor = Color.FromArgb(255, 215, 70);
                fgColor = Color.FromArgb(60, 45, 0);
            }
            else if (hitMissing)
            {
                // 红色：技能会播命中特效但 HitEffect 漏配（悬停可看原因）
                bgColor = Color.FromArgb(255, 130, 130);
                fgColor = Color.FromArgb(70, 0, 0);
            }
            else if (areaMismatch)
            {
                // 淡红色：提示特效分类与字段期望不一致
                bgColor = Color.FromArgb(255, 190, 190);
                fgColor = Color.FromArgb(70, 25, 25);
            }
            else if (referenced)
            {
                // 脚本已引用该特效字段：绿色背景 + 浅绿文字
                bgColor = Color.FromArgb(45, 105, 60);
                fgColor = Color.FromArgb(225, 255, 230);
            }
            else if (isHighlighted)
            {
                bgColor = Color.FromArgb(245, 235, 150);
                fgColor = Color.FromArgb(40, 40, 30);
            }
            else
            {
                bgColor = e.CellStyle.BackColor;
                fgColor = e.CellStyle.ForeColor;
            }

            using (Brush bgBrush = new SolidBrush(bgColor))
            {
                e.Graphics.FillRectangle(bgBrush, e.CellBounds);
            }
            if (!missileMismatch && !hitMissing && !areaMismatch && !referenced && !isHighlighted && (e.State & DataGridViewElementStates.Selected) == DataGridViewElementStates.Selected)
            {
                using (Brush selBrush = new SolidBrush(e.CellStyle.SelectionBackColor))
                {
                    e.Graphics.FillRectangle(selBrush, e.CellBounds);
                }
            }

            Rectangle btnRect = GetCellPickerButtonBounds(e.CellBounds);
            var textRect = new Rectangle(e.CellBounds.X + 4, e.CellBounds.Y,
                Math.Max(0, btnRect.X - e.CellBounds.X - 6), e.CellBounds.Height);
            using (Brush textBrush = new SolidBrush(fgColor))
            {
                using (var sf = new StringFormat
                {
                    LineAlignment = StringAlignment.Center,
                    Alignment = StringAlignment.Near,
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                })
                {
                    e.Graphics.DrawString(text, e.CellStyle.Font, textBrush, textRect, sf);
                }
            }

            using (Brush btnBrush = new SolidBrush(Color.FromArgb(70, 90, 115)))
            {
                e.Graphics.FillRectangle(btnBrush, btnRect);
            }
            using (Pen btnPen = new Pen(Color.FromArgb(130, 160, 200)))
            {
                e.Graphics.DrawRectangle(btnPen, btnRect.X, btnRect.Y, btnRect.Width - 1, btnRect.Height - 1);
            }
            using (var btnSf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center })
            {
                e.Graphics.DrawString("选", effectButtonFont, Brushes.White, btnRect, btnSf);
            }

            using (Pen borderPen = new Pen(dataGridView1.GridColor))
            {
                e.Graphics.DrawRectangle(borderPen, new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1));
            }

            // 绿色背景会盖掉高亮底色，这里用黄色内框保留整行/整列高亮提示
            if (isHighlighted)
            {
                using (Pen hlPen = new Pen(Color.FromArgb(255, 220, 60), 2f))
                {
                    e.Graphics.DrawRectangle(hlPen, new Rectangle(e.CellBounds.X + 1, e.CellBounds.Y + 1,
                        e.CellBounds.Width - 3, e.CellBounds.Height - 3));
                }
            }
        }

        // 多选列格子：左侧显示配置项名字（存储的仍是逗号分隔 Id），右侧画“选”按钮，点击打开勾选面板
        private void PaintPickFieldCell(DataGridViewCellPaintingEventArgs e, string source)
        {
            if (effectButtonFont == null)
                effectButtonFont = new Font("微软雅黑", 8F);

            bool isHighlighted = (e.RowIndex == selectedRowIndex) || (e.ColumnIndex == selectedColumnIndex);
            Color bgColor = isHighlighted ? Color.FromArgb(245, 235, 150) : e.CellStyle.BackColor;
            Color fgColor = isHighlighted ? Color.FromArgb(40, 40, 30) : e.CellStyle.ForeColor;

            using (Brush bgBrush = new SolidBrush(bgColor))
            {
                e.Graphics.FillRectangle(bgBrush, e.CellBounds);
            }
            if (!isHighlighted && (e.State & DataGridViewElementStates.Selected) == DataGridViewElementStates.Selected)
            {
                using (Brush selBrush = new SolidBrush(e.CellStyle.SelectionBackColor))
                {
                    e.Graphics.FillRectangle(selBrush, e.CellBounds);
                }
            }

            string rawValue = e.Value != null ? e.Value.ToString() : "";
            string text = GetPickDisplayText(rawValue, source);

            Rectangle btnRect = GetCellPickerButtonBounds(e.CellBounds);
            var textRect = new Rectangle(e.CellBounds.X + 4, e.CellBounds.Y,
                Math.Max(0, btnRect.X - e.CellBounds.X - 6), e.CellBounds.Height);
            using (Brush textBrush = new SolidBrush(fgColor))
            {
                using (var sf = new StringFormat
                {
                    LineAlignment = StringAlignment.Center,
                    Alignment = StringAlignment.Near,
                    FormatFlags = StringFormatFlags.NoWrap,
                    Trimming = StringTrimming.EllipsisCharacter
                })
                {
                    e.Graphics.DrawString(text, e.CellStyle.Font, textBrush, textRect, sf);
                }
            }

            using (Brush btnBrush = new SolidBrush(Color.FromArgb(70, 90, 115)))
            {
                e.Graphics.FillRectangle(btnBrush, btnRect);
            }
            using (Pen btnPen = new Pen(Color.FromArgb(130, 160, 200)))
            {
                e.Graphics.DrawRectangle(btnPen, btnRect.X, btnRect.Y, btnRect.Width - 1, btnRect.Height - 1);
            }
            using (var btnSf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center })
            {
                e.Graphics.DrawString("选", effectButtonFont, Brushes.White, btnRect, btnSf);
            }

            using (Pen borderPen = new Pen(dataGridView1.GridColor))
            {
                e.Graphics.DrawRectangle(borderPen, new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1));
            }
        }

        // 多选列在表格里显示名字；找不到配置项时回退显示 #Id，避免数值凭空消失
        private string GetPickDisplayText(string rawValue, string source)
        {
            List<int> ids = ParseIdList(rawValue);
            if (ids.Count == 0) return "";

            List<IdPickerItem> items = GetPickItems(source);
            var names = new List<string>();
            foreach (int id in ids)
            {
                IdPickerItem item = items.FirstOrDefault(it => it.Id == id);
                names.Add(item != null && !string.IsNullOrEmpty(item.Name) ? item.Name : "#" + id);
            }
            return string.Join("、", names.ToArray());
        }

        private static List<int> ParseIdList(string value)
        {
            var ids = new List<int>();
            if (string.IsNullOrWhiteSpace(value)) return ids;
            foreach (string part in value.Split(','))
            {
                int id;
                if (!int.TryParse(part.Trim(), out id)) continue;
                if (!ids.Contains(id)) ids.Add(id);
            }
            return ids;
        }

        // 多选列的候选配置项（Id/名字/附加说明），按来源缓存；配置表有未保存修改时优先用内存数据
        private List<IdPickerItem> GetPickItems(string source)
        {
            List<IdPickerItem> items;
            if (pickItemCache.TryGetValue(source, out items)) return items;

            ConfigData data = null;
            if (source == "job") data = ResolveConfigForStats("JobConfig", JobConfigPath);
            else if (source == "force") data = ResolveConfigForStats("ForceConfig", ForceConfigPath);
            else if (source == "friend") data = ResolveConfigForStats("HeroFriendConfig", HeroFriendConfigPath);

            items = new List<IdPickerItem>();
            if (data == null)
            {
                System.Diagnostics.Debug.WriteLine("读取多选列候选配置项失败：" + source);
            }
            else
            {
                Dictionary<int, HeroBrief> heroBriefs = source == "friend" ? BuildHeroBriefs() : null;
                foreach (var row in data.Rows)
                {
                    int id;
                    if (!row.ContainsKey("Id") || !int.TryParse(row["Id"].Trim(), out id)) continue;

                    var item = new IdPickerItem();
                    item.Id = id;
                    item.Name = row.ContainsKey("Name") ? row["Name"] : "";
                    if (source == "friend")
                        item.Detail = BuildFriendHeroDetail(row, heroBriefs);
                    items.Add(item);
                }
            }

            pickItemCache[source] = items;
            return items;
        }

        // 好友组的“拥有武将”：只列品质4/5的英雄（名字+品质），供勾选面板展示
        private static string BuildFriendHeroDetail(Dictionary<string, string> row, Dictionary<int, HeroBrief> heroBriefs)
        {
            string heroes;
            if (heroBriefs == null || !row.TryGetValue("Heros", out heroes) || string.IsNullOrWhiteSpace(heroes))
                return "";

            var names = new List<string>();
            foreach (string part in heroes.Split(','))
            {
                int heroId;
                if (!int.TryParse(part.Trim(), out heroId)) continue;

                HeroBrief brief;
                if (!heroBriefs.TryGetValue(heroId, out brief) || brief.Quality < 4) continue;
                names.Add(string.Format("{0}(q{1})", brief.Name, brief.Quality));
            }
            return string.Join(" ", names.ToArray());
        }

        // 英雄Id -> 名字/品质；英雄在不同剧本品质不同，取 Scenario1~3 的最高品质
        private Dictionary<int, HeroBrief> BuildHeroBriefs()
        {
            var map = new Dictionary<int, HeroBrief>();
            ConfigData data = ResolveConfigForStats("HeroConfig", HeroConfigPath);
            if (data == null) return map;

            foreach (var row in data.Rows)
            {
                int id;
                if (!row.ContainsKey("Id") || !int.TryParse(row["Id"].Trim(), out id)) continue;

                var brief = new HeroBrief();
                brief.Name = row.ContainsKey("Name") ? row["Name"] : "";
                foreach (string field in new[] { "Scenario1", "Scenario2", "Scenario3", "Scenario4" })
                {
                    string value;
                    if (!row.TryGetValue(field, out value)) continue;

                    int quality;
                    string sideName;
                    if (TrySplitQualitySide(value, out quality, out sideName) && quality > brief.Quality)
                        brief.Quality = quality;
                }
                map[id] = brief;
            }
            return map;
        }

        private sealed class HeroBrief
        {
            public string Name;
            public int Quality;
        }

        private static string GetPickTitle(string source)
        {
            if (source == "job") return "选择喜欢的职业";
            if (source == "force") return "选择喜欢的势力";
            if (source == "friend") return "选择喜欢的好友组";
            return "选择配置项";
        }

        // 打开多选列的勾选面板，确定后把勾选的 Id 写回格子（表格显示名字，存储 Id）
        private void OpenIdPicker(int rowIdx, int colIdx, string source)
        {
            if (currentConfig == null || dataTable == null) return;
            if (rowIdx < HeaderRowCount || rowIdx >= dataGridView1.Rows.Count || colIdx < 0) return;

            List<IdPickerItem> items = GetPickItems(source);
            if (items.Count == 0)
            {
                MessageBox.Show("没有读取到可选的配置项，请确认对应配置表已存在", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            object cellValue = dataGridView1.Rows[rowIdx].Cells[colIdx].Value;
            string rawValue = cellValue != null ? cellValue.ToString() : "";
            List<int> currentIds = ParseIdList(rawValue);

            string detailTitle = source == "friend" ? "拥有武将(品质4/5)" : null;
            using (var dlg = new IdPickerForm(GetPickTitle(source), items, currentIds, detailTitle))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                // 已不在配置表里的旧 Id 原样保留，避免整体覆盖时静默丢失
                var selected = new List<int>(dlg.SelectedIds);
                foreach (int id in currentIds)
                {
                    if (selected.Contains(id)) continue;
                    if (items.Any(it => it.Id == id)) continue;
                    selected.Add(id);
                }

                string newValue = string.Join(",", selected.ConvertAll(id => id.ToString()).ToArray());
                if (newValue != rawValue)
                {
                    dataGridView1.Rows[rowIdx].Cells[colIdx].Value = newValue;
                    SyncDataTableToConfig();
                    MarkCurrentConfigModified();
                }
                dataGridView1.InvalidateCell(colIdx, rowIdx);
            }
        }

        // 打开特效截图选择面板；选中后把同一 Sname（多等级）的全部行一起改掉
        private void OpenEffectPicker(int rowIdx, int colIdx)
        {
            if (currentConfig == null || dataTable == null) return;
            if (rowIdx < HeaderRowCount || rowIdx >= dataGridView1.Rows.Count || colIdx < 0) return;

            int fieldIdx = GetFieldIndexFromColumnIndex(colIdx);
            if (!IsEffectField(fieldIdx)) return;

            string fieldName = currentConfig.Fields[fieldIdx].Name;
            object cellValue = dataGridView1.Rows[rowIdx].Cells[colIdx].Value;
            string currentValue = cellValue != null ? cellValue.ToString() : "";

            using (var dlg = new EffectPickerForm(EffectConfigPath, EffectScreenshotDir, currentValue, BuildEffectUsageStats()))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (string.IsNullOrEmpty(dlg.SelectedEffect)) return;
                ApplyEffectValueToAllLevels(rowIdx, fieldName, dlg.SelectedEffect);
            }
        }

        // 统计特效引用：
        // 导弹=SkillConfig.HitEffect（按 Sname 去重）；Buff=BuffConfig.BuffEffect（按行）；
        // 其余=SkillConfig.SelfEffect/HitEffect/AreaEffect（按 Sname 去重）；
        // Extra=JobConfig/SoldierConfig.HitEffect（按行，选图面板显示黄色标签）
        private EffectUsageStats BuildEffectUsageStats()
        {
            var stats = new EffectUsageStats
            {
                SkillCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                MissileCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                BuffCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                ExtraCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
            };

            ConfigData skill = ResolveConfigForStats("SkillConfig", SkillConfigPath);
            if (skill != null)
            {
                string[] effectFields = { "SelfEffect", "HitEffect", "AreaEffect" };
                var effectToSkills = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                var hitToSkills = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < skill.Rows.Count; i++)
                {
                    Dictionary<string, string> row = skill.Rows[i];
                    string sname;
                    if (!row.TryGetValue("Sname", out sname) || string.IsNullOrWhiteSpace(sname))
                        sname = "#row" + i;   // 没有 Sname 时按行各算一次

                    foreach (string fieldName in effectFields)
                        AddEffectSkill(row, fieldName, sname, effectToSkills);
                    AddEffectSkill(row, "HitEffect", sname, hitToSkills);
                }

                foreach (var kv in effectToSkills)
                    stats.SkillCounts[kv.Key] = kv.Value.Count;
                foreach (var kv in hitToSkills)
                    stats.MissileCounts[kv.Key] = kv.Value.Count;
            }

            CountEffectRows(ResolveConfigForStats("BuffConfig", BuffConfigPath), "BuffEffect", stats.BuffCounts);
            CountEffectRows(ResolveConfigForStats("JobConfig", JobConfigPath), "HitEffect", stats.ExtraCounts);
            CountEffectRows(ResolveConfigForStats("SoldierConfig", SoldierConfigPath), "HitEffect", stats.ExtraCounts);
            return stats;
        }

        // 优先用工具内已加载的配置（含未保存修改），否则读文件
        private ConfigData ResolveConfigForStats(string configName, string path)
        {
            if (currentConfigName == configName && currentConfig != null)
                return currentConfig;

            ConfigData cfg;
            if (loadedConfigs.TryGetValue(configName, out cfg) && cfg != null)
                return cfg;

            if (!File.Exists(path)) return null;
            try
            {
                return ConfigData.Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("读取 " + configName + " 统计特效引用失败：" + ex.Message);
                return null;
            }
        }

        private static void AddEffectSkill(Dictionary<string, string> row, string fieldName, string sname,
            Dictionary<string, HashSet<string>> effectToSkills)
        {
            string value;
            if (!row.TryGetValue(fieldName, out value)) return;
            value = value == null ? "" : value.Trim();
            if (value.Length == 0) return;

            HashSet<string> skills;
            if (!effectToSkills.TryGetValue(value, out skills))
            {
                skills = new HashSet<string>();
                effectToSkills[value] = skills;
            }
            skills.Add(sname);
        }

        private static void CountEffectRows(ConfigData config, string fieldName, Dictionary<string, int> counts)
        {
            if (config == null) return;
            foreach (var row in config.Rows)
            {
                string value;
                if (!row.TryGetValue(fieldName, out value)) continue;
                value = value == null ? "" : value.Trim();
                if (value.Length == 0) continue;

                int count;
                counts.TryGetValue(value, out count);
                counts[value] = count + 1;
            }
        }

        // 技能配置按 Sname 展开为多等级行：改特效时把同 Sname 的全部行一起改掉
        private void ApplyEffectValueToAllLevels(int rowIdx, string fieldName, string value)
        {
            if (dataTable == null || rowIdx < 0 || rowIdx >= dataTable.Rows.Count) return;

            string sname = null;
            if (dataTable.Columns.Contains("Sname"))
            {
                object v = dataTable.Rows[rowIdx]["Sname"];
                sname = v == null || v == DBNull.Value ? "" : v.ToString().Trim();
            }

            bool changed = false;
            for (int i = HeaderRowCount; i < dataTable.Rows.Count; i++)
            {
                DataRow dr = dataTable.Rows[i];
                if ((dr["_RowTag_"] as string) != "Data") continue;

                if (!string.IsNullOrEmpty(sname))
                {
                    object sv = dr["Sname"];
                    string rowSname = sv == null || sv == DBNull.Value ? "" : sv.ToString().Trim();
                    if (rowSname != sname) continue;
                }
                else if (i != rowIdx)
                {
                    continue;
                }

                string oldValue = dr[fieldName] == DBNull.Value ? "" : dr[fieldName].ToString();
                if (oldValue == value) continue;

                dr[fieldName] = value;
                changed = true;
            }

            if (!changed) return;

            SyncDataTableToConfig();
            MarkCurrentConfigModified();
            dataGridView1.Invalidate();
        }

        private bool ValidateInput(string input, string type)
        {
            if (string.IsNullOrEmpty(input)) return true;

            if (type == "int")
            {
                int v;
                return int.TryParse(input, out v);
            }
            if (type == "float")
            {
                string s = input.TrimEnd('f', 'F');
                float v;
                return float.TryParse(s, out v);
            }
            if (type == "bool")
            {
                return input == "true" || input == "false" || input == "True" || input == "False";
            }
            if (type == "int[]")
            {
                if (string.IsNullOrWhiteSpace(input)) return true;
                var items = input.Split(',');
                foreach (var item in items)
                {
                    int v;
                    if (!int.TryParse(item.Trim(), out v)) return false;
                }
                return true;
            }
            if (type == "float[]")
            {
                if (string.IsNullOrWhiteSpace(input)) return true;
                var items = input.Split(',');
                foreach (var item in items)
                {
                    string s = item.Trim().TrimEnd('f', 'F');
                    float v;
                    if (!float.TryParse(s, out v)) return false;
                }
                return true;
            }
            return true;
        }

        private void btnForeColor_Click(object sender, EventArgs e)
        {
            if (dataGridView1 == null || dataGridView1.SelectedCells.Count == 0)
            {
                MessageBox.Show("请先选中要设置的单元格", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (colorDialog1.ShowDialog() != DialogResult.OK) return;

            foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
            {
                if (cell.RowIndex >= HeaderRowCount)
                    cell.Style.ForeColor = colorDialog1.Color;
            }
            SyncCellMetasToConfig();
            MarkCurrentConfigModified();
        }

        private void btnBackColor_Click(object sender, EventArgs e)
        {
            if (dataGridView1 == null || dataGridView1.SelectedCells.Count == 0)
            {
                MessageBox.Show("请先选中要设置的单元格", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (colorDialog1.ShowDialog() != DialogResult.OK) return;

            foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
            {
                if (cell.RowIndex >= HeaderRowCount)
                    cell.Style.BackColor = colorDialog1.Color;
            }
            SyncCellMetasToConfig();
            MarkCurrentConfigModified();
        }

        private void btnClearColors_Click(object sender, EventArgs e)
        {
            if (dataGridView1 == null || dataGridView1.SelectedCells.Count == 0)
            {
                MessageBox.Show("请先选中要清除颜色的单元格", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
            {
                if (cell.RowIndex >= HeaderRowCount)
                {
                    cell.Style.ForeColor = Color.Empty;
                    cell.Style.BackColor = Color.Empty;
                }
            }
            SyncCellMetasToConfig();
            MarkCurrentConfigModified();
        }

        private void btnSearch_Click(object sender, EventArgs e)
        {
            DoSearch();
        }

        private void searchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;   // 屏蔽回车提示音
                DoSearch();
            }
        }

        // 在当前表中查找包含关键字的单元格；关键字不变时不断回车可循环定位到下一个匹配
        private void DoSearch()
        {
            if (currentConfig == null || dataGridView1 == null) return;

            int rowCount = dataGridView1.Rows.Count;
            int colCount = dataGridView1.Columns.Count;
            if (rowCount <= HeaderRowCount || colCount == 0) return;

            string keyword = searchBox.Text != null ? searchBox.Text.Trim() : "";
            if (keyword.Length == 0)
            {
                MessageBox.Show("请输入要查找的文本", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // 关键字变化时重置搜索起点（表头下方第一格之前），保证从头查找
            if (!string.Equals(keyword, lastSearchText, StringComparison.Ordinal))
            {
                lastSearchText = keyword;
                lastSearchRow = HeaderRowCount - 1;
                lastSearchCol = int.MaxValue;
            }

            int dataRowCount = rowCount - HeaderRowCount;
            int total = dataRowCount * colCount;

            // 上次命中的线性序号（按数据行主序编号），未命中过则为 -1
            int lastIndex = -1;
            if (lastSearchRow >= HeaderRowCount && lastSearchCol < colCount)
                lastIndex = (lastSearchRow - HeaderRowCount) * colCount + lastSearchCol;

            for (int step = 1; step <= total; step++)
            {
                int idx = (int)(((long)lastIndex + step) % total);
                int rowIdx = HeaderRowCount + idx / colCount;
                int colIdx = idx % colCount;

                if (!dataGridView1.Columns[colIdx].Visible) continue;

                var cell = dataGridView1.Rows[rowIdx].Cells[colIdx];
                string text = cell.Value != null ? cell.Value.ToString() : "";
                if (text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    lastSearchRow = rowIdx;
                    lastSearchCol = colIdx;
                    GotoCell(rowIdx, colIdx);
                    return;
                }
            }

            MessageBox.Show(string.Format("未找到包含\"{0}\"的单元格", keyword), "定位", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // 选中目标单元格并滚动到可视区域
        private void GotoCell(int rowIdx, int colIdx)
        {
            var cell = dataGridView1.Rows[rowIdx].Cells[colIdx];
            dataGridView1.CurrentCell = cell;

            if (rowIdx < dataGridView1.FirstDisplayedScrollingRowIndex ||
                rowIdx >= dataGridView1.FirstDisplayedScrollingRowIndex + dataGridView1.DisplayedRowCount(true))
            {
                dataGridView1.FirstDisplayedScrollingRowIndex = rowIdx;
            }

            dataGridView1.Focus();
        }

        private string ShowInputDialog(string title, string prompt, string defaultValue = null)
        {
            Form inputForm = new Form();
            inputForm.Text = title;
            inputForm.Size = new Size(300, 150);
            inputForm.StartPosition = FormStartPosition.CenterParent;
            inputForm.FormBorderStyle = FormBorderStyle.FixedDialog;
            inputForm.MaximizeBox = false;
            inputForm.MinimizeBox = false;

            Label lbl = new Label();
            lbl.Text = prompt;
            lbl.Location = new Point(10, 10);
            lbl.AutoSize = true;
            inputForm.Controls.Add(lbl);

            TextBox txt = new TextBox();
            txt.Location = new Point(10, 35);
            txt.Size = new Size(260, 22);
            if (!string.IsNullOrEmpty(defaultValue))
            {
                txt.Text = defaultValue;
                txt.SelectAll();
            }
            inputForm.Controls.Add(txt);

            Button btnOk = new Button();
            btnOk.Text = "确定";
            btnOk.DialogResult = DialogResult.OK;
            btnOk.Location = new Point(100, 70);
            inputForm.Controls.Add(btnOk);

            Button btnCancel = new Button();
            btnCancel.Text = "取消";
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.Location = new Point(190, 70);
            inputForm.Controls.Add(btnCancel);

            inputForm.AcceptButton = btnOk;
            inputForm.CancelButton = btnCancel;

            if (inputForm.ShowDialog() == DialogResult.OK)
                return txt.Text;
            return null;
        }

        private FieldDef ShowAddColumnDialog()
        {
            Form dlg = new Form();
            dlg.Text = "新增列";
            dlg.Size = new Size(360, 300);
            dlg.StartPosition = FormStartPosition.CenterParent;
            dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
            dlg.MaximizeBox = false;
            dlg.MinimizeBox = false;
            dlg.Font = new Font("微软雅黑", 9F);

            int labelX = 15, inputX = 100, inputW = 220, rowH = 32, startY = 15;

            Label lblName = new Label(); lblName.Text = "字段名:"; lblName.Location = new Point(labelX, startY + 5); lblName.AutoSize = true; dlg.Controls.Add(lblName);
            TextBox txtName = new TextBox(); txtName.Location = new Point(inputX, startY); txtName.Size = new Size(inputW, 22); dlg.Controls.Add(txtName);

            startY += rowH;
            Label lblChinese = new Label(); lblChinese.Text = "中文名:"; lblChinese.Location = new Point(labelX, startY + 5); lblChinese.AutoSize = true; dlg.Controls.Add(lblChinese);
            TextBox txtChinese = new TextBox(); txtChinese.Location = new Point(inputX, startY); txtChinese.Size = new Size(inputW, 22); dlg.Controls.Add(txtChinese);

            startY += rowH;
            Label lblType = new Label(); lblType.Text = "类型:"; lblType.Location = new Point(labelX, startY + 5); lblType.AutoSize = true; dlg.Controls.Add(lblType);
            ComboBox cmbType = new ComboBox();
            cmbType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbType.Items.AddRange(new object[] { "int", "float", "string", "bool", "string[]", "int[]", "float[]" });
            cmbType.Location = new Point(inputX, startY);
            cmbType.Size = new Size(inputW, 22);
            cmbType.SelectedIndex = 0;
            dlg.Controls.Add(cmbType);

            startY += rowH;
            Label lblRule = new Label(); lblRule.Text = "字段规则:"; lblRule.Location = new Point(labelX, startY + 5); lblRule.AutoSize = true; dlg.Controls.Add(lblRule);
            TextBox txtRule = new TextBox(); txtRule.Location = new Point(inputX, startY); txtRule.Size = new Size(inputW, 22); dlg.Controls.Add(txtRule);

            startY += rowH + 10;
            Button btnOk = new Button();
            btnOk.Text = "确定";
            btnOk.DialogResult = DialogResult.OK;
            btnOk.Location = new Point(inputX + 50, startY);
            dlg.Controls.Add(btnOk);

            Button btnCancel = new Button();
            btnCancel.Text = "取消";
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.Location = new Point(inputX + 140, startY);
            dlg.Controls.Add(btnCancel);

            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnCancel;

            if (dlg.ShowDialog() != DialogResult.OK)
                return null;

            string fieldName = txtName.Text.Trim();
            if (string.IsNullOrEmpty(fieldName))
            {
                MessageBox.Show("字段名不能为空", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            if (currentConfig.Fields.Any(f => f.Name == fieldName))
            {
                MessageBox.Show(string.Format("字段名\"{0}\"已存在", fieldName), "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            var fd = new FieldDef();
            fd.Name = fieldName;
            fd.ChineseName = txtChinese.Text.Trim();
            fd.Type = cmbType.SelectedItem.ToString();
            fd.Comment = txtChinese.Text.Trim();
            fd.FieldRule = txtRule.Text.Trim();
            return fd;
        }

        private string GetDefaultValueForType(string type)
        {
            switch (type)
            {
                case "int": return "0";
                case "float": return "0";
                case "bool": return "false";
                case "string": return "";
                case "string[]": return "";
                case "int[]": return "";
                case "float[]": return "";
                default: return "";
            }
        }

        private void InsertColumn(FieldDef newField, int insertAtFieldIndex)
        {
            isLoading = true;
            try
            {
                currentConfig.Fields.Insert(insertAtFieldIndex, newField);

                string defaultValue = GetDefaultValueForType(newField.Type);

                dataTable.Columns.Add(newField.Name, typeof(string));
                dataTable.Columns[newField.Name].SetOrdinal(insertAtFieldIndex + 1);

                dataTable.Rows[0][newField.Name] = newField.IsIndex ? "★" + newField.Name : newField.Name;
                dataTable.Rows[1][newField.Name] = newField.ChineseName ?? newField.Comment ?? "";
                dataTable.Rows[2][newField.Name] = newField.Type;

                for (int i = HeaderRowCount; i < dataTable.Rows.Count; i++)
                {
                    if (dataTable.Rows[i]["_RowTag_"] as string == "Data")
                        dataTable.Rows[i][newField.Name] = defaultValue;
                }

                foreach (var row in currentConfig.Rows)
                {
                    if (!row.ContainsKey(newField.Name))
                        row[newField.Name] = defaultValue;
                }

                AdjustCellMetasAfterColumnInsert(insertAtFieldIndex);

                dataGridView1.DataSource = null;
                dataGridView1.DataSource = dataTable;
                SetupDataGridView();
                ApplyColors();
                ApplyRowFilter();
                dataGridView1.Invalidate();

                MarkCurrentConfigModified();
            }
            finally
            {
                isLoading = false;
            }
        }

        private void AdjustCellMetasAfterColumnInsert(int insertedFieldIndex)
        {
            int insertedColIndex = insertedFieldIndex + 1;

            foreach (var cm in currentConfig.CellMetas)
            {
                if (cm.Col >= insertedColIndex)
                    cm.Col++;
            }
        }

        private int GetSelectedFieldIndex()
        {
            if (dataGridView1.CurrentCell == null) return -1;
            int colIdx = dataGridView1.CurrentCell.ColumnIndex;
            if (colIdx <= 0) return -1;
            string colName = dataGridView1.Columns[colIdx].Name;
            for (int i = 0; i < currentConfig.Fields.Count; i++)
            {
                if (currentConfig.Fields[i].Name == colName)
                    return i;
            }
            return -1;
        }

        private void menuAddColLeft_Click(object sender, EventArgs e)
        {
            if (currentConfig == null || dataTable == null) return;

            int fieldIdx = GetSelectedFieldIndex();
            if (fieldIdx < 0)
            {
                MessageBox.Show("请先选中一个数据列", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var newField = ShowAddColumnDialog();
            if (newField == null) return;

            InsertColumn(newField, fieldIdx);
        }

        private void menuAddColRight_Click(object sender, EventArgs e)
        {
            if (currentConfig == null || dataTable == null) return;

            int fieldIdx = GetSelectedFieldIndex();
            if (fieldIdx < 0)
            {
                MessageBox.Show("请先选中一个数据列", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var newField = ShowAddColumnDialog();
            if (newField == null) return;

            InsertColumn(newField, fieldIdx + 1);
        }

        private void menuDeleteCol_Click(object sender, EventArgs e)
        {
            if (currentConfig == null || dataTable == null) return;

            int fieldIdx = GetSelectedFieldIndex();
            if (fieldIdx < 0)
            {
                MessageBox.Show("请先选中一个数据列", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string fieldName = currentConfig.Fields[fieldIdx].Name;
            if (MessageBox.Show(string.Format("确定要删除列\"{0}\"吗？", fieldName), "确认删除", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;

            isLoading = true;
            try
            {
                int colIndex = fieldIdx + 1;

                currentConfig.Fields.RemoveAt(fieldIdx);

                // 删列前先清空行筛选表达式，避免表达式引用已删除的列
                dataTable.DefaultView.RowFilter = "";
                columnFilters.Remove(fieldName);

                foreach (var row in currentConfig.Rows)
                {
                    if (row.ContainsKey(fieldName))
                        row.Remove(fieldName);
                }

                var metasToRemove = currentConfig.CellMetas.Where(cm => cm.Col == colIndex).ToList();
                foreach (var cm in metasToRemove)
                    currentConfig.CellMetas.Remove(cm);

                foreach (var cm in currentConfig.CellMetas)
                {
                    if (cm.Col > colIndex)
                        cm.Col--;
                }

                dataTable.Columns.Remove(fieldName);

                dataGridView1.DataSource = null;
                dataGridView1.DataSource = dataTable;
                SetupDataGridView();
                ApplyColors();
                ApplyRowFilter();
                dataGridView1.Invalidate();

                MarkCurrentConfigModified();
            }
            finally
            {
                isLoading = false;
            }
        }

        private void menuSetIndex_Click(object sender, EventArgs e)
        {
            if (currentConfig == null || dataTable == null) return;

            int fieldIdx = GetSelectedFieldIndex();
            if (fieldIdx < 0) return;

            currentConfig.Fields[fieldIdx].IsIndex = true;

            string colName = currentConfig.Fields[fieldIdx].Name;
            if (dataTable.Columns.Contains(colName))
            {
                dataTable.Rows[0][colName] = "★" + colName;
            }

            MarkCurrentConfigModified();
        }

        private void menuCancelIndex_Click(object sender, EventArgs e)
        {
            if (currentConfig == null || dataTable == null) return;

            int fieldIdx = GetSelectedFieldIndex();
            if (fieldIdx < 0) return;

            currentConfig.Fields[fieldIdx].IsIndex = false;

            string colName = currentConfig.Fields[fieldIdx].Name;
            if (dataTable.Columns.Contains(colName))
            {
                dataTable.Rows[0][colName] = colName;
            }

            MarkCurrentConfigModified();
        }

        private void contextMenuStrip1_Opening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            int fieldIdx = GetSelectedFieldIndex();
            bool isDataColumn = fieldIdx >= 0;
            bool isIndexed = isDataColumn && currentConfig.Fields[fieldIdx].IsIndex;
            bool isIntColumn = isDataColumn && currentConfig.Fields[fieldIdx].Type.ToLower() == "int";

            menuSetIndex.Enabled = isDataColumn && !isIndexed;
            menuCancelIndex.Enabled = isDataColumn && isIndexed;
            menuMoveColLeft.Enabled = isDataColumn && fieldIdx > 0;
            menuMoveColRight.Enabled = isDataColumn && fieldIdx < currentConfig.Fields.Count - 1;
            menuViewDistribution.Enabled = isIntColumn;

            string fieldName = isDataColumn ? currentConfig.Fields[fieldIdx].Name : null;
            menuFilterColumn.Enabled = isDataColumn;
            menuClearFilterColumn.Enabled = isDataColumn && fieldName != null && columnFilters.ContainsKey(fieldName);
            menuClearAllFilters.Enabled = columnFilters.Count > 0;
        }

        private void menuMoveColLeft_Click(object sender, EventArgs e)
        {
            if (currentConfig == null || dataTable == null) return;
            int fieldIdx = GetSelectedFieldIndex();
            if (fieldIdx <= 0) return;
            MoveColumn(fieldIdx, fieldIdx - 1);
        }

        private void menuMoveColRight_Click(object sender, EventArgs e)
        {
            if (currentConfig == null || dataTable == null) return;
            int fieldIdx = GetSelectedFieldIndex();
            if (fieldIdx < 0 || fieldIdx >= currentConfig.Fields.Count - 1) return;
            MoveColumn(fieldIdx, fieldIdx + 1);
        }

        private void MoveColumn(int fromFieldIdx, int toFieldIdx)
        {
            isLoading = true;
            try
            {
                var temp = currentConfig.Fields[fromFieldIdx];
                currentConfig.Fields[fromFieldIdx] = currentConfig.Fields[toFieldIdx];
                currentConfig.Fields[toFieldIdx] = temp;

                int fromColIdx = fromFieldIdx + 1;
                int toColIdx = toFieldIdx + 1;

                dataTable.Columns[fromColIdx].SetOrdinal(toColIdx);

                foreach (var cm in currentConfig.CellMetas)
                {
                    if (cm.Col == fromColIdx)
                        cm.Col = toColIdx;
                    else if (cm.Col == toColIdx)
                        cm.Col = fromColIdx;
                }

                dataGridView1.DataSource = null;
                dataGridView1.DataSource = dataTable;
                SetupDataGridView();
                ApplyColors();
                ApplyRowFilter();
                dataGridView1.Invalidate();

                MarkCurrentConfigModified();
            }
            finally
            {
                isLoading = false;
            }
        }

        private void ApplyColors()
        {
            if (currentConfig == null || currentConfig.CellMetas == null || currentConfig.CellMetas.Count == 0) return;

            // 数据行号 -> 显示行号（筛选隐藏的行走不到，直接跳过）
            var displayRowByDataRow = new Dictionary<int, int>();
            if (dataTable != null)
            {
                foreach (DataGridViewRow row in dataGridView1.Rows)
                {
                    var drv = row.DataBoundItem as DataRowView;
                    if (drv == null) continue;
                    int dataRowIdx = dataTable.Rows.IndexOf(drv.Row);
                    if (dataRowIdx >= 0)
                        displayRowByDataRow[dataRowIdx] = row.Index;
                }
            }

            foreach (var cm in currentConfig.CellMetas)
            {
                int dataRowIdx = cm.Row + HeaderRowCount;
                int rowIdx;
                if (!displayRowByDataRow.TryGetValue(dataRowIdx, out rowIdx)) continue;
                int colIdx = cm.Col;

                if (rowIdx >= HeaderRowCount && rowIdx < dataGridView1.Rows.Count &&
                    colIdx >= 0 && colIdx < dataGridView1.Columns.Count)
                {
                    var cell = dataGridView1.Rows[rowIdx].Cells[colIdx];
                    if (cm.ForeColor.HasValue)
                        cell.Style.ForeColor = Color.FromArgb(cm.ForeColor.Value);
                    if (cm.BackColor.HasValue)
                        cell.Style.BackColor = Color.FromArgb(cm.BackColor.Value);
                }
            }
        }

        private void dataGridView1_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex == 2 && e.ColumnIndex >= 0)
            {
                SortDataByColumn(e.ColumnIndex);
            }

            // 点击前三行（表头区）→ 整列高亮；点击第一列（Id列）→ 整行高亮；已点亮再点一次取消
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
            {
                bool isHeaderRow = e.RowIndex < HeaderRowCount;
                bool isFirstCol = e.ColumnIndex == firstDataColIdx;

                if (isHeaderRow)
                {
                    selectedColumnIndex = (selectedColumnIndex == e.ColumnIndex) ? -1 : e.ColumnIndex;
                    dataGridView1.Invalidate();
                }
                else if (isFirstCol)
                {
                    selectedRowIndex = (selectedRowIndex == e.RowIndex) ? -1 : e.RowIndex;
                    dataGridView1.Invalidate();
                }
            }
        }

        private void dataGridView1_SelectionChanged(object sender, EventArgs e)
        {
            // 行/列高亮不再跟随当前选中格自动变化，统一由 CellClick 点击表头/首列时显式设置
            if (isLoading) return;
        }

        private void dataGridView1_Scroll(object sender, ScrollEventArgs e)
        {
            if (e.ScrollOrientation == ScrollOrientation.HorizontalScroll && firstDataColIdx >= 0)
            {
                int firstRow = Math.Max(0, dataGridView1.FirstDisplayedScrollingRowIndex);
                int lastRow = Math.Min(dataGridView1.Rows.Count - 1, firstRow + dataGridView1.DisplayedRowCount(true));
                for (int r = 0; r < HeaderRowCount && r < dataGridView1.Rows.Count; r++)
                    dataGridView1.InvalidateCell(firstDataColIdx, r);
                for (int r = firstRow; r <= lastRow; r++)
                    dataGridView1.InvalidateCell(firstDataColIdx, r);
            }
        }

        private void dataGridView1_CurrentCellDirtyStateChanged(object sender, EventArgs e)
        {
            if (dataGridView1.IsCurrentCellDirty)
            {
                dataGridView1.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        }

        private void dataGridView1_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            // 表头第一行右侧的筛选按钮：点击打开该列的筛选面板（Excel 式自动筛选）
            if (e.Button == MouseButtons.Left && e.RowIndex == 0 && e.ColumnIndex >= 0)
            {
                int fieldIdx = GetFieldIndexFromColumnIndex(e.ColumnIndex);
                if (fieldIdx >= 0)
                {
                    Rectangle cellRect = dataGridView1.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
                    Rectangle glyphRect = GetFilterGlyphBounds(cellRect);
                    var clickPoint = new Point(cellRect.X + e.X, cellRect.Y + e.Y);
                    if (glyphRect.Contains(clickPoint))
                    {
                        ShowColumnFilterDialog(e.ColumnIndex);
                        return;
                    }
                }
            }

            // 多选列右侧的“选”按钮：点击打开配置项勾选面板
            if (e.Button == MouseButtons.Left && e.RowIndex >= HeaderRowCount && e.ColumnIndex >= 0)
            {
                int fieldIdx = GetFieldIndexFromColumnIndex(e.ColumnIndex);
                string pickSource = GetPickSource(fieldIdx);
                if (pickSource != null)
                {
                    Rectangle cellRect = dataGridView1.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
                    Rectangle btnRect = GetCellPickerButtonBounds(cellRect);
                    var clickPoint = new Point(cellRect.X + e.X, cellRect.Y + e.Y);
                    if (btnRect.Contains(clickPoint))
                    {
                        dataGridView1.CurrentCell = dataGridView1[e.ColumnIndex, e.RowIndex];
                        OpenIdPicker(e.RowIndex, e.ColumnIndex, pickSource);
                        return;
                    }
                }
            }

            // 特效字段右侧的“选”按钮：点击打开特效截图选择面板
            if (e.Button == MouseButtons.Left && e.RowIndex >= HeaderRowCount && e.ColumnIndex >= 0)
            {
                int fieldIdx = GetFieldIndexFromColumnIndex(e.ColumnIndex);
                if (IsEffectField(fieldIdx))
                {
                    Rectangle cellRect = dataGridView1.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
                    Rectangle btnRect = GetCellPickerButtonBounds(cellRect);
                    var clickPoint = new Point(cellRect.X + e.X, cellRect.Y + e.Y);
                    if (btnRect.Contains(clickPoint))
                    {
                        dataGridView1.CurrentCell = dataGridView1[e.ColumnIndex, e.RowIndex];
                        OpenEffectPicker(e.RowIndex, e.ColumnIndex);
                        return;
                    }
                }
            }

            if (e.Button == MouseButtons.Right)
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
                {
                    dataGridView1.CurrentCell = dataGridView1[e.ColumnIndex, e.RowIndex];
                }
                if (e.RowIndex < HeaderRowCount)
                {
                    dataGridView1.ContextMenuStrip = contextMenuStrip1;
                }
                else
                {
                    dataGridView1.ContextMenuStrip = contextMenuStripCell;
                }
            }
        }

        private void menuDeleteRowCtx_Click(object sender, EventArgs e)
        {
            if (dataGridView1 == null || currentConfig == null) return;

            if (dataGridView1.SelectedCells.Count == 0)
            {
                MessageBox.Show("请先选中要删除的行中的单元格", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            HashSet<int> rowsToDelete = new HashSet<int>();
            foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
            {
                if (cell.RowIndex >= HeaderRowCount && !cell.OwningRow.IsNewRow)
                    rowsToDelete.Add(cell.RowIndex);
            }

            if (rowsToDelete.Count == 0) return;

            if (MessageBox.Show(string.Format("确定要删除选中的{0}行吗？", rowsToDelete.Count), "确认删除", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;

            var sortedRows = rowsToDelete.OrderByDescending(r => r).ToList();
            foreach (int rowIdx in sortedRows)
            {
                dataGridView1.Rows.RemoveAt(rowIdx);
            }

            SyncDataTableToConfig();
            MarkCurrentConfigModified();
        }

        private void dataGridView1_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= HeaderRowCount && e.ColumnIndex >= 0)
            {
                SyncDataTableToConfig();
                MarkCurrentConfigModified();
                // 同一行内存在联动校验（如 TargetType 的 missile 标记影响 HitEffect 提示），整行重绘
                dataGridView1.InvalidateRow(e.RowIndex);
            }
        }

        // 黄色/淡红色警告格子的悬停原因说明
        private void dataGridView1_CellToolTipTextNeeded(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            if (isLoading || e.RowIndex < HeaderRowCount || e.ColumnIndex < 0) return;
            if (currentConfig == null) return;

            int fieldIdx = GetFieldIndexFromColumnIndex(e.ColumnIndex);
            if (fieldIdx < 0 || fieldIdx >= currentConfig.Fields.Count) return;

            string fieldName = currentConfig.Fields[fieldIdx].Name;
            string text = GetRowCellText(e.RowIndex, fieldName);
            var reasons = new List<string>();
            if (IsMissileHitEffectMismatch(e.RowIndex, fieldName, text))
                reasons.Add(GetMissileHitEffectMismatchReason(e.RowIndex, text));
            if (IsEffectAreaMismatch(e.RowIndex, fieldName, text))
                reasons.Add(GetEffectAreaMismatchReason(e.RowIndex, fieldName, text));
            if (IsHitEffectMissing(e.RowIndex, fieldName, text))
                reasons.Add(GetHitEffectMissingReason(e.RowIndex));
            reasons.RemoveAll(r => string.IsNullOrEmpty(r));
            if (reasons.Count > 0)
                e.ToolTipText = string.Join("\n", reasons.ToArray());
        }

        private void dataGridView1_ColumnWidthChanged(object sender, DataGridViewColumnEventArgs e)
        {
            if (isLoading) return;
            SyncColumnWidthsToConfig();
            MarkCurrentConfigModified();
        }

        private void SortDataByColumn(int columnIndex)
        {
            if (dataTable == null || columnIndex < 0) return;
            if (!dataGridView1.Columns[columnIndex].Visible) return;

            string columnName = dataGridView1.Columns[columnIndex].Name;
            string fieldType = "";
            if (dataTable.Rows.Count > 2)
            {
                var typeRow = dataTable.Rows[2];
                fieldType = typeRow[columnIndex] != null ? typeRow[columnIndex].ToString().ToLower() : "";
            }

            if (sortedColumnIndex == columnIndex)
            {
                sortAscending = !sortAscending;
            }
            else
            {
                sortedColumnIndex = columnIndex;
                sortAscending = true;
            }

            List<object[]> headerRows = new List<object[]>();
            List<object[]> dataRows = new List<object[]>();

            foreach (DataRow row in dataTable.Rows)
            {
                string tag = row["_RowTag_"] as string;
                if (tag == "Data")
                    dataRows.Add(row.ItemArray);
                else
                    headerRows.Add(row.ItemArray);
            }

            dataRows.Sort((r1, r2) =>
            {
                string v1 = r1[columnIndex] == null ? "" : r1[columnIndex].ToString();
                string v2 = r2[columnIndex] == null ? "" : r2[columnIndex].ToString();
                
                int cmp;
                if (fieldType == "int")
                {
                    int i1, i2;
                    int.TryParse(v1, out i1);
                    int.TryParse(v2, out i2);
                    cmp = i1.CompareTo(i2);
                }
                else if (fieldType == "float")
                {
                    float f1, f2;
                    string s1 = v1.TrimEnd('f', 'F');
                    string s2 = v2.TrimEnd('f', 'F');
                    float.TryParse(s1, out f1);
                    float.TryParse(s2, out f2);
                    cmp = f1.CompareTo(f2);
                }
                else
                {
                    cmp = string.Compare(v1, v2, StringComparison.Ordinal);
                }
                return sortAscending ? cmp : -cmp;
            });

            dataTable.Rows.Clear();
            foreach (var rowData in headerRows)
                dataTable.Rows.Add(rowData);
            foreach (var rowData in dataRows)
                dataTable.Rows.Add(rowData);

            SetupDataGridView();
            ApplyColors();
            dataGridView1.Invalidate();
        }

        private void dataGridView1_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            if (e.RowIndex < HeaderRowCount)
            {
                bool isSelectedCol = e.ColumnIndex == selectedColumnIndex;
                int fieldIdx = GetFieldIndexFromColumnIndex(e.ColumnIndex);
                bool isIndexCol = fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count && currentConfig.Fields[fieldIdx].IsIndex;
                e.Paint(e.CellBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground & ~DataGridViewPaintParts.Background);

                Color headerBg;
                Color headerText = isSelectedCol ? Color.FromArgb(45, 42, 15) : Color.White;
                if (isIndexCol)
                    headerBg = isSelectedCol ? Color.FromArgb(230, 216, 110) : Color.FromArgb(130, 110, 50);
                else
                    headerBg = isSelectedCol ? Color.FromArgb(244, 233, 145) : Color.FromArgb(70, 90, 115);
                using (Brush bgBrush = new SolidBrush(headerBg))
                {
                    e.Graphics.FillRectangle(bgBrush, e.CellBounds);
                }

                if (e.RowIndex == 2)
                {
                    string cellValue = e.Value != null ? e.Value.ToString() : "";
                    string displayText = cellValue;
                    if (e.ColumnIndex == sortedColumnIndex)
                    {
                        displayText += sortAscending ? " ▲" : " ▼";
                    }
                    using (Brush brush = new SolidBrush(headerText))
                    {
                        SizeF textSize = e.Graphics.MeasureString(displayText, e.CellStyle.Font);
                        float x = e.CellBounds.Left + (e.CellBounds.Width - textSize.Width) / 2;
                        float y = e.CellBounds.Top + (e.CellBounds.Height - textSize.Height) / 2;
                        e.Graphics.DrawString(displayText, e.CellStyle.Font, brush, x, y);
                    }
                }
                else
                {
                    string cellValue = e.Value != null ? e.Value.ToString() : "";
                    Rectangle textRect = e.CellBounds;
                    // 第一行右侧留有筛选按钮的位置，文字不压住图标
                    if (e.RowIndex == 0 && GetFieldIndexFromColumnIndex(e.ColumnIndex) >= 0)
                        textRect.Width -= FilterButtonWidth;
                    using (Brush brush = new SolidBrush(headerText))
                    {
                        StringFormat sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center };
                        e.Graphics.DrawString(cellValue, e.CellStyle.Font, brush, textRect, sf);
                    }
                }

                // 字段名行右侧画筛选按钮（漏斗），该列已筛选时高亮
                if (e.RowIndex == 0 && fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count)
                {
                    bool filterActive = columnFilters.ContainsKey(currentConfig.Fields[fieldIdx].Name);
                    DrawFilterGlyph(e.Graphics, e.CellBounds, filterActive, isSelectedCol);
                }

                using (Pen borderPen = new Pen(Color.FromArgb(60, 60, 65)))
                {
                    e.Graphics.DrawRectangle(borderPen, new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1));
                }
                e.Handled = true;
                return;
            }

            if (e.RowIndex >= HeaderRowCount)
            {
                string cellValue = e.Value != null ? e.Value.ToString() : "";
                int fieldIdx = GetFieldIndexFromColumnIndex(e.ColumnIndex);
                string fieldType = fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count ? currentConfig.Fields[fieldIdx].Type.ToLower() : "";

                // 多选列：左侧显示名字（存储 Id）+ 右侧勾选按钮
                string pickSource = GetPickSource(fieldIdx);
                if (pickSource != null)
                {
                    PaintPickFieldCell(e, pickSource);
                    e.Handled = true;
                    return;
                }
                // 特效字段：左侧文本 + 右侧选图按钮
                if (IsEffectField(fieldIdx))
                {
                    PaintEffectFieldCell(e);
                    e.Handled = true;
                    return;
                }
                // 剧本字段：左半品质色 + 右半势力色（空值或格式不对时按普通格子显示）
                int qualityValue;
                string sideShortName;
                if (IsQualitySideField(fieldIdx) && TrySplitQualitySide(cellValue, out qualityValue, out sideShortName))
                {
                    PaintQualitySideCell(e, qualityValue, sideShortName);
                    e.Handled = true;
                    return;
                }
                Color? colorValue = TryParseColorString(cellValue);
                bool isBoolTrue = cellValue == "true" || cellValue == "True";
                bool isBoolFalse = cellValue == "false" || cellValue == "False";
                bool isNumberType = fieldType == "int" || fieldType == "float";
                string enumLabel = null;
                Color? enumColor = null;
                // 枚举配色同时支持数值列与字符串列（如 SkillConfig.Type、组件表 Category）
                if (fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count)
                {
                    TryGetEnumInfo(currentConfig.Fields[fieldIdx].FieldRule, cellValue, out enumLabel, out enumColor);
                }
                bool isRowHighlighted = (e.RowIndex == selectedRowIndex);
                bool isColHighlighted = (e.ColumnIndex == selectedColumnIndex);
                bool isHighlighted = isRowHighlighted || isColHighlighted;
                bool isFirstColHighlight = (e.ColumnIndex == firstDataColIdx && e.RowIndex == selectedRowIndex);

                if (colorValue.HasValue || isBoolTrue || isBoolFalse || isNumberType || enumColor.HasValue || isHighlighted)
                {
                    Color bgColor = e.CellStyle.BackColor;
                    Color fgColor = e.CellStyle.ForeColor;

                    if (isHighlighted)
                    {
                        // 整行/整列高亮：统一亮黄色背景 + 深色文本
                        bgColor = Color.FromArgb(245, 235, 150);
                        fgColor = Color.FromArgb(40, 40, 30);
                    }
                    else
                    {
                        if (isFirstColHighlight)
                        {
                            bgColor = Color.FromArgb(80, 130, 200);
                        }

                        if (isNumberType || enumColor.HasValue)
                        {
                            if (isNumberType)
                                fgColor = Color.FromArgb(100, 220, 130);
                            Color? ruleColor = enumColor;
                            if (!ruleColor.HasValue && fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count)
                                ruleColor = GetRuleColor(currentConfig.Fields[fieldIdx].FieldRule, cellValue);
                            if (ruleColor.HasValue)
                            {
                                bgColor = ruleColor.Value;
                                fgColor = e.CellStyle.ForeColor;
                            }
                        }
                    }
                    using (Brush bgBrush = new SolidBrush(bgColor))
                    {
                        e.Graphics.FillRectangle(bgBrush, e.CellBounds);
                    }
                    if (!isHighlighted && (e.State & DataGridViewElementStates.Selected) == DataGridViewElementStates.Selected)
                    {
                        using (Brush selBrush = new SolidBrush(e.CellStyle.SelectionBackColor))
                        {
                            e.Graphics.FillRectangle(selBrush, e.CellBounds);
                        }
                    }

                    int barWidth = 4;
                    int barPadding = 2;
                    int iconSize = 12;
                    int leftOffset = barPadding;

                    if (colorValue.HasValue && !isHighlighted)
                    {
                        Rectangle barRect = new Rectangle(
                            e.CellBounds.Left + barPadding,
                            e.CellBounds.Top + barPadding,
                            barWidth,
                            e.CellBounds.Height - barPadding * 2
                        );
                        using (Brush brush = new SolidBrush(colorValue.Value))
                        {
                            e.Graphics.FillRectangle(brush, barRect);
                        }
                        leftOffset = barWidth + barPadding * 2;
                    }

                    if ((isBoolTrue || isBoolFalse) && !isHighlighted)
                    {
                        int iconX = e.CellBounds.Left + barPadding + 2;
                        int iconY = e.CellBounds.Top + (e.CellBounds.Height - iconSize) / 2;

                        if (isBoolTrue)
                        {
                            using (Pen greenPen = new Pen(Color.FromArgb(100, 220, 100), 2))
                            {
                                e.Graphics.DrawLine(greenPen, iconX, iconY + 6, iconX + 4, iconY + 10);
                                e.Graphics.DrawLine(greenPen, iconX + 4, iconY + 10, iconX + 10, iconY + 2);
                            }
                        }
                        else
                        {
                            using (Pen redPen = new Pen(Color.FromArgb(220, 80, 80), 2))
                            {
                                e.Graphics.DrawLine(redPen, iconX, iconY, iconX + iconSize, iconY + iconSize);
                                e.Graphics.DrawLine(redPen, iconX + iconSize, iconY, iconX, iconY + iconSize);
                            }
                        }
                        leftOffset = iconSize + barPadding * 2 + 4;
                    }

                    if (enumLabel != null)
                    {
                        // 枚举列：左侧显示语义标签，右侧显示实际数值
                        using (Brush labelBrush = new SolidBrush(fgColor))
                        {
                            Rectangle labelRect = new Rectangle(
                                e.CellBounds.Left + leftOffset,
                                e.CellBounds.Top,
                                e.CellBounds.Width - leftOffset,
                                e.CellBounds.Height
                            );
                            StringFormat labelFormat = new StringFormat
                            {
                                LineAlignment = StringAlignment.Center,
                                Alignment = StringAlignment.Near
                            };
                            e.Graphics.DrawString(enumLabel, e.CellStyle.Font, labelBrush, labelRect, labelFormat);
                        }
                        using (Brush valBrush = new SolidBrush(Color.FromArgb(130, 140, 150)))
                        {
                            Rectangle valRect = new Rectangle(
                                e.CellBounds.Right - 26,
                                e.CellBounds.Top,
                                22,
                                e.CellBounds.Height
                            );
                            StringFormat valFormat = new StringFormat
                            {
                                LineAlignment = StringAlignment.Center,
                                Alignment = StringAlignment.Far
                            };
                            e.Graphics.DrawString(cellValue, e.CellStyle.Font, valBrush, valRect, valFormat);
                        }
                    }
                    else
                    {
                        using (Brush textBrush = new SolidBrush(fgColor))
                        {
                            Rectangle textRect = new Rectangle(
                                e.CellBounds.Left + leftOffset,
                                e.CellBounds.Top,
                                e.CellBounds.Width - leftOffset,
                                e.CellBounds.Height
                            );
                            StringFormat sf = new StringFormat
                            {
                                LineAlignment = StringAlignment.Center,
                                Alignment = StringAlignment.Near
                            };
                            e.Graphics.DrawString(cellValue, e.CellStyle.Font, textBrush, textRect, sf);
                        }
                    }

                    using (Pen borderPen = new Pen(dataGridView1.GridColor))
                    {
                        e.Graphics.DrawRectangle(borderPen, new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1));
                    }
                    e.Handled = true;
                }
            }
        }

        /// <summary>
        /// 从 FieldRule 解析枚举条目并返回该值对应的标签与颜色。
        /// 规则格式："key:标签:#颜色"（颜色可省）、"key:标签"、"key:#颜色"，多个条目用逗号分隔；
        /// 区间配色（min-max:#颜色）不属于枚举，跳过（仍由 GetRuleColor 处理）。
        /// 未显式写颜色时按枚举值取 EnumPalette 调色板（0灰/1绿/2黄…）。未命中返回 false。
        /// </summary>
        private bool TryGetEnumInfo(string fieldRule, string cellValue, out string label, out Color? color)
        {
            label = null;
            color = null;
            if (string.IsNullOrEmpty(fieldRule) || string.IsNullOrEmpty(cellValue)) return false;

            string trimmedValue = cellValue.Trim();
            string[] rules = fieldRule.Split(',');
            foreach (string rule in rules)
            {
                string trimmed = rule.Trim();
                if (trimmed.Length == 0) continue;

                int lastColon = trimmed.LastIndexOf(':');
                if (lastColon < 0) continue;

                string keyPart = trimmed.Substring(0, lastColon).Trim();
                string rightPart = trimmed.Substring(lastColon + 1).Trim();
                if (rightPart.Length == 0) continue;

                string lab = null;
                Color? c = null;

                if (rightPart[0] == '#')
                {
                    // key:标签:#颜色 或 key:#颜色（纯配色）
                    c = TryParseColorString(rightPart);
                    if (!c.HasValue) continue;

                    int innerColon = keyPart.LastIndexOf(':');
                    if (innerColon >= 0)
                    {
                        lab = keyPart.Substring(innerColon + 1).Trim();
                        keyPart = keyPart.Substring(0, innerColon).Trim();
                    }
                    // 区间配色（如 0-10:#xxx）按范围匹配，不属于枚举，交给 GetRuleColor
                    if (keyPart.IndexOf('-') >= 0) continue;
                }
                else
                {
                    // key:标签
                    lab = rightPart;
                }

                if (keyPart != trimmedValue) continue;

                label = lab;
                if (c.HasValue)
                {
                    color = c;
                }
                else
                {
                    int idx;
                    if (int.TryParse(trimmedValue, out idx) && idx >= 0)
                        color = EnumPalette[idx % EnumPalette.Length];
                }
                return true;
            }
            return false;
        }

        private Color? GetRuleColor(string fieldRule, string cellValue)
        {
            if (string.IsNullOrEmpty(fieldRule) || string.IsNullOrEmpty(cellValue)) return null;

            double numValue;
            if (!double.TryParse(cellValue, out numValue)) return null;

            string[] rules = fieldRule.Split(',');
            foreach (string rule in rules)
            {
                string trimmed = rule.Trim();
                int colonIdx = trimmed.LastIndexOf(':');
                if (colonIdx < 0) continue;

                string rangePart = trimmed.Substring(0, colonIdx).Trim();
                string colorPart = trimmed.Substring(colonIdx + 1).Trim();

                Color? color = TryParseColorString(colorPart);
                if (!color.HasValue) continue;

                int dashIdx = rangePart.IndexOf('-');
                if (dashIdx >= 0)
                {
                    double rangeMin, rangeMax;
                    if (double.TryParse(rangePart.Substring(0, dashIdx).Trim(), out rangeMin) &&
                        double.TryParse(rangePart.Substring(dashIdx + 1).Trim(), out rangeMax))
                    {
                        if (numValue >= rangeMin && numValue <= rangeMax)
                            return color;
                    }
                }
                else
                {
                    double exactVal;
                    if (double.TryParse(rangePart, out exactVal))
                    {
                        if (numValue == exactVal)
                            return color;
                    }
                }
            }

            return null;
        }

        private Color? TryParseColorString(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            if (value.Length != 7 && value.Length != 9 && value.Length != 4 && value.Length != 5) return null;
            if (value[0] != '#') return null;

            try
            {
                string hex = value.Substring(1);
                if (hex.Length == 3)
                {
                    int r = Convert.ToInt32(hex[0].ToString() + hex[0], 16);
                    int g = Convert.ToInt32(hex[1].ToString() + hex[1], 16);
                    int b = Convert.ToInt32(hex[2].ToString() + hex[2], 16);
                    return Color.FromArgb(r, g, b);
                }
                else if (hex.Length == 4)
                {
                    int r = Convert.ToInt32(hex[0].ToString() + hex[0], 16);
                    int g = Convert.ToInt32(hex[1].ToString() + hex[1], 16);
                    int b = Convert.ToInt32(hex[2].ToString() + hex[2], 16);
                    int a = Convert.ToInt32(hex[3].ToString() + hex[3], 16);
                    return Color.FromArgb(a, r, g, b);
                }
                else if (hex.Length == 6)
                {
                    int rgb = Convert.ToInt32(hex, 16);
                    return Color.FromArgb((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
                }
                else if (hex.Length == 8)
                {
                    int argb = Convert.ToInt32(hex, 16);
                    return Color.FromArgb((argb >> 24) & 0xFF, (argb >> 16) & 0xFF, (argb >> 8) & 0xFF, argb & 0xFF);
                }
            }
            catch
            {
                return null;
            }
            return null;
        }

        private void menuViewDistribution_Click(object sender, EventArgs e)
        {
            if (currentConfig == null || dataTable == null) return;

            int fieldIdx = GetSelectedFieldIndex();
            if (fieldIdx < 0) return;

            var field = currentConfig.Fields[fieldIdx];
            if (field.Type.ToLower() != "int") return;

            List<int> values = new List<int>();
            string colName = field.Name;
            foreach (DataRow row in dataTable.Rows)
            {
                if (row["_RowTag_"] as string != "Data") continue;
                string val = row[colName] == DBNull.Value ? "" : row[colName].ToString();
                int intVal;
                if (int.TryParse(val, out intVal))
                    values.Add(intVal);
            }

            if (values.Count == 0)
            {
                MessageBox.Show("该列没有有效的int数据", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var distForm = new DistributionForm(field.ChineseName ?? field.Name, field.Name, values))
            {
                distForm.ShowDialog(this);
            }
        }

        private void dataGridView1_KeyDown(object sender, KeyEventArgs e)
        {
            if (currentConfig == null || dataTable == null) return;

            if (e.KeyCode == Keys.Delete)
            {
                if (dataGridView1.SelectedCells.Count == 0) return;

                bool anyChanged = false;
                foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
                {
                    if (cell.RowIndex >= HeaderRowCount && cell.ColumnIndex >= 0)
                    {
                        int fieldIdx = GetFieldIndexFromColumnIndex(cell.ColumnIndex);
                        if (fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count)
                        {
                            string fieldType = currentConfig.Fields[fieldIdx].Type;
                            string defaultValue = GetDefaultValueForType(fieldType);
                            cell.Value = defaultValue;
                            anyChanged = true;
                        }
                    }
                }

                if (anyChanged)
                {
                    SyncDataTableToConfig();
                    MarkCurrentConfigModified();
                }
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.C)
            {
                if (dataGridView1.SelectedCells.Count == 1)
                {
                    var cell = dataGridView1.SelectedCells[0];
                    if (cell.RowIndex >= HeaderRowCount && cell.ColumnIndex >= 0)
                    {
                        copiedCellValue = cell.Value != null ? cell.Value.ToString() : "";
                    }
                }
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.V)
            {
                if (copiedCellValue != null && dataGridView1.SelectedCells.Count > 1)
                {
                    bool anyChanged = false;
                    foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
                    {
                        if (cell.RowIndex >= HeaderRowCount && cell.ColumnIndex >= 0)
                        {
                            int fieldIdx = GetFieldIndexFromColumnIndex(cell.ColumnIndex);
                            if (fieldIdx >= 0 && fieldIdx < currentConfig.Fields.Count)
                            {
                                string fieldType = currentConfig.Fields[fieldIdx].Type;
                                if (!ValidateInput(copiedCellValue, fieldType))
                                {
                                    MessageBox.Show(string.Format("值\"{0}\"不符合字段\"{1}\"的类型({2})", copiedCellValue, currentConfig.Fields[fieldIdx].Name, fieldType), "类型错误", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                    return;
                                }
                            }
                        }
                    }

                    foreach (DataGridViewCell cell in dataGridView1.SelectedCells)
                    {
                        if (cell.RowIndex >= HeaderRowCount && cell.ColumnIndex >= 0)
                        {
                            cell.Value = copiedCellValue;
                            anyChanged = true;
                        }
                    }

                    if (anyChanged)
                    {
                        SyncDataTableToConfig();
                        MarkCurrentConfigModified();
                    }
                }
                e.Handled = true;
            }
        }

        // ---------- 列筛选（Excel 式自动筛选） ----------

        private void SetupFilterMenuItems()
        {
            menuFilterColumn = new ToolStripMenuItem("筛选此列…");
            menuFilterColumn.Click += (s, e) => OpenFilterForCurrentColumn();

            menuClearFilterColumn = new ToolStripMenuItem("清除此列筛选");
            menuClearFilterColumn.Click += (s, e) => ClearCurrentColumnFilter();

            menuClearAllFilters = new ToolStripMenuItem("清除全部筛选");
            menuClearAllFilters.Click += (s, e) =>
            {
                if (columnFilters.Count == 0) return;
                columnFilters.Clear();
                ApplyRowFilter(true);
            };

            contextMenuStrip1.Items.Add(new ToolStripSeparator());
            contextMenuStrip1.Items.Add(menuFilterColumn);
            contextMenuStrip1.Items.Add(menuClearFilterColumn);
            contextMenuStrip1.Items.Add(menuClearAllFilters);
        }

        private void OpenFilterForCurrentColumn()
        {
            if (dataGridView1.CurrentCell == null) return;
            ShowColumnFilterDialog(dataGridView1.CurrentCell.ColumnIndex);
        }

        private void ClearCurrentColumnFilter()
        {
            if (dataGridView1.CurrentCell == null) return;
            string name = dataGridView1.Columns[dataGridView1.CurrentCell.ColumnIndex].Name;
            if (columnFilters.Remove(name))
                ApplyRowFilter(true);
        }

        // 表头第一行右侧筛选按钮的命中区域（绘制与点击共用）
        private static Rectangle GetFilterGlyphBounds(Rectangle cellBounds)
        {
            int height = Math.Max(10, cellBounds.Height - 8);
            return new Rectangle(cellBounds.Right - FilterButtonWidth - 2, cellBounds.Y + 4, FilterButtonWidth, height);
        }

        private void DrawFilterGlyph(Graphics g, Rectangle cellBounds, bool active, bool selectedColumn)
        {
            Rectangle rect = GetFilterGlyphBounds(cellBounds);
            Color color = active
                ? Color.FromArgb(255, 205, 90)
                : (selectedColumn ? Color.FromArgb(70, 58, 20) : Color.FromArgb(200, 215, 235));

            int w = 9;
            int h = 6;
            Point[] points =
            {
                new Point(rect.X + (rect.Width - w) / 2, rect.Y + (rect.Height - h) / 2),
                new Point(rect.X + (rect.Width + w) / 2, rect.Y + (rect.Height - h) / 2),
                new Point(rect.X + rect.Width / 2, rect.Y + (rect.Height + h) / 2)
            };
            using (Brush brush = new SolidBrush(color))
                g.FillPolygon(brush, points);
        }

        // 打开某列的筛选面板；确定后仅显示勾选值对应的数据行
        private void ShowColumnFilterDialog(int columnIndex)
        {
            if (currentConfig == null || dataTable == null) return;
            if (columnIndex < 0 || columnIndex >= dataGridView1.Columns.Count) return;

            string fieldName = dataGridView1.Columns[columnIndex].Name;
            if (fieldName == "_RowTag_") return;

            dataGridView1.EndEdit();
            SyncDataTableToConfig();

            List<string> values = GetDistinctColumnValues(fieldName);
            HashSet<string> current = columnFilters.ContainsKey(fieldName) ? columnFilters[fieldName] : null;

            string chinese = dataTable.Rows.Count > 1 && dataTable.Rows[1][fieldName] != null
                ? dataTable.Rows[1][fieldName].ToString() : "";
            string title = string.IsNullOrEmpty(chinese) ? fieldName : string.Format("{0}（{1}）", fieldName, chinese);

            using (var dlg = new FilterForm(title, values, current))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                if (dlg.Cleared || dlg.SelectedValues == null || dlg.SelectedValues.Count >= values.Count)
                    columnFilters.Remove(fieldName);
                else
                    columnFilters[fieldName] = dlg.SelectedValues;

                ApplyRowFilter(true);
            }
        }

        // 该列现有全部数据值（仅统计数据行），数字优先排序，空值放最后
        private List<string> GetDistinctColumnValues(string fieldName)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (dataTable != null && dataTable.Columns.Contains(fieldName))
            {
                foreach (DataRow row in dataTable.Rows)
                {
                    if ((row["_RowTag_"] as string) != "Data") continue;
                    string value = row[fieldName] == DBNull.Value ? "" : row[fieldName].ToString();
                    set.Add(value);
                }
            }
            var values = new List<string>(set);
            values.Sort(CompareFilterValues);
            return values;
        }

        private static int CompareFilterValues(string a, string b)
        {
            bool emptyA = string.IsNullOrEmpty(a);
            bool emptyB = string.IsNullOrEmpty(b);
            if (emptyA || emptyB)
                return (emptyA && emptyB) ? 0 : (emptyA ? 1 : -1);

            int intA, intB;
            if (int.TryParse(a, out intA) && int.TryParse(b, out intB))
                return intA.CompareTo(intB);
            return string.CompareOrdinal(a, b);
        }

        // 应用筛选并刷新标题栏统计；resetRowHighlight 用于筛选条件变化时丢弃已失效的行高亮
        private void ApplyRowFilter(bool resetRowHighlight = false)
        {
            if (dataTable == null) return;

            try
            {
                dataTable.DefaultView.RowFilter = BuildRowFilterExpression();
            }
            catch (Exception ex)
            {
                dataTable.DefaultView.RowFilter = "";
                columnFilters.Clear();
                MessageBox.Show("筛选条件无效，已清除筛选：" + ex.Message, "筛选", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            if (resetRowHighlight)
                selectedRowIndex = -1;
            UpdateFilterCaption();
            // 筛选变化后数据行对象会重建，重新上色，避免隐藏行重新显示时颜色丢失
            ApplyColors();
            if (dataGridView1 != null)
                dataGridView1.Invalidate();
        }

        // 表头 3 行始终保留，数据行按各列勾选值做 AND/OR 组合
        private string BuildRowFilterExpression()
        {
            if (dataTable == null || columnFilters.Count == 0) return "";

            var andParts = new List<string>();
            foreach (KeyValuePair<string, HashSet<string>> kv in columnFilters)
            {
                if (!dataTable.Columns.Contains(kv.Key)) continue;

                string column = "[" + kv.Key.Replace("]", "]]") + "]";
                var orParts = new List<string>();
                foreach (string value in kv.Value)
                    orParts.Add(column + " = '" + EscapeFilterValue(value) + "'");

                if (orParts.Count == 0)
                {
                    andParts.Add("1 = 0");
                    continue;
                }
                andParts.Add("(" + string.Join(" OR ", orParts.ToArray()) + ")");
            }

            if (andParts.Count == 0) return "";
            return "_RowTag_ <> 'Data' OR (" + string.Join(" AND ", andParts.ToArray()) + ")";
        }

        private static string EscapeFilterValue(string value)
        {
            return value == null ? "" : value.Replace("'", "''");
        }

        private void UpdateFilterCaption()
        {
            string baseText = currentConfigName != null ? "ConfigCoder - " + currentConfigName : "ConfigCoder";
            if (dataTable == null || columnFilters.Count == 0)
            {
                Text = baseText;
                return;
            }

            int shown = Math.Max(0, dataTable.DefaultView.Count - HeaderRowCount);
            int total = 0;
            foreach (DataRow row in dataTable.Rows)
                if ((row["_RowTag_"] as string) == "Data") total++;

            Text = string.Format("{0}  [筛选 {1} 列 · 显示 {2}/{3} 行]",
                baseText, columnFilters.Count, shown, total);
        }

        // 显示行号 -> 数据行号（筛选后两者不一致；无效返回 -1）
        private int GetDataRowIndexFromDisplayRow(int displayRowIdx)
        {
            if (dataTable == null) return -1;
            if (displayRowIdx < 0 || displayRowIdx >= dataGridView1.Rows.Count) return -1;
            var view = dataGridView1.Rows[displayRowIdx].DataBoundItem as DataRowView;
            return view == null ? -1 : dataTable.Rows.IndexOf(view.Row);
        }

        // 数据行号 -> 显示行号（被筛选隐藏的行返回 -1）
        private int GetDisplayRowIndexFromDataRow(int dataRowIdx)
        {
            if (dataTable == null) return -1;
            if (dataRowIdx < 0 || dataRowIdx >= dataTable.Rows.Count) return -1;
            DataRow target = dataTable.Rows[dataRowIdx];
            foreach (DataGridViewRow row in dataGridView1.Rows)
            {
                var view = row.DataBoundItem as DataRowView;
                if (view != null && view.Row == target) return row.Index;
            }
            return -1;
        }
    }
}
