using Bili;
using JsonUtil;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Xml;

namespace BiliDownload
{
    internal static class Sidecars
    {
        internal static void Save(DownloadTask task, string stem, CancellationToken token)
        {
            if (!task.Info.SkipComments)
                Optional(() =>
                {
                    var text = BiliApi.RequestTextResult(BiliApi.Api + "/x/v1/dm/list.so",
                        new Dictionary<string, string> { { "oid", task.Cid.ToString() } });
                    using (var reader = XmlReader.Create(new StringReader(text)))
                    {
                        if (reader.MoveToContent() != XmlNodeType.Element || reader.Name != "i") return;
                        while (reader.Read()) { }
                    }
                    File.WriteAllText(stem + ".xml", text, Encoding.UTF8);
                });

            token.ThrowIfCancellationRequested();
            if (task.Info.SkipSubtitles) return;
            Optional(() =>
            {
                var query = new Dictionary<string, string>
                {
                    { "aid", task.Aid.ToString() }, { "cid", task.Cid.ToString() }
                };
                var data = BiliApi.RequestJsonResult(BiliApi.Api + "/x/player/wbi/v2", query, true).Data();
                foreach (var item in data.Field("subtitle").Items("subtitles"))
                {
                    token.ThrowIfCancellationRequested();
                    Optional(() =>
                    {
                        string url = BiliApi.Https(item.Text("subtitle_url"));
                        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https") return;
                        string name = stem + "." + DownloadTask.SafeName(item.Text("lan", item.Text("lan_doc")), 20);
                        string text = BiliApi.RequestTextResult(url);
                        string srt = ToSrt(BiliApi.Parse(text));
                        File.WriteAllText(name + ".json", text, Encoding.UTF8);
                        if (srt.Length > 0) File.WriteAllText(name + ".srt", srt, Encoding.UTF8);
                    });
                }
            });
        }

        private static void Optional(Action save)
        {
            try { save(); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { System.Diagnostics.Trace.WriteLine("附加文件保存失败，" + ex.Message); }
        }

        internal static string ToSrt(Json.Value json)
        {
            var output = new StringBuilder();
            int count = 0;
            foreach (var line in json.Items("body"))
            {
                string text = line.Text("content").Trim();
                if (!(line.Field("from") is Json.Value.Number from) ||
                    !(line.Field("to") is Json.Value.Number to) ||
                    (double)from < 0 || (double)to <= (double)from || text.Length == 0) continue;
                output.AppendLine((++count).ToString());
                output.AppendLine(Time(from) + " --> " + Time(to));
                output.AppendLine(text).AppendLine();
            }
            return output.ToString();
        }

        private static string Time(double seconds)
        {
            var time = TimeSpan.FromSeconds(seconds);
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00},{3:000}",
                (int)time.TotalHours, time.Minutes, time.Seconds, time.Milliseconds);
        }
    }
}
