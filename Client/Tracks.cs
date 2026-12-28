using System;
using System.IO;

namespace Nana
{
    internal sealed class Track
    {
        public readonly string File;
        public byte[] Cover { get; private set; }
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
        internal void ClearCover() => Cover = null;

        // Reject oversized images before allocating a Unity texture, including compressed images.
        internal static bool FitsCover(byte[] data)
        {
            if (data == null || data.Length < 12 || data.Length > 4 * 1024 * 1024)
                return false;
            static bool Fits(int w, int h) => w > 0 && h > 0 && w <= 2048 && h <= 2048;
            int U16(int i) => (data[i] << 8) | data[i + 1];
            if (data.Length >= 33 && U16(0) == 0x8950 && U16(2) == 0x4e47 && U16(4) == 0x0d0a &&
                U16(6) == 0x1a0a && U16(8) == 0 && U16(10) == 13 && U16(12) == 0x4948 && U16(14) == 0x4452)
                return U16(16) == 0 && U16(20) == 0 && Fits(U16(18), U16(22));
            if (U16(0) != 0xffd8)
                return false;
            int pos = 2;
            while (pos + 4 <= data.Length && data[pos] == 255)
            {
                while (pos < data.Length && data[pos] == 255)
                    pos++;
                if (pos + 3 > data.Length)
                    return false;
                int marker = data[pos++];
                if (marker == 0xda || marker == 0xd9)
                    return false;
                int size = U16(pos);
                if (size < 2 || pos + size > data.Length)
                    return false;
                if (marker == 0xc0 || marker == 0xc1 || marker == 0xc2)
                    return size >= 8 && Fits(U16(pos + 5), U16(pos + 3));
                pos += size;
            }
            return false;
        }
        public void Tags()
        {
            Title = Caption = Name;
            Artist = Album = "";
            Cover = null;
            try
            {
                string artist = "", album = "", title = "";
                if (!File.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || !Wave(File, out artist, out album, out title))
                {
                    using var f = TagLib.File.Create(File, TagLib.ReadStyle.None);
                    if (File.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            foreach (var picture in f.Tag.Pictures ?? Array.Empty<TagLib.IPicture>())
                            {
                                var data = picture?.Data;
                                if (data == null || data.Count > 4 * 1024 * 1024)
                                    continue;
                                var bytes = data.Data;
                                if (!FitsCover(bytes))
                                    continue;
                                if (picture.Type == TagLib.PictureType.FrontCover)
                                {
                                    Cover = bytes;
                                    break;
                                }
                                Cover ??= bytes;
                            }
                        }
                        catch (Exception) { Cover = null; }
                    }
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
