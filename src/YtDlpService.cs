using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace YouTubeDownloader
{
    internal sealed class DownloadPlan
    {
        public string Url = "";
        public string OutputDirectory = "";
        public string TempDirectory = "";
        public string ResultFile = "";
        public string Container = "mp4";
        public string FormatSelector = "";
        public string Mode = DownloadModes.VideoAudio;
        public bool StripAudio;
        public QualityOption Quality;
        public string Arguments = "";
        public string CookieArgument = "";
        public string OutputPattern = "";
    }

    internal sealed class YtDlpService
    {
        private readonly string _ytDlpPath;
        private readonly string _ffmpegDirectory;
        private readonly string _jsRuntimeArgument;
        private readonly List<CookieAttempt> _cookieAttempts;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        // Индекс использованного источника cookies: -1 — без cookies.
        private int _cookieIndex = -1;

        public YtDlpService(string ytDlpPath, string ffmpegDirectory, List<CookieAttempt> cookieAttempts)
        {
            _ytDlpPath = ytDlpPath;
            _ffmpegDirectory = ffmpegDirectory;
            _cookieAttempts = cookieAttempts ?? new List<CookieAttempt>();
            _json.MaxJsonLength = int.MaxValue;
            _json.RecursionLimit = 512;

            string denoPath = Path.Combine(ffmpegDirectory, "deno.exe");
            _jsRuntimeArgument = File.Exists(denoPath)
                ? "--js-runtimes " + ProcessRunner.Quote("deno:" + denoPath) + " "
                : "";
        }

        public string YtDlpPath { get { return _ytDlpPath; } }
        public string FfmpegDirectory { get { return _ffmpegDirectory; } }
        public bool HasJavaScriptRuntime { get { return _jsRuntimeArgument.Length > 0; } }

        /// <summary>Источник cookies, который сработал последним (для сообщений и журнала).</summary>
        public string ActiveCookieLabel { get { return LabelAt(_cookieIndex); } }

        /// <summary>Есть ли хоть один источник cookies (иначе запросы идут без них).</summary>
        public bool HasCookieSources { get { return _cookieAttempts.Count > 0; } }

        /// <summary>Все источники cookies по порядку попыток — одной строкой.</summary>
        public string CookieSummary
        {
            get
            {
                if (_cookieAttempts.Count == 0) return Loc.T("без cookies", "no cookies");
                List<string> labels = new List<string>();
                foreach (CookieAttempt attempt in _cookieAttempts) labels.Add(attempt.Label);
                return string.Join(" → ", labels.ToArray());
            }
        }

        public Task<ProcessOutput> GetInfoAsync(string url, Action<string> log, Action<string> notice,
            CancellationToken token)
        {
            int start = _cookieAttempts.Count > 0 ? 0 : -1;
            return RunWithCookieFallback(delegate(string cookieArgument)
            {
                return ProcessRunner.RunAsync(_ytDlpPath, BuildInfoArguments(url, cookieArgument),
                    null, log, token);
            }, notice, start);
        }

        private string BuildInfoArguments(string url, string cookieArgument)
        {
            StringBuilder args = new StringBuilder();
            args.Append("--ignore-config --no-playlist --no-progress --dump-single-json ");
            args.Append(_jsRuntimeArgument);
            args.Append("--socket-timeout 25 --retries 5 --no-color ");
            AppendCookieArgument(args, cookieArgument);
            args.Append(ProcessRunner.Quote(url));
            return args.ToString();
        }

        private static void AppendCookieArgument(StringBuilder args, string cookieArgument)
        {
            if (string.IsNullOrEmpty(cookieArgument)) return;
            args.Append(cookieArgument).Append(' ');
        }

        private string ArgumentAt(int index)
        {
            return index >= 0 && index < _cookieAttempts.Count ? _cookieAttempts[index].Argument : "";
        }

        private string LabelAt(int index)
        {
            return index >= 0 && index < _cookieAttempts.Count ? _cookieAttempts[index].Label : Loc.T("без cookies", "no cookies");
        }

        /// <summary>
        /// Запускает операцию и, если YouTube требует вход, пробует следующий источник cookies.
        /// Без этого списка пришлось бы вручную искать cookies.txt и ждать снятия блокировки.
        /// </summary>
        private async Task<ProcessOutput> RunWithCookieFallback(Func<string, Task<ProcessOutput>> run,
            Action<string> notice, int startIndex)
        {
            int lastIndex = _cookieAttempts.Count - 1;
            if (startIndex < -1) startIndex = -1;
            if (lastIndex < startIndex) lastIndex = startIndex;

            ProcessOutput result = null;
            for (int index = startIndex; index <= lastIndex; index++)
            {
                if (index > startIndex && notice != null)
                    notice(Loc.T("Пробую cookies: ", "Trying cookies: ") + LabelAt(index) + "…");

                result = await run(ArgumentAt(index));
                bool success = result.WasCancelled || result.ExitCode == 0;
                bool retry = !success && NeedsAnotherCookieSource(result) && index < lastIndex;

                _cookieIndex = index;
                if (!retry) return result;

                if (notice != null)
                    notice(Loc.T("Не подошло: ", "Did not work: ") + LabelAt(index) + "." + CookieProblemHint(result));
            }
            return result;
        }

        private static bool NeedsAnotherCookieSource(ProcessOutput result)
        {
            if (RequiresSignIn(result)) return true;
            string text = ((result.StandardError ?? "") + "\n" + (result.StandardOutput ?? "")).ToLowerInvariant();
            // Сам источник cookies не читается: другой браузер может сработать.
            if (text.Contains("failed to decrypt") || text.Contains("could not copy")) return true;
            if (text.Contains("cookie database") || text.Contains("cookies database")) return true;
            if (text.Contains("cookiesfrombrowser")) return true;
            if (text.Contains("could not find") && text.Contains("cookies")) return true;
            return false;
        }

        /// <summary>
        /// YouTube требует вход: проверка «вы не робот», возрастное ограничение, приватное видео и т.п.
        /// Именно в этом случае пользователю предлагается включить cookies из браузера.
        /// </summary>
        public static bool RequiresSignIn(ProcessOutput result)
        {
            string text = ((result.StandardError ?? "") + "\n" + (result.StandardOutput ?? "")).ToLowerInvariant();
            if (text.Contains("sign in to confirm") || text.Contains("not a bot")) return true;
            if (text.Contains("confirm your age") || text.Contains("age-restricted") ||
                text.Contains("age restricted")) return true;
            if (text.Contains("login required") || text.Contains("log in to confirm")) return true;
            if (text.Contains("private video") || text.Contains("this video is private")) return true;
            if (text.Contains("members-only") || text.Contains("join this channel")) return true;
            return false;
        }

        private static string CookieProblemHint(ProcessOutput result)
        {
            string text = ((result.StandardError ?? "") + "\n" + (result.StandardOutput ?? "")).ToLowerInvariant();
            if (text.Contains("failed to decrypt"))
                return Loc.T(" Браузер зашифровал cookies (App-Bound Encryption) — попробуйте Firefox или cookies.txt.",
                    " The browser encrypted cookies (App-Bound Encryption); try Firefox or cookies.txt.");
            if (text.Contains("could not copy"))
                return Loc.T(" База cookies занята запущенным браузером.", " The cookies database is in use by a running browser.");
            if (text.Contains("could not find") && text.Contains("cookies"))
                return Loc.T(" В этом профиле нет базы cookies.", " This browser profile has no cookies database.");
            return "";
        }

        public VideoInfo ParseInfo(string jsonText)
        {
            if (string.IsNullOrWhiteSpace(jsonText))
                throw new AppException(Loc.T("YouTube вернул пустой ответ. Попробуйте ещё раз.",
                    "YouTube returned an empty response. Please try again."));

            Dictionary<string, object> root;
            try
            {
                object parsed = _json.DeserializeObject(jsonText);
                root = parsed as Dictionary<string, object>;
            }
            catch (Exception)
            {
                throw new AppException(Loc.T("Не удалось разобрать ответ YouTube. Обновите yt-dlp и попробуйте снова.",
                    "Could not parse the YouTube response. Update yt-dlp and try again."));
            }

            if (root == null)
                throw new AppException(Loc.T("Не удалось разобрать ответ YouTube.", "Could not parse the YouTube response."));

            object entries;
            if (root.TryGetValue("entries", out entries) && entries is object[])
            {
                object[] list = (object[])entries;
                if (list.Length != 1)
                    throw new AppException(Loc.T("Это ссылка на плейлист. Вставьте ссылку на одно видео.",
                        "This is a playlist link. Enter a link to a single video."));
                Dictionary<string, object> only = list[0] as Dictionary<string, object>;
                if (only == null)
                    throw new AppException(Loc.T("Это ссылка на плейлист. Вставьте ссылку на одно видео.",
                        "This is a playlist link. Enter a link to a single video."));
                root = only;
            }

            VideoInfo info = new VideoInfo();
            info.Title = GetString(root, "title");
            if (string.IsNullOrEmpty(info.Title)) info.Title = Loc.T("Без названия", "Untitled");
            info.Uploader = GetString(root, "uploader");
            if (string.IsNullOrEmpty(info.Uploader)) info.Uploader = GetString(root, "channel");
            info.WebpageUrl = GetString(root, "webpage_url");
            info.DurationSeconds = GetDouble(root, "duration");
            info.IsLive = GetBool(root, "is_live");
            info.ThumbnailUrl = PickThumbnail(root);

            object formatsObject;
            if (!root.TryGetValue("formats", out formatsObject) || !(formatsObject is object[]))
                throw new AppException(Loc.T("Для этого видео не найдено доступных форматов.",
                    "No downloadable formats were found for this video."));

            foreach (object item in (object[])formatsObject)
            {
                Dictionary<string, object> f = item as Dictionary<string, object>;
                if (f == null) continue;

                if (GetBool(f, "has_drm")) continue;
                string note = GetString(f, "format_note");
                if (!string.IsNullOrEmpty(note) &&
                    note.IndexOf("storyboard", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                VideoFormat format = new VideoFormat();
                format.FormatId = GetString(f, "format_id");
                format.Ext = GetString(f, "ext");
                format.VideoCodec = GetString(f, "vcodec");
                format.AudioCodec = GetString(f, "acodec");
                format.Protocol = GetString(f, "protocol");
                format.FormatNote = note;
                format.Language = GetString(f, "language");
                format.Height = (int)GetDouble(f, "height");
                format.Width = (int)GetDouble(f, "width");
                format.Fps = GetDouble(f, "fps");
                format.Tbr = GetDouble(f, "tbr");
                format.Abr = GetDouble(f, "abr");
                long size = (long)GetDouble(f, "filesize");
                if (size <= 0) size = (long)GetDouble(f, "filesize_approx");
                format.FileSize = size;

                if (string.IsNullOrEmpty(format.FormatId)) continue;
                if (!format.HasVideo && !format.HasAudio) continue;
                if (format.HasVideo && format.Height <= 0) continue;
                info.Formats.Add(format);
            }

            if (info.IsLive)
                throw new AppException(Loc.T("Это прямая трансляция. Приложение скачивает обычные видео.",
                    "This is a live stream. The app downloads regular videos."));

            info.Qualities = BuildQualities(info.Formats);
            if (info.Qualities.Count == 0)
                throw new AppException(Loc.T("Для этого видео не найдено подходящих форматов.",
                    "No suitable formats were found for this video."));

            return info;
        }

        private static List<QualityOption> BuildQualities(List<VideoFormat> formats)
        {
            VideoFormat bestAudio = PickAudio(formats);
            Dictionary<int, List<VideoFormat>> byHeight = new Dictionary<int, List<VideoFormat>>();

            foreach (VideoFormat f in formats)
            {
                if (!f.HasVideo || f.Height <= 0) continue;
                List<VideoFormat> list;
                if (!byHeight.TryGetValue(f.Height, out list))
                {
                    list = new List<VideoFormat>();
                    byHeight[f.Height] = list;
                }
                list.Add(f);
            }

            List<QualityOption> result = new List<QualityOption>();
            foreach (KeyValuePair<int, List<VideoFormat>> pair in byHeight)
            {
                int height = pair.Key;
                List<VideoFormat> candidates = pair.Value;
                List<VideoFormat> separate = candidates.Where(delegate(VideoFormat f) { return !f.IsProgressive; }).ToList();
                VideoFormat chosen;
                bool progressive;

                List<VideoFormat> progressiveFormats = candidates
                    .Where(delegate(VideoFormat f) { return f.IsProgressive; }).ToList();

                if (separate.Count > 0 && bestAudio != null)
                {
                    chosen = PickVideo(separate);
                    progressive = false;
                }
                else if (progressiveFormats.Count > 0)
                {
                    chosen = PickVideo(progressiveFormats);
                    progressive = true;
                }
                else
                {
                    chosen = PickVideo(separate);
                    progressive = false;
                }

                if (chosen == null) continue;

                QualityOption option = new QualityOption();
                option.Height = height;
                option.Video = chosen;
                option.Audio = progressive ? null : bestAudio;
                option.EstimatedSize = chosen.FileSize + (option.Audio != null ? option.Audio.FileSize : 0);

                string label = QualityNames.ForHeight(height);
                if (!string.IsNullOrEmpty(chosen.VideoCodecName))
                    label += " · " + chosen.VideoCodecName;
                if (chosen.Fps >= 45)
                    label += string.Format(Loc.Culture, " · {0:0} fps", chosen.Fps);
                if (option.EstimatedSize > 0)
                    label += " · " + ValueFormat.ShortSize(option.EstimatedSize);
                option.Display = label;
                result.Add(option);
            }

            return result.OrderByDescending(delegate(QualityOption q) { return q.Height; }).ToList();
        }

        private static VideoFormat PickVideo(List<VideoFormat> formats)
        {
            if (formats == null || formats.Count == 0) return null;
            return formats
                .OrderByDescending(delegate(VideoFormat f) { return CodecRank(f.VideoCodec); })
                .ThenByDescending(delegate(VideoFormat f) { return ProtocolRank(f.Protocol); })
                .ThenByDescending(delegate(VideoFormat f) { return f.Tbr; })
                .ThenByDescending(delegate(VideoFormat f) { return f.Fps; })
                .ThenByDescending(delegate(VideoFormat f) { return f.FileSize; })
                .First();
        }

        private static List<VideoFormat> AudioOnly(List<VideoFormat> formats)
        {
            if (formats == null) return new List<VideoFormat>();
            return formats.Where(delegate(VideoFormat f) { return f.IsAudioOnly; }).ToList();
        }

        private static VideoFormat PickAudio(List<VideoFormat> formats)
        {
            return PickAudioFrom(AudioOnly(formats));
        }

        private static VideoFormat PickAudioFrom(List<VideoFormat> audio)
        {
            if (audio == null || audio.Count == 0) return null;
            return audio
                .OrderBy(delegate(VideoFormat f) { return IsDrc(f) ? 1 : 0; })
                .ThenByDescending(delegate(VideoFormat f) { return AudioRank(f.AudioCodec); })
                .ThenByDescending(delegate(VideoFormat f) { return ProtocolRank(f.Protocol); })
                .ThenByDescending(delegate(VideoFormat f) { return AudioBitrate(f); })
                .ThenByDescending(delegate(VideoFormat f) { return f.FileSize; })
                .First();
        }

        private static bool IsDrc(VideoFormat format)
        {
            if ((format.FormatId ?? "").EndsWith("-drc", StringComparison.OrdinalIgnoreCase)) return true;
            return (format.FormatNote ?? "").IndexOf("DRC", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static double AudioBitrate(VideoFormat format)
        {
            return format.Abr > 0 ? format.Abr : format.Tbr;
        }

        private static string BaseLanguage(string language)
        {
            string value = (language ?? "").Trim().ToLowerInvariant();
            if (value.Length == 0) return "";
            int dash = value.IndexOf('-');
            if (dash > 0) value = value.Substring(0, dash);
            return value;
        }

        private static bool HasOriginalTrack(List<VideoFormat> audio, string language)
        {
            return audio.Any(delegate(VideoFormat f)
            {
                return BaseLanguage(f.Language) == language &&
                       (f.FormatNote ?? "").IndexOf("original", StringComparison.OrdinalIgnoreCase) >= 0;
            });
        }

        /// <summary>
        /// Языковые дорожки, которые можно предложить пользователю. Список пуст, если у видео
        /// только одна озвучка: тогда выбирать нечего и скачивается лучшее аудио автоматически.
        /// </summary>
        public static List<AudioOption> BuildAudioOptions(List<VideoFormat> formats)
        {
            List<AudioOption> result = new List<AudioOption>();
            List<VideoFormat> audio = AudioOnly(formats);

            List<string> languages = new List<string>();
            foreach (VideoFormat format in audio)
            {
                string language = BaseLanguage(format.Language);
                if (language.Length == 0) continue;
                bool known = languages.Any(delegate(string l) { return l == language; });
                if (!known) languages.Add(language);
            }
            if (languages.Count < 2) return result;

            List<string> ordered = languages
                .OrderBy(delegate(string l) { return HasOriginalTrack(audio, l) ? 0 : 1; })
                .ToList();
            foreach (string language in ordered)
            {
                bool original = HasOriginalTrack(audio, language);
                AudioOption track = new AudioOption();
                track.Key = "lang:" + language;
                track.Display = Loc.T("Дорожка: ", "Track: ") + language.ToUpperInvariant() +
                                (original ? Loc.T(" (оригинал)", " (original)") : "");
                result.Add(track);
            }

            return result;
        }

        /// <summary>Подбирает аудиоформат под выбранный язык (или лучшее аудио, если выбора нет).</summary>
        public static VideoFormat PickAudioFor(List<VideoFormat> formats, string key)
        {
            List<VideoFormat> audio = AudioOnly(formats);
            if (audio.Count == 0) return null;

            string choice = (key ?? "").Trim();
            if (choice.StartsWith("lang:", StringComparison.OrdinalIgnoreCase))
            {
                string language = BaseLanguage(choice.Substring(5));
                List<VideoFormat> matching = audio.Where(delegate(VideoFormat f)
                {
                    return BaseLanguage(f.Language) == language;
                }).ToList();
                if (matching.Count > 0) return PickAudioFrom(matching);
            }
            return PickAudioFrom(audio);
        }

        /// <summary>Возвращает копию варианта качества с выбранной пользователем звуковой дорожкой.</summary>
        public static QualityOption WithAudio(QualityOption quality, List<VideoFormat> formats, string audioKey)
        {
            if (quality == null || quality.IsProgressive) return quality;
            VideoFormat audio = PickAudioFor(formats, audioKey);
            if (audio == null) return quality;

            QualityOption copy = new QualityOption();
            copy.Height = quality.Height;
            copy.Display = quality.Display;
            copy.Video = quality.Video;
            copy.Audio = audio;
            copy.EstimatedSize = audio.FileSize + (quality.Video != null ? quality.Video.FileSize : 0);
            return copy;
        }

        private static int CodecRank(string codec)
        {
            string c = (codec ?? "").ToLowerInvariant();
            if (c.StartsWith("avc") || c.StartsWith("h264")) return 40;
            if (c.StartsWith("vp09") || c.StartsWith("vp9")) return 30;
            if (c.StartsWith("av01") || c.StartsWith("av1")) return 20;
            if (c.StartsWith("hev") || c.StartsWith("hvc")) return 10;
            return 0;
        }

        private static int AudioRank(string codec)
        {
            string c = (codec ?? "").ToLowerInvariant();
            if (c.StartsWith("mp4a")) return 20;
            if (c.StartsWith("opus")) return 10;
            return 0;
        }

        private static int ProtocolRank(string protocol)
        {
            string p = (protocol ?? "").ToLowerInvariant();
            if (p == "https") return 30;
            if (p == "http") return 20;
            if (p.StartsWith("m3u8")) return 10;
            return 0;
        }

        public DownloadPlan CreateDownloadPlan(
            string url,
            QualityOption quality,
            string containerChoice,
            string audioChoice,
            string mode,
            List<VideoFormat> formats,
            string outputDirectory,
            string tempDirectory,
            string resultFile)
        {
            DownloadPlan plan = new DownloadPlan();
            plan.Url = url;
            plan.Mode = DownloadModes.Normalize(mode);
            plan.OutputDirectory = outputDirectory;
            plan.TempDirectory = tempDirectory;
            plan.ResultFile = resultFile;

            if (plan.Mode == DownloadModes.Audio)
            {
                VideoFormat audio = PickAudioFor(formats, audioChoice);
                if (audio == null) audio = PickAudioFrom(AudioOnly(formats));
                QualityOption audioOnly = new QualityOption();
                audioOnly.Height = quality != null ? quality.Height : 0;
                audioOnly.Display = quality != null ? quality.Display : "";
                audioOnly.Audio = audio;
                audioOnly.EstimatedSize = audio != null ? audio.FileSize : 0;
                plan.Quality = audioOnly;
                plan.Container = ResolveAudioFormat(containerChoice);
                plan.FormatSelector = audio != null && !string.IsNullOrEmpty(audio.FormatId)
                    ? audio.FormatId + "/bestaudio/best"
                    : "bestaudio/best";
                plan.OutputPattern = BuildAudioOutputPattern(audioChoice, formats,
                    audio != null ? audio.Language : "");
            }
            else if (plan.Mode == DownloadModes.Video)
            {
                VideoFormat video = quality != null ? quality.Video : null;
                bool progressive = video != null && video.IsProgressive;
                QualityOption videoOnly = new QualityOption();
                videoOnly.Height = quality != null ? quality.Height : 0;
                videoOnly.Display = quality != null ? quality.Display : "";
                videoOnly.Video = video;
                videoOnly.EstimatedSize = video != null ? video.FileSize : 0;
                plan.Quality = videoOnly;
                plan.Container = ResolveContainer(videoOnly, containerChoice);
                plan.FormatSelector = BuildVideoOnlyFormatSelector(videoOnly, plan.Container, progressive);
                plan.StripAudio = progressive;
                plan.OutputPattern = "%(title)s [%(height)sp].%(ext)s";
            }
            else
            {
                QualityOption effective = WithAudio(quality, formats, audioChoice);
                plan.Quality = effective;
                plan.Container = ResolveContainer(effective, containerChoice);
                plan.FormatSelector = BuildFormatSelector(effective, plan.Container);
                plan.OutputPattern = BuildOutputPattern(effective, audioChoice, formats);
            }

            plan.CookieArgument = ArgumentAt(_cookieIndex);
            plan.Arguments = BuildDownloadArguments(plan, plan.CookieArgument);
            return plan;
        }

        private string BuildDownloadArguments(DownloadPlan plan, string cookieArgument)
        {
            StringBuilder a = new StringBuilder();
            a.Append("--ignore-config --newline --no-playlist --no-mtime --no-color ");
            a.Append(_jsRuntimeArgument);
            a.Append("--windows-filenames --trim-filenames 150 ");
            a.Append("--concurrent-fragments 4 --retries 10 --fragment-retries 10 --socket-timeout 25 ");
            a.Append("--ffmpeg-location ").Append(ProcessRunner.Quote(_ffmpegDirectory)).Append(' ');
            AppendCookieArgument(a, cookieArgument);

            if (plan.Mode == DownloadModes.Audio)
            {
                a.Append("--extract-audio --audio-format ").Append(plan.Container).Append(" --audio-quality 0 ");
            }
            else if (plan.Mode == DownloadModes.Video)
            {
                // Even without a merge yt-dlp can remux a single stream into the selected container.
                a.Append("--remux-video ").Append(plan.Container).Append(' ');
            }
            else
            {
                a.Append("--merge-output-format ").Append(plan.Container).Append(' ');
            }

            a.Append("-f ").Append(ProcessRunner.Quote(plan.FormatSelector)).Append(' ');
            a.Append("-P ").Append(ProcessRunner.Quote("home:" + plan.OutputDirectory)).Append(' ');
            a.Append("-P ").Append(ProcessRunner.Quote("temp:" + plan.TempDirectory)).Append(' ');
            a.Append("-o ").Append(ProcessRunner.Quote(plan.OutputPattern)).Append(' ');
            a.Append("--progress-template ").Append(ProcessRunner.Quote(
                "download:PROGRESS|%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s|%(progress._downloaded_bytes_str)s|%(progress._total_bytes_estimate_str)s")).Append(' ');
            a.Append("--print-to-file ").Append(ProcessRunner.Quote("after_move:filepath")).Append(' ')
                .Append(ProcessRunner.Quote(plan.ResultFile)).Append(' ');
            a.Append(ProcessRunner.Quote(plan.Url));
            return a.ToString();
        }

        private static string BuildOutputPattern(QualityOption quality, string audioChoice, List<VideoFormat> formats)
        {
            string pattern = "%(title)s [%(height)sp].%(ext)s";
            if (quality == null || quality.Audio == null) return pattern;
            string choice = (audioChoice ?? "").Trim();
            if (!choice.StartsWith("lang:", StringComparison.OrdinalIgnoreCase)) return pattern;

            // Язык добавляется в имя, только если выбран не тот, что подставляется по умолчанию.
            List<AudioOption> options = BuildAudioOptions(formats);
            if (options.Count > 0 && string.Equals(options[0].Key, choice, StringComparison.OrdinalIgnoreCase))
                return pattern;

            string language = (quality.Audio.Language ?? "").Trim().ToUpperInvariant();
            if (language.Length == 0) return pattern;
            foreach (char invalid in Path.GetInvalidFileNameChars())
                language = language.Replace(invalid, '-');
            return "%(title)s [%(height)sp] [" + language + "].%(ext)s";
        }

        private static string BuildAudioOutputPattern(string audioChoice, List<VideoFormat> formats, string language)
        {
            string suffix = "";
            string choice = (audioChoice ?? "").Trim();
            if (choice.StartsWith("lang:", StringComparison.OrdinalIgnoreCase))
            {
                List<AudioOption> options = BuildAudioOptions(formats);
                bool isDefault = options.Count > 0 &&
                    string.Equals(options[0].Key, choice, StringComparison.OrdinalIgnoreCase);
                if (!isDefault)
                {
                    language = (language ?? "").Trim().ToUpperInvariant();
                    foreach (char invalid in Path.GetInvalidFileNameChars())
                        language = language.Replace(invalid, '-');
                    if (language.Length > 0) suffix = " [" + language + "]";
                }
            }
            return "%(title)s" + suffix + ".%(ext)s";
        }

        public static string ResolveAudioFormat(string choice)
        {
            return string.Equals(choice, "mp3", StringComparison.OrdinalIgnoreCase) ? "mp3" : "m4a";
        }

        public static string ResolveContainer(QualityOption quality, string choice)
        {
            if (quality == null) return "mkv";
            if (string.Equals(choice, "mp4", StringComparison.OrdinalIgnoreCase)) return "mp4";
            if (string.Equals(choice, "mkv", StringComparison.OrdinalIgnoreCase)) return "mkv";

            string video = (quality.Video != null ? quality.Video.VideoCodec : "").ToLowerInvariant();
            bool h264 = video.StartsWith("avc") || video.StartsWith("h264");
            bool compatibleAudio = quality.Audio == null ||
                (quality.Audio.AudioCodec ?? "").ToLowerInvariant().StartsWith("mp4a");
            if (h264 && compatibleAudio) return "mp4";
            return "mkv";
        }

        private static string BuildFormatSelector(QualityOption quality, string container)
        {
            List<string> candidates = new List<string>();
            VideoFormat video = quality.Video;
            VideoFormat audio = quality.Audio;

            if (video != null && !quality.IsProgressive && audio != null)
                candidates.Add(video.FormatId + "+" + audio.FormatId);

            if (!quality.IsProgressive)
            {
                if (container == "mp4")
                    candidates.Add(video.FormatId + "+ba[ext=m4a]");
                candidates.Add(video.FormatId + "+ba");
            }

            candidates.Add(video.FormatId);
            candidates.Add("bv*[height=" + quality.Height + "]+ba");
            candidates.Add("bv*[height<=" + quality.Height + "]+ba");
            candidates.Add("b[height<=" + quality.Height + "]");
            candidates.Add("b");

            return string.Join("/", candidates.Distinct().ToArray());
        }

        private static string BuildVideoOnlyFormatSelector(QualityOption quality, string container, bool progressive)
        {
            List<string> candidates = new List<string>();
            VideoFormat video = quality.Video;
            if (video != null && !string.IsNullOrEmpty(video.FormatId))
                candidates.Add(video.FormatId);

            if (progressive)
            {
                // Only progressive formats exist for this quality. yt-dlp downloads the best one,
                // then the app removes its audio track with ffmpeg without re-encoding the video.
                candidates.Add("b[height=" + quality.Height + "]");
                candidates.Add("b[height<=" + quality.Height + "]");
                candidates.Add("b");
            }
            else
            {
                // Do not fall back to a format with audio: the Video mode must stay silent.
                if (container == "mp4")
                    candidates.Add("bv*[ext=mp4][height=" + quality.Height + "]");
                candidates.Add("bv*[height=" + quality.Height + "]");
                candidates.Add("bv*[height<=" + quality.Height + "]");
                candidates.Add("bv*");
            }

            return string.Join("/", candidates.Distinct().ToArray());
        }

        public Task<ProcessOutput> DownloadAsync(
            DownloadPlan plan,
            Action<string> log,
            Action<string> progress,
            Action<string> notice,
            CancellationToken token)
        {
            return RunWithCookieFallback(delegate(string cookieArgument)
            {
                plan.CookieArgument = cookieArgument;
                plan.Arguments = BuildDownloadArguments(plan, cookieArgument);
                return ProcessRunner.RunAsync(_ytDlpPath, plan.Arguments,
                    delegate(string line)
                    {
                        if (line.StartsWith("PROGRESS|", StringComparison.Ordinal))
                        {
                            if (progress != null) progress(line);
                        }
                        else if (log != null)
                        {
                            log(line);
                        }
                    },
                    log, token);
            }, notice, _cookieIndex);
        }

        public static string ReadResultPath(string resultFile)
        {
            try
            {
                if (!File.Exists(resultFile)) return "";
                string text = File.ReadAllText(resultFile, Encoding.UTF8).Trim();
                if (text.Length == 0) return "";
                string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length == 0) return "";
                string path = lines[lines.Length - 1].Trim().Trim('"');
                if (File.Exists(path)) return path;
                return "";
            }
            catch
            {
                return "";
            }
        }

        private static string PickThumbnail(Dictionary<string, object> root)
        {
            string direct = GetString(root, "thumbnail");
            string bestJpg = "";
            object thumbsObject;
            if (root.TryGetValue("thumbnails", out thumbsObject) && thumbsObject is object[])
            {
                int bestWidth = -1;
                foreach (object item in (object[])thumbsObject)
                {
                    Dictionary<string, object> t = item as Dictionary<string, object>;
                    if (t == null) continue;
                    string u = GetString(t, "url");
                    if (string.IsNullOrEmpty(u)) continue;
                    int w = (int)GetDouble(t, "width");
                    if (IsJpg(u) && w > bestWidth)
                    {
                        bestJpg = u;
                        bestWidth = w;
                    }
                }
            }
            if (!string.IsNullOrEmpty(bestJpg)) return bestJpg;
            if (!string.IsNullOrEmpty(direct) && !direct.ToLowerInvariant().Contains(".webp")) return direct;
            return "";
        }

        private static bool IsJpg(string url)
        {
            string u = url.ToLowerInvariant();
            int q = u.IndexOf('?');
            if (q >= 0) u = u.Substring(0, q);
            return u.EndsWith(".jpg") || u.EndsWith(".jpeg");
        }

        private static string GetString(Dictionary<string, object> dict, string key)
        {
            object value;
            if (!dict.TryGetValue(key, out value) || value == null) return "";
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static double GetDouble(Dictionary<string, object> dict, string key)
        {
            object value;
            if (!dict.TryGetValue(key, out value) || value == null) return 0;
            try
            {
                if (value is double) return (double)value;
                if (value is int) return (int)value;
                if (value is long) return (long)value;
                if (value is decimal) return (double)(decimal)value;
                double result;
                if (double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture),
                    NumberStyles.Any, CultureInfo.InvariantCulture, out result)) return result;
            }
            catch { }
            return 0;
        }

        private static bool GetBool(Dictionary<string, object> dict, string key)
        {
            object value;
            if (!dict.TryGetValue(key, out value) || value == null) return false;
            if (value is bool) return (bool)value;
            bool result;
            return bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out result) && result;
        }
    }
}
