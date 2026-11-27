using System;
using System.IO;
using System.Xml.Serialization;
using System.Windows.Forms;

namespace LightCapture
{
    /// <summary>兼容缺失字段的本地配置，解压目录只读时也可以使用。</summary>
    public sealed class AppSettings
    {
        /// <summary>当前用户的配置与诊断目录。</summary>
        public static string DataDirectory { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LightCapture"); } }
        /// <summary>录屏自动保存目录，同时用作截图保存对话框的默认位置。</summary>
        public string SaveDirectory { get; set; }
        /// <summary>截图快捷键的主键。</summary>
        public int ScreenshotKey { get; set; }
        /// <summary>开始或停止录屏的主键。</summary>
        public int RecordKey { get; set; }
        /// <summary>截图快捷键修饰键，默认 Ctrl + Shift。</summary>
        public uint ScreenshotModifiers { get; set; }
        /// <summary>录屏快捷键修饰键，默认 Ctrl + Shift。</summary>
        public uint RecordModifiers { get; set; }
        /// <summary>是否采集系统播放的声音。</summary>
        public bool SystemAudio { get; set; }
        /// <summary>是否采集默认麦克风，默认关闭。</summary>
        public bool Microphone { get; set; }
        /// <summary>目标视频帧率。</summary>
        public int FrameRate { get; set; }
        /// <summary>是否优先使用系统硬件编码器。</summary>
        public bool HardwareEncoding { get; set; }
        /// <summary>限制输出尺寸以降低录屏资源占用。</summary>
        public bool LimitTo1080p { get; set; }
        /// <summary>是否在录屏中显示鼠标。</summary>
        public bool IncludeCursor { get; set; }

        /// <summary>旧配置缺失字段时保留这些默认值。</summary>
        public AppSettings()
        {
            SaveDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "轻截");
            ScreenshotKey = (int)Keys.D1;
            RecordKey = (int)Keys.D2;
            ScreenshotModifiers = RecordModifiers = 6;
            SystemAudio = true;
            Microphone = false;
            FrameRate = 30;
            HardwareEncoding = true;
            LimitTo1080p = true;
            IncludeCursor = true;
        }

        /// <summary>读取配置；损坏时保留原文件并使用默认值。</summary>
        public static AppSettings Load()
        {
            string path = Path.Combine(DataDirectory, "settings.xml");
            try
            {
                if (!File.Exists(path)) return new AppSettings();
                using (var reader = new StreamReader(path))
                {
                    var value = (AppSettings)new XmlSerializer(typeof(AppSettings)).Deserialize(reader);
                    if (string.IsNullOrWhiteSpace(value.SaveDirectory)) value.SaveDirectory = new AppSettings().SaveDirectory;
                    if (value.FrameRate != 15 && value.FrameRate != 30) value.FrameRate = 30;
                    if (!ValidKey(value.ScreenshotKey, value.ScreenshotModifiers) || !ValidKey(value.RecordKey, value.RecordModifiers) ||
                        (value.ScreenshotKey == value.RecordKey && value.ScreenshotModifiers == value.RecordModifiers))
                    {
                        value.ScreenshotKey = (int)Keys.D1; value.RecordKey = (int)Keys.D2;
                        value.ScreenshotModifiers = value.RecordModifiers = 6;
                    }
                    return value;
                }
            }
            catch (Exception ex) { AppLog.Write(ex.ToString()); return new AppSettings(); }
        }

        /// <summary>校验允许的快捷键，避免无修饰键抢占普通输入。</summary>
        internal static bool ValidKey(int key, uint modifiers)
        {
            return ((key >= 0x30 && key <= 0x39) || (key >= 0x41 && key <= 0x5A) || (key >= 0x70 && key <= 0x7B)) && modifiers > 0 && modifiers <= 7;
        }

        /// <summary>先写临时文件再替换，避免异常退出破坏旧配置。</summary>
        public void Save()
        {
            Directory.CreateDirectory(DataDirectory);
            string path = Path.Combine(DataDirectory, "settings.xml");
            string temp = path + ".tmp";
            using (var writer = new StreamWriter(temp)) new XmlSerializer(typeof(AppSettings)).Serialize(writer, this);
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }

        /// <summary>创建用于设置对话框的副本，取消操作不改现有配置。</summary>
        internal AppSettings Copy() { return (AppSettings)MemberwiseClone(); }

        /// <summary>把快捷键转换为易读名称。</summary>
        internal static string HotkeyText(int key, uint modifiers)
        {
            string value = ((modifiers & 2) != 0 ? "Ctrl + " : "") + ((modifiers & 1) != 0 ? "Alt + " : "") + ((modifiers & 4) != 0 ? "Shift + " : "");
            return value + (key >= 48 && key <= 57 ? ((char)key).ToString() : ((Keys)key).ToString());
        }

        /// <summary>生成不覆盖已有文件的输出路径。</summary>
        internal string CreatePath(string prefix, string extension)
        {
            Directory.CreateDirectory(SaveDirectory);
            return Path.Combine(SaveDirectory, prefix + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 4) + extension);
        }
    }
}
