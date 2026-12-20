using System;
using System.IO;

namespace Nana
{
    internal sealed class Track
    {
        public readonly string File;
        public string Name => Path.GetFileName(File);
        public string Caption
        {
            get; private set;
        }
        public string Title
        {
            get; private set;
        }
        public string Album
        {
            get; private set;
        }
        public string Artist
        {
            get; private set;
        }
        public Track(string file)
        {
            File = file;
            Caption = Title = Name;
        }
        static string Clean(string s) => (s ?? "").Trim().Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        // FFmpeg uses RIFF LIST/INFO, including IPRD for album. Some tag readers omit IPRD.
        static bool Wave(string file, out string artist, out string album, out string title)
        {
            artist = album = title = "";
            using var stream = System.IO.File.OpenRead(file);
            using var r = new BinaryReader(stream);
            string Id() => System.Text.Encoding.ASCII.GetString(r.ReadBytes(4));
            if (stream.Length < 12 || Id() != "RIFF")
                return false;
            stream.Position = 8;
            if (Id() != "WAVE")
                return false;
            for (int outer = 0; outer < 512 && stream.Position + 8 <= stream.Length; outer++)
            {
                string key = Id();
                uint n = r.ReadUInt32();
                long end = stream.Position + n;
                if (end > stream.Length)
                    return false;
                if (key == "LIST" && n >= 4 && Id() == "INFO")
                {
                    for (int entry = 0; entry < 256 && stream.Position + 8 <= end; entry++)
                    {
                        string kind = Id();
                        uint size = r.ReadUInt32();
                        long next = stream.Position + size;
                        if (next > end)
                            return false;
                        if (size <= 16384 && (kind == "IART" || kind == "IPRD" || kind == "IALB" || kind == "INAM"))
                        {
                            string v = Clean(System.Text.Encoding.UTF8.GetString(r.ReadBytes((int)size)).TrimEnd('\0'));
                            if (kind == "IART")
                                artist = v;
                            else if (kind == "INAM")
                                title = v;
                            else
                                album = v;
                        }
                        stream.Position = next + (size & 1);
                    }
                }
                stream.Position = end + (n & 1);
            }
            return artist.Length > 0 && album.Length > 0 && title.Length > 0;
        }
        public void Tags()
        {
            Title = Caption = Name;
            Artist = Album = "";
            try
            {
                string artist = "", album = "", title = "";
                if (!File.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || !Wave(File, out artist, out album, out title))
                {
                    using var f = TagLib.File.Create(File, TagLib.ReadStyle.None);
                    artist = Clean(f.Tag.JoinedPerformers);
                    if (artist.Length == 0)
                        artist = Clean(f.Tag.JoinedAlbumArtists);
                    album = Clean(f.Tag.Album);
                    title = Clean(f.Tag.Title);
                }
                if (artist.Length == 0 || album.Length == 0 || title.Length == 0)
                    return;
                Artist = artist;
                Album = album;
                Title = title;
                Caption = artist + "  ·  " + album + "  ·  " + title;
            }
            catch (Exception) { /* Unreadable tags must never stop audio or suppress the filename. */ }
        }
        public static string Time(float t)
        {
            int n = (int)Math.Max(0, t);
            return n >= 3600 ? $"{n / 3600}:{n / 60 % 60:00}:{n % 60:00}" : $"{n / 60:00}:{n % 60:00}";
        }
        public static bool Accepts(string extension) => extension.ToLowerInvariant() is ".mp3" or ".wav" or ".ogg";
    }
}
