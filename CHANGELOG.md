# Bili-dl 更新日志 / Changelog

## v0.9.5 · 2026-12-29

相对 v0.9.4-alpha（`d692acd`）的下载器改动。详见[技术变更说明](docs/technical-changes.md)。

### 新增

- 支持下载 DASH 分离音视频，使用 FFmpeg 无转码合并为 MP4。同一清晰度优先选择 H.264，保留原有 FLV 分段合并功能。
- 支持 SS、EP、`b23.tv` 短链接和视频链接中的 `?p=` 分 P 参数。可将全部分集按所选画质一次加入队列，自动跳过重复任务。
- 可独立选择保存 XML 弹幕和多语言字幕。字幕保留原始 JSON，并将有效时间轴导出为 SRT。

### 修复与改进

- 版本检查和自动更新改为使用 [wpn-zju/Bili-dl](https://github.com/wpn-zju/Bili-dl/releases) 的发布版本。
- 更新扫码登录、账号信息、搜索、投稿、收藏夹和番剧接口。修复 BV 前缀丢失及较大视频、分集和用户 ID 被截断的问题。
- 根据播放接口实际返回的轨道显示画质。某集没有指定画质时显示错误，后续任务继续执行。
- 断点续传会校验 HTTP 分段范围和长度。网络错误时尝试备用地址，重试次数有限。失败任务可在队列中手动重试。
- 修复并发解析 JSON 时的数据干扰、重试后字幕与弹幕内容重复，以及项目路径含空格时更新器复制失败的问题。

### 升级须知

- 运行需要 .NET Framework 4.8。请将 `ffmpeg.exe` 放在程序目录或加入 PATH。源码不包含 FFmpeg，缺少它时可用的直链画质可能较少。
- 旧版临时分段需要重新下载。缺少剧集 ID 的旧番剧任务可能需要重新添加。画质仍取决于片源、账号和播放权限，部分 UP 主投稿请求可能返回 HTTP 412。

## English

Changes to the downloader since v0.9.4-alpha (`d692acd`). See the [build instructions](README.md#构建和测试).

### Added

- Download separate DASH video and audio tracks and mux them into MP4 with FFmpeg without re-encoding. The downloader prefers H.264 at the selected quality and retains support for merging FLV segments.
- Open SS and EP identifiers, `b23.tv` links and video URLs with a `?p=` part number. Queue all parts at one quality and skip duplicate jobs.
- Save XML comments and multilingual subtitles independently. Keep the original subtitle JSON and export valid cues to SRT.

### Fixed and improved

- Version checks and automatic updates now use releases from [wpn-zju/Bili-dl](https://github.com/wpn-zju/Bili-dl/releases).
- Updated QR login, account, search, creator, favorites and series APIs. Fixed missing BV prefixes and truncation of large video, episode and user IDs.
- Show qualities backed by available streams. If an episode lacks the selected quality, report the error and continue with the next job.
- Validate HTTP byte ranges and lengths when resuming. Retry transient failures a limited number of times using backup URLs when available. Failed jobs can be retried manually.
- Fixed concurrent JSON parsing, duplicate comment and subtitle data after retries, and updater builds in paths containing spaces.

### Upgrade notes

- Requires .NET Framework 4.8. Place `ffmpeg.exe` beside the app or on PATH. FFmpeg is distributed separately. Without it, direct downloads may offer fewer qualities.
- Partial files from older builds must be downloaded again. Older series jobs without an episode ID may need to be added again. Available quality depends on the source and playback permissions. Some creator video requests may return HTTP 412.
