using Nana;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

internal static class MoreTests
{
    static Action<bool, string> Check;
    public static void Run(string root, string[] args, Action<bool, string> check)
    {
        Check = check;
        Languages();
        Folders(Path.Combine(root, "индекс"));
        Shuffle();
        Presets(root, args);
        Signal();
        Background();
        Covers(root, Path.Combine(root, "Music", "Песня #7 full.mp3"));
        Player(Path.Combine(root, "Клиент #7"), Path.Combine(root, "Music", "Песня #7 full.mp3"));
    }
    static void Languages()
    {
        foreach (var culture in new[] { "ru", "RU", "ru-RU", "ru_RU", "Russian" })
        {
            UiText.SetCulture(culture);
            Check(UiText.Russian && UiText.Manage.Contains("УПРАВЛЕНИЕ"), "Russian controls for " + culture);
        }
        UiText.SetCulture(null);
        Check(UiText.Russian, "retain selected language while game settings reload");
        foreach (var culture in new[] { "en", "en-US", "de", "fr", "tr", "russian-other" })
        {
            UiText.SetCulture(culture);
            Check(!UiText.Russian && UiText.Manage.Contains("MANAGE"), "English controls for " + culture);
        }
        Check(UiText.PresetName("Бас", true) == "Bass" && UiText.PresetName("Бас", false) == "Бас",
            "translate built-in EQ labels only");
        UiText.SetCulture("ru");
    }
    static void Covers(string root, string source)
    {
        var path = Path.Combine(root, "apic.mp3");
        var png = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "../../../../Assets/icon.png"));
        File.Copy(source, path);
        using (var file = TagLib.File.Create(path))
        {
            file.Tag.Pictures = new TagLib.IPicture[]
            {
                new TagLib.Picture(new TagLib.ByteVector(png))
                {
                    Type = TagLib.PictureType.FrontCover, MimeType = "image/png"
                }
            };
            file.Save();
        }
        var track = new Track(path);
        track.Tags();
        Check(track.Cover != null && png.SequenceEqual(track.Cover) && track.Caption.Contains("Группа"),
            "MP3 with embedded front cover and Unicode metadata");
        track.ClearCover();
        Check(track.Cover == null && track.Caption.Contains("Группа"), "release artwork without losing caption");
        png[18] = 16;
        Check(!Track.FitsCover(png) && !Track.FitsCover(new byte[4 * 1024 * 1024 + 1]), "oversized covers rejected");
        byte[] jpeg = {255,216,255,224,0,4,0,0,255,194,0,11,8,2,0,4,0,1,1,17,0};
        Check(Track.FitsCover(jpeg) && !Track.FitsCover(jpeg.Take(17).ToArray()), "JPEG header and truncated segment");
        jpeg[13] = 9;
        Check(!Track.FitsCover(jpeg), "oversized JPEG height rejected");
    }
    static void Folders(string path)
    {
        var index = new LibraryIndex(path);
        string dir = Path.Combine(path, "Music"), file = Path.Combine(dir, "Демо #1.WaV");
        index.Scan(0);
        File.WriteAllText(file, "chunk");
        Check(index.Scan(1).Music.Count == 0 && index.Scan(1.3).Music == null, "manual scan cannot bypass copy delay");
        File.AppendAllText(file, "size changed");
        Check(index.Scan(2).Music == null && index.Scan(2.5).Music == null, "growing file stays pending");
        using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Check(index.Scan(3).Music == null, "writer lock prevents partial import");
        var first = index.Scan(4).Music.Single();
        Check(first.File == file && index.Scan(5).Music == null, "new track once, then unchanged");
        File.AppendAllText(file, "new");
        Check(index.Scan(6).Music == null && index.Scan(7).Music.Single() != first, "replacement with same name");
        File.Move(file, file + ".tmp");
        Check(index.Scan(8).Music.Count == 0, "renamed temporary file excluded");
        Directory.Delete(dir, true);
        index.Scan(9);
        Check(Directory.Exists(dir), "deleted Music directory restored");
        Directory.Delete(dir);
        File.WriteAllText(dir, "do not replace");
        Check(index.Scan(10).MusicError != null && File.ReadAllText(dir) == "do not replace", "path collision handled without overwrite");
        File.Delete(dir);
        Check(index.Scan(11).MusicError == null && Directory.Exists(dir), "automatic recovery after folder access failure");
        for (int i = 0; i < 1000; i++)
            File.WriteAllText(Path.Combine(dir, $"{i:D4}.MP3"), "1");
        index.Scan(12);
        var big = index.Scan(13).Music;
        Check(big.Count == 1000 && big[999].Name == "0999.MP3" && index.Scan(14).Music == null, "1000 files in one batch, no duplicate imports");
    }
    static void Shuffle()
    {
        var random = new Random(7);
        foreach (var size in new[] { 1, 2, 3, 10, 100, 550 })
        {
            var list = Enumerable.Range(0, size).Select(i => new Track(i + ".mp3")).ToList();
            var order = new PlaybackOrder(random);
            order.Reset(list, list[0].File);
            int k = 0;
            for (int round = 0; round < 8; round++)
            {
                var visited = new HashSet<int>();
                for (int i = 0; i < size; i++)
                {
                    if (round + i > 0)
                    {
                        int prev = k;
                        k = order.Next(list, k, 1);
                        if (size > 1 && (k == prev || order.Next(list, k, -1) != prev || order.Next(list, prev, 1) != k))
                            throw new Exception("Shuffle history");
                    }
                    if (!visited.Add(k) || k < 0 || k >= size)
                        throw new Exception("Shuffle cycle");
                }
            }
        }
        Check(true, "shuffle, eight complete cycles at 1/2/3/10/100/550 tracks, back and forward");
        var items = new List<Track> { new Track("a"), new Track("b"), new Track("c") };
        var q = new PlaybackOrder(random);
        q.Reset(items, "a");
        int idx = q.Next(items, 0, 1);
        var played = items[idx].File;
        items.Insert(0, new Track("0"));
        q.Sync(items, played);
        int a = q.Next(items, idx + 1, -1);
        Check(items[a].File == "a" && items[q.Next(items, a, 1)].File == played, "shuffle history survives path reorder");
    }
    static string Aimp(int n, string name, string value = "2,75") =>
        $"[{name}]\r\nVersion={(n == 20 ? 3 : 2)}\r\nPreamp=-3,5\r\n" +
        string.Join("", Enumerable.Range(0, n).Select(i => $"Band{i}={(i == 0 ? value : "1.25")}\r\n"));
    static List<EqPreset> Read(string path)
    {
        using var s = File.OpenRead(path);
        return EqPreset.Read(s);
    }
    static void Presets(string root, string[] args)
    {
        var index = new LibraryIndex(root);
        var dir = Path.Combine(root, "Presets");
        string ini = Path.Combine(dir, "EQPresetsLibrary.ini");
        foreach (var encoding in new Encoding[] { Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode })
        {
            File.WriteAllText(ini, Aimp(18, "Джаз") + Aimp(20, "Техно") + Aimp(10, "Кино") + Aimp(17, "bad") + Aimp(20, "bad2", "NaN"), encoding);
            var p = Read(ini);
            Check(p.Count == 3 && p[0].Name == "Джаз" && p[0].Db.Length == 18 && p[1].Db.Length == 20 &&
                p[2].Db.Length == 10 && p[0].Db[0] == 2.75 && p[0].Db[1] == 1.25 && p[1].Preamp == -3.5,
                "AIMP " + encoding.WebName + " / Band0, 10/18/20, decimal comma/point, malformed skipped");
        }
        File.WriteAllText(ini, Aimp(18, "Джаз"));
        var winamp = new byte[299];
        Encoding.ASCII.GetBytes("Winamp EQ library file v1.1\u001a!--Entry1").CopyTo(winamp, 0);
        Array.Fill(winamp, (byte)31, 288, 11);
        winamp[288] = 0;
        winamp[289] = 63;
        winamp[298] = 47;
        string eqf = Path.Combine(dir, "Имя.EQF");
        File.WriteAllBytes(eqf, winamp);
        var eq = Read(eqf).Single();
        Check(eq.Name == "Имя" && eq.Db[0] == 12 && eq.Db[1] == -12 && eq.Db[2] == 0 && eq.Preamp == -6, "EQF name fallback, polarity, preamp");
        Check(EqPreset.Decode(eq.Encode(), eq.Name).Encode() == eq.Encode() && EqPreset.Decode("bad", "").Db.All(x => x == 0), "EQ config round trip and invalid fallback");
        File.WriteAllBytes(Path.Combine(dir, "broken.q1"), winamp[..290]);
        index.Scan(1);
        var scan = index.Scan(2);
        Check(scan.Warnings.Count == 1 && scan.Presets.Count == 2 && index.Scan(3).Warnings.Count == 0, "auto-discovery, one warning for malformed Q1");
        File.Delete(eqf);
        Check(index.Scan(4).Presets.Count == 1, "preset removal");
        if (args.Length > 0)
        {
            var q = Read(Path.Combine(args[0], "Winamp.q1"));
            var classical = Read(Path.Combine(args[0], "classical.eqf")).Single();
            Check(q.Count == 18 && q.Single(x => x.Name == "Classical").Encode() == classical.Encode() &&
                q.Single(x => x.Name == "Flat").Db.All(x => x == 0) && q.Single(x => x.Name == "Full Bass").Db[0] > 0,
                "external Winamp.q1 (18 presets) matches classical.eqf");
            foreach (var file in Directory.GetFiles(args[0], "*.ini"))
                Check(Read(file).Count > 0, "AIMP external INI " + Path.GetFileName(file));
        }
    }
    static void Signal()
    {
        foreach (var rate in new[] { 44100, 48000, 96000 })
        {
            foreach (float db in new[] { -6f, 6f })
            {
                var eq = new EqDsp();
                var p = EqPreset.Flat();
                p.Db[5] = db;
                eq.Set(p, true, rate);
                var b = new float[rate * 2];
                for (int i = 0; i < rate; i++)
                    b[i * 2] = .05f * (float)Math.Sin(2 * Math.PI * 1000 * i / rate);
                var dry = (float[])b.Clone();
                eq.Process(b, 2);
                double rms(float[] data) => Math.Sqrt(data.Skip(rate).Select(f => f * (double)f).Average());
                double measured = 20 * Math.Log10(rms(b) / rms(dry));
                Check(Math.Abs(measured - db) < .02 && !b.Where((v, i) => i % 2 == 1).Any(x => x != 0),
                    $"1 kHz @ {rate} Hz, {measured:F3} dB, silent right channel");
                var independent = new EqDsp();
                var untouched = (float[])dry.Clone();
                independent.Process(untouched, 2);
                eq.Set(p, false, rate);
                eq.Process(b, 2);
                eq.Process(dry, 2);
                if (!untouched.SequenceEqual(dry))
                    throw new Exception("Bypass leakage");
            }
        }
        var dsp = new EqDsp();
        var rng = new Random(7);
        float[] buffer = new float[8192];
        foreach (int channels in new[] { 1, 2, 4, 8 })
            foreach (int rate in new[] { 32000, 44100, 48000, 96000 })
                foreach (var hz in new[] { EqPreset.Winamp, EqPreset.Wide, EqPreset.Legacy, EqPreset.Octave })
                {
                    var preset = new EqPreset("Stress", hz, hz.Select(_ => 15f).ToArray(), 15f);
                    dsp.Set(preset, true, rate);
                    for (int i = 0; i < buffer.Length; i++)
                        buffer[i] = (float)rng.NextDouble() * 2 - 1;
                    buffer[42] = float.NaN;
                    buffer[100] = float.PositiveInfinity;
                    dsp.Process(buffer, channels);
                    if (buffer.Any(f => !float.IsFinite(f) || Math.Abs(f) > 1.00001))
                        throw new Exception("Unbounded output");
                }
        Check(true, "64 EQ stress combinations, limiter, independent sources and bypass");
        dsp.Process(buffer, 2);
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++)
            dsp.Process(buffer, 2);
        Check(GC.GetAllocatedBytesForCurrentThread() == start, "steady-state DSP allocated 0 managed bytes in 50 calls");
    }
    static void Background()
    {
        var music = new GameMusic();
        var gui = new EFT.UI.GUISounds { BackgroundMusicActive = true };
        UnityEngine.Object.Found = gui;
        music.Set(true);
        Check(!gui.BackgroundMusicActive, "EFT background music suppressed");
        music.Set(false);
        Check(gui.BackgroundMusicActive, "restored on pause or stop");
        gui.BackgroundMusicActive = false;
        music.Set(true);
        music.Set(false);
        Check(!gui.BackgroundMusicActive, "preserve an initially silent menu");
        music.Set(true);
        bool request = true;
        music.Requested(gui, ref request);
        Check(!request, "suppress delayed menu restart");
        music.Set(false);
        Check(gui.BackgroundMusicActive, "restore last game request");
        music.Set(true);
        bool disable = false;
        music.Requested(gui, ref disable);
        music.Set(false);
        Check(!gui.BackgroundMusicActive, "no restart after game requests silence");
    }
    static void Player(string root, string source)
    {
        Console.WriteLine("Playback logic simulation (test doubles for Unity, BepInEx and GUISounds)");
        var app = new Plugin(root);
        var dir = Path.Combine(root, "Music");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "песня #7.mp3");
        File.Copy(source, file);
        Time.unscaledTime = 0;
        using var deck = new Deck(app);
        void Until(Func<bool> done)
        {
            for (int i = 0; i < 5000 && !done(); i++)
            {
                deck.Poll();
                deck.Update();
                Time.unscaledTime += .01f;
                Thread.Sleep(1);
            }
            if (!done())
                throw new Exception("Timed out / " + deck.Notice + " / " + string.Join(";", app.Warnings));
        }
        Until(() => deck.List.Count == 1);
        deck.Volume = .48f;
        deck.Save();
        Check(deck.Elapsed == 0 && deck.Length == 0 && deck.Volume == .48f && app.Warnings.Count == 0,
            "HUD, volume and settings before the first audio host");
        deck.Toggle();
        var stale = UnityWebRequest.Latest;
        stale.isDone = false;
        deck.Toggle();
        Check(!deck.Active && deck.Notice == "" && stale.aborted && stale.disposed, "cancel pending request without stale caption");
        deck.Toggle();
        var request = UnityWebRequest.Latest;
        request.Clip.loadState = AudioDataLoadState.Loading;
        deck.Update();
        Check(deck.Loading && !request.disposed && !request.downloadHandler.streamAudio, "defer playback during decoder loading");
        request.Clip.loadState = AudioDataLoadState.Loaded;
        Until(() => deck.Playing && deck.Current.Caption.Contains("Группа"));
        Check(deck.Current.Caption.Contains("Группа"), "published tags on current request only");
        deck.Seek(.25f);
        var clip = AudioSource.Last.clip;
        var dead = AudioSource.Last;
        var host = dead.gameObject;
        deck.Eq.Select(deck.Eq.Choices[1]);
        UnityEngine.Object.Destroy(host);
        deck.Volume = .61f;
        deck.Save();
        Check(deck.Length == 120 && deck.Elapsed == 30 && deck.Volume == .61f && app.Warnings.Count == 0,
            "destroyed GameObject cannot break timeline, volume or save");
        deck.Update();
        var replacement = AudioSource.Last;
        Check(deck.Playing && replacement != dead && replacement.gameObject != host &&
            replacement.gameObject.transform.Parent == app.transform && replacement.time == 30 &&
            replacement.clip == clip && replacement.volume == .61f && deck.Eq.Enabled &&
            replacement.gameObject.Components.OfType<PodFilter>().Count(f => f) == 1,
            "destroyed host recreated with same clip, playback position, volume and local EQ");
        UnityEngine.Object.Destroy(replacement);
        deck.Update();
        Check(AudioSource.Last != replacement && AudioSource.Last.gameObject == replacement.gameObject &&
            AudioSource.Last.time == 30 && deck.Playing && AudioSource.Last.clip == clip,
            "recreate source without duplicating host");
        var restoredHost = AudioSource.Last.gameObject;
        UnityEngine.Object.Destroy(restoredHost.Components.OfType<PodFilter>().Single());
        deck.Update();
        Check(restoredHost.Components.OfType<PodFilter>().Count(f => f) == 1 && deck.Eq.Enabled, "reattach EQ without interrupting playback");
        File.Copy(source, Path.Combine(dir, "001.mp3"));
        Until(() => deck.List.Count == 2);
        Check(deck.Playing && deck.Current.File == file && deck.Index == 1 && deck.Elapsed == 30 && AudioSource.Last.clip == clip,
            "automatic insertion before current track preserves clip, position and selection");
        deck.Toggle();
        UnityEngine.Object.Destroy(AudioSource.Last.gameObject);
        deck.Update();
        Check(deck.Paused && !AudioSource.Last.isPlaying && AudioSource.Last.time == 30 && deck.Elapsed == 30,
            "paused track stays paused when host is lost");
        File.Copy(source, Path.Combine(dir, "002.mp3"));
        Until(() => deck.List.Count == 3);
        Check(deck.Paused && !deck.SuppressMusic && deck.Elapsed == 30, "pause persists while library grows");
        deck.Toggle();
        deck.Repeat = true;
        Time.unscaledTime += 1;
        AudioSource.Last.time = 119.95f;
        deck.Update();
        AudioSource.Last.isPlaying = false;
        AudioSource.Last.time = 0;
        deck.Update();
        Check(deck.Playing && deck.Elapsed == 0 && deck.Current.File == file, "repeat on actual playback end");
        deck.Repeat = false;
        File.Delete(file);
        Until(() => deck.List.Count == 2 && !deck.Active);
        Check(deck.Index == 0 && clip.Destroyed, "removed track stops, next selection waits for user");
        File.WriteAllText(Path.Combine(dir, "broken.mp3"), "bad");
        Until(() => deck.List.Count == 3);
        deck.Repeat = true;
        int requests = UnityWebRequest.Issued;
        deck.Play(2);
        Until(() => !deck.Active);
        for (int i = 0; i < 140; ++i) deck.Update();
        Check(deck.Index == 2 && app.Warnings.Count == 1 && UnityWebRequest.Issued == requests + 1 &&
            !deck.SuppressMusic && deck.Notice.Contains("Ошибка"), "one decoder failure stops without scanning the playlist");
        UiText.SetCulture("en");
        Check(deck.Notice == "Playback failed" && deck.Eq.DisplayName == "Bass",
            "existing error and selected EQ follow game language without restarting audio");
        UiText.SetCulture("ru");
        deck.Repeat = false;
        deck.Play(0);
        Until(() => deck.Playing);
        AudioSource.Last.isPlaying = false;
        deck.Update();
        Check(!deck.Active && deck.Index == 0 && !deck.SuppressMusic, "interrupted playback is not a natural ending");
        deck.Toggle();
        Until(() => deck.Playing);
        AudioSource.Last.time = 119.99f;
        deck.Update();
        AudioSource.Last.isPlaying = false;
        deck.Update();
        Until(() => deck.Playing);
        Check(deck.Index == 1 && AudioSource.Last.isPlaying, "natural end advances once");
        app.Owned = false;
        deck.Step(1);
        Check(!deck.Active && !deck.SuppressMusic, "missing owned item prevents playback");
        app.Owned = true;
        deck.Toggle();
        app.Owned = false;
        Until(() => !deck.Active);
        Check(!deck.Playing, "ownership lost during load");
        app.Owned = true;
        for (int i = 0; i < 25; ++i)
            deck.Step(1);
        deck.ResetSession();
        Check(!deck.Active && !deck.SuppressMusic && UnityWebRequest.Issued == UnityWebRequest.Released,
            "25 rapid skips and session teardown, no pending handles");
        UnityEngine.Object.Destroy(AudioSource.Last.gameObject);
        deck.Play(0);
        Until(() => deck.Playing);
        Check(AudioSource.Last && AudioSource.Last.gameObject && deck.Length > 0,
            "loss of the entire host between sessions does not prevent Play");
        int issued = UnityWebRequest.Issued;
        for (int i = 0; i < 4; i++)
        {
            UnityEngine.Object.Destroy(AudioSource.Last.gameObject);
            deck.Update();
        }
        Check(!deck.Active && deck.Index == 0 && deck.Notice.Contains("Ошибка") && !deck.SuppressMusic &&
            UnityWebRequest.Issued == issued, "repeated output loss stops on the selected track without a retry loop");
        deck.Toggle();
        Until(() => deck.Playing);
        Check(deck.Index == 0 && deck.Volume == .61f, "manual retry restores output after the recovery limit");
        deck.Stop();
        File.Delete(Path.Combine(dir, "001.mp3"));
        File.Delete(Path.Combine(dir, "002.mp3"));
        File.WriteAllText(Path.Combine(dir, "broken2.wav"), "bad");
        Until(() => deck.List.Count == 2 && deck.List.All(t => t.Name.Contains("broken")));
        int before = UnityWebRequest.Issued;
        deck.Toggle();
        Until(() => !deck.Active);
        Check(UnityWebRequest.Issued - before == 1 && deck.Notice.Contains("Ошибка"), "no automatic retries on a damaged library");
        deck.Volume = .64f;
        deck.Eq.Select(deck.Eq.Choices[2]);
        deck.Eq.Change(-1, -3.5f);
        deck.Eq.Change(2, 4);
        deck.Save();
        var restored = new Equalizer(app, new GameObject("test"));
        Check(restored.Enabled && restored.Current.Db[2] == 4 && restored.Current.Preamp == -3.5 && deck.Eq.Choices[2].Db[2] == -1, "EQ saved; original preset unchanged");
        UiText.SetCulture("en");
        var external = new EqPreset("Бас", EqPreset.Octave, new float[10]);
        deck.Eq.ReplaceChoices(new List<EqPreset>{ external });
        deck.Eq.Select(external);
        deck.Eq.Save();
        Check(new Equalizer(app).DisplayName == "Бас", "imported EQ name survives reload even when it matches a built-in name");
        UiText.SetCulture("ru");
        deck.Stop();
        Check(UnityWebRequest.Issued == UnityWebRequest.Released, "all requests released");
    }
}
