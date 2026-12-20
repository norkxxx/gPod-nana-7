using Nana;
using System.Diagnostics;
static void Check(bool ok, string s) { if (!ok) throw new Exception(s); Console.WriteLine("OK " + s); }
var temp = Directory.CreateTempSubdirectory("gpod-");
try
{
    var dir = Path.Combine(temp.FullName, "Music");
    var index = new LibraryIndex(temp.FullName);
    Check((index.Scan(0).Music?.Count ?? 0) == 0 && Directory.Exists(dir) && Directory.Exists(Path.Combine(temp.FullName, "Presets")), "client creates Music + Presets");
    foreach (var ext in new[] { "mp3", "ogg", "wav" })
    {
        foreach (string variant in new[] { "full", "noalbum", "bare" })
        {
            var file = Path.Combine(dir, $"Песня #7 {variant}.{ext}");
            string tags = variant == "bare" ? "" : "-metadata title=Трек -metadata artist=Группа " + (variant == "full" ? "-metadata album=Сборник" : "");
            using var p = Process.Start("ffmpeg", $"-loglevel error -f lavfi -i sine=frequency=600:duration=1.5 {tags} \"{file}\"");
            p!.WaitForExit();
            if (p.ExitCode != 0)
                throw new Exception("ffmpeg");
            var t = new Track(file);
            t.Tags();
            Check(t.Caption == (variant == "full" ? "Группа  ·  Сборник  ·  Трек" : Path.GetFileName(file)), variant + " " + ext + " / " + t.Caption);
        }
    }
    File.WriteAllText(Path.Combine(dir, "skip.txt"), "");
    File.WriteAllText(Path.Combine(dir, "invalid.MP3"), "bad data");
    Directory.CreateDirectory(Path.Combine(dir, "skip"));
    File.WriteAllText(Path.Combine(dir, "skip", "hidden.mp3"), "ignore");
    File.WriteAllText(Path.Combine(dir, "zero.wav"), "");
    Check(index.Scan(1).Music.Count == 0, "delay while copying");
    var tracks = index.Scan(2).Music;
    Check(tracks.Count == 10, "library filtering + uppercase");
    var bad = tracks.First(t => t.Name == "invalid.MP3");
    bad.Tags();
    Check(bad.Caption == bad.Name, "corrupt file metadata");
    Check(Track.Time(0) == "00:00" && Track.Time(93.9f) == "01:33" && Track.Time(3733) == "1:02:13", "timeline");
    Check(Pod.Prices.Count == 9 && Pod.Prices.Values.All(x => x >= 40000 && x <= 70000), "quotes");
    foreach (double rate in new[] { 1d, 121, 134, 157, 200 })
        for (int price = 401000; price <= 499000; price += 1000)
            if (Math.Abs(price - Pod.Units(price, rate) * rate) > rate / 2)
                throw new Exception("quote rounding");
    Console.WriteLine("OK 495 currency conversions");
    MoreTests.Run(temp.FullName, args, Check);
}
finally { temp.Delete(true); }
