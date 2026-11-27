using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace LightCapture
{
    /// <summary>轻截的程序入口。</summary>
    internal static class Program
    {
        /// <summary>初始化界面，并限制为当前用户单实例运行。</summary>
        [STAThread]
        private static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, "Local\\LightCapture.Desktop.v1", out created))
            {
                if (!created)
                {
                    Native.PostMessage(new IntPtr(0xFFFF), Native.WakeMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
                {
                    AppLog.Write(e.Exception.ToString());
                    MessageBox.Show("操作未完成，请重试。诊断信息已保存在设置目录。", "轻截", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                };
                try { Application.Run(new MainForm()); }
                catch (Exception ex)
                {
                    AppLog.Write(ex.ToString());
                    MessageBox.Show("轻截启动失败，请重新解压完整程序包，并确认系统为 Windows 10/11 64 位且已安装 .NET Framework 4.8。", "轻截");
                }
            }
        }
    }

    /// <summary>仅在出错时写入有上限的本地诊断文件。</summary>
    internal static class AppLog
    {
        /// <summary>保存诊断信息，不采集图片、声音或屏幕内容。</summary>
        internal static void Write(string message)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.DataDirectory);
                string path = Path.Combine(AppSettings.DataDirectory, "diagnostics.log");
                if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024) File.WriteAllText(path, "");
                File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine);
            }
            catch { /* 诊断失败不能阻断截图或退出。 */ }
        }
    }
}
