using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LightCapture
{
    /// <summary>保留原有四种截图标注。</summary>
    internal enum MarkKind
    {
        /// <summary>矩形框。</summary>
        Rectangle,
        /// <summary>指向箭头。</summary>
        Arrow,
        /// <summary>文字说明。</summary>
        Text,
        /// <summary>马赛克遮挡。</summary>
        Mosaic
    }

    /// <summary>标注固定在冻结桌面的坐标中，调整选区不会改变标注对应的内容。</summary>
    internal sealed class ImageMark
    {
        /// <summary>标注类型。</summary>
        internal MarkKind Kind;
        /// <summary>起点。</summary>
        internal Point Start;
        /// <summary>终点。</summary>
        internal Point End;
        /// <summary>文字内容。</summary>
        internal string Text;
        /// <summary>颜色。</summary>
        internal Color Color;
        /// <summary>线宽。</summary>
        internal float Width;
        /// <summary>正向矩形范围。</summary>
        internal Rectangle Bounds { get { return Rectangle.FromLTRB(Math.Min(Start.X, End.X), Math.Min(Start.Y, End.Y), Math.Max(Start.X, End.X), Math.Max(Start.Y, End.Y)); } }
    }

    /// <summary>复用原有标注合成逻辑，缓存仅包含当前选区，不保存逐步整图副本。</summary>
    internal sealed class ScreenshotDocument : IDisposable
    {
        /// <summary>借用框选窗口持有的冻结桌面，生命周期由窗口管理。</summary>
        private readonly Bitmap desktop;
        /// <summary>标注历史。</summary>
        private readonly List<ImageMark> marks = new List<ImageMark>();
        /// <summary>重做历史。</summary>
        private readonly Stack<ImageMark> redo = new Stack<ImageMark>();
        /// <summary>当前选区。</summary>
        internal Rectangle Bounds { get; private set; }
        /// <summary>合成后的选区缓存。</summary>
        internal Bitmap Rendered { get; private set; }
        /// <summary>是否可撤销。</summary>
        internal bool CanUndo { get { return marks.Count > 0; } }
        /// <summary>是否可重做。</summary>
        internal bool CanRedo { get { return redo.Count > 0; } }

        /// <summary>关联冻结桌面。</summary>
        internal ScreenshotDocument(Bitmap image) { desktop = image; }

        /// <summary>仅在拖动结束时重建选区，避免每次鼠标移动复制整张大图。</summary>
        internal void SetBounds(Rectangle bounds)
        {
            Rectangle valid = Rectangle.Intersect(bounds, new Rectangle(Point.Empty, desktop.Size));
            if (valid.Width < 1 || valid.Height < 1) throw new ArgumentException("截图区域不能为空。");
            if (valid == Bounds && Rendered != null) return;
            Bounds = valid; Rebuild();
        }

        /// <summary>提交一个标注并清空重做历史。</summary>
        internal void Add(ImageMark mark) { marks.Add(mark); redo.Clear(); Rebuild(); }
        /// <summary>撤销最近标注。</summary>
        internal void Undo() { if (!CanUndo) return; redo.Push(marks[marks.Count - 1]); marks.RemoveAt(marks.Count - 1); Rebuild(); }
        /// <summary>恢复撤销标注。</summary>
        internal void Redo() { if (!CanRedo) return; marks.Add(redo.Pop()); Rebuild(); }

        /// <summary>按标注顺序合成，马赛克也会遮挡之前的文字或箭头。</summary>
        private void Rebuild()
        {
            var next = desktop.Clone(Bounds, PixelFormat.Format32bppArgb);
            try
            {
                foreach (var mark in marks)
                {
                    if (mark.Kind == MarkKind.Mosaic)
                    {
                        Rectangle area = mark.Bounds; area.Offset(-Bounds.X, -Bounds.Y); Pixelate(next, area);
                    }
                    else using (var g = Graphics.FromImage(next))
                    {
                        g.TranslateTransform(-Bounds.X, -Bounds.Y); DrawMark(g, mark);
                    }
                }
            }
            catch { next.Dispose(); throw; }
            if (Rendered != null) Rendered.Dispose(); Rendered = next;
        }

        /// <summary>按桌面坐标绘制普通标注，供合成和拖动预览共同使用。</summary>
        internal static void DrawMark(Graphics graphics, ImageMark mark)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(mark.Color, mark.Width))
            {
                if (mark.Kind == MarkKind.Rectangle) graphics.DrawRectangle(pen, mark.Bounds);
                else if (mark.Kind == MarkKind.Arrow)
                {
                    using (var cap = new AdjustableArrowCap(5, 6, true)) { pen.CustomEndCap = cap; graphics.DrawLine(pen, mark.Start, mark.End); }
                }
                else if (mark.Kind == MarkKind.Text)
                {
                    using (var font = new Font("Microsoft YaHei UI", 22, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var brush = new SolidBrush(mark.Color)) graphics.DrawString(mark.Text, font, brush, mark.Start);
                }
            }
        }

        /// <summary>局部缩小后以最近邻放大，复用原有马赛克算法。</summary>
        private static void Pixelate(Bitmap target, Rectangle bounds)
        {
            bounds.Intersect(new Rectangle(Point.Empty, target.Size));
            if (bounds.Width < 1 || bounds.Height < 1) return;
            using (var small = new Bitmap(Math.Max(1, bounds.Width / 14), Math.Max(1, bounds.Height / 14)))
            {
                using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(target, new Rectangle(Point.Empty, small.Size), bounds, GraphicsUnit.Pixel); }
                using (var g = Graphics.FromImage(target)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(small, bounds); }
            }
        }

        /// <summary>释放选区缓存，冻结桌面由调用方释放。</summary>
        public void Dispose() { if (Rendered != null) { Rendered.Dispose(); Rendered = null; } }
    }
}
