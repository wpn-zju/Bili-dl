using Bili;
using JsonUtil;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace BiliUser
{
    /// <summary>
    /// FavList.xaml 的交互逻辑
    /// </summary>
    public partial class FavList : UserControl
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

        public FavList()
        {
            InitializeComponent();
            PagesBox.JumpTo += PagesBox_JumpTo;
        }

        private CancellationTokenSource cancellationTokenSource;
        public async void LoadAsync()
        {
            LoadingPromptList.Visibility = Visibility.Visible;
            PagesBox.Visibility = Visibility.Hidden;
            try
            {
                var nav = await BiliApi.RequestJsonResultAsync(BiliApi.Api + "/x/web-interface/nav");
                var query = new Dictionary<string, string> { { "up_mid", nav.Data().Int("mid").ToString() } };
                var folders = await BiliApi.RequestJsonResultAsync(BiliApi.Api + "/x/v3/fav/folder/created/list-all", query);
                foreach (var folder in folders.Data().Items("list"))
                    AddFavFolder(new FavFolder(folder.Text("title"), (int)folder.Int("media_count"), folder.Int("id")));
            }
            catch (Exception ex) { ContentPanel.Children.Add(new TextBlock { Text = ex.Message }); }
            finally
            {
                AddFavFolder(new FavFolder(FavFolder.SpecialFolder.ToView));
                LoadingPromptList.Visibility = Visibility.Hidden;
            }
        }

        private readonly List<FavFolder> FavFolders = new List<FavFolder>();
        private void AddFavFolder(FavFolder favFolder)
        {
            favFolder.Selected += FavFolder_Selected; ;
            FavFolders.Add(favFolder);
            FavFoldersStack.Children.Add(favFolder);
        }

        private void FavFolder_Selected(FavFolder sender)
        {
            foreach (FavFolder f in FavFolders)
            {
                f.InActive();
            }

            sender.Active();
            ShowFolder(sender.Mid, 1, true);
        }

        private void FavItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            FavItem favItemSender = (FavItem)sender;
            VideoSelected?.Invoke(favItemSender.Title, favItemSender.Id);
        }

        private long MediaId;
        private async void ShowFolder(long mediaId, int pagenum, bool init)
        {
            cancellationTokenSource?.Cancel();
            cancellationTokenSource = new CancellationTokenSource();
            var token = cancellationTokenSource.Token;
            ContentViewer.ScrollToHome();
            ContentPanel.Children.Clear();
            MediaId = mediaId;
            LoadingPromptFolder.Visibility = Visibility.Visible;
            PagesBox.Visibility = Visibility.Hidden;
            bool fav = mediaId >= 0;
            try
            {
                var args = new Dictionary<string, string> { { "pn", pagenum.ToString() }, { "ps", "20" } };
                if (fav)
                {
                    args.Add("media_id", mediaId.ToString());
                    args.Add("order", "mtime");
                    args.Add("type", "0");
                    args.Add("platform", "web");
                }
                var path = fav ? "/x/v3/fav/resource/list" : "/x/v2/history/toview/web";
                var response = await BiliApi.RequestJsonResultAsync(BiliApi.Api + path, args);
                if (token.IsCancellationRequested) return;
                var data = response.Data();
                foreach (var media in data.Items(fav ? "medias" : "list"))
                {
                    if (fav && media.Int("type", 2) != 2) continue;
                    var item = new FavItem(media.Text("title"), BiliApi.Https(media.Text(fav ? "cover" : "pic")),
                        media.Int(fav ? "fav_time" : "add_at"), media.Int(fav ? "id" : "aid"));
                    item.PreviewMouseLeftButtonDown += FavItem_PreviewMouseLeftButtonDown;
                    ContentPanel.Children.Add(item);
                }
                long count = fav ? data.Field("info").Int("media_count") : data.Int("count");
                if (init) PagesBox.SetPage((int)Math.Ceiling(count / 20.0), 1, true);
                if (count > 20) PagesBox.Visibility = Visibility.Visible;
                if (ContentPanel.Children.Count == 0)
                    ContentPanel.Children.Add(new TextBlock { Text = "本页没有视频" });
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    ContentPanel.Children.Add(new TextBlock { Text = ex.Message });
            }
            finally
            {
                if (!token.IsCancellationRequested) LoadingPromptFolder.Visibility = Visibility.Hidden;
            }
        }

        private void PagesBox_JumpTo(int pagenum)
        {
            ShowFolder(MediaId, pagenum, false);
        }

        private void FavGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            ((Grid)this.Parent).Children.Remove(this);
        }

        private void FavPanel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
        }
    }
}
