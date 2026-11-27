using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ScreenRecorderLib;

namespace LightCapture
{
    /// <summary>应用层录制状态，防止重复启动或提前退出。</summary>
    internal enum RecordingState
    {
        /// <summary>未录制。</summary>
        Idle,
        /// <summary>正在初始化设备。</summary>
        Starting,
        /// <summary>正在录制。</summary>
        Recording,
        /// <summary>暂停中。</summary>
        Paused,
        /// <summary>正在封装视频文件。</summary>
        Finishing
    }

    /// <summary>封装成熟录制组件，帧和音频不进入托管界面层。</summary>
    internal sealed class RecordingService : IDisposable
    {
        /// <summary>底层录制实例，结束回调之后才释放。</summary>
        private Recorder recorder;
        /// <summary>把回调切回界面线程的方法。</summary>
        private readonly Action<Action> dispatch;
        /// <summary>不包含暂停时间的录制时钟。</summary>
        private readonly Stopwatch elapsed = new Stopwatch();
        /// <summary>已经最终封装完成的目标路径。</summary>
        private string finalPath;
        /// <summary>正在写入的临时 MP4 路径。</summary>
        private string workingPath;
        /// <summary>状态变化通知。</summary>
        internal event Action Changed;
        /// <summary>成功或失败的结果通知，参数为路径和错误提示。</summary>
        internal event Action<string, string> Finished;
        /// <summary>当前录制状态。</summary>
        internal RecordingState State { get; private set; }
        /// <summary>是否正在占用录制资源。</summary>
        internal bool IsBusy { get { return State != RecordingState.Idle; } }
        /// <summary>有效录制时长。</summary>
        internal TimeSpan Elapsed { get { return elapsed.Elapsed; } }

        /// <summary>创建只在用户启动录制时分配设备的服务。</summary>
        internal RecordingService(Action<Action> uiDispatch) { dispatch = uiDispatch; }

        /// <summary>创建录制参数，屏幕裁剪坐标按选定显示器的原点计算。</summary>
        internal static RecorderOptions CreateOptions(Rectangle bounds, Screen screen, AppSettings settings)
        {
            // H.264 要求偶数尺寸；只收缩最右或最下的一列像素，绝不扩大选区。
            int width = bounds.Width / 2 * 2, height = bounds.Height / 2 * 2;
            double scale = settings.LimitTo1080p ? Math.Min(1.0, Math.Min(1920.0 / width, 1080.0 / height)) : 1.0;
            int outputWidth = Math.Max(2, (int)(width * scale) / 2 * 2);
            int outputHeight = Math.Max(2, (int)(height * scale) / 2 * 2);
            var source = new DisplayRecordingSource(screen.DeviceName)
            {
                SourceRect = new ScreenRect(bounds.Left - screen.Bounds.Left, bounds.Top - screen.Bounds.Top, width, height),
                IsVideoFramePreviewEnabled = false,
                IsCursorCaptureEnabled = settings.IncludeCursor
            };
            var audio = new List<AudioSourceBase>();
            if (settings.SystemAudio) audio.Add(LoopbackAudioSource.Default);
            if (settings.Microphone) audio.Add(CaptureAudioSource.Default);
            return new RecorderOptions
            {
                SourceOptions = new SourceOptions { RecordingSources = new List<RecordingSourceBase> { source } },
                OutputOptions = new OutputOptions { RecorderMode = RecorderMode.Video, OutputFrameSize = new ScreenSize(outputWidth, outputHeight), Stretch = StretchMode.Uniform, IsVideoFramePreviewEnabled = false },
                AudioOptions = new AudioOptions { IsAudioEnabled = audio.Count > 0, AudioSources = audio, Bitrate = AudioBitrate.bitrate_128kbps, Channels = AudioChannels.Stereo, IsAudioPacketPreviewEnabled = false },
                VideoEncoderOptions = new VideoEncoderOptions
                {
                    Encoder = new H264VideoEncoder { BitrateMode = H264BitrateControlMode.CBR, EncoderProfile = H264Profile.Main },
                    Bitrate = Math.Min(16000000, Math.Max(2000000, outputWidth * outputHeight * (settings.FrameRate == 15 ? 2 : 3))),
                    Framerate = settings.FrameRate, IsFixedFramerate = false,
                    IsHardwareEncodingEnabled = settings.HardwareEncoding,
                    IsThrottlingDisabled = false, IsLowLatencyEnabled = false,
                    IsFragmentedMp4Enabled = false, IsMp4FastStartEnabled = false
                },
                MouseOptions = new MouseOptions { IsMousePointerEnabled = settings.IncludeCursor, IsMouseClicksDetected = false },
                SnapshotOptions = new SnapshotOptions { SnapshotsWithVideo = false },
                LogOptions = new LogOptions { IsLogEnabled = false }
            };
        }

        /// <summary>检查音频设备及磁盘，再开始实时写入 MP4。</summary>
        internal void Start(Rectangle bounds, AppSettings settings)
        {
            if (IsBusy) return;
            Screen screen = Screen.FromRectangle(bounds);
            if (bounds.Width < 4 || bounds.Height < 4 || !screen.Bounds.Contains(bounds)) throw new InvalidOperationException("录屏区域必须位于同一显示器内。请重新框选。");
            if (settings.SystemAudio && !Recorder.GetSystemAudioLoopbackDevices().Any()) throw new InvalidOperationException("没有可用的系统声音设备，请连接音频设备或关闭系统声音。");
            if (settings.Microphone && !Recorder.GetSystemAudioCaptureDevices().Any()) throw new InvalidOperationException("没有可用的麦克风，请连接麦克风或关闭麦克风选项。");
            finalPath = settings.CreatePath("录屏", ".mp4");
            workingPath = Path.ChangeExtension(finalPath, ".recording.mp4");
            var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(finalPath)));
            if (drive.IsReady && drive.AvailableFreeSpace < 256L * 1024 * 1024) throw new InvalidOperationException("保存位置的空间不足，请至少预留 256 MB。");
            // 提前验证目录权限，避免倒计时结束后才发现无法写入。
            using (var probe = new FileStream(workingPath, FileMode.CreateNew, FileAccess.Write)) { }
            File.Delete(workingPath);
            recorder = Recorder.CreateRecorder(CreateOptions(bounds, screen, settings));
            recorder.OnStatusChanged += OnStatusChanged;
            recorder.OnRecordingComplete += OnComplete;
            recorder.OnRecordingFailed += OnFailed;
            elapsed.Reset(); SetState(RecordingState.Starting);
            try { recorder.Record(workingPath); }
            catch { Release(); SetState(RecordingState.Idle); throw; }
        }

        /// <summary>请求停止并等待文件完成，不能立即释放编码器。</summary>
        internal void Stop()
        {
            if (!IsBusy || State == RecordingState.Finishing) return;
            elapsed.Stop(); SetState(RecordingState.Finishing); recorder.Stop();
        }

        /// <summary>暂停或恢复录制。</summary>
        internal void TogglePause()
        {
            if (State == RecordingState.Recording) recorder.Pause();
            else if (State == RecordingState.Paused) recorder.Resume();
        }

        /// <summary>显示真实文件增长，不扫描目录。</summary>
        internal long FileSize()
        {
            try { return File.Exists(workingPath) ? new FileInfo(workingPath).Length : 0; }
            catch { return 0; }
        }

        /// <summary>每隔一段时间检查剩余空间，预留封装文件所需余量。</summary>
        internal bool LowDiskSpace()
        {
            try { var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(workingPath))); return drive.IsReady && drive.AvailableFreeSpace < 64L * 1024 * 1024; }
            catch { return false; }
        }

        /// <summary>映射底层状态；停止请求之后的迟到录制通知不能重新启动时钟。</summary>
        private void OnStatusChanged(object sender, RecordingStatusEventArgs args)
        {
            var status = args.Status;
            dispatch(delegate
            {
                if (recorder == null || State == RecordingState.Idle) return;
                if (State == RecordingState.Finishing && status != RecorderStatus.Finishing) return;
                if (status == RecorderStatus.Recording) { elapsed.Start(); SetState(RecordingState.Recording); }
                else if (status == RecorderStatus.Paused) { elapsed.Stop(); SetState(RecordingState.Paused); }
                else if (status == RecorderStatus.Finishing) { elapsed.Stop(); SetState(RecordingState.Finishing); }
            });
        }

        /// <summary>成功封装之后才去掉文件名中的录制中标记。</summary>
        private void OnComplete(object sender, RecordingCompleteEventArgs args)
        {
            dispatch(delegate
            {
                elapsed.Stop(); Release();
                string output = finalPath; string error = null;
                try { File.Move(workingPath, finalPath); }
                catch (Exception ex) { AppLog.Write(ex.ToString()); output = workingPath; error = "视频已保存，但重命名失败，可在保存目录打开 recording.mp4 文件。"; }
                SetState(RecordingState.Idle);
                if (Finished != null) Finished(output, error);
            });
        }

        /// <summary>记录底层诊断，向用户提供可操作的简洁提示。</summary>
        private void OnFailed(object sender, RecordingFailedEventArgs args)
        {
            string details = args.Error;
            dispatch(delegate
            {
                AppLog.Write(details); elapsed.Stop(); Release(); SetState(RecordingState.Idle);
                if (Finished != null) Finished(null, "录屏未完成。请检查磁盘空间和声音设备；也可在设置中关闭硬件编码后重试。未完成文件会保留在保存目录。");
            });
        }

        /// <summary>更新状态并通知界面。</summary>
        private void SetState(RecordingState value) { State = value; if (Changed != null) Changed(); }

        /// <summary>解除事件并释放录制设备。</summary>
        private void Release()
        {
            if (recorder == null) return;
            recorder.OnStatusChanged -= OnStatusChanged; recorder.OnRecordingComplete -= OnComplete; recorder.OnRecordingFailed -= OnFailed;
            recorder.Dispose(); recorder = null;
        }

        /// <summary>仅在录制结束后由主窗体清理资源。</summary>
        public void Dispose() { elapsed.Stop(); Release(); }
    }
}
