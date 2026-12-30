// Compiled separately by Test.ps1. No user configuration or login is loaded.
using Bili;
using BiliDownload;
using JsonUtil;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

static class BiliDlTests
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            var root = args[0];
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Check(VideoLink.TryParse("https://www.bilibili.com/video/BV1xx411c7mD/?p=3&x=1", out var link)
                && link.Value == "BV1xx411c7mD" && link.Page == 3, "BV and page");
            Check(VideoLink.TryParse("AV5000000000", out link) && link.Parameter == "aid"
                && VideoLink.TryParse("ss123", out link) && link.Season
                && VideoLink.TryParse("https://www.bilibili.com/bangumi/play/ep321", out link)
                && link.Parameter == "ep_id" && !VideoLink.TryParse("Java123", out link)
                && VideoLink.ShortUrl("share https://b23.tv/AbC?x=1") == "https://b23.tv/AbC", "links");
            Parallel.For(0, 1000, i =>
            {
                var json = BiliApi.Parse("{\"text\":\"" + i + "\",\"value\":1.5}");
                if (json.Text("text") != i.ToString() || (double)json["value"] != 1.5) throw new Exception("JSON");
            });
            Check(true, "concurrent JSON and decimal locale");
            bool restricted = false;
            try { BiliApi.Parse(@"{""code"":-10403,""message"":""抱歉您所在地区不可观看！""}").Data(); }
            catch (InvalidDataException ex) { restricted = ex.Message.Contains("-10403") && ex.Message.Contains("地区"); }
            Check(restricted, "region error reported with original code and message");
            var episode = new VideoInfo(BiliApi.Parse(@"{""title"":""test"",""episodes"":[{""aid"":5000000000,""cid"":7000000000,""id"":123,""title"":""1"",""long_title"":""one""}]}"), true).pages.Single();
            Check(episode.Aid == 5000000000 && episode.Cid == 7000000000 && episode.EpisodeId == 123, "64-bit episode");
            var dash = BiliApi.Parse(@"{""accept_quality"":[80,32],""accept_description"":[""HD"",""SD""],
              ""dash"":{""video"":[{""id"":32,""baseUrl"":""https://host/v1"",""codecid"":12},
              {""id"":32,""base_url"":""//host/v2"",""codecid"":7,""backup_url"":[""//host/b""]}],
              ""audio"":[{""bandwidth"":1,""baseUrl"":""//host/a1""},{""bandwidth"":2,""baseUrl"":""//host/a2""}]}}");
            var p = new Playback(dash, 32);
            Check(p.Qualities.Count == 1 && p.Qualities[32] == "SD" && p.Tracks.Count == 2 &&
                p.Tracks[0].Urls[0] == "https://host/v2" && p.Tracks[0].Urls.Length == 2 &&
                p.Tracks[1].Urls[0].EndsWith("a2") && new Playback(dash, 80).Tracks.Count == 0, "DASH selection");
            var direct = new Playback(BiliApi.Parse(@"{""quality"":16,""durl"":[{""size"":123,""url"":""https://host/video.mp4""}]}"), 16);
            Check(!direct.Dash && direct.Tracks.Single().Size == 123, "direct MP4");
            var flv = new Playback(BiliApi.Parse(@"{""quality"":32,""format"":""flv480"",""durl"":[
                {""url"":""https://host/1.flv""},{""url"":""https://host/2.flv""}]}"), 32);
            Check(flv.Flv && !flv.Dash && flv.Tracks.Count == 2, "legacy FLV segments");
            string srt = Sidecars.ToSrt(BiliApi.Parse(@"{""body"":[{""from"":1.125,""to"":3600.25,""content"":""test""}]}"));
            Check(srt == "1\r\n00:00:01,125 --> 01:00:00,250\r\ntest\r\n\r\n", "SRT");
            Check(DownloadTask.SafeName("a:b/c. ", 20) == "abc", "file names");
            bool rejected = false;
            try { MediaTransfer.CheckRange("bytes 1-3/15", 0, 3); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected, "incorrect Content-Range rejected");
            TestTransfer(root, true);
            TestTransfer(root, false);
            if (File.Exists(Path.Combine(root, "video.mp4")))
            {
                var output = Path.Combine(root, "merged.mp4");
                DownloadTask.Mux(DownloadTask.FindFfmpeg(), Path.Combine(root, "video.mp4"),
                    Path.Combine(root, "audio.m4a"), output, CancellationToken.None);
                Check(File.Exists(output) && new FileInfo(output).Length > 0, "FFmpeg mux");
            }
            var app = new System.Windows.Application();
            app.Resources["Version"] = "Test";
            new Bili_dl.MainWindow();
            var configPath = Path.Combine(root, "Config.dat");
            ConfigUtil.ConfigManager.Init(configPath);
            ConfigUtil.ConfigManager.GetSettings().TempPath = root;
            var option = new DownloadOption();
            var quality = new VideoInfo.Page.Quality { Page = episode, Qn = 32, Description = "SD" };
            var info = new DownloadInfo(quality, 3) { SkipComments = true };
            var task = new DownloadTask(info);
            DownloadManager.StopAll().GetAwaiter().GetResult();
            Check(DownloadManager.AppendAll(new System.Collections.Generic.List<DownloadTask> { task, new DownloadTask(info) }) == 1,
                "batch deduplication");
            ConfigUtil.ConfigManager.ConfirmStatement();
            ConfigUtil.ConfigManager.Init(configPath);
            var loaded = ConfigUtil.ConfigManager.GetDownloadInfos().Single();
            Check(loaded.ContentId == 7000000000 && loaded.EpisodeId == 123 && loaded.SkipComments
                && !loaded.SkipSubtitles && loaded.Threads == 3, "queue persistence");
            var source = Path.Combine(root, "old");
            var destination = Path.Combine(root, "new");
            Directory.CreateDirectory(source);
            const string part = "bili-5000000000-7000000000-32-0-32-123-456.0-455";
            const string other = "bili-5000000000-7000000000-32-notes.txt";
            File.WriteAllText(Path.Combine(source, part), "test");
            File.WriteAllText(Path.Combine(source, other), "keep");
            Bili_dl.MainWindow.MoveDownloadParts(source, destination);
            Check(File.Exists(Path.Combine(destination, part)) && File.Exists(Path.Combine(source, other)),
                "only download parts moved");
            new DownloadQueueItem(task);
            new Bili_dl.SettingPanel();
            new DownloadQueue();
            new BiliLogin.MoblieLoginWindow(null);
            new BiliUser.FavList();
            Check(true, "WPF initialization");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    static void TestTransfer(string root, bool ranges)
    {
        byte[] source = new byte[3000123];
        new Random(42).NextBytes(source);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = "http://" + listener.LocalEndpoint + "/";
        bool resumed = false;
        var server = Task.Run(() =>
        {
            for (int i = 0; i < (ranges ? 3 : 2); i++)
            using (var client = listener.AcceptTcpClient())
            using (var stream = client.GetStream())
            {
                int start = 0, end = source.Length - 1;
                var reader = new StreamReader(stream, Encoding.ASCII);
                string line;
                while (!string.IsNullOrEmpty(line = reader.ReadLine()))
                {
                    var match = Regex.Match(line, @"Range: bytes=(\d+)-(\d+)", RegexOptions.IgnoreCase);
                    if (!ranges || !match.Success) continue;
                    start = int.Parse(match.Groups[1].Value);
                    end = int.Parse(match.Groups[2].Value);
                    if (start == 111) resumed = true;
                }
                string status = ranges ? "206 Partial Content\r\nContent-Range: bytes " + start + "-" + end + "/" + source.Length : "200 OK";
                string header = "HTTP/1.1 " + status + "\r\nContent-Type: video/mp4\r\nConnection: close\r\nContent-Length: " + (end-start+1) + "\r\n\r\n";
                var bytes = Encoding.ASCII.GetBytes(header);
                stream.Write(bytes, 0, bytes.Length);
                if (ranges || i > 0) stream.Write(source, start, end-start+1);
            }
        });
        try
        {
            string prefix = Path.Combine(root, ranges ? "range" : "whole");
            var track = new Playback.Track(BiliApi.Parse(@"{""url"":""https://example.org/content""}"));
            var transfer = new MediaTransfer(track, prefix, 2, 1, CancellationToken.None, _ => { },
                _ => WebRequest.CreateHttp(endpoint));
            if (ranges) File.WriteAllBytes(prefix + "-0-0-3000123.0-1500060", source.Take(111).ToArray());
            Check(transfer.Probe() == source.Length && File.ReadAllBytes(transfer.Download()).SequenceEqual(source)
                && (!ranges || resumed), ranges ? "parallel range resume" : "server without ranges");
            server.GetAwaiter().GetResult();
        }
        finally { listener.Stop(); }
    }
}
