using ConfigUtil;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BiliDownload
{
    public static class DownloadManager
    {
        public static List<DownloadTask> TaskList { get; } = new List<DownloadTask>();
        public static event Action<DownloadTask> Appended;
        private static bool closing;

        public static int AppendAll(List<DownloadTask> tasks)
        {
            var existing = new HashSet<(long, long, uint)>(TaskList.Select(x => (x.Aid, x.Cid, x.Qn)));
            var added = tasks.Where(t => existing.Add((t.Aid, t.Cid, t.Qn))).ToList();
            ConfigManager.AppendDownloadInfos(added.Select(t => t.Info));
            foreach (var task in added)
            {
                task.Finished += Finished;
                TaskList.Add(task);
                Appended?.Invoke(task);
            }
            Schedule();
            return added.Count;
        }

        internal static void Schedule()
        {
            if (closing || TaskList.Any(x => x.IsRunning)) return;
            TaskList.FirstOrDefault(x => x.State == DownloadTask.Status.Waiting)?.Start();
        }

        private static void Finished(DownloadTask task, string path)
        {
            TaskList.Remove(task);
            ConfigManager.RemoveDownloadInfo(task.Info);
        }

        public static void Retry(DownloadTask task)
        {
            if (task.IsRunning || task.Error == null || !TaskList.Contains(task)) return;
            task.Reset();
            Schedule();
        }

        public static async Task Remove(DownloadTask task)
        {
            try { await task.Stop(); }
            catch (Exception ex) { System.Diagnostics.Trace.WriteLine(ex.Message); }
            task.Clean();
            TaskList.Remove(task);
            ConfigManager.RemoveDownloadInfo(task.Info);
            Schedule();
        }

        public static Task StopAll()
        {
            closing = true;
            return Task.WhenAll(TaskList.Where(t => t.IsRunning).Select(t => t.Stop()));
        }
    }
}
