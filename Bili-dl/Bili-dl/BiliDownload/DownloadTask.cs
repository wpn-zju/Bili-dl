using ConfigUtil;
using FlvMerge;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BiliDownload
{
    public class DownloadTask
    {
        public readonly DownloadInfo Info;
        public string Title => Info.Title;
        public string Index => Info.Index;
        public string Part => Info.Part;
        public string Description => Info.Description;
        public string Pic => Info.Pic;
        public long Aid => Info.VideoId > 0 ? Info.VideoId : Info.Aid;
        public long Cid => Info.ContentId > 0 ? Info.ContentId : Info.Cid;
        public uint Qn => Info.Qn;
        public bool IsRunning { get; private set; }
        public bool IsFinished { get; private set; }
        public string Error { get; private set; }
        public double ProgressPercentage { get; private set; }
        public Status State { get; private set; }

        public enum Status { Waiting, Analyzing, Downloading, Merging, Extras, Finished, AnalysisFailed }
        public delegate void FinishedHandler(DownloadTask task, string filepath);
        public event FinishedHandler Finished;
        public delegate void StatusUpdateDel(DownloadTask task, double percent, long bps, Status status);
        public event StatusUpdateDel StatusUpdate;

        private CancellationTokenSource stop;
        private Task<string> work;
        private string TempPrefix => Path.Combine(ConfigManager.GetSettings().TempPath, $"bili-{Aid}-{Cid}-{Qn}-");

        public DownloadTask(DownloadInfo info) { Info = info; }

        private void Report(Status state, double percent = 0, long bps = 0)
        {
            State = state;
            ProgressPercentage = percent;
            StatusUpdate?.Invoke(this, percent, bps, state);
        }

        // Queue transitions and WPF notifications run on the caller's dispatcher.
        internal async void Start()
        {
            if (IsRunning || IsFinished) return;
            IsRunning = true;
            Error = null;
            stop = new CancellationTokenSource();
            var token = stop.Token;
            Report(Status.Analyzing);
            var progress = new Progress<Tuple<Status, double, long>>(p =>
            {
                if (IsRunning && !token.IsCancellationRequested) Report(p.Item1, p.Item2, p.Item3);
            });
            string path;
            try
            {
                work = Task.Run(() => Run(token, progress), token);
                path = await work;
                if (token.IsCancellationRequested) return;
                IsFinished = true;
            }
            catch (Exception ex)
            {
                if (token.IsCancellationRequested) return;
                Error = ex.GetBaseException().Message;
                Report(Status.AnalysisFailed, ProgressPercentage);
                return;
            }
            finally
            {
                IsRunning = false;
                stop.Dispose();
                stop = null;
                DownloadManager.Schedule();
            }
            Report(Status.Finished, 100);
            Finished?.Invoke(this, path);
            try
            {
                if (Notifications.NotificationManager.Available)
                    await Task.Run(() => DownloadFinishedNotification.SendNotification(this, path));
                else DownloadFinishedNotification.SendNotification(this, path);
            }
            catch (Exception ex) { Trace.WriteLine(ex.Message); }
        }

        internal void Reset()
        {
            Error = null;
            Report(Status.Waiting);
        }

        internal Task Stop()
        {
            stop?.Cancel();
            return (Task)work ?? Task.CompletedTask;
        }

        internal static bool IsTempFile(string name)
        {
            return System.Text.RegularExpressions.Regex.IsMatch(name, @"^bili-\d+-\d+-\d+-\d+-\d+-\d+-\d+(\.\d+-\d+)?$");
        }

        internal void Clean()
        {
            string directory = Path.GetDirectoryName(TempPrefix);
            if (!Directory.Exists(directory)) return;
            try
            {
                foreach (var file in Directory.GetFiles(directory, Path.GetFileName(TempPrefix) + "*"))
                    if (IsTempFile(Path.GetFileName(file))) File.Delete(file);
            }
            catch (Exception ex) { Trace.WriteLine(ex.Message); }
        }

        private string Run(CancellationToken token, IProgress<Tuple<Status, double, long>> progress)
        {
            var settings = ConfigManager.GetSettings();
            string ffmpeg = FindFfmpeg();
            var playback = Playback.Load(Aid, Cid, Info.EpisodeId, Qn, ffmpeg != null);
            if (playback.Tracks.Count == 0)
                throw new InvalidDataException(ffmpeg == null
                    ? "未找到该清晰度的直链，请安装 FFmpeg 或重新选择"
                    : "当前分集没有所选清晰度，请检查登录或重新选择");
            if (playback.Dash && playback.Tracks.Count > 1 && ffmpeg == null)
                throw new InvalidDataException("请将 ffmpeg.exe 放在程序目录后重试");
            if (!playback.Dash && !playback.Flv && playback.Tracks.Count > 1)
                throw new InvalidDataException("暂不支持多段 MP4");

            string directory = Path.Combine(settings.DownloadPath, SafeName($"[{Description}]{Title}", 85));
            string filename = SafeName($"{Index}-{Part}", Math.Min(90, 219 - directory.Length));
            Directory.CreateDirectory(directory);
            Directory.CreateDirectory(settings.TempPath);
            string extension = playback.Flv ? ".flv" : ".mp4";
            string stem = Path.Combine(directory, filename);
            for (int i = 2; File.Exists(stem + extension); i++)
                stem = Path.Combine(directory, filename + " (" + i + ")");

            long downloaded = 0, previous = 0, total = 0;
            var clock = Stopwatch.StartNew();
            var gate = new object();
            Action<long> received = bytes =>
            {
                lock (gate)
                {
                    downloaded += bytes;
                    long ms = clock.ElapsedMilliseconds;
                    if (ms < 500) return;
                    progress.Report(Tuple.Create(Status.Downloading, downloaded * 100.0 / total,
                        Math.Max(0, (downloaded - previous) * 1000 / ms)));
                    previous = downloaded;
                    clock.Restart();
                }
            };
            var transfers = playback.Tracks.Select((track, i) => new MediaTransfer(
                track, TempPrefix + i, Info.Threads, settings.RetryInterval, token, received)).ToArray();
            total = transfers.Sum(t => t.Probe());
            progress.Report(Tuple.Create(Status.Downloading, 0.0, 0L));
            string[] files = transfers.Select(t => t.Download()).ToArray();
            token.ThrowIfCancellationRequested();
            progress.Report(Tuple.Create(Status.Merging, 100.0, 0L));
            string output = stem + extension;
            string staging = Path.Combine(directory, Guid.NewGuid().ToString("N") + extension);
            try
            {
                if (files.Length == 1) File.Copy(files[0], staging);
                else if (playback.Flv) FlvUtil.FlvMerge(files, staging);
                else Mux(ffmpeg, files[0], files[1], staging, token);
                if (new FileInfo(staging).Length == 0) throw new IOException("生成的视频为空");
                token.ThrowIfCancellationRequested();
                progress.Report(Tuple.Create(Status.Extras, 100.0, 0L));
                Sidecars.Save(this, stem, token);
                token.ThrowIfCancellationRequested();
                File.Move(staging, output);
            }
            finally
            {
                if (File.Exists(staging)) File.Delete(staging);
            }
            Clean();
            return output;
        }

        internal static string SafeName(string name, int limit)
        {
            if (limit < 1) throw new PathTooLongException("请选择更短的下载目录");
            var invalid = Path.GetInvalidFileNameChars();
            string result = new string(name.Where(c => !invalid.Contains(c)).Take(limit).ToArray())
                .Trim().TrimEnd('.', ' ');
            return result.Length == 0 ? "_" : result;
        }

        internal static string FindFfmpeg()
        {
            string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
            if (File.Exists(local)) return local;
            foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                string dir = entry.Trim().Trim('"');
                if (!Path.IsPathRooted(dir)) continue;
                string path = Path.Combine(dir, "ffmpeg.exe");
                if (File.Exists(path)) return path;
            }
            return null;
        }

        internal static void Mux(string ffmpeg, string video, string audio, string output, CancellationToken token)
        {
            var start = new ProcessStartInfo(ffmpeg,
                $"-nostdin -n -loglevel error -i \"{video}\" -i \"{audio}\" -map 0:v:0 -map 1:a:0 -c copy \"{output}\"")
            {
                UseShellExecute = false, CreateNoWindow = true
            };
            using (var process = Process.Start(start))
            {
                while (!process.WaitForExit(250))
                {
                    if (!token.IsCancellationRequested) continue;
                    process.Kill();
                    process.WaitForExit();
                    token.ThrowIfCancellationRequested();
                }
                if (process.ExitCode != 0) throw new IOException("FFmpeg 合并失败，请检查磁盘空间和音视频格式");
            }
        }
    }
}
