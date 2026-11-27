using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LightCapture
{
    /// <summary>免费开源、作者及许可说明，只在用户主动打开时显示。</summary>
    internal sealed class AboutForm : Form
    {
        /// <summary>由作者确认的公开署名。</summary>
        private const string AuthorName = "古熏儿";
        /// <summary>建立关于窗口，展示随包许可证入口。</summary>
        internal AboutForm()
        {
            Theme.Apply(this); Text = "轻截 - 关于";
            ClientSize = new Size(700, 440); FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Controls.Add(Theme.Label("轻截 · 免费开源", 28, 24, 640, 48, 23, Theme.Ink));
            Controls.Add(Theme.Label("版本 " + Application.ProductVersion + "  ·  作者：" + AuthorName, 30, 84, 640, 28, 10, Theme.Muted));
            Controls.Add(Theme.Label("截图、标注、录屏，全部功能免费使用。", 30, 138, 640, 32, 12, Theme.Ink));
            Controls.Add(Theme.Label("无需登录，没有广告或付费解锁。\r\n截图、录屏和声音仅保存在本机，不上传屏幕内容。", 30, 184, 640, 64, 10, Theme.Muted));
            Controls.Add(Theme.Label("项目代码采用 MIT 许可证。\r\n第三方组件遵循各自许可，详见随包说明。", 30, 264, 640, 62, 10, Theme.Muted));
            var license = Theme.Button("查看许可证", 30, 366, 150, 36, false);
            license.Click += delegate { OpenLocalFile("LICENSE.txt"); }; Controls.Add(license);
            var notices = Theme.Button("第三方组件说明", 194, 366, 166, 36, false);
            notices.Click += delegate { OpenLocalFile("第三方组件说明.txt"); }; Controls.Add(notices);
            var close = Theme.Button("关闭", 550, 366, 120, 36, true);
            close.DialogResult = DialogResult.Cancel; Controls.Add(close); CancelButton = close;
        }

        /// <summary>仅在点击时交给系统查看随包文档。</summary>
        private void OpenLocalFile(string relativePath)
        {
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath);
                if (!File.Exists(path)) throw new FileNotFoundException("随包文件缺失。", path);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AppLog.Write(ex.ToString());
                MessageBox.Show(this, "文件暂时无法打开，请在解压目录中查看，或重新解压完整程序包。", "轻截", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>关闭窗口时释放独立的窗口图标。</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (Icon != null) Icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
