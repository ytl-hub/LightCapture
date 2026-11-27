using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LightCapture
{
    /// <summary>选区工具栏动作。</summary>
    internal enum CaptureAction
    {
        /// <summary>移动或调整选区。</summary>
        Move,
        /// <summary>矩形标注。</summary>
        Rectangle,
        /// <summary>箭头标注。</summary>
        Arrow,
        /// <summary>文字标注。</summary>
        Text,
        /// <summary>马赛克。</summary>
        Mosaic,
        /// <summary>标注颜色。</summary>
        Color,
        /// <summary>撤销标注。</summary>
        Undo,
        /// <summary>重做标注。</summary>
        Redo,
        /// <summary>选择文件位置并保存。</summary>
        Save,
        /// <summary>取消本次操作。</summary>
        Cancel,
        /// <summary>截图复制或开始录屏。</summary>
        Confirm
    }

    /// <summary>贴近选区的原生轻量工具栏，按钮名称和悬停提示说明实际动作。</summary>
    internal sealed class CaptureToolbar : ToolStrip
    {
        /// <summary>动作与按钮映射。</summary>
        private readonly Dictionary<CaptureAction, ToolStripButton> buttons = new Dictionary<CaptureAction, ToolStripButton>();
        /// <summary>执行选中动作。</summary>
        internal event Action<CaptureAction> Command;

        /// <summary>根据截图或录屏模式建立工具栏。</summary>
        internal CaptureToolbar(bool recording)
        {
            Dock = DockStyle.None; AutoSize = true; GripStyle = ToolStripGripStyle.Hidden;
            BackColor = Color.White; ForeColor = Theme.Ink; Padding = new Padding(5);
            CanOverflow = false; ShowItemToolTips = true; Font = new Font("Microsoft YaHei UI", 9F);
            ImageScalingSize = new Size(22, 22); RenderMode = ToolStripRenderMode.System;
            Add(CaptureAction.Move, "移动选区", false, "拖动选区移动，拖动边角调整大小");
            if (!recording)
            {
                Add(CaptureAction.Rectangle, "矩形", false, "矩形标注");
                Add(CaptureAction.Arrow, "箭头", false, "箭头标注");
                Add(CaptureAction.Text, "文字", false, "点击选区输入文字，Ctrl + Enter 完成");
                Add(CaptureAction.Mosaic, "马赛克", false, "拖动遮挡区域");
                Add(CaptureAction.Color, "颜色", false, "选择标注颜色");
                Items.Add(new ToolStripSeparator());
                Add(CaptureAction.Undo, "撤销", false, "撤销 (Ctrl + Z)");
                Add(CaptureAction.Redo, "重做", false, "重做 (Ctrl + Y)");
                Items.Add(new ToolStripSeparator());
                Add(CaptureAction.Save, "保存", true, "选择保存位置 (Ctrl + S)，不会修改剪贴板");
            }
            else Items.Add(new ToolStripLabel("选好区域后开始") { ForeColor = Theme.Muted });
            Add(CaptureAction.Cancel, "取消", true, "取消 (Esc)");
            Add(CaptureAction.Confirm, recording ? "开始录屏" : "复制", true, recording ? "确认区域，倒计时后开始 (Enter)" : "复制到剪贴板并关闭 (Enter / Ctrl + C)");
            buttons[CaptureAction.Confirm].ForeColor = Theme.Accent;
            buttons[CaptureAction.Cancel].ForeColor = Theme.Red;
            SelectTool(CaptureAction.Move);
        }

        /// <summary>添加有明确可访问名称的图标按钮。</summary>
        private void Add(CaptureAction action, string label, bool showText, string hint)
        {
            var button = new ToolStripButton(label, DrawIcon(action))
            {
                Name = action.ToString(), AccessibleName = label, ToolTipText = hint,
                DisplayStyle = showText ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Image,
                Padding = new Padding(5, 3, 5, 3), Margin = new Padding(1)
            };
            button.Click += delegate { if (Command != null) Command(action); };
            buttons.Add(action, button); Items.Add(button);
        }

        /// <summary>高亮当前工具。</summary>
        internal void SelectTool(CaptureAction action)
        {
            foreach (var pair in buttons) pair.Value.Checked = pair.Key == action && pair.Key <= CaptureAction.Mosaic;
        }

        /// <summary>更新撤销和重做可用状态。</summary>
        internal void UpdateHistory(bool undo, bool redo)
        {
            if (!buttons.ContainsKey(CaptureAction.Undo)) return;
            buttons[CaptureAction.Undo].Enabled = undo; buttons[CaptureAction.Redo].Enabled = redo;
        }

        /// <summary>本地绘制简单图标，不新增图片库或字体依赖。</summary>
        private static Bitmap DrawIcon(CaptureAction action)
        {
            var image = new Bitmap(24, 24);
            using (var g = Graphics.FromImage(image))
            using (var pen = new Pen(action == CaptureAction.Confirm ? Theme.Accent : action == CaptureAction.Cancel ? Theme.Red : Theme.Ink, 1.8F))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; pen.StartCap = pen.EndCap = LineCap.Round;
                switch (action)
                {
                    case CaptureAction.Move:
                        g.DrawLine(pen, 12, 3, 12, 21); g.DrawLine(pen, 3, 12, 21, 12);
                        g.DrawLines(pen, new[] { new Point(9, 6), new Point(12, 3), new Point(15, 6) });
                        g.DrawLines(pen, new[] { new Point(9, 18), new Point(12, 21), new Point(15, 18) });
                        g.DrawLines(pen, new[] { new Point(6, 9), new Point(3, 12), new Point(6, 15) });
                        g.DrawLines(pen, new[] { new Point(18, 9), new Point(21, 12), new Point(18, 15) }); break;
                    case CaptureAction.Rectangle: g.DrawRectangle(pen, 4, 4, 16, 16); break;
                    case CaptureAction.Arrow:
                        g.DrawLine(pen, 4, 20, 20, 4); g.DrawLines(pen, new[] { new Point(10, 4), new Point(20, 4), new Point(20, 14) }); break;
                    case CaptureAction.Text:
                        g.DrawLine(pen, 4, 4, 20, 4); g.DrawLine(pen, 12, 4, 12, 21); g.DrawLine(pen, 8, 21, 16, 21); break;
                    case CaptureAction.Mosaic:
                        for (int x = 0; x < 3; x++) for (int y = 0; y < 3; y++)
                            using (var brush = new SolidBrush((x + y) % 2 == 0 ? Theme.Ink : Color.FromArgb(153, 174, 191))) g.FillRectangle(brush, 3 + x * 6, 3 + y * 6, 5, 5);
                        break;
                    case CaptureAction.Color:
                        g.FillEllipse(Brushes.Crimson, 3, 3, 11, 11); g.FillEllipse(Brushes.Goldenrod, 12, 3, 9, 11); g.FillEllipse(Brushes.Teal, 7, 12, 11, 10); break;
                    case CaptureAction.Undo:
                    case CaptureAction.Redo:
                        if (action == CaptureAction.Redo) { g.TranslateTransform(24, 0); g.ScaleTransform(-1, 1); }
                        g.DrawArc(pen, 5, 7, 15, 13, 190, 230); g.DrawLines(pen, new[] { new Point(3, 3), new Point(3, 10), new Point(10, 10) }); break;
                    case CaptureAction.Save:
                        g.DrawLine(pen, 12, 3, 12, 15); g.DrawLines(pen, new[] { new Point(7, 10), new Point(12, 15), new Point(17, 10) });
                        g.DrawLines(pen, new[] { new Point(4, 16), new Point(4, 21), new Point(20, 21), new Point(20, 16) }); break;
                    case CaptureAction.Cancel: g.DrawLine(pen, 5, 5, 19, 19); g.DrawLine(pen, 19, 5, 5, 19); break;
                    case CaptureAction.Confirm: g.DrawLines(pen, new[] { new Point(4, 12), new Point(10, 18), new Point(21, 5) }); break;
                }
            }
            return image;
        }

        /// <summary>释放工具栏创建的图像与字体。</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing) { foreach (var button in buttons.Values) if (button.Image != null) button.Image.Dispose(); Font.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
