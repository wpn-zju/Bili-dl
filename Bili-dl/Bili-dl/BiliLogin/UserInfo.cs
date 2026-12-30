using Bili;
using JsonUtil;
using System.Net;
using System.Threading.Tasks;

namespace BiliLogin
{
    /// <summary>
    /// Class <c>UserInfo</c> models a UserInfo.
    /// Author: Xuan525
    /// Date: 24/04/2019
    /// </summary>
    class UserInfo
    {
        public long CurrentLevel;
        public string Face;
        public string Uname;
        public long VipStatus;

        public static async Task<UserInfo> GetUserInfoAsync()
        {
            try
            {
                var json = await BiliApi.RequestJsonResultAsync(BiliApi.Api + "/x/web-interface/nav");
                if (json.Int("code", -1) != 0) return null;
                var data = json.Field("data");
                return new UserInfo
                {
                    Face = BiliApi.Https(data.Text("face")),
                    Uname = data.Text("uname"),
                    CurrentLevel = data.Field("level_info").Int("current_level"),
                    VipStatus = data.Int("vipStatus", data.Field("vip").Int("status"))
                };
            }
            catch (WebException) { return null; }
        }
    }
}
