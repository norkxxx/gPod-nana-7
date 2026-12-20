using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Nana
{
    // One background worker per library. Snapshots contain immutable lists until
    // ownership passes to the UI thread. Never enumerate or parse files on the mixer.
    internal sealed class StableFolder<T> where T : class
    {
        sealed class Entry
        {
            public long Size, Stamp;
            public double Since;
            public bool Ready;
            public T Value;
        }
        readonly string dir;
        readonly Func<string, bool> accepts;
        readonly Func<FileStream, T> read;
        Dictionary<string, Entry> known = new Dictionary<string, Entry>(StringComparer.Ordinal);
        public StableFolder(string path, Func<string, bool> accept, Func<FileStream, T> load)
        {
            dir = path;
            accepts = accept;
            read = load;
        }
        public List<T> Scan(double now, List<string> warnings)
        {
            var current = new Dictionary<string, Entry>(StringComparer.Ordinal);
            Directory.CreateDirectory(dir);
            foreach (var file in new DirectoryInfo(dir).EnumerateFiles())
            {
                if (!accepts(file.Extension))
                    continue;
                var path = file.FullName;
                known.TryGetValue(path, out var old);
                try
                {
                    long size = file.Length, stamp = file.LastWriteTimeUtc.Ticks;
                    if (old == null || old.Size != size || old.Stamp != stamp)
                    {
                        current[path] = new Entry { Size = size, Stamp = stamp, Since = now, Value = old?.Value };
                        continue;
                    }
                    current[path] = old;
                    if (old.Ready || size == 0 || now - old.Since < .85)
                        continue;
                    // FileShare.Read excludes writers on Windows, even during a long copy pause.
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                    if (stream.Length != size)
                        continue;
                    var value = read(stream);
                    file.Refresh();
                    if (file.Length != size || file.LastWriteTimeUtc.Ticks != stamp)
                        continue;
                    current[path] = new Entry { Ready = true, Size = size, Stamp = stamp, Value = value };
                }
                catch (InvalidDataException ex)
                {
                    warnings.Add(file.Name + " / " + ex.Message);
                    current[path] = new Entry { Ready = true, Size = old?.Size ?? 0, Stamp = old?.Stamp ?? 0 };
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (old != null)
                        current[path] = old;
                }
            }
            bool changed = current.Count != known.Count ||
                current.Any(p => !known.TryGetValue(p.Key, out var previous) || previous.Value != p.Value.Value);
            known = current;
            if (!changed)
                return null;
            return current.Where(x => x.Value.Value != null).OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Value.Value).ToList();
        }
    }

    internal sealed class LibraryUpdate
    {
        public List<Track> Music;
        public List<EqPreset> Presets;
        public string MusicError, PresetError;
        public readonly List<string> Warnings = new List<string>();
    }
    internal sealed class LibraryIndex
    {
        readonly StableFolder<Track> music;
        readonly StableFolder<List<EqPreset>> presets;
        public LibraryIndex(string root)
        {
            music = new StableFolder<Track>(Path.Combine(root, "Music"), Track.Accepts, s => new Track(s.Name));
            presets = new StableFolder<List<EqPreset>>(Path.Combine(root, "Presets"), EqPreset.Accepts, EqPreset.Read);
        }
        public LibraryUpdate Scan(double now)
        {
            var result = new LibraryUpdate();
            try
            {
                result.Music = music.Scan(now, result.Warnings);
            }
            catch (Exception e) { result.MusicError = e.Message; }
            try
            {
                var files = presets.Scan(now, result.Warnings);
                if (files != null)
                    result.Presets = files.SelectMany(x => x).Take(4096).ToList();
            }
            catch (Exception e) { result.PresetError = e.Message; }
            return result;
        }
    }
}
