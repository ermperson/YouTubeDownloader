using System;
using System.Collections.Generic;
using System.Globalization;

namespace YouTubeDownloader
{
    internal sealed class VideoFormat
    {
        public string FormatId = "";
        public string Ext = "";
        public string VideoCodec = "";
        public string AudioCodec = "";
        public string Protocol = "";
        public string FormatNote = "";
        public string Language = "";
        public int Height;
        public int Width;
        public double Fps;
        public double Tbr;
        public double Abr;
        public long FileSize;

        public bool HasVideo
        {
            get { return !string.IsNullOrEmpty(VideoCodec) && VideoCodec != "none"; }
        }

        public bool HasAudio
        {
            get { return !string.IsNullOrEmpty(AudioCodec) && AudioCodec != "none"; }
        }

        public bool IsAudioOnly
        {
            get { return !HasVideo && HasAudio; }
        }

        public bool IsProgressive
        {
            get { return HasVideo && HasAudio; }
        }

        public string VideoCodecName
        {
            get
            {
                string c = (VideoCodec ?? "").ToLowerInvariant();
                if (c.StartsWith("avc") || c.StartsWith("h264")) return "H.264";
                if (c.StartsWith("vp09") || c.StartsWith("vp9")) return "VP9";
                if (c.StartsWith("av01") || c.StartsWith("av1")) return "AV1";
                if (c.StartsWith("hev") || c.StartsWith("hvc")) return "HEVC";
                return string.IsNullOrEmpty(c) || c == "none" ? "" : c;
            }
        }

        public string AudioCodecName
        {
            get
            {
                string c = (AudioCodec ?? "").ToLowerInvariant();
                if (c.StartsWith("mp4a")) return "AAC";
                if (c.StartsWith("opus")) return "Opus";
                if (c.StartsWith("vorbis")) return "Vorbis";
                return string.IsNullOrEmpty(c) || c == "none" ? "" : c;
            }
        }
    }

    internal sealed class AudioOption
    {
        public string Key = "auto";
        public string Display = "";

        public override string ToString()
        {
            return Display;
        }
    }

    internal sealed class QualityOption
    {
        public int Height;
        public string Display = "";
        public VideoFormat Video;
        public VideoFormat Audio;
        public long EstimatedSize;

        public bool IsProgressive
        {
            get { return Video != null && Video.IsProgressive; }
        }

        public string ShortName
        {
            get { return QualityNames.ForHeight(Height); }
        }

        public override string ToString()
        {
            return Display;
        }
    }

    internal sealed class VideoInfo
    {
        public string Title = "";
        public string Uploader = "";
        public string ThumbnailUrl = "";
        public string WebpageUrl = "";
        public double DurationSeconds;
        public bool IsLive;
        public List<VideoFormat> Formats = new List<VideoFormat>();
        public List<QualityOption> Qualities = new List<QualityOption>();
    }

    internal static class QualityNames
    {
        public static string ForHeight(int height)
        {
            switch (height)
            {
                case 4320: return "4320p (8K)";
                case 2160: return "2160p (4K)";
                case 1440: return "1440p (2K)";
                case 1080: return "1080p (Full HD)";
                case 720: return "720p (HD)";
                case 480: return "480p";
                case 360: return "360p";
                case 240: return "240p";
                case 144: return "144p";
                default: return height + "p";
            }
        }
    }

    internal static class ValueFormat
    {
        public static string Duration(double seconds)
        {
            if (seconds <= 0 || double.IsNaN(seconds)) return "";
            TimeSpan t = TimeSpan.FromSeconds(seconds);
            if (t.TotalHours >= 1)
                return string.Format(Loc.Culture, "{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
            return string.Format(Loc.Culture, "{0}:{1:00}", t.Minutes, t.Seconds);
        }

        public static string Size(long bytes)
        {
            if (bytes <= 0) return "";
            double gb = bytes / 1073741824.0;
            string gbUnit = Loc.T("ГБ", "GB");
            string mbUnit = Loc.T("МБ", "MB");
            if (gb >= 1.0) return string.Format(Loc.Culture, "{0:0.0} " + gbUnit, gb);
            double mb = bytes / 1048576.0;
            if (mb >= 100) return string.Format(Loc.Culture, "{0:0} " + mbUnit, mb);
            if (mb >= 10) return string.Format(Loc.Culture, "{0:0.0} " + mbUnit, mb);
            return string.Format(Loc.Culture, "{0:0.0} " + mbUnit, mb);
        }

        public static string ShortSize(long bytes)
        {
            string s = Size(bytes);
            return string.IsNullOrEmpty(s) ? "" : "~" + s;
        }

        public static string BigNumber(double value)
        {
            return value.ToString("0.#", Loc.Culture);
        }
    }

    internal sealed class AppException : Exception
    {
        public AppException(string message) : base(message) { }
    }
}
