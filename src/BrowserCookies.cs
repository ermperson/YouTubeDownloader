using System;
using System.Collections.Generic;
using System.IO;

namespace YouTubeDownloader
{
    /// <summary>
    /// Один источник cookies для yt-dlp: файл cookies.txt или профиль браузера.
    /// Argument — готовый фрагмент командной строки, который подставляется в вызов yt-dlp.
    /// </summary>
    internal sealed class CookieAttempt
    {
        public string Label = "";
        public string Argument = "";
        public string Kind = "none";

        public static CookieAttempt FromFile(string path)
        {
            CookieAttempt attempt = new CookieAttempt();
            attempt.Kind = "file";
            attempt.Label = "cookies.txt";
            attempt.Argument = "--cookies " + ProcessRunner.Quote(path);
            return attempt;
        }

        public static CookieAttempt FromBrowser(string specId, string displayName, string profilePath)
        {
            CookieAttempt attempt = new CookieAttempt();
            attempt.Kind = "browser";
            attempt.Label = displayName;
            // yt-dlp принимает путь к профилю, поэтому не нужно угадывать имя профиля по умолчанию.
            string spec = string.IsNullOrEmpty(profilePath) ? specId : specId + ":" + profilePath;
            attempt.Argument = "--cookies-from-browser " + ProcessRunner.Quote(spec);
            return attempt;
        }
    }

    /// <summary>
    /// Поиск браузеров, в которых пользователь мог войти в YouTube.
    /// Порядок попыток: Firefox первым — его cookies yt-dlp читает без проблем с шифрованием
    /// Windows (DPAPI / App-Bound Encryption), затем Chromium-браузеры.
    /// </summary>
    internal sealed class BrowserCookies
    {
        public string Id = "";
        public string Name = "";
        public string SpecId = "";
        public string ProfilePath = "";
        public string DatabasePath = "";

        public static readonly string[] Order = new string[] { "firefox", "chrome", "edge", "opera", "yandex" };

        public static string DisplayName(string id)
        {
            switch ((id ?? "").ToLowerInvariant())
            {
                case "firefox": return "Firefox";
                case "chrome": return "Chrome";
                case "edge": return "Edge";
                case "opera": return "Opera";
                case "yandex": return Loc.T("Яндекс", "Yandex");
                default: return id ?? "";
            }
        }

        public static List<BrowserCookies> Detect()
        {
            List<BrowserCookies> result = new List<BrowserCookies>();
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            BrowserCookies firefox = FindFirefox(appData);
            if (firefox != null) result.Add(firefox);

            BrowserCookies chrome = FindChromium(
                Path.Combine(localData, "Google", "Chrome", "User Data"), "chrome", "Chrome", "chrome");
            if (chrome != null) result.Add(chrome);

            BrowserCookies edge = FindChromium(
                Path.Combine(localData, "Microsoft", "Edge", "User Data"), "edge", "Edge", "edge");
            if (edge != null) result.Add(edge);

            // Opera хранит профиль в Roaming, а не в Local.
            BrowserCookies opera = FindChromium(
                Path.Combine(appData, "Opera Software"), "opera", "Opera", "opera");
            if (opera != null) result.Add(opera);

            // Яндекс.Браузер — Chromium, но отдельного имени в yt-dlp нет: читаем как chromium.
            BrowserCookies yandex = FindChromium(
                Path.Combine(localData, "Yandex", "YandexBrowser", "User Data"), "yandex", Loc.T("Яндекс", "Yandex"), "chromium");
            if (yandex != null) result.Add(yandex);

            return result;
        }

        public static bool IsInstalled(string id)
        {
            foreach (BrowserCookies browser in Detect())
                if (string.Equals(browser.Id, id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public CookieAttempt ToAttempt()
        {
            return CookieAttempt.FromBrowser(SpecId, Name, ProfilePath);
        }

        private static BrowserCookies FindFirefox(string appData)
        {
            if (string.IsNullOrEmpty(appData)) return null;
            string profilesRoot = Path.Combine(appData, "Mozilla", "Firefox", "Profiles");
            if (!Directory.Exists(profilesRoot)) return null;

            string bestProfile = "";
            string bestDatabase = "";
            DateTime bestTime = DateTime.MinValue;
            try
            {
                foreach (string directory in Directory.GetDirectories(profilesRoot))
                {
                    string database = Path.Combine(directory, "cookies.sqlite");
                    if (!File.Exists(database)) continue;
                    DateTime time = LastWrite(database);
                    if (bestDatabase.Length == 0 || time > bestTime)
                    {
                        bestProfile = directory;
                        bestDatabase = database;
                        bestTime = time;
                    }
                }
            }
            catch { }
            if (bestDatabase.Length == 0) return null;
            return Create("firefox", "Firefox", "firefox", bestProfile, bestDatabase);
        }

        private static BrowserCookies FindChromium(string userDataRoot, string id, string name, string specId)
        {
            if (string.IsNullOrEmpty(userDataRoot) || !Directory.Exists(userDataRoot)) return null;

            string bestProfile = "";
            string bestDatabase = "";
            DateTime bestTime = DateTime.MinValue;
            try
            {
                foreach (string directory in Directory.GetDirectories(userDataRoot))
                {
                    string file = Path.GetFileName(directory);
                    if (string.Equals(file, "Guest Profile", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(file, "System Profile", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(file, "Snapshot", StringComparison.OrdinalIgnoreCase)) continue;

                    string database = Path.Combine(directory, "Network", "Cookies");
                    if (!File.Exists(database)) database = Path.Combine(directory, "Cookies");
                    if (!File.Exists(database)) continue;

                    DateTime time = LastWrite(database);
                    if (bestDatabase.Length == 0 || time > bestTime)
                    {
                        bestProfile = directory;
                        bestDatabase = database;
                        bestTime = time;
                    }
                }
            }
            catch { }
            if (bestDatabase.Length == 0) return null;
            return Create(id, name, specId, bestProfile, bestDatabase);
        }

        private static BrowserCookies Create(string id, string name, string specId, string profile, string database)
        {
            BrowserCookies browser = new BrowserCookies();
            browser.Id = id;
            browser.Name = name;
            browser.SpecId = specId;
            browser.ProfilePath = profile;
            browser.DatabasePath = database;
            return browser;
        }

        private static DateTime LastWrite(string path)
        {
            try { return File.GetLastWriteTimeUtc(path); }
            catch { return DateTime.MinValue; }
        }
    }
}
