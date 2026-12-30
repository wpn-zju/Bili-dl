using System;
using System.Text.RegularExpressions;

namespace Bili
{
    public sealed class VideoLink
    {
        public string Parameter { get; private set; }
        public string Value { get; private set; }
        public int Page { get; private set; }
        public bool Season => Parameter == "season_id" || Parameter == "ep_id";

        public static string ShortUrl(string text)
        {
            var m = Regex.Match(text ?? "", @"(?:^|\s)(?:https?://)?b23\.tv/([A-Za-z0-9_-]+)", RegexOptions.IgnoreCase);
            return m.Success ? "https://b23.tv/" + m.Groups[1].Value : null;
        }

        public static VideoLink Resolve(string url)
        {
            var request = BiliApi.CreateRequest(url);
            request.AllowAutoRedirect = false;
            using (var response = request.GetResponse())
            {
                string location = response.Headers["Location"];
                if (TryParse(location, out var link)) return link;
                throw new System.IO.InvalidDataException("短链接没有指向可识别的视频或剧集");
            }
        }

        public static bool TryParse(string text, out VideoLink link)
        {
            link = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var match = Regex.Match(text.Trim(),
                @"(?:^|(?:^|//|\s)(?:www\.|m\.)?bilibili\.com/(?:video|bangumi/play)/)(?<kind>bv|av|ep|ss)(?<id>[a-z0-9]+)(?=$|[/?#\s])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!match.Success) return false;
            string kind = match.Groups["kind"].Value.ToLowerInvariant();
            string id = match.Groups["id"].Value;
            if (kind == "bv")
            {
                if (id.Length != 10) return false;
                id = "BV" + id;
            }
            else if (!long.TryParse(id, out long number) || number <= 0) return false;
            int.TryParse(Regex.Match(text, @"[?&]p=(\d+)").Groups[1].Value, out int page);
            link = new VideoLink
            {
                Parameter = kind == "bv" ? "bvid" : kind == "av" ? "aid" : kind == "ss" ? "season_id" : "ep_id",
                Value = id,
                Page = page
            };
            return true;
        }
    }
}
