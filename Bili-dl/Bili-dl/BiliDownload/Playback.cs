using Bili;
using JsonUtil;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BiliDownload
{
    internal sealed class Playback
    {
        internal sealed class Track
        {
            public string[] Urls;
            public long Size;
            public long Id;
            public long Bandwidth;
            public bool Avc;

            public Track(Json.Value stream)
            {
                string url = stream.Text("baseUrl", stream.Text("base_url", stream.Text("url")));
                Urls = new[] { url }.Concat(stream.Items("backupUrl").Concat(stream.Items("backup_url"))
                    .OfType<Json.Value.String>().Select(x => (string)x))
                    .Select(BiliApi.Https).Where(x => Uri.TryCreate(x, UriKind.Absolute, out Uri uri)
                        && uri.Scheme == Uri.UriSchemeHttps).Distinct().ToArray();
                Size = stream.Int("size");
                Id = stream.Int("id");
                Bandwidth = stream.Int("bandwidth");
                Avc = stream.Int("codecid") == 7 || stream.Text("codecs").StartsWith("avc");
            }
        }

        public readonly Dictionary<uint, string> Qualities = new Dictionary<uint, string>();
        public readonly List<Track> Tracks = new List<Track>();
        public bool Dash, Flv;

        public static Playback Load(long aid, long cid, long ep, uint quality, bool dash = true)
        {
            var args = new Dictionary<string, string>
            {
                { "avid", aid.ToString() }, { "cid", cid.ToString() }, { "qn", quality.ToString() },
                { "fnval", dash ? "4048" : "1" }, { "fnver", "0" }, { "fourk", "1" }
            };
            if (ep > 0) args.Add("ep_id", ep.ToString());
            var path = ep > 0 ? "/pgc/player/web/v2/playurl" : "/x/player/wbi/playurl";
            var json = BiliApi.RequestJsonResult(BiliApi.Api + path, args, ep == 0);
            var data = json.Data(json.Field("result") is Json.Value.Object ? "result" : "data");
            CheckAccess(data);
            return new Playback(data.Field("video_info") ?? data, quality);
        }

        private static void CheckAccess(Json.Value data)
        {
            foreach (string field in new[] { "is_preview", "is_drm" })
                if (data.Int(field) == 1 || data.Field(field) is Json.Value.Boolean flag && (bool)flag)
                    throw new InvalidDataException("当前内容仅供试看或需授权，请检查账号权限");
        }

        internal Playback(Json.Value data, uint requested)
        {
            CheckAccess(data);
            var names = new Dictionary<uint, string>();
            var descriptions = data.Items("accept_description").ToArray();
            int i = 0;
            foreach (var id in data.Items("accept_quality"))
            {
                if (id is Json.Value.Number && i < descriptions.Length && descriptions[i] is Json.Value.String)
                    names[(uint)id] = descriptions[i];
                i++;
            }
            foreach (var format in data.Items("support_formats"))
            {
                var description = format.Text("new_description", format.Text("display_desc"));
                if (description.Length > 0) names[(uint)format.Int("quality")] = description;
            }

            var dash = data.Field("dash");
            var videos = dash.Items("video").Select(x => new Track(x))
                .Where(x => x.Id > 0 && x.Urls.Length > 0).OrderByDescending(x => x.Id).ToList();
            Dash = videos.Count > 0;
            if (Dash)
            {
                foreach (var v in videos)
                    AddQuality((uint)v.Id, names);
                var video = videos.Where(x => x.Id == requested).OrderByDescending(x => x.Avc)
                    .ThenByDescending(x => x.Bandwidth).FirstOrDefault();
                if (video != null)
                {
                    Tracks.Add(video);
                    var audio = dash.Items("audio").Select(x => new Track(x)).Where(x => x.Urls.Length > 0)
                        .OrderByDescending(x => x.Bandwidth).FirstOrDefault();
                    if (audio != null) Tracks.Add(audio);
                    else if (dash.Items("audio").Any() || dash.Field("dolby").Items("audio").Any() ||
                        dash.Field("flac").Field("audio") is Json.Value.Object)
                        throw new InvalidDataException("没有兼容的音轨");
                }
            }
            else
            {
                uint actual = (uint)data.Int("quality");
                var files = data.Items("durl").Select(x => new Track(x)).ToList();
                if (actual > 0 && files.Count > 0 && files.All(x => x.Urls.Length > 0))
                {
                    AddQuality(actual, names);
                    Flv = data.Text("format").Contains("flv");
                    if (actual == requested) Tracks.AddRange(files);
                }
            }
            if (Qualities.Count == 0) throw new InvalidDataException("未返回可下载的视频，请检查登录状态和播放权限");
        }

        private void AddQuality(uint id, Dictionary<uint, string> names)
        {
            Qualities[id] = names.TryGetValue(id, out string name) ? name : "清晰度 " + id;
        }
    }
}
