using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LightCapture
{
    /// <summary>独立工具主窗口与托盘生命周期。</summary>
    internal sealed class MainForm : Form
    {
        /// <summary>截图快捷键编号。</summary>
        private const int ScreenshotHotkey = 1;
        /// <summary>录屏快捷键编号。</summary>
        private const int RecordHotkey = 2;
        /// <summary>当前配置。</summary>
        private AppSettings settings;
        /// <summary>录制服务。</summary>
        private readonly RecordingService recording;
        /// <summary>托盘图标。</summary>
        private readonly NotifyIcon tray;
        /// <summary>普通状态图标。</summary>
        private readonly Icon idleIcon;
        /// <summary>录制状态图标。</summary>
        private readonly Icon recordingIcon;
        /// <summary>只在录制期间运行的状态计时器。</summary>
        private readonly Timer timer;
        /// <summary>帧率外的低频磁盘检查计数。</summary>
        private int ticks;
        /// <summary>屏幕选择列表。</summary>
        private readonly ComboBox displays;
        /// <summary>区域录屏选项。</summary>
        private readonly RadioButton region;
        /// <summary>系统声音选项。</summary>
        private readonly CheckBox systemAudio;
        /// <summary>麦克风选项。</summary>
        private readonly CheckBox microphone;
        /// <summary>截图操作区。</summary>
        private readonly Panel screenshotCard;
        /// <summary>录屏操作区。</summary>
        private readonly Panel recordCard;
        /// <summary>录屏按钮。</summary>
        private readonly Button recordButton;
        /// <summary>设置按钮。</summary>
        private readonly Button settingsButton;
        /// <summary>免费开源与作者许可说明入口。</summary>
        private readonly Button aboutButton;
        /// <summary>保存目录说明。</summary>
        private readonly Label folderLabel;
        /// <summary>状态说明。</summary>
        private readonly Label status;
        /// <summary>截图快捷键提示。</summary>
        private readonly Label screenshotHint;
        /// <summary>录屏快捷键提示。</summary>
        private readonly Label recordingHint;
        /// <summary>录制控制条。</summary>
        private RecordBar bar;
        /// <summary>是否正在框选或编辑，防止快捷键重入。</summary>
        private bool preparing;
        /// <summary>是否已经申请退出。</summary>
        private bool exitRequested;
        /// <summary>当前操作是否已经允许窗口销毁。</summary>
        private bool allowExit;
        /// <summary>是否已经完成首次显示。</summary>
        private bool initialized;

        /// <summary>建立本地工具界面；此阶段不分配录制设备。</summary>
        internal MainForm()
        {
            settings = AppSettings.Load(); Theme.Apply(this);
            Text = "轻截 · 截图与录屏"; ClientSize = new Size(620, 610);
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
            Controls.Add(Theme.Label("轻截", 28, 18, 160, 46, 25, Theme.Ink));
            Controls.Add(Theme.Label("截图、标注、录屏。一处完成。", 30, 66, 460, 26, 10, Theme.Muted));
            aboutButton = Theme.Button("关于轻截", 480, 32, 112, 30, false); aboutButton.Click += ShowAbout; Controls.Add(aboutButton);
            Controls.Add(Theme.Label("目标屏幕", 30, 112, 100, 28, 9, Theme.Muted));
            displays = new ComboBox { Bounds = new Rectangle(134, 112, 456, 28), DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = "Label" };
            Controls.Add(displays); RefreshDisplays();

            screenshotCard = new Panel { Bounds = new Rectangle(28, 160, 564, 136), BackColor = Color.White };
            screenshotCard.Controls.Add(Theme.Label("截取画面", 18, 12, 220, 30, 13, Theme.Ink));
            screenshotHint = Theme.Label("", 18, 44, 320, 24, 9, Theme.Muted); screenshotCard.Controls.Add(screenshotHint);
            var areaShot = Theme.Button("框选截图", 18, 84, 250, 36, true); areaShot.Click += async delegate { await TakeScreenshot(false); };
            var screenShot = Theme.Button("全屏截图", 280, 84, 266, 36, false); screenShot.Click += async delegate { await TakeScreenshot(true); };
            screenshotCard.Controls.Add(areaShot); screenshotCard.Controls.Add(screenShot); Controls.Add(screenshotCard);

            recordCard = new Panel { Bounds = new Rectangle(28, 312, 564, 164), BackColor = Color.White };
            recordCard.Controls.Add(Theme.Label("录制屏幕", 18, 10, 220, 30, 13, Theme.Ink));
            recordingHint = Theme.Label("", 248, 14, 298, 24, 9, Theme.Muted); recordingHint.TextAlign = ContentAlignment.MiddleRight; recordCard.Controls.Add(recordingHint);
            region = new RadioButton { Text = "框选区域", Checked = true, Bounds = new Rectangle(18, 52, 120, 28) };
            var full = new RadioButton { Text = "整个屏幕", Bounds = new Rectangle(154, 52, 120, 28) };
            systemAudio = new CheckBox { Text = "系统声音", Checked = settings.SystemAudio, Bounds = new Rectangle(304, 52, 120, 28) };
            microphone = new CheckBox { Text = "麦克风", Checked = settings.Microphone, Bounds = new Rectangle(434, 52, 112, 28) };
            recordCard.Controls.Add(region); recordCard.Controls.Add(full); recordCard.Controls.Add(systemAudio); recordCard.Controls.Add(microphone);
            recordButton = Theme.Button("开始录屏", 18, 102, 528, 42, true); recordButton.Click += async delegate { await ToggleRecording(); };
            recordCard.Controls.Add(recordButton); Controls.Add(recordCard);

            folderLabel = Theme.Label("", 30, 488, 390, 24, 8, Theme.Muted); folderLabel.AutoEllipsis = true;
            var open = Theme.Button("打开目录", 432, 492, 160, 34, false); open.Click += delegate { OpenFolder(); };
            Controls.Add(Theme.Label("截图：对勾复制 · 点击保存时选择位置", 30, 516, 390, 24, 8, Theme.Muted));
            settingsButton = Theme.Button("快捷键 / 保存位置", 432, 558, 160, 34, false); settingsButton.Click += EditSettings;
            status = Theme.Label("就绪 · 关闭窗口后保留在托盘", 30, 552, 390, 42, 9, Theme.Muted);
            Controls.Add(folderLabel); Controls.Add(open); Controls.Add(settingsButton); Controls.Add(status);

            recording = new RecordingService(delegate(Action action) { if (!IsDisposed && IsHandleCreated) BeginInvoke(action); });
            recording.Changed += UpdateRecording; recording.Finished += RecordingFinished;
            timer = new Timer { Interval = 1000 }; timer.Tick += Tick;
            idleIcon = Theme.CreateIcon(false); recordingIcon = Theme.CreateIcon(true);
            var menu = new ContextMenuStrip();
            menu.Items.Add("打开轻截", null, delegate { RestoreWindow(); });
            menu.Items.Add("框选截图", null, async delegate { await TakeScreenshot(false); });
            menu.Items.Add("开始 / 停止录屏", null, async delegate { await ToggleRecording(); });
            menu.Items.Add("打开保存目录", null, delegate { OpenFolder(); }); menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("关于轻截", null, ShowAbout);
            menu.Items.Add("退出轻截", null, delegate { ExitApplication(); });
            tray = new NotifyIcon { Icon = idleIcon, Text = "轻截 · 截图与录屏", ContextMenuStrip = menu, Visible = true };
            tray.DoubleClick += delegate { RestoreWindow(); };
            UpdateSettingsText();
        }

        /// <summary>在创建窗口句柄后注册快捷键。</summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e); if (initialized) return; initialized = true;
            if (!RegisterHotkeys(settings)) status.Text = "快捷键被占用，可在设置中更换；按钮仍可使用。";
        }

        /// <summary>刷新显示器，不持久化易变化的显示器编号。</summary>
        private void RefreshDisplays()
        {
            displays.Items.Clear(); int index = 1;
            foreach (Screen screen in Screen.AllScreens) displays.Items.Add(new DisplayChoice { Screen = screen, Label = "屏幕 " + index++ + (screen.Primary ? " · 主屏" : "") + "  " + screen.Bounds.Width + " × " + screen.Bounds.Height });
            if (displays.Items.Count > 0) displays.SelectedIndex = 0;
        }

        /// <summary>取当前选择的屏幕。</summary>
        private Screen SelectedScreen() { var choice = displays.SelectedItem as DisplayChoice; return choice == null ? Screen.PrimaryScreen : choice.Screen; }

        /// <summary>截图和标注都在选区完成；托盘快捷键调用后不弹回主窗口抢占粘贴焦点。</summary>
        private async Task TakeScreenshot(bool full)
        {
            if (preparing || recording.IsBusy) return;
            preparing = true; bool restoreMain = Visible && ContainsFocus;
            try
            {
                Rectangle bounds = SelectedScreen().Bounds; Hide(); await Task.Delay(200);
                using (var selection = new SelectionForm(false, settings, full ? bounds : Rectangle.Empty))
                {
                    if (selection.ShowDialog() == DialogResult.OK && !string.IsNullOrEmpty(selection.ResultMessage)) status.Text = selection.ResultMessage;
                }
            }
            catch (Exception ex) { ShowError(ex, "截图未完成，请重试。若屏幕布局发生变化，请重新打开轻截。"); }
            finally { preparing = false; if (restoreMain) RestoreWindow(); }
        }

        /// <summary>同一入口处理开始和停止，快捷键在录制期间始终用于停止。</summary>
        private async Task ToggleRecording()
        {
            if (recording.IsBusy) { recording.Stop(); return; }
            if (preparing) return;
            preparing = true; bool started = false;
            try
            {
                settings.SystemAudio = systemAudio.Checked; settings.Microphone = microphone.Checked; settings.Save();
                Rectangle bounds = SelectedScreen().Bounds; bool chooseRegion = region.Checked;
                Hide(); await Task.Delay(200);
                using (var selection = new SelectionForm(true, settings, chooseRegion ? Rectangle.Empty : bounds))
                {
                    if (selection.ShowDialog() != DialogResult.OK) return;
                    bounds = selection.SelectedBounds;
                }
                using (var countdown = new CountdownForm())
                {
                    countdown.Show();
                    for (int n = 3; n >= 1; n--)
                    {
                        if (countdown.Cancelled) return;
                        countdown.SetNumber(n); await Task.Delay(1000);
                    }
                    if (countdown.Cancelled) return;
                    countdown.Close();
                }
                await Task.Delay(150);
                bar = new RecordBar(delegate { recording.TogglePause(); }, delegate { recording.Stop(); }); bar.Show();
                recording.Start(bounds, settings); started = true;
            }
            catch (InvalidOperationException ex) { ShowError(ex, ex.Message); }
            catch (Exception ex) { ShowError(ex, "无法开始录屏。请检查保存目录和音频设备，或在设置中关闭硬件编码后重试。"); }
            finally
            {
                preparing = false;
                if (!started) { if (bar != null) { bar.Close(); bar.Dispose(); bar = null; } RestoreWindow(); }
            }
        }

        /// <summary>录制时锁定设备配置，主界面保留停止入口。</summary>
        private void UpdateRecording()
        {
            bool busy = recording.IsBusy;
            screenshotCard.Enabled = !busy; settingsButton.Enabled = !busy; aboutButton.Enabled = !busy; displays.Enabled = !busy;
            foreach (Control control in recordCard.Controls) if (control != recordButton && !(control is Label)) control.Enabled = !busy;
            recordButton.Text = busy ? "停止并保存" : "开始录屏";
            recordButton.Enabled = recording.State != RecordingState.Finishing && recording.State != RecordingState.Starting;
            tray.Icon = busy ? recordingIcon : idleIcon;
            tray.Text = busy ? "轻截 · 录屏进行中" : "轻截 · 截图与录屏";
            if (busy) timer.Start(); else timer.Stop();
            if (bar != null) bar.UpdateState(recording);
            if (busy) status.Text = recording.State == RecordingState.Finishing ? "正在保存视频，请稍候…" : "录屏进行中 · 使用快捷键可随时停止";
        }

        /// <summary>每秒仅更新状态，十秒检查一次磁盘余量。</summary>
        private void Tick(object sender, EventArgs e)
        {
            if (bar != null) bar.UpdateState(recording);
            if (recording.State == RecordingState.Recording || recording.State == RecordingState.Paused)
                status.Text = (recording.State == RecordingState.Paused ? "已暂停  " : "录制中  ") + recording.Elapsed.ToString(@"hh\:mm\:ss") + "  ·  " + (recording.FileSize() / 1048576.0).ToString("F1") + " MB";
            if (++ticks % 10 == 0 && recording.IsBusy && recording.LowDiskSpace()) { recording.Stop(); tray.ShowBalloonTip(4000, "磁盘空间不足", "已自动停止录制，正在保存视频。", ToolTipIcon.Warning); }
        }

        /// <summary>视频封装完成后恢复界面，必要时完成退出。</summary>
        private void RecordingFinished(string path, string error)
        {
            if (bar != null) { bar.Close(); bar.Dispose(); bar = null; }
            timer.Stop();
            status.Text = path == null ? "录屏未完成，请重试。" : "视频已保存 · 点击「打开目录」查看";
            if (error != null) { RestoreWindow(); MessageBox.Show(this, error, "轻截", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            else if (!exitRequested) { RestoreWindow(); tray.ShowBalloonTip(3000, "录屏已保存", Path.GetFileName(path), ToolTipIcon.Info); }
            if (exitRequested) { allowExit = true; Close(); }
        }

        /// <summary>设置期间释放本程序快捷键，允许在输入框中录入原组合键。</summary>
        private void EditSettings(object sender, EventArgs e)
        {
            if (recording.IsBusy || preparing) return;
            preparing = true; UnregisterHotkeys();
            try
            {
                using (var dialog = new SettingsForm(settings))
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        if (!RegisterHotkeys(dialog.Value))
                        {
                            UnregisterHotkeys(); MessageBox.Show(this, "快捷键已被其它程序占用，设置没有保存，请换一组快捷键。", "轻截");
                        }
                        else
                        {
                            dialog.Value.Save(); settings = dialog.Value; UpdateSettingsText();
                        }
                    }
                }
            }
            catch (Exception ex) { ShowError(ex, "设置保存失败，请重试。"); }
            finally { UnregisterHotkeys(); RegisterHotkeys(settings); preparing = false; }
        }

        /// <summary>主动查看说明，复用操作锁以防模态窗口期间启动截图或录屏。</summary>
        private void ShowAbout(object sender, EventArgs e)
        {
            if (recording.IsBusy || preparing) return;
            preparing = true;
            try { using (var dialog = new AboutForm()) dialog.ShowDialog(this); }
            finally { preparing = false; }
        }

        /// <summary>更新保存位置和快捷键说明。</summary>
        private void UpdateSettingsText()
        {
            folderLabel.Text = "录屏保存到：" + settings.SaveDirectory;
            screenshotHint.Text = AppSettings.HotkeyText(settings.ScreenshotKey, settings.ScreenshotModifiers) + "  ·  选区内直接标注";
            recordingHint.Text = AppSettings.HotkeyText(settings.RecordKey, settings.RecordModifiers) + "  开始 / 停止";
        }

        /// <summary>尝试注册两组快捷键，任一失败时返回失败。</summary>
        private bool RegisterHotkeys(AppSettings value)
        {
            bool first = Native.RegisterHotKey(Handle, ScreenshotHotkey, value.ScreenshotModifiers | Native.NoRepeat, (uint)value.ScreenshotKey);
            bool second = Native.RegisterHotKey(Handle, RecordHotkey, value.RecordModifiers | Native.NoRepeat, (uint)value.RecordKey);
            return first && second;
        }

        /// <summary>释放快捷键注册。</summary>
        private void UnregisterHotkeys() { Native.UnregisterHotKey(Handle, ScreenshotHotkey); Native.UnregisterHotKey(Handle, RecordHotkey); }

        /// <summary>处理全局快捷键与显示器布局改变。</summary>
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == Native.WmHotkey)
            {
                if (message.WParam.ToInt32() == ScreenshotHotkey) BeginInvoke(new Action(async delegate { await TakeScreenshot(false); }));
                else if (message.WParam.ToInt32() == RecordHotkey) BeginInvoke(new Action(async delegate { await ToggleRecording(); }));
            }
            if (message.Msg == Native.WmDisplayChange && initialized && !recording.IsBusy) BeginInvoke(new Action(RefreshDisplays));
            if ((uint)message.Msg == Native.WakeMessage && !preparing) RestoreWindow();
            base.WndProc(ref message);
        }

        /// <summary>显示主窗口。</summary>
        private void RestoreWindow() { if (IsDisposed || allowExit) return; Show(); WindowState = FormWindowState.Normal; Activate(); }

        /// <summary>打开输出目录。</summary>
        private void OpenFolder()
        {
            try { Directory.CreateDirectory(settings.SaveDirectory); Process.Start(new ProcessStartInfo(settings.SaveDirectory) { UseShellExecute = true }); }
            catch (Exception ex) { ShowError(ex, "目录暂时无法打开，请在设置中选择其它保存位置。"); }
        }

        /// <summary>错误细节仅写本地日志。</summary>
        private void ShowError(Exception exception, string message) { AppLog.Write(exception.ToString()); RestoreWindow(); MessageBox.Show(this, message, "轻截", MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        /// <summary>显式退出时先完成正在录制的视频。</summary>
        private void ExitApplication()
        {
            if (preparing) return;
            if (recording.IsBusy)
            {
                if (MessageBox.Show("正在录屏，停止并保存后退出？", "轻截", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                exitRequested = true; recording.Stop(); return;
            }
            allowExit = true; Close();
        }

        /// <summary>关闭按钮进入托盘，不打断录屏。</summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!allowExit && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            else if (recording.IsBusy && !allowExit) { exitRequested = true; recording.Stop(); e.Cancel = true; }
            base.OnFormClosing(e);
        }

        /// <summary>退出时释放托盘、计时器、快捷键和录制资源。</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UnregisterHotkeys(); timer.Dispose(); recording.Dispose();
                tray.Visible = false; tray.ContextMenuStrip.Dispose(); tray.Dispose();
                idleIcon.Dispose(); recordingIcon.Dispose(); if (Icon != null) Icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>显示器列表项。</summary>
    internal sealed class DisplayChoice
    {
        /// <summary>实际显示器。</summary>
        public Screen Screen { get; set; }
        /// <summary>用户可读的分辨率说明。</summary>
        public string Label { get; set; }
    }
}
