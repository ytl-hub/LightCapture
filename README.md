# 轻截 LightCapture

免费开源的 Windows 截图、标注与录屏小工具。作者：**古熏儿**。

基于 C#、.NET Framework 4.8 和 WinForms，使用 Windows 原生采集与编码能力。无需登录，截图和录屏保存在本机；没有广告或付费解锁。

## 使用

从 [Releases 下载页面](https://github.com/ytl-hub/LightCapture/releases/latest) 获取 `LightCapture-1.2.0-win-x64.zip`，完整解压后运行 `LightCapture.exe`。开发者可下载同一页面的 `LightCapture-1.2.0-source.zip`。请保留使用包中的全部文件。

适用于 Windows 10 2004 或更新版本、Windows 11 的 Intel / AMD 64 位电脑，需要 .NET Framework 4.8；Windows N / KN 需要系统的 Media Feature Pack。当前实测环境为 Windows 10 22H2 单屏，其它设备兼容性仍需反馈。

| 操作 | 默认快捷键与行为 |
| --- | --- |
| 框选截图 | `Ctrl + Shift + 1`，框选后直接在选区旁标注 |
| 复制截图 | 绿色对勾，复制并关闭，不创建图片文件 |
| 保存截图 | 向下箭头，每次选择目录与文件名 |
| 取消截图 | 红色叉号或 `Esc`，不复制、不保存 |
| 开始 / 停止录屏 | `Ctrl + Shift + 2`，确认区域后倒计时开始，停止后自动保存 |
| 修改快捷键与目录 | 主界面“快捷键 / 保存位置” |

支持矩形、箭头、文字、马赛克、撤销和重做；支持选区移动、八方向缩放。录屏支持系统声音、麦克风、暂停继续、15 / 30 FPS 与硬件优先编码。

点击关闭按钮会保留在托盘；右键托盘选择“退出轻截”完全退出。更新前退出旧版，再解压新版；用户配置、图片与视频继续保留。

完整说明见 [使用说明](使用说明.txt)，本机验证边界见 [验证记录](验证记录.txt)。

## 构建

在安装了 .NET Framework 4.8 的 Windows 64 位电脑上，进入源码根目录执行：

```powershell
powershell -NoProfile -File .\build.ps1
```

输出位于 `dist`。脚本使用 Windows 自带 Framework64 C# 编译器；不要求安装 Node、Python、FFmpeg 或浏览器运行时。第三方 DLL 随源码包提供，构建过程无需联网。

维护说明见 [开发说明](开发说明.txt)。提交代码时请使用中文注释，并附上适合改动范围的验证结果；不要提交配置、日志、测试录屏或测试临时文件。

## 许可

本项目自行编写的代码、构建脚本和说明文档采用 [MIT 许可证](LICENSE.txt)，允许商业使用，分发时需保留版权和许可声明。

第三方组件遵循各自许可，详见 [第三方组件说明](第三方组件说明.txt)。微软运行库不属于本项目的 MIT 授权范围。

项目发布步骤见 [发布说明](发布说明.md)。
