using Bili;
using System.Threading.Tasks;
using QRCoder;
using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows;

namespace BiliLogin
{
    /// <summary>
    /// Class <c>BiliLoginQR</c> used to request and listen a login QR code for bilibili.
    /// Author: Xuan525
    /// Date: 24/04/2019
    /// </summary>
    class BiliLoginQR
    {
        /// <summary>
        /// LoginUrlRecieved delegate.
        /// </summary>
        /// <param name="sender">Seader</param>
        /// <param name="url">login url</param>
        public delegate void LoginUrlRecievedDel(BiliLoginQR sender, string url);
        /// <summary>
        /// Occurs when a login url has been recieved.
        /// </summary>
        public event LoginUrlRecievedDel LoginUrlRecieved;

        /// <summary>
        /// QRImageLoaded delegate.
        /// </summary>
        /// <param name="sender">Sender</param>
        /// <param name="qrImage">QR code bitmap</param>
        public delegate void QRImageLoadedDel(BiliLoginQR sender, Bitmap qrImage);
        /// <summary>
        /// Occurs when a login QR code has been generated.
        /// </summary>
        public event QRImageLoadedDel QRImageLoaded;

        /// <summary>
        /// LoggedIn delegate.
        /// </summary>
        /// <param name="sender">Sender</param>
        /// <param name="cookies">Identity cookie</param>
        /// <param name="uid">Loged in uid</param>
        public delegate void LoggedInDel(BiliLoginQR sender, CookieCollection cookies, long uid);
        /// <summary>
        /// Occurs when user logged in.
        /// </summary>
        public event LoggedInDel LoggedIn;

        /// <summary>
        /// Updated delegate.
        /// </summary>
        /// <param name="sender">Sender</param>
        public delegate void UpdatedDel(BiliLoginQR sender);
        /// <summary>
        /// Occurs when a status info has been recieved.
        /// </summary>
        public event UpdatedDel Updated;

        /// <summary>
        /// ConnectionFailed delegate.
        /// </summary>
        /// <param name="sender">Seander</param>
        /// <param name="ex">Exception</param>
        public delegate void ConnectionFailedDel(BiliLoginQR sender, WebException ex);
        /// <summary>
        /// Occurs when connection failed.
        /// </summary>
        public event ConnectionFailedDel ConnectionFailed;

        /// <summary>
        /// Timeout delegate.
        /// </summary>
        /// <param name="sender">Sender</param>
        public delegate void TimeoutDel(BiliLoginQR sender);
        /// <summary>
        /// Occurs when the QR code is timeout.
        /// </summary>
        public event TimeoutDel Timeout;

        private const string Endpoint = "https://passport.bilibili.com/x/passport-login/web/qrcode/";
        private readonly CancellationTokenSource stop = new CancellationTokenSource();

        public BiliLoginQR(Window parent)
        {
            parent.Closed += (s, e) => stop.Cancel();
        }

        public async void Begin()
        {
            var token = stop.Token;
            var jar = new CookieContainer();
            try
            {
                var data = await Task.Run(() => BiliApi.Parse(BiliApi.Read(
                    BiliApi.CreateRequest(Endpoint + "generate", jar))).Data());
                token.ThrowIfCancellationRequested();
                string url = data.Text("url");
                string key = data.Text("qrcode_key");
                if (url.Length == 0 || key.Length == 0) throw new InvalidDataException("二维码生成失败");
                LoginUrlRecieved?.Invoke(this, url);
                using (var image = RenderQrCode(url))
                    QRImageLoaded?.Invoke(this, image);
                Updated?.Invoke(this);
                string poll = Endpoint + "poll?qrcode_key=" + Uri.EscapeDataString(key);
                while (true)
                {
                    await Task.Delay(2000, token);
                    var state = await Task.Run(() => BiliApi.Parse(BiliApi.Read(
                        BiliApi.CreateRequest(poll, jar))).Data());
                    token.ThrowIfCancellationRequested();
                    switch (state.Int("code", -1))
                    {
                        case 86101:
                        case 86090:
                            Updated?.Invoke(this);
                            break;
                        case 86038:
                            Timeout?.Invoke(this);
                            return;
                        case 0:
                            var cookies = jar.GetCookies(new Uri(BiliApi.Api));
                            if (cookies["SESSDATA"] == null ||
                                !long.TryParse(cookies["DedeUserID"]?.Value, out long uid))
                                throw new InvalidDataException("未收到登录信息");
                            LoggedIn?.Invoke(this, cookies, uid);
                            return;
                        default:
                            throw new InvalidDataException(state.Text("message", "扫码失败"));
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (token.IsCancellationRequested) return;
                ConnectionFailed?.Invoke(this, new WebException(ex.Message, ex));
                Timeout?.Invoke(this);
            }
        }

        private Bitmap RenderQrCode(string text)
        {
            using (var generator = new QRCodeGenerator())
            using (var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q))
            using (var qr = new QRCode(data))
                return qr.GetGraphic(6, Color.Black, Color.White, false);
        }
    }
}
