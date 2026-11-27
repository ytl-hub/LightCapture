using System;
using System.Drawing;
using System.Windows.Forms;

namespace LightCapture
{
    /// <summary>录制时始终可见的控制条，提供明确的录制状态和停止入口。</summary>
    internal sealed class RecordBar : Form
    {
        /// <summary>状态和时长文本。</summary>
        private readonly Label duration;
        /// <summary>暂停按钮。</summary>
        private readonly Button pause;
        /// <summary>停止按钮。</summary>
        private readonly Button stop;

        /// <summary>创建小型录制控制条。</summary>
        internal RecordBar(Action pauseAction, Action stopAction)
        {
            Theme.Apply(this); Text = "轻截 - 正在录屏"; ShowInTaskbar = false; TopMost = true;
            FormBorderStyle = FormBorderStyle.FixedToolWindow; ControlBox = false;
            ClientSize = new Size(340, 64); StartPosition = FormStartPosition.Manual;
            var area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - 24, area.Top + 24);
            duration = Theme.Label("正在准备…", 16, 12, 140, 40, 10, Theme.Red);
            pause = Theme.Button("暂停", 164, 14, 74, 36, false); pause.Click += delegate { pauseAction(); };
            stop = Theme.Button("停止", 248, 14, 76, 36, true); stop.BackColor = Theme.Red; stop.Click += delegate { stopAction(); };
            Controls.Add(duration); Controls.Add(pause); Controls.Add(stop);
        }

        /// <summary>让 Windows 的屏幕采集排除此控制条，仍保留用户可见状态。</summary>
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.SetWindowDisplayAffinity(Handle, Native.ExcludeFromCapture); }

        /// <summary>同步实际录制状态。</summary>
        internal void UpdateState(RecordingService service)
        {
            bool recording = service.State == RecordingState.Recording, paused = service.State == RecordingState.Paused;
            duration.Text = service.State == RecordingState.Starting ? "正在准备…" : service.State == RecordingState.Finishing ? "正在保存…" : (paused ? "已暂停  " : "●  ") + service.Elapsed.ToString(@"hh\:mm\:ss");
            pause.Text = paused ? "继续" : "暂停"; pause.Enabled = recording || paused;
            stop.Enabled = recording || paused;
        }

        /// <summary>释放窗口图标。</summary>
        protected override void Dispose(bool disposing) { if (disposing && Icon != null) Icon.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>录屏前可取消的三秒倒计时。</summary>
    internal sealed class CountdownForm : Form
    {
        /// <summary>倒计时数字。</summary>
        private readonly Label number;
        /// <summary>用户是否取消。</summary>
        internal bool Cancelled { get; private set; }

        /// <summary>显示明确的录屏前提示。</summary>
        internal CountdownForm()
        {
            Theme.Apply(this); Text = "轻截 - 准备录屏"; TopMost = true; FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ClientSize = new Size(260, 152); KeyPreview = true;
            number = Theme.Label("3", 0, 16, 260, 66, 32, Theme.Accent); number.TextAlign = ContentAlignment.MiddleCenter;
            var caption = Theme.Label("即将开始录屏 · Esc 取消", 0, 100, 260, 30, 10, Theme.Muted); caption.TextAlign = ContentAlignment.MiddleCenter;
            Controls.Add(number); Controls.Add(caption);
        }
        /// <summary>更新剩余秒数。</summary>
        internal void SetNumber(int value) { number.Text = value.ToString(); }
        /// <summary>接受取消键。</summary>
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); base.OnKeyDown(e); }
        /// <summary>记录关闭动作，调用方据此取消录屏。</summary>
        protected override void OnFormClosing(FormClosingEventArgs e) { Cancelled = true; base.OnFormClosing(e); }
        /// <summary>释放图标。</summary>
        protected override void Dispose(bool disposing) { if (disposing && Icon != null) Icon.Dispose(); base.Dispose(disposing); }
    }
}
