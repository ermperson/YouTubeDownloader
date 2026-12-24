using System;
using System.Globalization;

namespace YouTubeDownloader
{
    /// <summary>Small two-language UI switch shared by the form and the download service.</summary>
    internal static class Loc
    {
        private static string _language = "ru";

        public static string Language
        {
            get { return _language; }
            set { _language = value == "en" ? "en" : "ru"; }
        }

        public static bool IsEnglish
        {
            get { return _language == "en"; }
        }

        public static CultureInfo Culture
        {
            get { return CultureInfo.GetCultureInfo(IsEnglish ? "en-US" : "ru-RU"); }
        }

        public static string T(string russian, string english)
        {
            return IsEnglish ? english : russian;
        }

        public static string F(string russian, string english, params object[] args)
        {
            return string.Format(Culture, T(russian, english), args);
        }
    }

    internal static class DownloadModes
    {
        public const string VideoAudio = "video_audio";
        public const string Video = "video";
        public const string Audio = "audio";

        public static bool IsValid(string mode)
        {
            return mode == VideoAudio || mode == Video || mode == Audio;
        }

        public static string Normalize(string mode)
        {
            return IsValid(mode) ? mode : VideoAudio;
        }

        public static int Index(string mode)
        {
            mode = Normalize(mode);
            if (mode == Video) return 1;
            if (mode == Audio) return 2;
            return 0;
        }

        public static string FromIndex(int index)
        {
            if (index == 1) return Video;
            if (index == 2) return Audio;
            return VideoAudio;
        }
    }

    internal static class AppInfo
    {
        public const string Version = "1.001";
        public const string AboutUrl = "https://t.me/PetrErmolaevVFX/134";
        public const string RepositoryUrl = "https://github.com/ermperson/YouTubeDownloader";
    }
}
