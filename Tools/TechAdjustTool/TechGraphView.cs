using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace TechAdjustTool
{
    /// <summary>
    /// 科技树画布：按 PosX/PosY 绘制节点与前置连线（箭头指向被解锁节点）。
    /// 拖动空白平移、滚轮缩放；拖动节点到另一个节点上松开可交换两者配置（Id/坐标/前置关系不变）；连线模式下点起点再点终点建立前后关系。
    /// </summary>
    public sealed class TechGraphView : Control
    {
        private const float NodeWidth = 160f;
        private const float NodeHeight = 100f;

        // 职业短名 → 职业技能图标文件（Textures/SkillPic，取自职业技能 Icon）
        private static readonly Dictionary<string, string> JobIconFiles = new Dictionary<string, string>
        {
            { "王", "shuai" }, { "马", "ma" }, { "车", "che" }, { "弓", "gong" }, { "弩", "nu" }, { "炮", "pao" },
            { "士", "shi" }, { "盾", "dun" }, { "扇", "shan" }, { "相", "xiang" }, { "棋", "mou" }, { "鼓", "gu" },
            { "琴", "song" }, { "医", "heal" }, { "锤", "dao" }, { "枪", "qiang" }, { "戟", "ji" }, { "工", "gong3" }
        };

        // 属性键 → 中文名（与游戏 HeroAttrConfig.Cname 一致）
        private static readonly Dictionary<string, string> AttrNames = new Dictionary<string, string>
        {
            { "atk", "攻击" }, { "ap", "法强" }, { "hp", "生命" }, { "armor", "护甲" }, { "magicres", "魔抗" },
            { "atkspeed", "攻速" }, { "crit", "暴击" }, { "hpRegen", "回血" }, { "mpRegen", "回蓝" },
            { "movespeed", "移速" }, { "dodge", "闪避" }
        };

        // 已加载的职业图标缓存（按文件名；null 表示缺失，避免重复读盘）
        private readonly Dictionary<string, Image> jobIconCache = new Dictionary<string, Image>();
        private const float ArrowLength = 26f;
        private const float ArrowHalf = 7f;

        private static readonly StringFormat CenterFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };

        private readonly Font nameFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
        private readonly Font smallFont = new Font("Microsoft YaHei UI", 9f);

        private TechStore store;
        private float zoom = 0.7f;
        private float camX;
        private float camY;
        private bool needFit = true;
        private bool viewInitialized;

        private TechNode selected;
        private TechNode linkSource;
        private bool linkMode;

        private bool panning;
        private Point lastMouse;

        // 节点拖拽交换：按住节点拖到另一个节点上松开，交换两者配置（Id/坐标/前置关系保留）
        private const int DragThreshold = 4;
        private TechNode dragSource;
        private bool draggingNode;
        private Point dragStart;
        private TechNode swapTarget;

        public event Action<TechNode> NodeSelected;
        public event Action<TechNode> NodeDataChanged;
        public event Action<string> StatusMessage;

        public TechGraphView()
        {
            DoubleBuffered = true;
            BackColor = Theme.Bg;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public bool LinkMode
        {
            get { return linkMode; }
            set
            {
                linkMode = value;
                if (!linkMode)
                    linkSource = null;
                Invalidate();
            }
        }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public TechNode SelectedNode
        {
            get { return selected; }
        }

        public void SetStore(TechStore newStore)
        {
            store = newStore;
            selected = null;
            linkSource = null;
            needFit = true;
            viewInitialized = false;
            Invalidate();
        }

        public void SelectNode(TechNode node)
        {
            selected = node;
            Invalidate();
        }

        public void FitToView()
        {
            Fit();
            viewInitialized = true;
            Invalidate();
        }

        private void Fit()
        {
            if (store == null || store.Nodes.Count == 0)
            {
                zoom = 1f;
                camX = 0f;
                camY = 0f;
                needFit = false;
                return;
            }

            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;
            foreach (TechNode node in store.Nodes)
            {
                minX = Math.Min(minX, node.PosX - NodeWidth * 0.5f);
                maxX = Math.Max(maxX, node.PosX + NodeWidth * 0.5f);
                minY = Math.Min(minY, node.PosY - NodeHeight * 0.5f);
                maxY = Math.Max(maxY, node.PosY + NodeHeight * 0.5f);
            }

            float w = Math.Max(200f, maxX - minX);
            float h = Math.Max(200f, maxY - minY);
            const float pad = 56f;
            float zx = (Width - pad * 2f) / w;
            float zy = (Height - pad * 2f) / h;
            zoom = Math.Max(0.2f, Math.Min(2f, Math.Min(zx, zy)));
            if (zoom <= 0.01f)
                zoom = 0.7f;

            camX = minX - pad / zoom;
            camY = minY - pad / zoom;
            needFit = false;
        }

        private PointF W2S(float wx, float wy)
        {
            return new PointF((wx - camX) * zoom, Height - (wy - camY) * zoom);
        }

        private PointF S2W(Point p)
        {
            return new PointF(camX + p.X / zoom, camY + (Height - p.Y) / zoom);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // 窗体布局完成前的尺寸变化会重新按最新尺寸适配，避免首次 Fit 使用过期尺寸。
            if (!viewInitialized && Width > 10 && Height > 10)
            {
                needFit = true;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (store == null)
            {
                DrawHint(g, "未加载科技表");
                return;
            }
            if (needFit && Width > 10 && Height > 10)
                Fit();

            DrawGrid(g);
            DrawEdges(g);
            DrawNodes(g);
            DrawLinkHint(g);

            if (store.Nodes.Count == 0)
                DrawHint(g, "科技表没有节点数据");
        }

        private void DrawGrid(Graphics g)
        {
            const float step = 100f;
            float screenStep = step * zoom;
            if (screenStep < 8f)
                return;

            using (var pen = new Pen(Theme.GridLine))
            {
                float worldLeft = camX;
                float startX = (float)Math.Ceiling(worldLeft / step) * step;
                for (float wx = startX; ; wx += step)
                {
                    float sx = (wx - camX) * zoom;
                    if (sx > Width)
                        break;
                    g.DrawLine(pen, sx, 0f, sx, Height);
                }

                float worldBottom = camY;
                float startY = (float)Math.Ceiling(worldBottom / step) * step;
                for (float wy = startY; ; wy += step)
                {
                    float sy = Height - (wy - camY) * zoom;
                    if (sy < 0f)
                        break;
                    g.DrawLine(pen, 0f, sy, Width, sy);
                }
            }
        }

        private void DrawEdges(Graphics g)
        {
            foreach (TechNode node in store.Nodes)
            {
                foreach (int preId in node.GetPrerequisiteIds())
                {
                    TechNode pre = store.Get(preId);
                    if (pre == null)
                        continue;

                    PointF from = W2S(pre.PosX, pre.PosY);
                    PointF to = W2S(node.PosX, node.PosY);
                    float dx = to.X - from.X;
                    float dy = to.Y - from.Y;
                    float len = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (len < 0.01f)
                        continue;

                    float ux = dx / len;
                    float uy = dy / len;
                    float halfW = NodeWidth * 0.5f * zoom;
                    float halfH = NodeHeight * 0.5f * zoom;

                    float fromEdge = EdgeDistance(ux, uy, halfW, halfH, pre.Shape == 2);
                    float toEdge = EdgeDistance(ux, uy, halfW, halfH, node.Shape == 2);
                    PointF start = new PointF(from.X + ux * fromEdge, from.Y + uy * fromEdge);
                    PointF tip = new PointF(to.X - ux * (toEdge + 2f), to.Y - uy * (toEdge + 2f));
                    PointF lineEnd = new PointF(tip.X - ux * ArrowLength * zoom, tip.Y - uy * ArrowLength * zoom);

                    Color color = node.Shape == 2 ? Theme.Equipment : Theme.CategoryColor(node.Category);
                    using (var pen = new Pen(Color.FromArgb(190, color), Math.Max(1.2f, 2f * zoom)))
                        g.DrawLine(pen, start, lineEnd);

                    float half = ArrowHalf * Math.Max(0.7f, zoom);
                    PointF left = new PointF(tip.X - ux * ArrowLength * zoom - uy * half,
                                             tip.Y - uy * ArrowLength * zoom + ux * half);
                    PointF right = new PointF(tip.X - ux * ArrowLength * zoom + uy * half,
                                              tip.Y - uy * ArrowLength * zoom - ux * half);
                    using (var brush = new SolidBrush(color))
                        g.FillPolygon(brush, new[] { tip, left, right });
                }
            }
        }

        private static float EdgeDistance(float ux, float uy, float halfW, float halfH, bool square)
        {
            if (square)
            {
                float tx = Math.Abs(ux) > 0.0001f ? halfW / Math.Abs(ux) : float.MaxValue;
                float ty = Math.Abs(uy) > 0.0001f ? halfH / Math.Abs(uy) : float.MaxValue;
                return Math.Min(tx, ty);
            }
            float a = ux / Math.Max(1f, halfW);
            float b = uy / Math.Max(1f, halfH);
            float d = a * a + b * b;
            return d < 0.000001f ? 0f : 1f / (float)Math.Sqrt(d);
        }

        private void DrawNodes(Graphics g)
        {
            foreach (TechNode node in store.Nodes)
            {
                PointF c = W2S(node.PosX, node.PosY);
                float hw = NodeWidth * 0.5f * zoom;
                float hh = NodeHeight * 0.5f * zoom;
                var rect = new RectangleF(c.X - hw, c.Y - hh, hw * 2f, hh * 2f);
                Color color = node.Shape == 2 ? Theme.Equipment : Theme.CategoryColor(node.Category);

                if (node.Shape == 2)
                    Theme.FillRound(g, rect, 6f * Math.Max(0.6f, zoom), color);
                else
                {
                    using (var brush = new SolidBrush(color))
                        g.FillEllipse(brush, rect);
                }

                bool elite = node.Shape == 2 || (node.Shape == 1 && !string.IsNullOrEmpty(node.EffectAttr) &&
                             node.EffectAttr != "atk" && node.EffectAttr != "hp" && node.EffectAttr != "armor");

                // 贵节点（非攻击/生命/护甲属性）与方形图纸节点暗金描边常驻，选中/连线高亮叠加在其上
                if (elite)
                {
                    using (var pen = new Pen(Theme.EliteBorder, 2.6f))
                    {
                        if (node.Shape == 2)
                        {
                            using (var path = Theme.RoundRect(rect, 6f * Math.Max(0.6f, zoom)))
                                g.DrawPath(pen, path);
                        }
                        else
                            g.DrawEllipse(pen, rect);
                    }
                }

                if (node == selected)
                {
                    using (var pen = new Pen(Color.White, 2.6f))
                    {
                        if (node.Shape == 2)
                        {
                            using (var path = Theme.RoundRect(rect, 6f * Math.Max(0.6f, zoom)))
                                g.DrawPath(pen, path);
                        }
                        else
                            g.DrawEllipse(pen, rect);
                    }
                }
                else if (node == swapTarget)
                {
                    // 拖拽悬停的交换目标：橙色粗描边
                    using (var pen = new Pen(Theme.Accent, 3.5f))
                    {
                        if (node.Shape == 2)
                        {
                            using (var path = Theme.RoundRect(rect, 6f * Math.Max(0.6f, zoom)))
                                g.DrawPath(pen, path);
                        }
                        else
                            g.DrawEllipse(pen, rect);
                    }
                }
                else if (node == linkSource)
                {
                    using (var pen = new Pen(Theme.Accent, 3f))
                    {
                        if (node.Shape == 2)
                        {
                            using (var path = Theme.RoundRect(rect, 6f * Math.Max(0.6f, zoom)))
                                g.DrawPath(pen, path);
                        }
                        else
                            g.DrawEllipse(pen, rect);
                    }
                }
                else if (!elite)
                {
                    Color border = Theme.Mix(color, Color.Black, 0.45);
                    using (var pen = new Pen(border, 1.2f))
                    {
                        if (node.Shape == 2)
                        {
                            using (var path = Theme.RoundRect(rect, 6f * Math.Max(0.6f, zoom)))
                                g.DrawPath(pen, path);
                        }
                        else
                            g.DrawEllipse(pen, rect);
                    }
                }

                if (zoom < 0.32f)
                    continue;

                GraphicsState state = g.Save();
                g.SetClip(rect);
                DrawNodeText(g, node, rect);
                g.Restore(state);
            }
        }

        /// <summary>职业节点左侧绘制职业图标，返回图标右边界（无图标返回节点左边界）。</summary>
        private float DrawJobIconInline(Graphics g, TechNode node, RectangleF rect)
        {
            Image icon = GetJobIcon(node.TargetValue);
            if (icon == null)
                return rect.X;

            float size = rect.Height * 0.46f;
            float x = rect.X + rect.Width * 0.10f;
            float y = rect.Y + (rect.Height - size) * 0.5f;
            InterpolationMode oldInterp = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(icon, new RectangleF(x, y, size, size));
            g.InterpolationMode = oldInterp;
            return x + size;
        }

        /// <summary>按职业短名加载职业技能图标（Textures/SkillPic/&lt;拼音&gt;.png），结果缓存。</summary>
        private Image GetJobIcon(string job)
        {
            if (store == null || string.IsNullOrEmpty(job))
                return null;
            string file;
            if (!JobIconFiles.TryGetValue(job, out file))
                return null;

            Image cached;
            if (jobIconCache.TryGetValue(file, out cached))
                return cached;

            Image icon = null;
            try
            {
                string path = Path.Combine(store.RootDir ?? "", "Assets", "Resources", "Textures", "SkillPic", file + ".png");
                if (File.Exists(path))
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read))
                    using (var source = Image.FromStream(stream))
                        icon = new Bitmap(source);
                }
            }
            catch
            {
                icon = null;
            }
            jobIconCache[file] = icon;
            return icon;
        }

        private void DrawNodeText(Graphics g, TechNode node, RectangleF rect)
        {
            using (var idBrush = new SolidBrush(Color.FromArgb(210, 255, 255, 255)))
                g.DrawString(node.Id.ToString(), smallFont, idBrush, rect.X + 7f, rect.Y + 4f);

            string cost = node.Cost + "点";
            SizeF costSize = g.MeasureString(cost, smallFont);
            using (var costBrush = new SolidBrush(Color.FromArgb(215, 255, 255, 255)))
                g.DrawString(cost, smallFont, costBrush, rect.Right - costSize.Width - 6f, rect.Bottom - costSize.Height - 3f);

            bool isJobNode = node.Shape == 1 && node.TargetType == 1 && !string.IsNullOrEmpty(node.TargetValue);
            using (var nameBrush = new SolidBrush(Color.White))
            {
                Font font = zoom < 0.55f ? smallFont : nameFont;
                if (isJobNode)
                {
                    // 职业节点：左侧职业图标 + 右侧属性名（如 车图标 + 攻击）
                    float iconRight = DrawJobIconInline(g, node, rect);
                    string label;
                    if (!AttrNames.TryGetValue(node.EffectAttr ?? "", out label))
                        label = node.EffectAttr ?? "";
                    var textRect = new RectangleF(iconRight + 4f, rect.Y + rect.Height * 0.30f,
                                                  rect.Right - iconRight - 12f, rect.Height * 0.42f);
                    g.DrawString(label, font, nameBrush, textRect, CenterFormat);
                }
                else
                {
                    var textRect = new RectangleF(rect.X + 6f, rect.Y + rect.Height * 0.30f, rect.Width - 12f, rect.Height * 0.42f);
                    g.DrawString(node.Name, font, nameBrush, textRect, CenterFormat);
                }
            }

            // 左下角：从中心起点点亮该节点的累计总花费（多前置按祖先去重）
            int total = GetTotalCost(store, node);
            string totalText = "共" + total + "点";
            using (var totalBrush = new SolidBrush(node.Shape == 2
                ? Color.FromArgb(230, 20, 20, 20)
                : Color.FromArgb(215, 255, 255, 255)))
                g.DrawString(totalText, smallFont, totalBrush, rect.X + 7f, rect.Bottom - smallFont.Height - 3f);
        }

        /// <summary>从中心起点点亮该节点的总花费：沿全部前置链去重累加（含自身）。</summary>
        private static int GetTotalCost(TechStore store, TechNode node)
        {
            if (store == null || node == null)
                return 0;
            var visited = new HashSet<int>();
            var stack = new Stack<TechNode>();
            stack.Push(node);
            int total = 0;
            while (stack.Count > 0)
            {
                TechNode cur = stack.Pop();
                if (cur == null || !visited.Add(cur.Id))
                    continue;
                total += cur.Cost;
                foreach (int preId in cur.GetPrerequisiteIds())
                {
                    TechNode pre = store.Get(preId);
                    if (pre != null)
                        stack.Push(pre);
                }
            }
            return total;
        }

        private void DrawLinkHint(Graphics g)
        {
            if (!linkMode)
                return;

            string text = linkSource == null
                ? "连线模式：点击起点节点（前置）"
                : string.Format("连线模式：已选前置「{0}」，点击目标节点生成箭头", linkSource.Name);

            SizeF size = g.MeasureString(text, Theme.Base);
            var rect = new RectangleF(14f, 12f, size.Width + 24f, size.Height + 14f);
            Theme.FillRound(g, rect, 6f, Color.FromArgb(230, 38, 44, 54));
            Theme.DrawRoundBorder(g, rect, 6f, Theme.Accent, 1f);
            using (var brush = new SolidBrush(Theme.Text))
                g.DrawString(text, Theme.Base, brush, rect.X + 12f, rect.Y + 7f);
        }

        private void DrawHint(Graphics g, string text)
        {
            using (var brush = new SolidBrush(Theme.Faint))
                g.DrawString(text, Theme.Title, brush, 24f, 24f);
        }

        // ---------------- 交互 ----------------

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (store == null)
                return;
            Focus();

            if (e.Button == MouseButtons.Right)
            {
                ShowContextMenu(e.Location);
                return;
            }
            if (e.Button != MouseButtons.Left)
                return;

            TechNode node = HitNode(e.Location);
            if (node == null)
            {
                panning = true;
                viewInitialized = true;
                lastMouse = e.Location;
                Cursor = Cursors.SizeAll;
                Capture = true;
                return;
            }

            // 节点：选中；连线模式下点按节点直接建立前后关系，否则按住可拖拽到另一个节点交换配置。
            selected = node;
            viewInitialized = true;
            Invalidate();
            if (NodeSelected != null)
                NodeSelected(node);
            if (linkMode)
            {
                HandleLinkClick(node);
                return;
            }
            dragSource = node;
            draggingNode = false;
            dragStart = e.Location;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (store == null)
                return;

            if (dragSource != null)
            {
                if (!draggingNode)
                {
                    if (Math.Abs(e.X - dragStart.X) + Math.Abs(e.Y - dragStart.Y) <= DragThreshold)
                        return;
                    draggingNode = true;
                    Cursor = Cursors.Hand;
                }

                TechNode hit = HitNode(e.Location);
                TechNode target = hit != null && hit != dragSource ? hit : null;
                if (target != swapTarget)
                {
                    swapTarget = target;
                    Invalidate();
                }
                return;
            }

            if (!panning)
                return;

            float dx = e.X - lastMouse.X;
            float dy = e.Y - lastMouse.Y;
            camX -= dx / zoom;
            // 屏幕 Y 轴向下、世界 Y 轴向上（见 W2S/S2W 的 Height 翻转），纵向平移需与横向反号才能跟手
            camY += dy / zoom;
            lastMouse = e.Location;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);

            if (dragSource != null)
            {
                TechNode source = dragSource;
                TechNode target = swapTarget;
                dragSource = null;
                swapTarget = null;
                draggingNode = false;
                Capture = false;
                Cursor = Cursors.Default;
                if (target != null)
                    SwapConfig(source, target);
                else
                    Invalidate();
                return;
            }

            panning = false;
            Capture = false;
            Cursor = Cursors.Default;
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (Capture)
                return;
            panning = false;
            dragSource = null;
            swapTarget = null;
            draggingNode = false;
            Cursor = Cursors.Default;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (store == null)
                return;

            viewInitialized = true;
            PointF before = S2W(e.Location);
            float factor = e.Delta > 0 ? 1.12f : 1f / 1.12f;
            zoom = Math.Max(0.2f, Math.Min(3f, zoom * factor));
            camX = before.X - e.Location.X / zoom;
            camY = before.Y - (Height - e.Location.Y) / zoom;
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left && HitNode(e.Location) == null)
                FitToView();
        }

        private void HandleLinkClick(TechNode node)
        {
            if (linkSource == null)
            {
                linkSource = node;
                selected = node;
                Report(string.Format("已选前置「{0}」，请点击目标节点", node.Name));
                Invalidate();
                if (NodeSelected != null)
                    NodeSelected(node);
                return;
            }

            if (linkSource.Id == node.Id)
            {
                Report("起点与终点是同一个节点，已取消");
                linkSource = null;
                Invalidate();
                return;
            }

            bool added = AddPrerequisite(node, linkSource.Id);
            if (added)
                Report(string.Format("已建立前置关系：{0} → {1}", linkSource.Name, node.Name));
            else
                Report(string.Format("「{0}」已经以「{1}」为前置", node.Name, linkSource.Name));

            selected = node;
            linkSource = null;
            Invalidate();
            if (NodeSelected != null)
                NodeSelected(node);
            if (added && NodeDataChanged != null)
                NodeDataChanged(node);
        }

        private bool AddPrerequisite(TechNode target, int preId)
        {
            if (store == null || target == null || preId == target.Id)
                return false;
            List<int> ids = target.GetPrerequisiteIds();
            if (ids.Contains(preId) || !store.ById.ContainsKey(preId))
                return false;
            ids.Add(preId);
            target.Prerequisites = TechStore.JoinIds(ids);
            store.MarkDirty(target.Id);
            return true;
        }

        private void ShowContextMenu(Point location)
        {
            TechNode node = HitNode(location);
            var menu = new ContextMenuStrip();
            menu.Font = Theme.Base;

            if (node != null)
            {
                var setPre = new ToolStripMenuItem("将「" + node.Name + "」设为选中节点的前置");
                setPre.Enabled = selected != null && selected.Id != node.Id;
                setPre.Click += (s, e) =>
                {
                    if (selected == null)
                        return;
                    if (AddPrerequisite(selected, node.Id))
                    {
                        Report(string.Format("已建立前置关系：{0} → {1}", node.Name, selected.Name));
                        if (NodeDataChanged != null)
                            NodeDataChanged(selected);
                        Invalidate();
                    }
                };
                menu.Items.Add(setPre);

                var clearPre = new ToolStripMenuItem("清空该节点的前置关系");
                clearPre.Click += (s, e) => ClearPrerequisites(node);
                menu.Items.Add(clearPre);

                var removeDown = new ToolStripMenuItem("移除该节点作为其他节点前置的关系");
                removeDown.Click += (s, e) => RemoveDownstream(node);
                menu.Items.Add(removeDown);
            }
            else
            {
                int fromId;
                TechNode target;
                if (!HitEdge(location, out fromId, out target))
                    return;
                TechNode source = store.Get(fromId);
                var item = new ToolStripMenuItem(string.Format("删除前置关系 {0} → {1}",
                    source != null ? source.Name : fromId.ToString(), target.Name));
                item.Click += (s, e) =>
                {
                    List<int> ids = target.GetPrerequisiteIds();
                    if (!ids.Remove(fromId))
                        return;
                    target.Prerequisites = TechStore.JoinIds(ids);
                    store.MarkDirty(target.Id);
                    Report(string.Format("已删除前置关系：{0} → {1}", fromId, target.Name));
                    if (NodeDataChanged != null)
                        NodeDataChanged(target);
                    Invalidate();
                };
                menu.Items.Add(item);
            }

            if (menu.Items.Count > 0)
                menu.Show(this, location);
        }

        private void ClearPrerequisites(TechNode node)
        {
            if (node == null || string.IsNullOrEmpty(node.Prerequisites))
                return;
            node.Prerequisites = "";
            store.MarkDirty(node.Id);
            Report(string.Format("已清空「{0}」的前置关系", node.Name));
            if (NodeDataChanged != null)
                NodeDataChanged(node);
            Invalidate();
        }

        private void RemoveDownstream(TechNode node)
        {
            if (node == null || store == null)
                return;
            int removed = 0;
            foreach (TechNode other in store.Nodes)
            {
                if (other.Id == node.Id)
                    continue;
                List<int> ids = other.GetPrerequisiteIds();
                if (!ids.Remove(node.Id))
                    continue;
                other.Prerequisites = TechStore.JoinIds(ids);
                store.MarkDirty(other.Id);
                removed++;
            }
            if (removed > 0)
            {
                Report(string.Format("已移除「{0}」作为前置的 {1} 条关系", node.Name, removed));
                if (NodeDataChanged != null)
                    NodeDataChanged(node);
                Invalidate();
            }
        }

        private TechNode HitNode(Point p)
        {
            if (store == null)
                return null;
            foreach (TechNode node in store.Nodes)
            {
                PointF c = W2S(node.PosX, node.PosY);
                const float hitPadding = 5f;
                float hw = NodeWidth * 0.5f * zoom + hitPadding;
                float hh = NodeHeight * 0.5f * zoom + hitPadding;
                if (node.Shape == 2)
                {
                    if (p.X >= c.X - hw && p.X <= c.X + hw && p.Y >= c.Y - hh && p.Y <= c.Y + hh)
                        return node;
                }
                else
                {
                    float nx = (p.X - c.X) / Math.Max(1f, hw);
                    float ny = (p.Y - c.Y) / Math.Max(1f, hh);
                    if (nx * nx + ny * ny <= 1f)
                        return node;
                }
            }
            return null;
        }

        private bool HitEdge(Point p, out int fromId, out TechNode target)
        {
            fromId = 0;
            target = null;
            float best = 7f;
            if (store == null)
                return false;

            foreach (TechNode node in store.Nodes)
            {
                foreach (int preId in node.GetPrerequisiteIds())
                {
                    TechNode pre = store.Get(preId);
                    if (pre == null)
                        continue;
                    PointF a = W2S(pre.PosX, pre.PosY);
                    PointF b = W2S(node.PosX, node.PosY);
                    float d = DistanceToSegment(p, a, b);
                    if (d < best)
                    {
                        best = d;
                        fromId = preId;
                        target = node;
                    }
                }
            }
            return target != null;
        }

        private static float DistanceToSegment(Point p, PointF a, PointF b)
        {
            float dx = b.X - a.X;
            float dy = b.Y - a.Y;
            float lenSq = dx * dx + dy * dy;
            if (lenSq < 0.0001f)
                return Distance(p, a);
            float t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq;
            t = Math.Max(0f, Math.Min(1f, t));
            return Distance(p, new PointF(a.X + dx * t, a.Y + dy * t));
        }

        private static float Distance(Point p, PointF q)
        {
            float dx = p.X - q.X;
            float dy = p.Y - q.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>交换两个节点的科技配置：只换内容字段，Id/坐标/前置关系保留在各自槽位。</summary>
        private void SwapConfig(TechNode a, TechNode b)
        {
            if (a == null || b == null || a == b)
                return;

            string aName = a.Name;
            string bName = b.Name;

            string name = a.Name; a.Name = b.Name; b.Name = name;
            string des = a.Des; a.Des = b.Des; b.Des = des;
            int shape = a.Shape; a.Shape = b.Shape; b.Shape = shape;
            string category = a.Category; a.Category = b.Category; b.Category = category;
            int cost = a.Cost; a.Cost = b.Cost; b.Cost = cost;
            string effectAttr = a.EffectAttr; a.EffectAttr = b.EffectAttr; b.EffectAttr = effectAttr;
            int targetType = a.TargetType; a.TargetType = b.TargetType; b.TargetType = targetType;
            string targetValue = a.TargetValue; a.TargetValue = b.TargetValue; b.TargetValue = targetValue;
            int value = a.Value; a.Value = b.Value; b.Value = value;
            int itemId = a.ItemId; a.ItemId = b.ItemId; b.ItemId = itemId;

            store.MarkDirty(a.Id);
            store.MarkDirty(b.Id);
            selected = a;
            Invalidate();
            if (NodeDataChanged != null)
                NodeDataChanged(a);
            Report(string.Format("已交换「{0}」与「{1}」的配置（Id/坐标/前置关系不变）", aName, bName));
        }

        private void Report(string message)
        {
            if (StatusMessage != null)
                StatusMessage(message);
        }


    }
}
