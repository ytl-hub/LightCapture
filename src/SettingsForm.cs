using System;
using System.Drawing;
using System.Windows.Forms;

namespace LightCapture
{
    /// <summary>保存目录、视频质量和全局快捷键设置。</summary>
    internal sealed class SettingsForm : Form
    {
        /// <summary>编辑中的配置副本。</summary>
        internal AppSettings Value { get; private set; }
        /// <summary>保存目录输入框。</summary>
        private readonly TextBox folder;
        /// <summary>截图快捷键输入。</summary>
        private readonly TextBox screenshot;
        /// <summary>录屏快捷键输入。</summary>
        private readonly TextBox record;
        /// <summary>帧率选择。</summary>
        private readonly ComboBox frameRate;
        /// <summary>硬件编码选项。</summary>
        private readonly CheckBox hardware;
        /// <summary>输出分辨率限制。</summary>
        private readonly CheckBox limit;
        /// <summary>鼠标显示选项。</summary>
        private readonly CheckBox cursor;

        /// <summary>以副本建立设置窗口。</summary>
        internal SettingsForm(AppSettings current)
        {
            Value = current.Copy(); Theme.Apply(this); Text = "轻截 - 设置";
            ClientSize = new Size(540, 470); FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; StartPosition = FormStartPosition.CenterParent;
            Controls.Add(Theme.Label("录屏目录 / 截图默认位置", 24, 16, 460, 26, 10, Theme.Ink));
            folder = new TextBox { Bounds = new Rectangle(24, 48, 400, 28), Text = Value.SaveDirectory };
            var browse = Theme.Button("浏览", 436, 45, 80, 32, false); browse.Click += Browse;
            Controls.Add(folder); Controls.Add(browse);
            Controls.Add(Theme.Label("录屏自动保存在此；截图每次保存都可另选位置。", 24, 80, 492, 24, 8, Theme.Muted));
            Controls.Add(Theme.Label("截图快捷键", 24, 96, 140, 28, 9, Theme.Ink));
            screenshot = new TextBox { Bounds = new Rectangle(180, 96, 336, 28), ReadOnly = true, BackColor = Color.White, Text = AppSettings.HotkeyText(Value.ScreenshotKey, Value.ScreenshotModifiers) };
            screenshot.KeyDown += CaptureScreenshotKey; Controls.Add(screenshot);
            Controls.Add(Theme.Label("开始 / 停止录屏", 24, 138, 150, 28, 9, Theme.Ink));
            record = new TextBox { Bounds = new Rectangle(180, 138, 336, 28), ReadOnly = true, BackColor = Color.White, Text = AppSettings.HotkeyText(Value.RecordKey, Value.RecordModifiers) };
            record.KeyDown += CaptureRecordKey; Controls.Add(record);
            Controls.Add(Theme.Label("点击输入框后按下新组合键，至少包含 Ctrl / Alt / Shift。", 24, 176, 492, 24, 8, Theme.Muted));
            Controls.Add(Theme.Label("录制帧率", 24, 216, 140, 28, 9, Theme.Ink));
            frameRate = new ComboBox { Bounds = new Rectangle(180, 216, 336, 28), DropDownStyle = ComboBoxStyle.DropDownList };
            frameRate.Items.AddRange(new object[] { "15 FPS · 更省资源", "30 FPS · 更流畅" }); frameRate.SelectedIndex = Value.FrameRate == 15 ? 0 : 1; Controls.Add(frameRate);
            hardware = new CheckBox { Text = "优先使用硬件编码", Checked = Value.HardwareEncoding, Bounds = new Rectangle(24, 260, 250, 28) };
            limit = new CheckBox { Text = "输出不超过 1920 × 1080，保持比例", Checked = Value.LimitTo1080p, Bounds = new Rectangle(24, 294, 470, 28) };
            cursor = new CheckBox { Text = "录屏中显示鼠标指针", Checked = Value.IncludeCursor, Bounds = new Rectangle(24, 328, 470, 28) };
            Controls.Add(hardware); Controls.Add(limit); Controls.Add(cursor);
            var save = Theme.Button("保存设置", 396, 388, 120, 36, true); save.Click += Save;
            var cancel = Theme.Button("取消", 286, 388, 98, 36, false); cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(save); Controls.Add(cancel); CancelButton = cancel;
            // 下移快捷键及视频设置，为保存行为说明留出空间。
            foreach (Control control in Controls) if (control.Top >= 96) control.Top += 24;
        }

        /// <summary>选择保存目录。</summary>
        private void Browse(object sender, EventArgs e)
        {
            using (var dialog = new FolderBrowserDialog { Description = "选择截图和录屏保存目录", SelectedPath = folder.Text })
                if (dialog.ShowDialog(this) == DialogResult.OK) folder.Text = dialog.SelectedPath;
        }

        /// <summary>提取允许的修饰键位掩码。</summary>
        private static uint Modifiers(KeyEventArgs e) { return (uint)((e.Alt ? 1 : 0) | (e.Control ? 2 : 0) | (e.Shift ? 4 : 0)); }

        /// <summary>录入截图快捷键。</summary>
        private void CaptureScreenshotKey(object sender, KeyEventArgs e)
        {
            e.SuppressKeyPress = true;
            if (!AppSettings.ValidKey((int)e.KeyCode, Modifiers(e))) return;
            Value.ScreenshotKey = (int)e.KeyCode; Value.ScreenshotModifiers = Modifiers(e);
            screenshot.Text = AppSettings.HotkeyText(Value.ScreenshotKey, Value.ScreenshotModifiers);
        }

        /// <summary>录入录屏快捷键。</summary>
        private void CaptureRecordKey(object sender, KeyEventArgs e)
        {
            e.SuppressKeyPress = true;
            if (!AppSettings.ValidKey((int)e.KeyCode, Modifiers(e))) return;
            Value.RecordKey = (int)e.KeyCode; Value.RecordModifiers = Modifiers(e);
            record.Text = AppSettings.HotkeyText(Value.RecordKey, Value.RecordModifiers);
        }

        /// <summary>校验设置，由主窗体验证快捷键占用后统一持久化。</summary>
        private void Save(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(folder.Text) || !System.IO.Path.IsPathRooted(folder.Text)) { MessageBox.Show(this, "请选择完整的保存目录。", "轻截"); return; }
            if (Value.ScreenshotKey == Value.RecordKey && Value.ScreenshotModifiers == Value.RecordModifiers) { MessageBox.Show(this, "截图和录屏不能使用相同的快捷键。", "轻截"); return; }
            Value.SaveDirectory = folder.Text.Trim(); Value.FrameRate = frameRate.SelectedIndex == 0 ? 15 : 30;
            Value.HardwareEncoding = hardware.Checked; Value.LimitTo1080p = limit.Checked; Value.IncludeCursor = cursor.Checked;
            DialogResult = DialogResult.OK;
        }

        /// <summary>释放窗口图标。</summary>
        protected override void Dispose(bool disposing) { if (disposing && Icon != null) Icon.Dispose(); base.Dispose(disposing); }
    }
}
