using System;
using System.Runtime.InteropServices;

namespace LightCapture
{
    /// <summary>少量 Windows 原生接口，保持托盘和快捷键低占用。</summary>
    internal static class Native
    {
        /// <summary>系统快捷键消息。</summary>
        internal const int WmHotkey = 0x0312;
        /// <summary>显示器布局改变消息。</summary>
        internal const int WmDisplayChange = 0x007E;
        /// <summary>再次启动时唤醒已有实例的消息。</summary>
        internal static readonly uint WakeMessage = RegisterWindowMessage("LightCapture.Desktop.Show.v1");
        /// <summary>注册快捷键时忽略长按重复消息。</summary>
        internal const uint NoRepeat = 0x4000;
        /// <summary>从系统画面采集中排除本工具的控制窗口。</summary>
        internal const uint ExcludeFromCapture = 0x11;
        /// <summary>注册系统级快捷键。</summary>
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        /// <summary>解除本进程注册的快捷键。</summary>
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool UnregisterHotKey(IntPtr window, int id);
        /// <summary>设置窗口的系统采集属性。</summary>
        [DllImport("user32.dll")]
        internal static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);
        /// <summary>释放绘图生成的原生图标句柄。</summary>
        [DllImport("user32.dll")]
        internal static extern bool DestroyIcon(IntPtr icon);
        /// <summary>创建当前会话中唯一的自定义窗口消息。</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string name);
        /// <summary>向已有实例发送恢复窗口消息。</summary>
        [DllImport("user32.dll")]
        internal static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    }
}
