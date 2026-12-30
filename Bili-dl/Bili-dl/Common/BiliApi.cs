using JsonUtil;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Bili
{
    /// <summary>
    /// Class <c>BiliApi</c> packaged a number of Apis for Bilibili.
    /// Author: Xuan525
    /// Date: 24/04/2019
    /// </summary>
    class BiliApi
    {
        public const string Api = "https://api.bilibili.com";
        public const string Home = "https://www.bilibili.com/";
        public const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
        public static CookieCollection Cookies;
        private static readonly object SessionLock = new object();
        private static readonly CookieContainer Guest = new CookieContainer();
        private static DateTime guestExpiry, keyExpiry;
        private static string mixinKey;

        public static HttpWebRequest CreateRequest(string url, CookieContainer jar = null)
        {
            var request = WebRequest.CreateHttp(url);
            if (request.RequestUri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException("需要 HTTPS 地址");
            request.UserAgent = UserAgent;
            request.Referer = Home;
            request.Timeout = request.ReadWriteTimeout = 15000;
            request.AutomaticDecompression = DecompressionMethods.Deflate | DecompressionMethods.GZip;
            request.CookieContainer = jar;
            return request;
        }

        private static void PrepareGuest()
        {
            lock (SessionLock)
            {
                if (DateTime.UtcNow < guestExpiry) return;
                guestExpiry = DateTime.UtcNow.AddMinutes(1);
                try
                {
                    var data = Parse(Read(CreateRequest(Api + "/x/frontend/finger/spi", Guest))).Field("data");
                    foreach (var name in new[] { "3", "4" })
                    {
                        string value = data.Text("b_" + name);
                        if (value.Length > 0)
                            Guest.Add(new Cookie("buvid" + name, value, "/", ".bilibili.com"));
                    }
                    guestExpiry = DateTime.UtcNow.AddHours(6);
                }
                catch (WebException) { /* Optional guest cookies. */ }
            }
        }

        private static string GetMixinKey()
        {
            lock (SessionLock)
            {
                if (DateTime.UtcNow < keyExpiry) return mixinKey;
                var images = RequestJsonResult(Api + "/x/web-interface/nav").Field("data").Field("wbi_img");
                var names = Path.GetFileNameWithoutExtension(images.Text("img_url")) +
                            Path.GetFileNameWithoutExtension(images.Text("sub_url"));
                if (names.Length != 64) throw new InvalidDataException("无法读取网页接口参数，请稍后重试");
                int[] order = { 46,47,18,2,53,8,23,32,15,50,10,31,58,3,45,35,
                                27,43,5,49,33,9,42,19,29,28,14,39,12,38,41,13 };
                mixinKey = new string(order.Select(i => names[i]).ToArray());
                keyExpiry = DateTime.UtcNow.AddMinutes(30);
                return mixinKey;
            }
        }

        internal static string BuildQuery(Dictionary<string, string> query, string key, long timestamp)
        {
            var args = new Dictionary<string, string>(query ?? new Dictionary<string, string>());
            if (key != null) args["wts"] = timestamp.ToString();
            var pairs = args.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x =>
            {
                string value = x.Value ?? "";
                if (key != null) value = System.Text.RegularExpressions.Regex.Replace(value, "[!'()*]", "");
                return Uri.EscapeDataString(x.Key) + "=" + Uri.EscapeDataString(value);
            });
            string result = string.Join("&", pairs);
            if (key == null) return result;
            using (var md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(result + key));
                return result + "&w_rid=" + BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        public static string Read(HttpWebRequest request)
        {
            try
            {
                using (var response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                    return reader.ReadToEnd();
            }
            catch (WebException ex)
            {
                var status = (ex.Response as HttpWebResponse)?.StatusCode;
                ex.Response?.Dispose();
                if (status == HttpStatusCode.PreconditionFailed || (int?)status == 429)
                    throw new WebException($"请求受限（HTTP {(int)status}），请稍后重试或登录后再试");
                throw;
            }
        }

        public static string RequestTextResult(string url, Dictionary<string, string> query = null, bool sign = false)
        {
            var uri = new Uri(url);
            var jar = new CookieContainer();
            if (uri.Host == "api.bilibili.com")
            {
                PrepareGuest();
                jar.Add(Guest.GetCookies(uri));
                var login = Cookies;
                if (login != null) jar.Add(login);
            }
            string args = BuildQuery(query, sign ? GetMixinKey() : null, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            if (args.Length > 0) url += (url.Contains("?") ? "&" : "?") + args;
            var request = CreateRequest(url, jar);
            if (uri.AbsolutePath.StartsWith("/x/space/") && query != null && query.TryGetValue("mid", out string mid))
                request.Referer = "https://space.bilibili.com/" + mid + "/video";
            return Read(request);
        }

        public static Json.Value Parse(string text)
        {
            try
            {
                var value = Json.Parser.Parse(text);
                if (value is Json.Value.Object) return value;
            }
            catch (Json.Parser.JsonParseException) { }
            throw new WebException("服务返回了无法识别的数据，请稍后重试");
        }

        public static Json.Value RequestJsonResult(string url, Dictionary<string, string> query = null, bool sign = false)
        {
            var json = Parse(RequestTextResult(url, query, sign));
            if (sign && json.Int("code") == -403)
                lock (SessionLock) keyExpiry = DateTime.MinValue;
            return json;
        }

        public static Task<Json.Value> RequestJsonResultAsync(string url, Dictionary<string, string> query = null, bool sign = false)
            => Task.Run(() => RequestJsonResult(url, query, sign));

        public static string Https(string url)
        {
            if (url.StartsWith("//")) return "https:" + url;
            if (url.StartsWith("http://")) return "https://" + url.Substring(7);
            return url;
        }

        /// <summary>
        /// Formatting numbers.
        /// </summary>
        /// <param name="number">Original number</param>
        /// <param name="decimalPlaces">Reserved decimal places</param>
        /// <returns>Formatted numeric string</returns>
        public static string FormatNum(long number, int decimalPlaces)
        {
            if (number < 10000)
            {
                return number.ToString();
            }
            else if (number < 100000000)
            {
                if (decimalPlaces == -1)
                    return ((double)number / 10000) + "万";
                else if (decimalPlaces == 0)
                    return (number / 10000) + "万";
                else
                    return ((double)(number / (10000 / (long)Math.Pow(10, decimalPlaces)))) / (long)Math.Pow(10, decimalPlaces) + "万";
            }
            else
            {
                if (decimalPlaces == -1)
                    return ((double)number / 100000000) + "亿";
                else if (decimalPlaces == 0)
                    return (number / 100000000) + "亿";
                else
                    return (double)(number / (100000000 / (long)Math.Pow(10, decimalPlaces))) / (long)Math.Pow(10, decimalPlaces) + "亿";
            }
        }
    }

    internal static class JsonFields
    {
        public static Json.Value Field(this Json.Value obj, string name)
            => obj is Json.Value.Object && obj.Contains(name) ? obj[name] : null;

        public static string Text(this Json.Value obj, string name, string fallback = "")
        {
            var value = obj.Field(name);
            return value is Json.Value.String ? (string)value : fallback;
        }

        public static long Int(this Json.Value obj, string name, long fallback = 0)
        {
            var value = obj.Field(name);
            if (value is Json.Value.Number) return (long)value;
            return long.TryParse(obj.Text(name), out long number) ? number : fallback;
        }

        public static IEnumerable<Json.Value> Items(this Json.Value obj, string name)
        {
            if (obj.Field(name) is Json.Value.Array array)
                foreach (Json.Value item in array) yield return item;
        }

        public static Json.Value Data(this Json.Value json, string field = "data")
        {
            long code = json.Int("code", -1);
            if (code != 0)
                throw new InvalidDataException($"B站返回 {code}，{json.Text("message", json.Text("msg", "请稍后重试"))}");
            return json.Field(field) ?? throw new InvalidDataException("接口未返回 " + field);
        }
    }
}
