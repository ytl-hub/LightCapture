using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LightCapture
{
    /// <summary>轻量原生控件的统一视觉样式。</summary>
    internal static class Theme
    {
        /// <summary>页面背景色。</summary>
        internal static readonly Color Background = Color.FromArgb(245, 247, 250);
        /// <summary>主要文字色。</summary>
        internal static readonly Color Ink = Color.FromArgb(25, 38, 58);
        /// <summary>次要文字色。</summary>
        internal static readonly Color Muted = Color.FromArgb(102, 116, 135);
        /// <summary>主要操作按钮色。</summary>
        internal static readonly Color Accent = Color.FromArgb(0, 112, 100);
        /// <summary>录制状态色。</summary>
        internal static readonly Color Red = Color.FromArgb(204, 60, 67);

        /// <summary>统一窗体的字体、缩放和图标。</summary>
        internal static void Apply(Form form)
        {
            form.Font = new Font("Microsoft YaHei UI", 9F);
            form.BackColor = Background; form.ForeColor = Ink;
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.AutoScaleDimensions = new SizeF(96F, 96F);
            form.StartPosition = FormStartPosition.CenterScreen;
            form.Icon = CreateIcon(false);
        }

        /// <summary>创建明确可访问名称的操作按钮。</summary>
        internal static Button Button(string text, int x, int y, int width, int height, bool primary)
        {
            var button = new Button { Text = text, AccessibleName = text, Bounds = new Rectangle(x, y, width, height), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            button.FlatAppearance.BorderSize = primary ? 0 : 1;
            button.FlatAppearance.BorderColor = Color.FromArgb(218, 225, 233);
            button.BackColor = primary ? Accent : Color.White;
            button.ForeColor = primary ? Color.White : Ink;
            return button;
        }

        /// <summary>创建统一的文本标签。</summary>
        internal static Label Label(string text, int x, int y, int width, int height, float size, Color color)
        {
            return new Label { Text = text, Bounds = new Rectangle(x, y, width, height), ForeColor = color, Font = new Font("Microsoft YaHei UI", size), TextAlign = ContentAlignment.MiddleLeft };
        }

        /// <summary>在本地绘制工具图标，不依赖网络图片或外部字体。</summary>
        internal static Icon CreateIcon(bool recording)
        {
            using (var bitmap = new Bitmap(32, 32))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                using (var brush = new SolidBrush(recording ? Red : Accent)) graphics.FillEllipse(brush, 1, 1, 30, 30);
                using (var pen = new Pen(Color.White, 2.5F))
                {
                    graphics.DrawLine(pen, 9, 10, 15, 10); graphics.DrawLine(pen, 9, 10, 9, 16);
                    graphics.DrawLine(pen, 23, 22, 17, 22); graphics.DrawLine(pen, 23, 22, 23, 16);
                }
                graphics.FillRectangle(Brushes.White, 13, 14, 6, 5);
                IntPtr handle = bitmap.GetHicon();
                try { using (var icon = Icon.FromHandle(handle)) return (Icon)icon.Clone(); }
                finally { Native.DestroyIcon(handle); }
            }
        }
    }
}
