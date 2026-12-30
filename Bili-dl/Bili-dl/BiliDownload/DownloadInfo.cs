using System;

namespace BiliDownload
{
    /// <summary>
    /// Class <c>DownloadInfo</c> models the info of a download task.
    /// Author: Xuan525
    /// Date: 24/04/2019
    /// </summary>
    [Serializable]
    public class DownloadInfo
    {
        public string Title;
        public string Index;
        public uint Aid;
        public uint Num;
        public uint Cid;
        public string Part;
        public uint Qn;
        public string Description;
        public int Threads;
        public string Pic;
        public bool MergeRequired;

        // Keep the original fields for existing serialized queues.
        [System.Runtime.Serialization.OptionalField] public long VideoId;
        [System.Runtime.Serialization.OptionalField] public long ContentId;
        [System.Runtime.Serialization.OptionalField] public long EpisodeId;
        [System.Runtime.Serialization.OptionalField] public bool SkipComments;
        [System.Runtime.Serialization.OptionalField] public bool SkipSubtitles;

        public DownloadInfo(VideoInfo.Page.Quality quality, int threads)
        {
            var page = quality.Page;
            Title = page.Title;
            Index = page.Index;
            VideoId = page.Aid;
            ContentId = page.Cid;
            EpisodeId = page.EpisodeId;
            Num = page.Num;
            Part = page.Part;
            Qn = quality.Qn;
            Description = quality.Description;
            Threads = threads;
            Pic = page.Pic;
        }
    }
}
