using Bili;
using JsonUtil;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace BiliSearch
{
    /// <summary>
    /// FavList.xaml 的交互逻辑
    /// </summary>
    public partial class UserVideoList : UserControl
    {
        /// <summary>
        /// Selected delegate.
        /// </summary>
        /// <param name="title">Title of the selected item</param>
        /// <param name="id">Aid/Season-id of the selected item</param>
        public delegate void SelectedDel(string title, long id);
        /// <summary>
        /// Occurs when a Video has been selected.
        /// </summary>
        public event SelectedDel VideoSelected;

        private long Mid;

        public UserVideoList()
        {
            InitializeComponent();
        }

        private CancellationTokenSource cancellationTokenSource;
        public async void LoadAsync(long mid, int page, bool init)
        {
            Mid = mid;
            if (cancellationTokenSource != null)
                cancellationTokenSource.Cancel();
            ContentViewer.ScrollToHome();
            ContentPanel.Children.Clear();
            PagesBox.Visibility = Visibility.Hidden;

            cancellationTokenSource = new CancellationTokenSource();
            CancellationToken cancellationToken = cancellationTokenSource.Token;

            LoadingPrompt.Visibility = Visibility.Visible;
            try
            {
                var query = new Dictionary<string, string>
                {
                    { "mid", mid.ToString() }, { "ps", "30" }, { "pn", page.ToString() },
                    { "order", "pubdate" }, { "tid", "0" }, { "keyword", "" }, { "platform", "web" }
                };
                var json = await BiliApi.RequestJsonResultAsync(BiliApi.Api + "/x/space/wbi/arc/search", query, true);
                if (cancellationToken.IsCancellationRequested) return;
                var data = json.Data();
                foreach (var v in data.Field("list").Items("vlist"))
                {
                    var resultVideo = new ResultVideo(new ResultBox.Video(v));
                    resultVideo.PreviewMouseLeftButtonDown += ResultVideo_PreviewMouseLeftButtonDown;
                    ContentPanel.Children.Add(resultVideo);
                }
                if (ContentPanel.Children.Count == 0)
                    ContentPanel.Children.Add(new TextBlock { Text = "暂无投稿" });
                var pagination = data.Field("page");
                var pages = (int)Math.Ceiling(pagination.Int("count") / (double)Math.Max(1, pagination.Int("ps", 30)));
                if (init) PagesBox.SetPage(pages, 1, true);
                if (pages > 1) PagesBox.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                if (!cancellationToken.IsCancellationRequested)
                    ContentPanel.Children.Add(new TextBlock { Text = ex.Message, TextWrapping = TextWrapping.Wrap });
            }
            finally
            {
                if (!cancellationToken.IsCancellationRequested) LoadingPrompt.Visibility = Visibility.Hidden;
            }
        }

        private void ResultVideo_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            VideoSelected?.Invoke(((ResultVideo)sender).Title, ((ResultVideo)sender).Aid);
        }

        private void PagesBox_JumpTo(int pagenum)
        {
            LoadAsync(Mid, pagenum, false);
        }
    }
}
