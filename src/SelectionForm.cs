using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace LightCapture
{
    /// <summary>在冻结桌面上框选和标注，使用浮动工具栏复制、保存或开始录屏。</summary>
    internal sealed class SelectionForm : Form
    {
        /// <summary>调整手柄的命中半径。</summary>
        private const int HandleRadius = 7;
        /// <summary>最小选区边长。</summary>
        private const int MinimumSelection = 4;
        /// <summary>冻结桌面。</summary>
        private readonly Bitmap desktop;
        /// <summary>包含负坐标的物理桌面范围。</summary>
        private readonly Rectangle desktopBounds;
        /// <summary>录屏模式限制单一显示器。</summary>
        private readonly bool recordingMode;
        /// <summary>保存对话框的默认目录配置。</summary>
        private readonly AppSettings settings;
        /// <summary>截图标注与选区缓存，录屏时不创建。</summary>
        private readonly ScreenshotDocument document;
        /// <summary>浮动工具栏。</summary>
        private readonly CaptureToolbar toolbar;
        /// <summary>尺寸提示字体。</summary>
        private readonly Font hintFont = new Font("Microsoft YaHei UI", 9F);
        /// <summary>当前选区，使用虚拟桌面客户区坐标。</summary>
        private Rectangle selection;
        /// <summary>拖动开始时的选区。</summary>
        private Rectangle dragBounds;
        /// <summary>本次拖动允许的范围。</summary>
        private Rectangle allowed;
        /// <summary>鼠标起点。</summary>
        private Point anchor;
        /// <summary>是否有有效选区。</summary>
        private bool selected;
        /// <summary>是否正在框选或调整。</summary>
        private bool dragging;
        /// <summary>是否正在移动整个选区。</summary>
        private bool moving;
        /// <summary>调整手柄编号，负数表示没有。</summary>
        private int resizeHandle = -1;
        /// <summary>当前工具。</summary>
        private CaptureAction tool = CaptureAction.Move;
        /// <summary>拖动中的标注。</summary>
        private ImageMark pending;
        /// <summary>当前标注颜色。</summary>
        private Color markColor = Color.FromArgb(230, 62, 67);
        /// <summary>原地输入文字的控件。</summary>
        private TextBox textEditor;
        /// <summary>文字标注的桌面坐标。</summary>
        private Point textOrigin;
        /// <summary>模态对话框期间暂停截图快捷操作。</summary>
        private bool dialogOpen;
        /// <summary>传给录制流程的物理屏幕坐标。</summary>
        internal Rectangle SelectedBounds { get; private set; }
        /// <summary>返回主界面的结果说明。</summary>
        internal string ResultMessage { get; private set; }

        /// <summary>建立截图或录屏选区；全屏模式可传入初始屏幕范围。</summary>
        internal SelectionForm(bool recording, AppSettings appSettings, Rectangle initialBounds)
        {
            recordingMode = recording; settings = appSettings;
            desktopBounds = SystemInformation.VirtualScreen; desktop = CaptureScreen(desktopBounds);
            if (!recordingMode) document = new ScreenshotDocument(desktop);
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = true; TopMost = true;
            StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
            Bounds = desktopBounds; DoubleBuffered = true; KeyPreview = true; Cursor = Cursors.Cross;
            Text = recordingMode ? "轻截 - 选择录屏区域" : "轻截 - 截图";
            toolbar = new CaptureToolbar(recordingMode) { Visible = false };
            toolbar.Command += Execute; Controls.Add(toolbar);
            if (!initialBounds.IsEmpty)
            {
                selection = Rectangle.Intersect(initialBounds, desktopBounds);
                selection.Offset(-desktopBounds.Left, -desktopBounds.Top); FinishSelection();
            }
        }

        /// <summary>复制物理屏幕区域，只在用户发起截图或选区时运行。</summary>
        internal static Bitmap CaptureScreen(Rectangle bounds)
        {
            var image = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            try { using (var g = Graphics.FromImage(image)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy); return image; }
            catch { image.Dispose(); throw; }
        }

        /// <summary>显示后按实际工具栏尺寸定位。</summary>
        protected override void OnShown(EventArgs e) { base.OnShown(e); if (selected) PositionToolbar(); Activate(); }

        /// <summary>绘制冻结画面、标注、遮罩和选区尺寸。</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.DrawImageUnscaled(desktop, 0, 0);
            if (document != null && document.Rendered != null && document.Bounds == selection && !dragging)
                e.Graphics.DrawImageUnscaled(document.Rendered, selection.Location);
            using (var veil = new SolidBrush(Color.FromArgb(112, 9, 20, 32)))
            using (var shade = new Region(ClientRectangle))
            {
                if (selection.Width > 0 && selection.Height > 0) shade.Exclude(selection);
                e.Graphics.FillRegion(veil, shade);
            }
            if (pending != null)
            {
                var state = e.Graphics.Save(); e.Graphics.SetClip(selection);
                if (pending.Kind == MarkKind.Mosaic) { using (var pen = new Pen(Theme.Accent, 2)) e.Graphics.DrawRectangle(pen, pending.Bounds); }
                else ScreenshotDocument.DrawMark(e.Graphics, pending);
                e.Graphics.Restore(state);
            }
            if (selection.Width > 0 && selection.Height > 0)
            {
                using (var pen = new Pen(Color.FromArgb(0, 163, 211), 1.5F))
                {
                    e.Graphics.DrawRectangle(pen, selection);
                    if (selected && !dragging) foreach (Point point in HandlePoints())
                    {
                        e.Graphics.FillEllipse(Brushes.White, point.X - 4, point.Y - 4, 8, 8);
                        e.Graphics.DrawEllipse(pen, point.X - 4, point.Y - 4, 8, 8);
                    }
                }
                string size = selection.Width + " × " + selection.Height;
                Size labelSize = TextRenderer.MeasureText(size, hintFont); labelSize.Width += 16; labelSize.Height += 8;
                Rectangle screen = LocalScreenBounds(selection.Location);
                int x = Math.Max(screen.Left, Math.Min(selection.Left, screen.Right - labelSize.Width));
                int y = selection.Top - labelSize.Height - 5; if (y < screen.Top) y = selection.Top + 7;
                e.Graphics.FillRectangle(Brushes.White, new Rectangle(new Point(x, y), labelSize));
                TextRenderer.DrawText(e.Graphics, size, hintFont, new Point(x + 8, y + 4), Theme.Ink);
            }
            else
            {
                Rectangle screen = LocalScreenBounds(PointToClient(Cursor.Position));
                string hint = recordingMode ? "拖动选择录屏区域，点击对勾开始 · Esc 取消" : "拖动选择截图区域 · Esc 取消";
                Size size = TextRenderer.MeasureText(hint, hintFont);
                using (var brush = new SolidBrush(Color.FromArgb(238, 25, 38, 58))) e.Graphics.FillRectangle(brush, screen.X + 24, screen.Y + 24, size.Width + 28, 44);
                TextRenderer.DrawText(e.Graphics, hint, hintFont, new Point(screen.X + 38, screen.Y + 37), Color.White);
            }
        }

        /// <summary>返回点所在显示器在桌面客户区的位置。</summary>
        private Rectangle LocalScreenBounds(Point point)
        {
            Rectangle bounds = Screen.FromPoint(PointToScreen(point)).Bounds;
            bounds.Offset(-desktopBounds.Left, -desktopBounds.Top); return bounds;
        }

        /// <summary>计算八个调整手柄。</summary>
        private Point[] HandlePoints()
        {
            int x = selection.Left, y = selection.Top, right = selection.Right, bottom = selection.Bottom;
            int middleX = x + selection.Width / 2, middleY = y + selection.Height / 2;
            return new[] { new Point(x, y), new Point(middleX, y), new Point(right, y), new Point(right, middleY), new Point(right, bottom), new Point(middleX, bottom), new Point(x, bottom), new Point(x, middleY) };
        }

        /// <summary>命中选区边角。</summary>
        private int HitHandle(Point point)
        {
            if (!selected) return -1;
            Point[] handles = HandlePoints();
            for (int i = 0; i < handles.Length; i++) if (Math.Abs(point.X - handles[i].X) <= HandleRadius && Math.Abs(point.Y - handles[i].Y) <= HandleRadius) return i;
            return -1;
        }

        /// <summary>开始调整选区或在选区内标注。</summary>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); if (dialogOpen) return;
            if (e.Button == MouseButtons.Right) { Cancel(); return; }
            if (e.Button != MouseButtons.Left) return;
            CommitText(); resizeHandle = HitHandle(e.Location);
            if (selected && resizeHandle < 0 && !selection.Contains(e.Location)) return;
            if (selected && resizeHandle < 0 && !recordingMode && tool != CaptureAction.Move)
            {
                if (tool == CaptureAction.Text) { BeginText(e.Location); return; }
                pending = new ImageMark { Kind = tool == CaptureAction.Rectangle ? MarkKind.Rectangle : tool == CaptureAction.Arrow ? MarkKind.Arrow : MarkKind.Mosaic, Start = e.Location, End = e.Location, Color = markColor, Width = 3F };
                Capture = true; return;
            }
            if (e.Clicks >= 2 && selected && resizeHandle < 0) { Confirm(); return; }
            anchor = e.Location; dragBounds = selection; moving = selected && resizeHandle < 0;
            allowed = recordingMode ? LocalScreenBounds(selected ? new Point(selection.Left + selection.Width / 2, selection.Top + selection.Height / 2) : anchor) : ClientRectangle;
            dragging = true; Capture = true; toolbar.Visible = false;
        }

        /// <summary>更新拖动预览，拖动中不重建大图缓存。</summary>
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pending != null) { pending.End = ClampToSelection(e.Location); Invalidate(); return; }
            if (!dragging)
            {
                int handle = HitHandle(e.Location);
                Cursor = handle < 0 ? (selected && selection.Contains(e.Location) && (recordingMode || tool == CaptureAction.Move) ? Cursors.SizeAll : tool == CaptureAction.Text ? Cursors.IBeam : Cursors.Cross)
                    : handle == 0 || handle == 4 ? Cursors.SizeNWSE : handle == 2 || handle == 6 ? Cursors.SizeNESW : handle == 1 || handle == 5 ? Cursors.SizeNS : Cursors.SizeWE;
                return;
            }
            int x = Math.Max(allowed.Left, Math.Min(allowed.Right, e.X)), y = Math.Max(allowed.Top, Math.Min(allowed.Bottom, e.Y));
            if (moving)
                selection = new Rectangle(Math.Max(allowed.Left, Math.Min(allowed.Right - dragBounds.Width, dragBounds.X + e.X - anchor.X)), Math.Max(allowed.Top, Math.Min(allowed.Bottom - dragBounds.Height, dragBounds.Y + e.Y - anchor.Y)), dragBounds.Width, dragBounds.Height);
            else if (resizeHandle >= 0)
            {
                int left = dragBounds.Left, top = dragBounds.Top, right = dragBounds.Right, bottom = dragBounds.Bottom;
                if (resizeHandle == 0 || resizeHandle == 6 || resizeHandle == 7) left = Math.Min(right - MinimumSelection, x);
                if (resizeHandle == 0 || resizeHandle == 1 || resizeHandle == 2) top = Math.Min(bottom - MinimumSelection, y);
                if (resizeHandle == 2 || resizeHandle == 3 || resizeHandle == 4) right = Math.Max(left + MinimumSelection, x);
                if (resizeHandle == 4 || resizeHandle == 5 || resizeHandle == 6) bottom = Math.Max(top + MinimumSelection, y);
                selection = Rectangle.FromLTRB(left, top, right, bottom);
            }
            else selection = Rectangle.FromLTRB(Math.Min(anchor.X, x), Math.Min(anchor.Y, y), Math.Max(anchor.X, x), Math.Max(anchor.Y, y));
            Invalidate();
        }

        /// <summary>释放鼠标后提交标注或选区，重新显示工具栏。</summary>
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); if (e.Button != MouseButtons.Left) return;
            Capture = false;
            if (pending != null)
            {
                pending.End = ClampToSelection(e.Location);
                if ((pending.Kind == MarkKind.Arrow && Math.Abs(pending.End.X - pending.Start.X) + Math.Abs(pending.End.Y - pending.Start.Y) >= 4) || (pending.Bounds.Width >= 2 && pending.Bounds.Height >= 2)) document.Add(pending);
                pending = null; RefreshHistory(); Invalidate(); return;
            }
            if (!dragging) return;
            dragging = moving = false; resizeHandle = -1; FinishSelection();
        }

        /// <summary>限制标注到图片范围。</summary>
        private Point ClampToSelection(Point point)
        {
            return new Point(Math.Max(selection.Left, Math.Min(selection.Right - 1, point.X)), Math.Max(selection.Top, Math.Min(selection.Bottom - 1, point.Y)));
        }

        /// <summary>完成选区并更新截图缓存。</summary>
        private void FinishSelection()
        {
            selected = selection.Width >= MinimumSelection && selection.Height >= MinimumSelection;
            if (!selected) selection = Rectangle.Empty;
            else
            {
                if (document != null) document.SetBounds(selection);
                SelectedBounds = new Rectangle(selection.X + desktopBounds.X, selection.Y + desktopBounds.Y, selection.Width, selection.Height);
                RefreshHistory(); PositionToolbar();
            }
            Invalidate();
        }

        /// <summary>工具栏优先放在选区下方，靠边时放到上方或屏幕内侧。</summary>
        private void PositionToolbar()
        {
            if (!selected) return;
            toolbar.Size = toolbar.GetPreferredSize(Size.Empty);
            Rectangle screen = LocalScreenBounds(new Point(selection.Left + selection.Width / 2, selection.Top + selection.Height / 2));
            int x = Math.Max(screen.Left + 8, Math.Min(selection.Right - toolbar.Width, screen.Right - toolbar.Width - 8));
            int y = selection.Bottom + 10;
            if (y + toolbar.Height > screen.Bottom - 8) y = selection.Top - toolbar.Height - 10;
            if (y < screen.Top + 8) y = Math.Max(screen.Top + 8, screen.Bottom - toolbar.Height - 12);
            toolbar.Location = new Point(x, y); toolbar.Visible = true; toolbar.BringToFront();
        }

        /// <summary>统一处理工具栏动作，对勾和保存执行各自独立的操作。</summary>
        private void Execute(CaptureAction action)
        {
            if (!selected || dragging || pending != null || dialogOpen) return;
            CommitText();
            if (action <= CaptureAction.Mosaic) { tool = action; toolbar.SelectTool(action); }
            else if (action == CaptureAction.Confirm) Confirm();
            else if (action == CaptureAction.Cancel) Cancel();
            else if (action == CaptureAction.Save) SaveScreenshot();
            else if (action == CaptureAction.Undo) { document.Undo(); RefreshHistory(); }
            else if (action == CaptureAction.Redo) { document.Redo(); RefreshHistory(); }
            else if (action == CaptureAction.Color)
            {
                dialogOpen = true;
                try { using (var dialog = new ColorDialog { Color = markColor, FullOpen = true }) if (dialog.ShowDialog(this) == DialogResult.OK) markColor = dialog.Color; }
                finally { dialogOpen = false; }
            }
            Invalidate();
        }

        /// <summary>同步撤销和重做按钮。</summary>
        private void RefreshHistory() { if (document != null) toolbar.UpdateHistory(document.CanUndo, document.CanRedo); }

        /// <summary>在选区内输入文字。</summary>
        private void BeginText(Point point)
        {
            textOrigin = point;
            textEditor = new TextBox
            {
                Multiline = true, WordWrap = false, AcceptsReturn = true, MaxLength = 2000,
                Font = new Font("Microsoft YaHei UI", 22, FontStyle.Bold, GraphicsUnit.Pixel), ForeColor = markColor,
                Bounds = new Rectangle(point.X, point.Y, Math.Max(50, Math.Min(280, selection.Right - point.X)), Math.Max(32, Math.Min(84, selection.Bottom - point.Y)))
            };
            Controls.Add(textEditor); textEditor.BringToFront(); textEditor.Focus();
        }

        /// <summary>把文字作为一个可撤销的标注提交。</summary>
        private void CommitText()
        {
            if (textEditor == null) return;
            string text = textEditor.Text; RemoveTextEditor();
            if (!string.IsNullOrWhiteSpace(text)) document.Add(new ImageMark { Kind = MarkKind.Text, Start = textOrigin, Text = text, Color = markColor, Width = 3F });
            RefreshHistory(); Invalidate();
        }

        /// <summary>释放文字控件及字体。</summary>
        private void RemoveTextEditor()
        {
            if (textEditor == null) return;
            var input = textEditor; textEditor = null; Controls.Remove(input); input.Font.Dispose(); input.Dispose();
        }

        /// <summary>截图对勾只复制；录屏对勾只返回确认区域，继续原有倒计时流程。</summary>
        private void Confirm()
        {
            if (!selected || dragging || pending != null || dialogOpen) return;
            CommitText();
            if (recordingMode) { DialogResult = DialogResult.OK; return; }
            try
            {
                Clipboard.SetImage(document.Rendered);
                ResultMessage = "截图已复制到剪贴板，可直接粘贴"; DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { ShowError(ex, "复制失败，剪贴板可能正被占用，请重试。"); }
        }

        /// <summary>每次保存都弹出文件位置选择，成功后关闭且不改变剪贴板。</summary>
        private void SaveScreenshot()
        {
            if (recordingMode || document == null) return;
            dialogOpen = true;
            try
            {
                using (var dialog = new SaveFileDialog
                {
                    Title = "保存截图", Filter = "PNG 图片 (*.png)|*.png", DefaultExt = "png", AddExtension = true,
                    InitialDirectory = Directory.Exists(settings.SaveDirectory) ? settings.SaveDirectory : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    FileName = "截图_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png"
                })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    document.Rendered.Save(dialog.FileName, ImageFormat.Png);
                    ResultMessage = "截图已保存到所选位置"; DialogResult = DialogResult.OK;
                }
            }
            catch (Exception ex) { ShowError(ex, "保存失败，请检查目录权限和磁盘空间后重试。"); }
            finally { dialogOpen = false; }
        }

        /// <summary>失败时保留选区和标注以便重试。</summary>
        private void ShowError(Exception exception, string message)
        {
            AppLog.Write(exception.ToString()); bool previous = dialogOpen; dialogOpen = true;
            try { MessageBox.Show(this, message, "轻截", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { dialogOpen = previous; }
        }

        /// <summary>取消时不复制、不创建文件。</summary>
        private void Cancel() { RemoveTextEditor(); ResultMessage = null; DialogResult = DialogResult.Cancel; }

        /// <summary>保留键盘操作，输入文字时 Enter 换行，Ctrl + Enter 完成文字。</summary>
        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (dialogOpen) return base.ProcessCmdKey(ref message, keyData);
            if (keyData == Keys.Escape)
            {
                if (textEditor != null) { RemoveTextEditor(); Invalidate(); } else Cancel(); return true;
            }
            if (textEditor != null)
            {
                if (keyData == (Keys.Control | Keys.Enter)) { CommitText(); return true; }
                if (keyData != (Keys.Control | Keys.S)) return base.ProcessCmdKey(ref message, keyData);
            }
            if (selected && !dragging && pending == null)
            {
                if (keyData == Keys.Enter || (!recordingMode && keyData == (Keys.Control | Keys.C))) { Confirm(); return true; }
                if (!recordingMode && keyData == (Keys.Control | Keys.S)) { CommitText(); SaveScreenshot(); return true; }
                if (!recordingMode && keyData == (Keys.Control | Keys.Z)) { Execute(CaptureAction.Undo); return true; }
                if (!recordingMode && keyData == (Keys.Control | Keys.Y)) { Execute(CaptureAction.Redo); return true; }
            }
            return base.ProcessCmdKey(ref message, keyData);
        }

        /// <summary>释放本次操作的位图和控件。</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing) { RemoveTextEditor(); if (document != null) document.Dispose(); desktop.Dispose(); hintFont.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
