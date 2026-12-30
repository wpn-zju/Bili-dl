using Bili;
using JsonUtil;
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace BiliSearch
{
    /// <summary>
    /// SearchResultBox.xaml 的交互逻辑
    /// Author: Xuan525
    /// Date: 24/04/2019
    /// </summary>
    public partial class ResultBox : UserControl
    {
        /// <summary>
        /// Selected delegate.
        /// </summary>
        /// <param name="title">Title of the selected item</param>
        /// <param name="id">Aid/Season-id of the selected item</param>
        public delegate void SelectedDel(string title, object id, string type);
        /// <summary>
        /// Occurs when a Video has been selected.
        /// </summary>
        public event SelectedDel VideoSelected;
        /// <summary>
        /// Occurs when a Season has been selected.
        /// </summary>
        public event SelectedDel SeasonSelected;
        /// <summary>
        /// Occurs when a User has been selected.
        /// </summary>
        public event SelectedDel UserSelected;


        /// <summary>
        /// History Selected delegate.
        /// </summary>
        /// <param name="text">History</param>
        public delegate void HistorySelectedDel(string text);
        /// <summary>
        /// Occurs when a History has been selected.
        /// </summary>
        public event HistorySelectedDel HistorySelected;

        /// <summary>
        /// Class <c>Video</c> models the info of a Video.
        /// Author: Xuan525
        /// Date: 15/06/2021
        /// </summary>
        public class Video
        {
            public string Pic;
            public string Title;
            public long Play;
            public long Pubdate;
            public string Author;
            public long Aid;

            public Video(Json.Value json)
            {
                Pic = BiliApi.Https(json.Text("pic"));
                Title = WebUtility.HtmlDecode(json.Text("title"));
                Play = json.Int("play");
                Pubdate = json.Int("pubdate", json.Int("created"));
                Author = json.Text("author");
                Aid = json.Int("aid");
            }
        }

        /// <summary>
        /// Class <c>Season</c> models the info of a Season.
        /// Author: Xuan525
        /// Date: 24/04/2019
        /// </summary>
        public class Season
        {
            public string Cover;
            public string Title;
            public string Styles;
            public string Areas;
            public long Pubtime;
            public string Cv;
            public string Description;
            public long SeasonId;
            public string SeasonTypeName;
            public string OrgTitle;

            public Season(Json.Value json)
            {
                Cover = BiliApi.Https(json.Text("cover"));
                Title = WebUtility.HtmlDecode(json.Text("title"));
                Styles = json.Text("styles");
                Areas = json.Text("areas");
                Pubtime = json.Int("pubtime");
                Cv = json.Text("cv");
                Description = json.Text("desc");
                SeasonId = json.Int("season_id");
                SeasonTypeName = json.Text("season_type_name");
                OrgTitle = WebUtility.HtmlDecode(json.Text("org_title"));
            }
        }

        /// <summary>
        /// Class <c>User</c> models the info of a User.
        /// Author: Xuan525
        /// Date: 24/04/2019
        /// </summary>
        public class User
        {
            public long Mid;
            public string Upic;
            public string Uname;
            public long Videos;
            public long Fans;
            public string Usign;

            public User(Json.Value json)
            {
                Mid = json.Int("mid");
                Upic = BiliApi.Https(json.Text("upic"));
                Uname = json.Text("uname");
                Videos = json.Int("videos");
                Fans = json.Int("fans");
                Usign = json.Text("usign");
            }
        }

        public ResultBox()
        {
            InitializeComponent();
        }

        public string SearchText;
        public string NavType;
        public RadioButton TypeBtn;

        private CancellationTokenSource cancellationTokenSource;

        /// <summary>
        /// Search a text asynchronously.
        /// </summary>
        /// <param name="text">text</param>
        public async void SearchAsync(string text, int pagenum)
        {
            SearchText = text = text?.Trim() ?? "";
            cancellationTokenSource?.Cancel();
            LoadingPrompt.Visibility = Visibility.Hidden;
            NoMoreGrid.Visibility = Visibility.Collapsed;
            cancellationTokenSource = new CancellationTokenSource();
            var token = cancellationTokenSource.Token;
            var shortUrl = VideoLink.ShortUrl(text);
            if (shortUrl != null)
            {
                HistoryBox.Insert(text);
                HistoryBox.Visibility = Visibility.Hidden;
                ContentViewer.Visibility = Visibility.Collapsed;
                LoadingPrompt.Visibility = Visibility.Visible;
                try
                {
                    var resolved = await Task.Run(() => VideoLink.Resolve(shortUrl));
                    if (!token.IsCancellationRequested) VideoSelected?.Invoke(text, resolved, "link");
                }
                catch (Exception ex)
                {
                    if (token.IsCancellationRequested) return;
                    ResultMessage.Text = ex.Message;
                    NoMoreGrid.Visibility = Visibility.Visible;
                }
                finally
                {
                    if (!token.IsCancellationRequested) LoadingPrompt.Visibility = Visibility.Hidden;
                }
                return;
            }
            if (VideoLink.TryParse(text, out var link))
            {
                HistoryBox.Insert(text);
                VideoSelected?.Invoke(text, link, "link");
                return;
            }

            ContentViewer.ScrollToHome();
            ContentPanel.Children.Clear();
            PagesBox.Visibility = Visibility.Hidden;
            ContentViewer.Visibility = Visibility.Collapsed;
            if (text.Length == 0)
            {
                HistoryBox.Visibility = Visibility.Visible;
                return;
            }
            HistoryBox.Insert(text);
            HistoryBox.Visibility = Visibility.Hidden;
            LoadingPrompt.Visibility = Visibility.Visible;
            string type = NavType ?? "video";
            try
            {
                var query = new Dictionary<string, string>
                {
                    { "highlight", "1" }, { "search_type", type },
                    { "keyword", text }, { "page", pagenum.ToString() }
                };
                var json = await BiliApi.RequestJsonResultAsync(BiliApi.Api + "/x/web-interface/wbi/search/type", query, true);
                if (token.IsCancellationRequested) return;
                var data = json.Data();
                ShowResult(data, type);
                if (ContentPanel.Children.Count == 0)
                {
                    ResultMessage.Text = "没有相关数据";
                    NoMoreGrid.Visibility = Visibility.Visible;
                    return;
                }
                PagesBox.SetPage((int)data.Int("numPages", 1), pagenum, false);
                PagesBox.Visibility = Visibility.Visible;
                ContentViewer.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                if (token.IsCancellationRequested) return;
                ResultMessage.Text = "搜索失败，" + ex.Message;
                NoMoreGrid.Visibility = Visibility.Visible;
            }
            finally
            {
                if (!token.IsCancellationRequested) LoadingPrompt.Visibility = Visibility.Hidden;
            }
        }

        private void ShowResult(Json.Value data, string type)
        {
            switch (type)
            {
                case "video":
                    foreach (Json.Value v in data.Items("result"))
                    {
                        Video video = new Video(v);
                        ResultVideo resultVideo = new ResultVideo(video);
                        resultVideo.PreviewMouseLeftButtonDown += ResultVideo_PreviewMouseLeftButtonDown;
                        ContentPanel.Children.Add(resultVideo);
                    }
                    break;
                case "media_bangumi":
                case "media_ft":
                    foreach (var v in data.Items("result"))
                    {
                        var result = new ResultSeason(new Season(v));
                        result.PreviewMouseLeftButtonDown += ResultSeason_PreviewMouseLeftButtonDown;
                        ContentPanel.Children.Add(result);
                    }
                    break;
                case "bili_user":
                    foreach (Json.Value v in data.Items("result"))
                    {
                        User user = new User(v);
                        ResultUser resultUser = new ResultUser(user);
                        resultUser.PreviewMouseLeftButtonDown += ResultUser_PreviewMouseLeftButtonDown;
                        ContentPanel.Children.Add(resultUser);
                    }
                    break;
            }

        }

        private void ResultUser_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            UserSelected?.Invoke(null, ((ResultUser)sender).Mid, "mid");
        }

        private void ResultSeason_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            SeasonSelected?.Invoke(((ResultSeason)sender).Title, ((ResultSeason)sender).SeasonId, "sid");
        }

        private void ResultVideo_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            VideoSelected?.Invoke(((ResultVideo)sender).Title, ((ResultVideo)sender).Aid, "aid");
        }

        private void RadioButton_Checked(object sender, RoutedEventArgs e)
        {
            TypeBtn = (RadioButton)sender;
            NavType = ((RadioButton)sender).Tag.ToString();
            if (SearchText != null && SearchText != "")
            {
                SearchAsync(SearchText, 1);
            }
        }

        public void SetHistory(List<string> history)
        {
            HistoryBox.SetHistory(history);
        }

        private void HistoryList_Search(string text)
        {
            HistorySelected?.Invoke(text);
            SearchAsync(text, 1);
        }

        private void PagesBox_JumpTo(int pagenum)
        {
            SearchAsync(SearchText, pagenum);
        }
    }
}
