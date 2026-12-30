# Bili-dl

Windows 桌面版哔哩哔哩下载工具，基于 WPF 和 .NET Framework 4.8。

[更新日志 / Changelog](CHANGELOG.md) · [技术变更说明](docs/technical-changes.md)

#### 使用

1. 从[本仓库的 Releases](https://github.com/wpn-zju/Bili-dl/releases/latest) 下载 `Bili-dl.exe` 并运行。需要 .NET Framework 4.8。要下载 DASH 音视频，请将 [FFmpeg](https://ffmpeg.org/download.html) 的 `ffmpeg.exe` 放在程序旁边或加入 PATH。
2. 在搜索框输入关键词、完整 BV 号、AV 号、SS 号、EP 号或粘贴视频链接，按回车。支持 b23.tv 短链接和 `?p=2` 这样的分 P 参数。
3. 在左侧选择分集，勾选所需的弹幕、字幕或「全部分集」，然后点击右侧清晰度加入队列。批量下载使用同一清晰度，遇到没有该清晰度的分集会提示失败，其他分集继续下载。
4. 在下载队列里查看进度、重试失败任务或打开下载目录。关闭程序会保留队列和可续传的分段，移除任务会清理它的临时文件。旧版临时分段格式不同，升级后需重新下载。

仅下载有权保存的内容。可用清晰度取决于账号和播放权限。遇到 HTTP 412 或 429 请稍后再试。

客户端沿用系统网络设置。若接口返回地区或播放权限限制，客户端会显示错误信息。

视频默认保存到系统「视频」文件夹下的 `Bili-dl`。DASH 音视频使用 FFmpeg 无转码合并为 MP4。同一清晰度优先选择 H.264，其他编码按码率选择。旧接口提供 FLV 时保留 FLV 格式。程序优先找同目录的 `ffmpeg.exe`，其次查找 PATH。没有 FFmpeg 时尝试单文件直链，可用清晰度可能更少。弹幕 XML 和字幕 JSON、SRT 与视频同名，字幕带语言标记。附加文件取决于接口是否提供，部分字幕需要登录。

#### 构建和测试

安装 Visual Studio 2022 的「.NET 桌面开发」工作负载和 .NET Framework 4.8 开发包。在开发人员 PowerShell 的仓库根目录执行以下命令。

```powershell
msbuild .\Bili-dl\Bili-dl.sln /p:Configuration=Release
.\Bili-dl\Bili-dl\Test.ps1
```

将 [FFmpeg Windows 版本](https://ffmpeg.org/download.html)中的 `ffmpeg.exe` 放在上述 Release 目录，可启用 DASH 合并和音视频合并测试。二进制文件不纳入源码管理。测试使用回环地址模拟断点续传和不支持分段的服务器，不读取用户配置，不连接 B 站。

#### 声明

本软件为第三方开源软件。

本软件及使用本软件下载的资源仅供合法非商业用途使用。

在未取得著作权所有者许可的情况下，您在使用对应资源时需遵循【合理使用】的判断原则，包括但不限于使用的目的及原则、版权作品的性质、版权作品使用量、使用对作品的价值或潜在市场的影响等。

软件开发者对任何原因在使用本软件时可能会对用户自己或是他人造成的任何形式的损失和伤害不承担任何责任。

#### 命令行功能

帮助：Bili-dl -?

完全卸载: Bili-dl -uninstall

#### 预览

![screenshot](screenshots/0.jpg)

![screenshot](screenshots/1.png)

![screenshot](screenshots/2.png)

![screenshot](screenshots/3.png)

![screenshot](screenshots/4.png)

![screenshot](screenshots/5.png)
