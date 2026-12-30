using Bili_dl;
using BiliDownload;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;

namespace ConfigUtil
{
    /// <summary>
    /// Class <c>ConfigManager</c> used to storing/loading configuration.
    /// Author: Xuan525
    /// Date: 24/04/2019
    /// </summary>
    public static class ConfigManager
    {
        public const string CurrentStatementVersion = "1908232";

        [Serializable]
        public class Config
        {
            public bool StatementConfirmed;
            public string StatementVersion;
            public CookieCollection CookieCollection;
            public List<DownloadInfo> DownloadInfos;
            public SettingPanel.Settings Settings;
            public List<string> SearchHistory;

            public Config()
            {
                StatementConfirmed = false;
                StatementVersion = CurrentStatementVersion;
                DownloadInfos = new List<DownloadInfo>();
                Settings = new SettingPanel.Settings();
                SearchHistory = new List<string>();
            }
        }

        // Current config instance.
        private static Config config;
        // The filepath of the config file.
        private static string configPath;

        /// <summary>
        /// Load/Create a config instance
        /// </summary>
        public static void Init()
        {
            Init(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Bili-dl", "Config.dat"));
        }

        internal static void Init(string path)
        {
            configPath = path;
            if (File.Exists(configPath))
            {
                config = Deserialize();

                if (config.DownloadInfos == null)
                    config.DownloadInfos = new List<DownloadInfo>();
                if (config.Settings == null)
                    config.Settings = new SettingPanel.Settings();
                if (config.SearchHistory == null)
                    config.SearchHistory = new List<string>();
            }
            else
                config = new Config();
        }

        public static void ConfirmStatement()
        {
            config.StatementConfirmed = true;
            config.StatementVersion = CurrentStatementVersion;
            Serialize();
        }

        public static bool GetStatementConfirmed()
        {
            if (config.StatementVersion == CurrentStatementVersion)
                return config.StatementConfirmed;
            else
                return false;
        }

        public static void SetCookieCollection(CookieCollection cookieCollection)
        {
            config.CookieCollection = cookieCollection;
            Serialize();
        }

        public static CookieCollection GetCookieCollection()
        {
            return config.CookieCollection;
        }

        public static void AppendDownloadInfos(IEnumerable<DownloadInfo> infos)
        {
            int count = config.DownloadInfos.Count;
            var existing = new HashSet<DownloadInfo>(config.DownloadInfos);
            foreach (var info in infos)
                if (existing.Add(info)) config.DownloadInfos.Add(info);
            if (count != config.DownloadInfos.Count) Serialize();
        }

        public static void RemoveDownloadInfo(DownloadInfo downloadInfo)
        {
            if (config.DownloadInfos.Contains(downloadInfo))
            {
                config.DownloadInfos.Remove(downloadInfo);
                Serialize();
            }
        }

        public static List<DownloadInfo> GetDownloadInfos()
        {
            return config.DownloadInfos;
        }

        public static void SetSettings(SettingPanel.Settings settings)
        {
            config.Settings = settings;
            Serialize();
        }

        public static SettingPanel.Settings GetSettings()
        {
            return config.Settings;
        }

        public static void SetSearchHistory(List<string> searchHistory)
        {
            config.SearchHistory = searchHistory;
            Serialize();
        }

        public static List<string> GetSearchHistory()
        {
            return config.SearchHistory;
        }

        private static void Serialize()
        {
            string folderPath = Path.GetDirectoryName(configPath);
            if (!Directory.Exists(folderPath))
                Directory.CreateDirectory(folderPath);

            string staging = configPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write))
                    new BinaryFormatter().Serialize(stream, config);
                if (File.Exists(configPath)) File.Replace(staging, configPath, null);
                else File.Move(staging, configPath);
            }
            finally
            {
                if (File.Exists(staging)) File.Delete(staging);
            }
        }

        private static Config Deserialize()
        {
            Config config = null;
            FileStream fileStream = new FileStream(configPath, FileMode.Open);
            try
            {
                BinaryFormatter formatter = new BinaryFormatter();
                config = (Config)formatter.Deserialize(fileStream);
            }
            catch (SerializationException)
            {
                //Console.WriteLine("Failed to deserialize. Reason: " + e.Message);
                config = new Config();
            }
            finally
            {
                fileStream.Close();
            }
            return config;
        }
    }
}
