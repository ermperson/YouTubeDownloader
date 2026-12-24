using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace YouTubeDownloader
{
    internal sealed class HistoryEntry
    {
        public string Title { get; set; }
        public string Url { get; set; }
        public string DownloadedAt { get; set; }
        public string Quality { get; set; }
        public string Format { get; set; }
        public string Audio { get; set; }
        public string Path { get; set; }

        public HistoryEntry()
        {
            Title = "";
            Url = "";
            DownloadedAt = "";
            Quality = "";
            Format = "";
            Audio = "";
            Path = "";
        }
    }

    internal sealed class DownloadHistory
    {
        public const int MaxEntries = 100;

        private readonly string _filePath;
        private readonly List<HistoryEntry> _entries = new List<HistoryEntry>();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        public DownloadHistory(string filePath)
        {
            _filePath = filePath;
            Load();
        }

        public string FilePath { get { return _filePath; } }
        public List<HistoryEntry> Entries { get { return _entries; } }
        public int Count { get { return _entries.Count; } }

        public void Load()
        {
            _entries.Clear();
            try
            {
                if (!File.Exists(_filePath)) return;
                string text = File.ReadAllText(_filePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(text)) return;
                List<HistoryEntry> loaded = _json.Deserialize<List<HistoryEntry>>(text);
                if (loaded == null) return;
                foreach (HistoryEntry entry in loaded)
                {
                    if (entry == null) continue;
                    Normalize(entry);
                    _entries.Add(entry);
                }
                Trim();
            }
            catch
            {
                _entries.Clear();
            }
        }

        public void Add(HistoryEntry entry)
        {
            if (entry == null) return;
            Normalize(entry);
            _entries.Insert(0, entry);
            Trim();
            Save();
        }

        public void Clear()
        {
            _entries.Clear();
            Save();
        }

        public void Save()
        {
            try
            {
                string directory = System.IO.Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);
                string text = _json.Serialize(_entries);
                File.WriteAllText(_filePath, text, new UTF8Encoding(false));
            }
            catch
            {
                // История не критична для скачивания: ошибки записи игнорируем.
            }
        }

        private static void Normalize(HistoryEntry entry)
        {
            if (entry.Title == null) entry.Title = "";
            if (entry.Url == null) entry.Url = "";
            if (entry.DownloadedAt == null) entry.DownloadedAt = "";
            if (entry.Quality == null) entry.Quality = "";
            if (entry.Format == null) entry.Format = "";
            if (entry.Audio == null) entry.Audio = "";
            if (entry.Path == null) entry.Path = "";
        }

        private void Trim()
        {
            while (_entries.Count > MaxEntries)
                _entries.RemoveAt(_entries.Count - 1);
        }
    }
}
