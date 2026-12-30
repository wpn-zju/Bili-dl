# Bili-dl 正式版技术变更说明

本文对比 2021-07-20 的 `d692acd`（v0.9.4-alpha）与 2026-12-29 的本地 Release 工作区。代码尚未发布为新的上游版本。范围仅包括正式版，网络请求沿用系统设置。

**最影响下载结果的变化是支持了分离的音视频轨道。** 旧版主要处理 `durl` 文件列表，能合并多段 FLV。新版保留这条路径，并能从 DASH 响应选择音视频轨道，交给 FFmpeg 封装为 MP4。清晰度列表取自本次请求实际可用的轨道。

开始修复时，工作区已有 .NET Framework 4.8 升级、响应解压和弹幕 XML、字幕 JSON 的初步实现。以下按最终行为描述差异，并标明沿用和改造的部分。

## 1. 从链接到输出文件

| 阶段 | 关键实现 | 输入和结果 |
| --- | --- | --- |
| 识别输入 | [VideoLink.cs](../Bili-dl/Bili-dl/Common/VideoLink.cs) | 解析 BV、AV、SS、EP 和网页链接。短链接读取一次重定向的 `Location`，其余文本走关键词搜索 |
| 读取分集 | [VideoInfo.cs](../Bili-dl/Bili-dl/BiliDownload/VideoInfo.cs) | 普通视频读取 `pages`，番剧读取 `episodes`。每集单独保存稿件 ID、内容 ID 和剧集 ID |
| 选择画质 | [DownloadOption.xaml.cs](../Bili-dl/Bili-dl/BiliDownload/DownloadOption.xaml.cs) | 按 `?p=` 或 `ep_id` 定位。快速切换时丢弃过期的清晰度响应。可把同一画质应用到全部分集 |
| 加入队列 | [DownloadManager.cs](../Bili-dl/Bili-dl/BiliDownload/DownloadManager.cs) | 按 `(Aid, Cid, Qn)` 去重，批量保存，依次执行任务 |
| 获取播放地址 | [Playback.cs](../Bili-dl/Bili-dl/BiliDownload/Playback.cs) | 任务开始时重新获取所选画质的地址，解析 DASH 或 `durl`、主地址及备用地址 |
| 传输和合并 | [MediaTransfer.cs](../Bili-dl/Bili-dl/BiliDownload/MediaTransfer.cs)、[DownloadTask.cs](../Bili-dl/Bili-dl/BiliDownload/DownloadTask.cs) | 探测长度、并行下载分段、校验、按顺序拼接每条轨道，再生成最终容器 |
| 写入附加文件 | [Sidecars.cs](../Bili-dl/Bili-dl/BiliDownload/Sidecars.cs) | 按任务选项保存弹幕和字幕。普通附加文件错误写入诊断日志，取消操作仍向上层传递 |

## 2. 接口迁移与登录

下表记录客户端实际调用的路径。未注明主机时使用 `api.bilibili.com`。扫码接口使用 `passport.bilibili.com`。

| 功能 | 基线或修复前工作区 | 当前调用 |
| --- | --- | --- |
| 申请二维码 | `/qrcode/getLoginUrl` | `/x/passport-login/web/qrcode/generate` |
| 轮询登录 | POST `/qrcode/getLoginInfo` | GET `/x/passport-login/web/qrcode/poll` |
| 用户信息 | `/nav` | `/x/web-interface/nav` |
| 搜索建议 | `app.bilibili.com/x/v2/search/suggest3` | `s.search.bilibili.com/main/suggest` |
| 分类搜索 | `/x/web-interface/search/type` | `/x/web-interface/wbi/search/type` |
| UP 主投稿 | `/x/space/arc/search` | `/x/space/wbi/arc/search` |
| 普通视频详情 | `/x/web-interface/view` | 保留，修复 BV 前缀和大整数 ID 传递 |
| 番剧详情 | `bangumi.bilibili.com/view/web_api/season` | `/pgc/view/web/season` |
| 普通视频播放 | `/x/player/playurl` | `/x/player/wbi/playurl` |
| 番剧播放 | `/pgc/player/web/playurl` | `/pgc/player/web/v2/playurl`，兼容嵌套的 `video_info` |
| 收藏夹列表 | `/medialist/gateway/base/created` | `/x/v3/fav/folder/created/list-all` |
| 收藏夹内容 | `/medialist/gateway/base/spaceDetail` | `/x/v3/fav/resource/list`，稍后再看仍用 `/x/v2/history/toview/web` |
| 弹幕 | `comment.bilibili.com/{cid}.xml` | `/x/v1/dm/list.so`，传入 `oid=cid` |
| 字幕列表 | `/x/player/v2` | `/x/player/wbi/v2`，按语言读取字幕地址 |

[BiliApi.cs](../Bili-dl/Bili-dl/Common/BiliApi.cs) 集中处理 HTTPS、请求头、15 秒请求及读写超时。文本响应支持 GZip 和 Deflate，媒体请求关闭自动解压，保证字节范围与实际写入长度一致。HTTP 412、429 显示限流提示，业务错误保留返回码和消息。

需要 WBI 的接口从 `nav.data.wbi_img` 获取签名材料，缓存 30 分钟。带签名请求返回业务码 `-403` 时使缓存失效，下次请求重新读取。访客 Cookie 通过 `/x/frontend/finger/spi` 获取，登录 Cookie 只在请求 `api.bilibili.com` 时主动加入。媒体 CDN 和字幕文件请求不主动附带登录 Cookie。

[扫码登录](../Bili-dl/Bili-dl/BiliLogin/BiliLoginQR.cs) 使用 `qrcode_key`，每轮等待 2 秒。状态 `86101` 和 `86090` 继续轮询，`86038` 提示刷新，`0` 校验登录信息后交给主窗口。关闭窗口会取消后续轮询。[用户信息](../Bili-dl/Bili-dl/BiliLogin/UserInfo.cs) 读取等级和会员状态，会员标记用于展示，实际可选画质由播放响应决定。

## 3. 清晰度、编码和封装

旧版先读取画质列表，再为每一档单独请求播放接口。新版加载分集时用 `qn=127` 发起一次画质查询。检测到 FFmpeg 时传 `fnval=4048`，否则传 `fnval=1` 尝试直链。播放器参数还包括 `fnver=0` 和 `fourk=1`。任务执行时用用户选择的 `qn` 重新请求，队列不保存临时 CDN 地址。

- **画质**。DASH 按有可用地址的 `dash.video[].id` 去重。`accept_description` 和 `support_formats` 提供显示名称。直链只列出实际返回的 `quality`。某一分集缺少指定画质时，该任务报错，不会静默降级。
- **视频编码**。在相同画质内先选 H.264（`codecid=7` 或 `codecs` 以 `avc` 开头），再按 `bandwidth` 降序。没有 H.264 时选该档码率最高的可用视频轨。
- **音频编码**。在常规 `dash.audio` 中选码率最高的可用音轨，不固定为 AAC。若只提供当前实现无法处理的特殊音轨，任务会提示没有兼容音轨。
- **播放权限**。遇到试看、DRM 标记或接口拒绝时停止处理该任务。会员身份不能保证每个片源都有 4K。

| 返回内容 | 处理方式 | 输出 |
| --- | --- | --- |
| DASH 视频轨和音轨 | FFmpeg 映射两个输入，直接复制编码数据 | `.mp4` |
| 单个直链文件或单轨 | 直接复制文件 | FLV 标记对应 `.flv`，其余使用 `.mp4` |
| 多段 FLV | 沿用 [FlvUtil.FlvMerge](../Bili-dl/Bili-dl/BiliDownload/FlvMerge/FlvUtil.cs) | `.flv` |
| 多段非 FLV 直链 | 明确提示暂不支持多段 MP4 | 不生成成品 |

FFmpeg 的核心参数为 `-i video -i audio -map 0:v:0 -map 1:a:0 -c copy output.mp4`。MP4 和 FLV 是封装格式，扩展名无法说明内部编码。`-c copy` 保留选中轨道的原始编码，不进行二次压缩。最终兼容性仍取决于播放器对源编码的支持。

## 4. 断点续传和任务恢复

原版已经使用 HTTP Range 和本地分段文件。新版将传输逻辑从 `DownloadTask` 的嵌套线程类移到 `MediaTransfer`，增加响应范围校验、重试上限和无分段支持时的处理。

1. **探测**。每条轨道先请求 `bytes=0-0`。收到 206 时从 `Content-Range` 读取总长，收到完整响应时使用 `Content-Length`。已知的接口长度必须与探测结果一致。
2. **并发**。队列同时只运行一个任务。视频与音频依次下载，同一轨道内部按字节范围并行。分段数取线程上限和按 2 MiB 向上取整的段数中较小的值，默认 5，最高 16。
3. **续传**。临时文件名包含稿件、分集内容、画质、轨道序号、轨道 ID、码率和总长。分段另带起止偏移。续传从已有长度继续，响应的起止位置和总长必须吻合。服务器不支持 Range 时单流重下。当前校验覆盖范围和长度，未做内容哈希比对。
4. **重试**。每次探测或分段传输最多尝试 3 次，依次轮换主备地址，默认间隔 5 秒。失败任务留在队列供手动重试，后续任务继续。取消时通过 `CancellationToken` 中止传输请求。
5. **落盘**。先在目标目录创建临时成品，确认非空并处理附加文件后再改为目标文件名。若视频重名，追加 `(2)` 等序号。成功后清理本任务分段，切换临时目录时仅移动符合命名规则的文件。

## 5. 字幕、配置和构建兼容性

- **字幕和弹幕**。工作区早期实现用追加模式写入文件，重试可能拼出多份 XML 或 JSON。现改为完整写入，弹幕先检查 XML 根元素。字幕保留原始 JSON，将有效的 `body[].from/to/content` 转为 SRT，跳过空文本和无效时间段。文件名附带语言标记。
- **旧队列**。[DownloadInfo.cs](../Bili-dl/Bili-dl/BiliDownload/DownloadInfo.cs) 保留旧 `uint Aid/Cid`，新增可选的 `long VideoId/ContentId/EpisodeId` 和附加文件选项。读取时可回退到旧 ID。旧番剧任务若缺少剧集 ID，可能需要重新添加。旧版缓存分段不能直接复用。
- **配置写入**。[ConfigManager.cs](../Bili-dl/Bili-dl/Common/ConfigManager.cs) 仍使用文档目录下的 `Bili-dl/Config.dat` 和原有 `BinaryFormatter` 格式。先写同目录临时文件，再用 `File.Replace` 或 `File.Move` 发布。配置包含登录信息，不应提交、分享或从不可信来源导入。
- **JSON 解析**。[JsonUtil.cs](../Bili-dl/Bili-dl/Common/JsonUtil.cs) 将共享缓冲区改为线程独立，浮点数按 `InvariantCulture` 解析，重复键取最后一个值。数字仍经 `double` 解析，超过其精确整数范围的 ID 仍有精度风险。
- **构建**。主程序和更新器沿用工作区已有的 .NET Framework 4.8 升级，基线为 4.5.2。[更新器项目](../Bili-dl/Bili-dl-updater/Bili-dl-updater.csproj) 改用 MSBuild 的 `Copy` 任务，修复含空格路径的复制失败。FFmpeg 单独部署，运行时优先查找程序目录，其次查找 PATH。

## 6. 验证范围

按 [README 的构建步骤](../README.md#构建和测试) 编译 Release。将 `ffmpeg.exe` 放入主程序的 `bin/Release` 后运行 [Test.ps1](../Bili-dl/Bili-dl/Test.ps1)。[BiliDlTests.cs](../Bili-dl/Bili-dl/BiliDlTests.cs) 使用临时配置和回环服务器，不读取个人登录状态。

| 验证方式 | 结果和边界 |
| --- | --- |
| 正式版离线回归 | 含 FFmpeg 时共 19 项通过，覆盖链接、并发解析、权限错误、选轨、FLV 分段识别、SRT、续传、队列恢复、目录迁移及 WPF 初始化 |
| 本地媒体测试 | 生成短视频和静音音轨，合并后分别解码验证。未放置 FFmpeg 时脚本跳过媒体测试 |
| 联网抽查 | 视频搜索、普通视频详情、番剧列表、短链接、扫码生成和等待状态、弹幕及字幕列表获得有效响应。UP 主投稿曾返回 HTTP 412 |
| 尚未覆盖 | 登录后的收藏夹完整流程、真实多段 FLV 合并、线上会员视频从下载到播放的全流程。其他测试环境取得的会员画质不能作为正式版在任意地区可用的保证 |
