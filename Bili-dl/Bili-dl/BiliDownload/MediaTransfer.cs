using Bili;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace BiliDownload
{
    // A range is reusable only for the same representation, length and offsets.
    internal sealed class MediaTransfer
    {
        private readonly Playback.Track track;
        private readonly string prefix;
        private readonly int workers, delay;
        private readonly CancellationToken token;
        private readonly Action<long> progress;
        private readonly Func<string, HttpWebRequest> createRequest;
        private long length;
        private bool ranges;

        internal MediaTransfer(Playback.Track track, string prefix, int workers, int delay,
            CancellationToken token, Action<long> progress, Func<string, HttpWebRequest> createRequest = null)
        {
            this.track = track;
            this.prefix = prefix + "-" + track.Id + "-" + track.Bandwidth;
            this.workers = Math.Max(1, Math.Min(16, workers));
            this.delay = Math.Max(1, Math.Min(60, delay));
            this.token = token;
            this.progress = progress;
            this.createRequest = createRequest ?? (url => BiliApi.CreateRequest(url));
        }

        internal long Probe()
        {
            Retry(url => Request(url, 0, 0, response =>
            {
                ranges = response.StatusCode == HttpStatusCode.PartialContent;
                length = ranges ? CheckRange(response.Headers["Content-Range"], 0, 0) : response.ContentLength;
                if (length <= 0 || (track.Size > 0 && track.Size != length))
                    throw new InvalidDataException("视频长度与接口返回不符");
            }));
            return length;
        }

        internal static long CheckRange(string header, long start, long end)
        {
            var m = Regex.Match(header ?? "", @"^bytes (\d+)-(\d+)/(\d+)$");
            if (!m.Success || long.Parse(m.Groups[1].Value) != start || long.Parse(m.Groups[2].Value) != end
                || !long.TryParse(m.Groups[3].Value, out long total) || total <= end)
                throw new InvalidDataException("服务器返回的分段范围不正确");
            return total;
        }

        internal string Download()
        {
            string path = prefix + "-" + length;
            if (File.Exists(path) && new FileInfo(path).Length == length)
            {
                progress(length);
                return path;
            }
            int count = ranges ? (int)Math.Min(workers, 1 + (length - 1) / (2 * 1024 * 1024)) : 1;
            var parts = new string[count];
            Parallel.For(0, count, new ParallelOptions { CancellationToken = token }, i =>
            {
                long start = length * i / count;
                long end = length * (i + 1) / count - 1;
                parts[i] = path + "." + start + "-" + end;
                Fetch(parts[i], start, end);
            });
            using (var output = File.Create(path))
            {
                foreach (string part in parts)
                {
                    token.ThrowIfCancellationRequested();
                    using (var input = File.OpenRead(part)) input.CopyTo(output);
                }
                if (output.Length != length) throw new InvalidDataException("下载文件长度不正确");
            }
            foreach (string part in parts) File.Delete(part);
            return path;
        }

        private void Fetch(string path, long start, long end)
        {
            long size = end - start + 1;
            long saved = File.Exists(path) ? new FileInfo(path).Length : 0;
            if (!ranges || saved > size) saved = 0;
            progress(saved);
            Retry(url =>
            {
                if (saved == size) return;
                if (!ranges && saved > 0)
                {
                    progress(-saved);
                    saved = 0;
                }
                Request(url, start + saved, end, response =>
                {
                    if (ranges)
                    {
                        if (response.StatusCode != HttpStatusCode.PartialContent ||
                            CheckRange(response.Headers["Content-Range"], start + saved, end) != length)
                            throw new InvalidDataException("服务器不再支持断点续传");
                    }
                    else if (response.StatusCode != HttpStatusCode.OK || response.ContentLength != size)
                        throw new InvalidDataException("视频长度发生变化");
                    using (var input = response.GetResponseStream())
                    using (var output = new FileStream(path, saved == 0 ? FileMode.Create : FileMode.Append))
                    {
                        byte[] buffer = new byte[65536];
                        while (saved < size)
                        {
                            token.ThrowIfCancellationRequested();
                            int read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, size - saved));
                            if (read == 0) throw new EndOfStreamException("视频传输提前结束");
                            output.Write(buffer, 0, read);
                            saved += read;
                            progress(read);
                        }
                    }
                });
            });
            if (new FileInfo(path).Length != size) throw new InvalidDataException("分段长度不正确");
        }

        private void Retry(Action<string> operation)
        {
            for (int i = 0; ; i++)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    operation(track.Urls[i % track.Urls.Length]);
                    return;
                }
                catch (Exception ex) when (ex is WebException || ex is IOException || ex is InvalidDataException)
                {
                    (ex as WebException)?.Response?.Dispose();
                    token.ThrowIfCancellationRequested();
                    if (i >= 2) throw;
                    token.WaitHandle.WaitOne(TimeSpan.FromSeconds(delay));
                }
            }
        }

        private void Request(string url, long start, long end, Action<HttpWebResponse> consume)
        {
            var request = createRequest(url);
            request.AutomaticDecompression = DecompressionMethods.None;
            request.ServicePoint.ConnectionLimit = workers;
            if (ranges || length == 0) request.AddRange(start, end);
            using (token.Register(request.Abort))
            using (var response = (HttpWebResponse)request.GetResponse())
            {
                var type = response.ContentType ?? "";
                if (type.StartsWith("text/") || type.Contains("json"))
                    throw new InvalidDataException("服务器未返回媒体文件");
                consume(response);
            }
        }
    }
}
