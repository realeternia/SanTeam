using System.Drawing;
using System.Drawing.Drawing2D;

namespace TechAdjustTool
{
    /// <summary>深色主题配色与绘制辅助（与其它 Tools 工具保持一致）。</summary>
    public static class Theme
    {
        public static readonly Color Bg = ColorTranslator.FromHtml("#14161A");
        public static readonly Color Card = ColorTranslator.FromHtml("#1D2127");
        public static readonly Color Card2 = ColorTranslator.FromHtml("#22272F");
        public static readonly Color Line = ColorTranslator.FromHtml("#2B313A");
        public static readonly Color Text = ColorTranslator.FromHtml("#E7EBF1");
        public static readonly Color Muted = ColorTranslator.FromHtml("#8B93A1");
        public static readonly Color Faint = ColorTranslator.FromHtml("#6F7785");
        public static readonly Color Accent = ColorTranslator.FromHtml("#D4A24A");
        public static readonly Color Danger = ColorTranslator.FromHtml("#E05A5A");
        public static readonly Color Ok = ColorTranslator.FromHtml("#7ED6A5");
        public static readonly Color GridLine = ColorTranslator.FromHtml("#1A1E24");

        public static readonly Font Base = new Font("Microsoft YaHei UI", 9f);
        public static readonly Font Small = new Font("Microsoft YaHei UI", 8.25f);
        public static readonly Font Bold = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
        public static readonly Font Title = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold);
        public static readonly Font TitleBig = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);

        public static readonly Color Core = ColorTranslator.FromHtml("#F2C14E");
        public static readonly Color Melee = ColorTranslator.FromHtml("#CC4033");
        public static readonly Color Defense = ColorTranslator.FromHtml("#4073D9");
        public static readonly Color Archer = ColorTranslator.FromHtml("#33A64C");
        public static readonly Color Mage = ColorTranslator.FromHtml("#9B59D0");
        public static readonly Color Soldier = ColorTranslator.FromHtml("#B08D57");
        public static readonly Color Support = ColorTranslator.FromHtml("#2FB8A8");
        public static readonly Color Equipment = ColorTranslator.FromHtml("#D9B226");
        public static readonly Color Locked = ColorTranslator.FromHtml("#595959");
        /// <summary>贵节点（非攻击/生命/护甲属性）暗金描边，与游戏内 Tech.EliteBorderColor 保持一致。</summary>
        public static readonly Color EliteBorder = ColorTranslator.FromHtml("#B8860B");

        public static Color CategoryColor(string category)
        {
            switch (category)
            {
                case "Core": return Core;
                case "Melee": return Melee;
                case "Defense": return Defense;
                case "Archer": return Archer;
                case "Mage": return Mage;
                case "Soldier": return Soldier;
                case "Support": return Support;
                default: return Locked;
            }
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            if (rect.Width <= 0 || rect.Height <= 0)
                return path;
            float r = System.Math.Max(0f, System.Math.Min(radius, System.Math.Min(rect.Width, rect.Height) / 2f));
            path.AddArc(rect.X, rect.Y, r * 2, r * 2, 180, 90);
            path.AddArc(rect.Right - r * 2, rect.Y, r * 2, r * 2, 270, 90);
            path.AddArc(rect.Right - r * 2, rect.Bottom - r * 2, r * 2, r * 2, 0, 90);
            path.AddArc(rect.X, rect.Bottom - r * 2, r * 2, r * 2, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, RectangleF rect, float radius, Color color)
        {
            using (var path = RoundRect(rect, radius))
            using (var brush = new SolidBrush(color))
                g.FillPath(brush, path);
        }

        public static void DrawRoundBorder(Graphics g, RectangleF rect, float radius, Color color, float width)
        {
            using (var path = RoundRect(rect, radius))
            using (var pen = new Pen(color, width))
                g.DrawPath(pen, path);
        }

        public static Color Mix(Color a, Color b, double ratioB)
        {
            double r = 1 - ratioB;
            return Color.FromArgb(
                (int)System.Math.Round(a.R * r + b.R * ratioB),
                (int)System.Math.Round(a.G * r + b.G * ratioB),
                (int)System.Math.Round(a.B * r + b.B * ratioB));
        }
    }
}
