using ConfigUtil;
using System;
using System.Collections.Generic;
using Bili;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace BiliDownload
{
    /// <summary>
    /// DownloadOptionPannel.xaml 的交互逻辑
    /// Author: Xuan525
    /// Date: 24/04/2019
    /// </summary>
    public partial class DownloadOption : UserControl
    {
        public event Action<List<DownloadTask>> TasksCreated;

        private int selection;

        public DownloadOption()
        {
            InitializeComponent();
        }

        public void ShowParts(string title, long id, bool isSeason)
        {
            if (VideoLink.TryParse((isSeason ? "ss" : "av") + id, out var link)) ShowLink(link);
        }

        public void ShowPartsBv(string title, string bvid)
        {
            if (VideoLink.TryParse(bvid, out var link)) ShowLink(link);
        }

        public async void ShowLink(VideoLink link)
        {
            TitleBox.Text = "正在读取视频信息…";
            PartsLoadingPrompt.Visibility = Visibility.Visible;
            try
            {
                var video = await VideoInfo.LoadAsync(link);
                TitleBox.Text = video.Title;
                foreach (var page in video.pages)
                    PageList.Items.Add(Item(page.Index + " - " + page.Part, page));
                AllParts.IsEnabled = video.pages.Count > 1;
                int index = link.Parameter == "ep_id"
                    ? video.pages.FindIndex(x => x.EpisodeId.ToString() == link.Value)
                    : Math.Max(link.Page - 1, 0);
                if (index >= 0 && index < video.pages.Count)
                {
                    PageList.SelectedIndex = index;
                    PageList.ScrollIntoView(PageList.SelectedItem);
                }
                else TitleBox.Text = "未找到指定分集，请从列表选择";
            }
            catch (Exception ex) { TitleBox.Text = ex.Message; TitleBox.ToolTip = ex.Message; }
            finally { PartsLoadingPrompt.Visibility = Visibility.Hidden; }
        }

        private static ListBoxItem Item(string label, object value)
        {
            return new ListBoxItem
            {
                Tag = value, ToolTip = label, IsEnabled = value != null,
                Content = new TextBlock { Text = label, TextWrapping = value == null ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }
            };
        }

        private async void PageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!(PageList.SelectedItem is ListBoxItem item)) return;
            int current = ++selection;
            QualitiesLoadingPrompt.Visibility = Visibility.Visible;
            QualityList.Items.Clear();
            var page = (VideoInfo.Page)item.Tag;
            try
            {
                var qualities = await Task.Run(page.GetQualities);
                if (current != selection) return;
                foreach (var quality in qualities)
                    QualityList.Items.Add(Item(quality.Description, quality));
            }
            catch (Exception ex)
            {
                if (current == selection) QualityList.Items.Add(Item(ex.Message, null));
            }
            finally
            {
                if (current == selection) QualitiesLoadingPrompt.Visibility = Visibility.Hidden;
            }
        }

        private void QualityListItem_Selected(object sender, RoutedEventArgs e)
        {
            var quality = (VideoInfo.Page.Quality)((ListBoxItem)sender).Tag;
            if (quality == null) return;
            var pages = AllParts.IsChecked == true
                ? PageList.Items.Cast<ListBoxItem>().Select(x => (VideoInfo.Page)x.Tag)
                : new[] { quality.Page };
            var tasks = new List<DownloadTask>();
            foreach (var page in pages)
            {
                var choice = new VideoInfo.Page.Quality { Page = page, Qn = quality.Qn, Description = quality.Description };
                var info = new DownloadInfo(choice, ConfigManager.GetSettings().DownloadThreads)
                {
                    SkipComments = Comments.IsChecked != true,
                    SkipSubtitles = Subtitles.IsChecked != true
                };
                tasks.Add(new DownloadTask(info));
            }
            TasksCreated?.Invoke(tasks);
            QualityList.SelectedIndex = -1;
        }

        private void DownloadPanel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
        }

        private void DownloadOptionGrid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            ((Grid)this.Parent).Children.Remove(this);
        }
    }
}
