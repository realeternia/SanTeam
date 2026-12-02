using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TechAdjustTool
{
    /// <summary>
    /// 科技树画布：按 PosX/PosY 绘制节点与前置连线（箭头指向被解锁节点）。
    /// 左键拖动节点改坐标、拖动空白平移、滚轮缩放；连线模式下点起点再点终点建立前后关系。
    /// </summary>
    public sealed class TechGraphView : Control
    {
        private const float NodeWidth = 160f;
        private const float NodeHeight = 100f;
        private const float ArrowLength = 26f;
        private const float ArrowHalf = 7f;

        private static readonly StringFormat CenterFormat = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = StringFormatFlags.NoWrap
        };

        private readonly Font nameFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
        private readonly Font smallFont = new Font("Microsoft YaHei UI", 7.5f);

        private TechStore store;
        private float zoom = 0.7f;
        private float camX;
        private float camY;
        private bool needFit = true;
        private bool viewInitialized;

        private TechNode selected;
        private TechNode linkSource;
        private bool linkMode;

        private TechNode dragNode;
        private bool dragMoved;
        private int dragStartX;
        private int dragStartY;
        private bool panning;
        private Point lastMouse;
        private Point mouseDown;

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

                    Color color = Theme.CategoryColor(node.Category);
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
                Color color = Theme.CategoryColor(node.Category);

                if (node.Shape == 2)
                    Theme.FillRound(g, rect, 6f * Math.Max(0.6f, zoom), color);
                else
                {
                    using (var brush = new SolidBrush(color))
                        g.FillEllipse(brush, rect);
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
                else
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

        private void DrawNodeText(Graphics g, TechNode node, RectangleF rect)
        {
            using (var idBrush = new SolidBrush(Color.FromArgb(210, 255, 255, 255)))
                g.DrawString(node.Id.ToString(), smallFont, idBrush, rect.X + 7f, rect.Y + 4f);

            string cost = node.Cost + "点";
            SizeF costSize = g.MeasureString(cost, smallFont);
            using (var costBrush = new SolidBrush(Color.FromArgb(215, 255, 255, 255)))
                g.DrawString(cost, smallFont, costBrush, rect.Right - costSize.Width - 6f, rect.Bottom - costSize.Height - 3f);

            using (var nameBrush = new SolidBrush(Color.White))
            {
                var textRect = new RectangleF(rect.X + 6f, rect.Y + rect.Height * 0.30f, rect.Width - 12f, rect.Height * 0.42f);
                g.DrawString(node.Name, zoom < 0.55f ? smallFont : nameFont, nameBrush, textRect, CenterFormat);
            }

            if (node.Shape == 2)
            {
                using (var tagBrush = new SolidBrush(Color.FromArgb(230, 20, 20, 20)))
                    g.DrawString("图纸", smallFont, tagBrush, rect.X + 7f, rect.Bottom - smallFont.Height - 3f);
            }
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

            // 连线模式下也允许拖动：按下并移动 = 移动节点，原地点按 = 建立前后关系（在 MouseUp 判定）。
            selected = node;
            viewInitialized = true;
            Invalidate();
            if (NodeSelected != null)
                NodeSelected(node);

            dragNode = node;
            dragMoved = false;
            dragStartX = node.PosX;
            dragStartY = node.PosY;
            lastMouse = e.Location;
            mouseDown = e.Location;
            Cursor = Cursors.SizeAll;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (store == null)
                return;

            if (panning)
            {
                float dx = e.X - lastMouse.X;
                float dy = e.Y - lastMouse.Y;
                camX -= dx / zoom;
                camY -= dy / zoom;
                lastMouse = e.Location;
                Invalidate();
                return;
            }

            if (dragNode == null)
                return;

            if (!dragMoved &&
                (Math.Abs(e.X - mouseDown.X) > 3 || Math.Abs(e.Y - mouseDown.Y) > 3))
                dragMoved = true;

            if (!dragMoved)
                return;

            PointF prev = S2W(lastMouse);
            PointF cur = S2W(e.Location);
            dragNode.PosX = (int)Math.Round(dragNode.PosX + (cur.X - prev.X));
            dragNode.PosY = (int)Math.Round(dragNode.PosY + (cur.Y - prev.Y));
            store.MarkDirty(dragNode.Id);
            lastMouse = e.Location;
            Invalidate();
            if (NodeDataChanged != null)
                NodeDataChanged(dragNode);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragNode != null)
            {
                TechNode dragged = dragNode;
                if (!dragMoved)
                {
                    if (linkMode)
                        HandleLinkClick(dragged);
                }
                else
                {
                    SnapToGrid(dragged);
                    if (dragged.PosX != dragStartX || dragged.PosY != dragStartY)
                    {
                        // 目标格已有节点时，两者交换位置，避免重叠并保持格子布局完整。
                        TechNode occupant = FindNodeAt(dragged.PosX, dragged.PosY, dragged.Id);
                        if (occupant != null)
                        {
                            occupant.PosX = dragStartX;
                            occupant.PosY = dragStartY;
                            store.MarkDirty(occupant.Id);
                        }
                        store.MarkDirty(dragged.Id);
                        if (NodeDataChanged != null)
                            NodeDataChanged(dragged);
                    }
                    else
                    {
                        Invalidate();
                    }
                }
            }
            dragNode = null;
            dragMoved = false;
            panning = false;
            Capture = false;
            Cursor = Cursors.Default;
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (Capture)
                return;
            // 捕获被其它控件抢走时结束拖动，避免松开鼠标后节点继续跟随。
            dragNode = null;
            dragMoved = false;
            panning = false;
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

        /// <summary>拖拽结束后吸附到科技树交错网格（行距 180、列距 220、奇偶行错位 110）。</summary>
        private TechNode FindNodeAt(int x, int y, int excludeId)
        {
            if (store == null)
                return null;
            foreach (TechNode node in store.Nodes)
            {
                if (node.Id != excludeId && node.PosX == x && node.PosY == y)
                    return node;
            }
            return null;
        }

        private static void SnapToGrid(TechNode node)
        {
            const int originY = 200;
            const int stepY = 180;
            const int stepX = 220;
            const int evenX = 200;
            const int oddX = 310;

            int row = (int)Math.Round((node.PosY - originY) / (double)stepY);
            node.PosY = originY + row * stepY;
            int parity = ((row % 2) + 2) % 2;
            int baseX = parity == 0 ? evenX : oddX;
            int col = (int)Math.Round((node.PosX - baseX) / (double)stepX);
            node.PosX = baseX + col * stepX;
        }

        private void Report(string message)
        {
            if (StatusMessage != null)
                StatusMessage(message);
        }


    }
}
