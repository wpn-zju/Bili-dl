using Bili;
using JsonUtil;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace BiliDownload
{
    public class VideoInfo
    {
        public string Title;
        public List<Page> pages = new List<Page>();

        public VideoInfo(Json.Value json, bool season)
        {
            Title = json.Text("title");
            foreach (var p in json.Items(season ? "episodes" : "pages"))
            {
                var page = new Page
                {
                    Title = Title,
                    Aid = season ? p.Int("aid") : json.Int("aid"),
                    Cid = p.Int("cid"),
                    EpisodeId = season ? p.Int("id", p.Int("ep_id")) : 0,
                    Num = (uint)p.Int("page", pages.Count + 1),
                    Pic = BiliApi.Https(season ? p.Text("cover") : json.Text("pic")),
                    Part = season ? p.Text("long_title") : p.Text("part")
                };
                page.Index = season ? p.Text("title", page.Num.ToString()) : page.Num.ToString();
                if (page.Part.Length == 0) page.Part = Title;
                if (page.Aid > 0 && page.Cid > 0 && (!season || page.EpisodeId > 0))
                    pages.Add(page);
            }
            if (pages.Count == 0) throw new InvalidDataException("没有可用的分集");
        }

        public static async Task<VideoInfo> LoadAsync(VideoLink link)
        {
            var query = new Dictionary<string, string> { { link.Parameter, link.Value } };
            var path = link.Season ? "/pgc/view/web/season" : "/x/web-interface/view";
            var json = await BiliApi.RequestJsonResultAsync(BiliApi.Api + path, query);
            return new VideoInfo(json.Data(link.Season ? "result" : "data"), link.Season);
        }

        public class Page
        {
            public string Title, Index, Part, Pic;
            public long Aid, Cid, EpisodeId;
            public uint Num;

            public List<Quality> GetQualities()
            {
                var playback = Playback.Load(Aid, Cid, EpisodeId, 127, DownloadTask.FindFfmpeg() != null);
                return playback.Qualities.Select(q => new Quality
                {
                    Page = this, Qn = q.Key, Description = q.Value
                }).ToList();
            }

            public class Quality
            {
                public Page Page;
                public uint Qn;
                public string Description;
            }
        }
    }
}
