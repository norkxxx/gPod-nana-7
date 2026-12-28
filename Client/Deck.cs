using System;
using static Nana.UiText;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Networking;

namespace Nana
{
    internal sealed class Deck : IDisposable
    {
        readonly Plugin app;
        GameObject speaker;
        AudioClip clip;
        float lastHeardAt, lastRecovery;
        int recoveries;
        AudioSource source;
        readonly GameMusic music;
        readonly ConfigEntry<string> last;
        readonly ConfigEntry<bool> shuffle, repeat;
        readonly PlaybackOrder order = new PlaybackOrder();
        readonly LibraryIndex index;
        Task<LibraryUpdate> scan;
        Task<Track> tags;
        UnityWebRequest pending;
        float nextScan, started;
        bool heard, firstScan = true;
        bool playbackError;
        string folderError, presetError;
        public readonly Equalizer Eq;
        public List<Track> List { get; private set; } = new List<Track>();
        public Track Current => Index < 0 || Index >= List.Count ? null : List[Index];
        public int Index { get; private set; } = -1;
        public string Notice => Loading ? T("Загрузка…", "Loading…") : playbackError ? T("Ошибка воспроизведения", "Playback failed") :
            folderError != null ? T("Music недоступна", "Music unavailable") : List.Count == 0 ? (firstScan ? T("Поиск музыки…", "Scanning music…") : T("Папка Music пуста", "Music folder is empty")) : "";
        public bool PresetError => presetError != null;
        public bool Loading => pending != null;
        public bool Playing
        {
            get; private set;
        }
        public bool Paused
        {
            get; private set;
        }
        public bool Active => Playing || Loading || Paused;
        public bool SuppressMusic => Playing || (Loading && heard);
        // The panel and settings must also work before the first track and between scenes.
        public float Elapsed { get; private set; }
        public float Length { get; private set; }
        public bool Shuffle
        {
            get => shuffle.Value;
            set
            {
                shuffle.Value = value;
                order.Reset(List, Current?.File);
            }
        }
        public bool Repeat
        {
            get => repeat.Value; set => repeat.Value = value;
        }
        public bool VolumeAvailable => music.Level.Available;
        public float Volume
        {
            get => music.Level.Value;
            set
            {
                music.Level.Set(value);
                if (Playing) music.Sync(true, source, Eq.OutputFilter);
            }
        }
        public void SyncMusic(EFT.UI.GUISounds hint = null) => music.Sync(SuppressMusic, source, Eq.OutputFilter, hint);
        public Deck(Plugin p)
        {
            app = p;
            index = new LibraryIndex(p.Root);
            Eq = new Equalizer(p);
            music = new GameMusic(p);
            last = p.Config.Bind("Player", "LastFile", "");
            shuffle = p.Config.Bind("Player", "Shuffle", false);
            repeat = p.Config.Bind("Player", "RepeatTrack", false);
            Poll();
        }

        // A separate child keeps the mixer filter local to gPod and follows the plugin lifetime.
        // Unity may remove the whole child, just its AudioSource, or just its filter.
        void EnsureOutput()
        {
            if (!speaker)
            {
                var host = new GameObject("gPod nana 7 / local audio");
                try { host.transform.SetParent(app.transform, false); }
                catch { UnityEngine.Object.Destroy(host); throw; }
                speaker = host;
                source = null;
            }
            if (!source)
            {
                source = speaker.AddComponent<AudioSource>();
                if (!source)
                    throw new InvalidOperationException("Could not create gPod AudioSource");
                source.playOnAwake = false;
                source.spatialBlend = 0;
                source.loop = false;
                source.priority = 150;
                source.dopplerLevel = 0;
            }
            source.volume = 0f;
            Eq.Attach(speaker);
        }

        void PlayClip(float offset, bool paused)
        {
            if (!clip)
                throw new InvalidOperationException("The selected audio clip is unavailable");
            EnsureOutput();
            source.clip = clip;
            Elapsed = Mathf.Clamp(offset, 0, Math.Max(0, Length - .05f));
            if (Elapsed > 0)
                source.time = Elapsed;
            if (!paused) music.Sync(true, source, Eq.OutputFilter, restart: true);
            source.Play();
            if (paused)
                source.Pause();
            Playing = !paused;
            Paused = paused;
            started = lastHeardAt = Time.unscaledTime;
            heard = source.isPlaying;
        }

        bool RestoreOutput()
        {
            if (speaker && source && clip && source.clip == clip)
            {
                if (!Eq.Attached)
                {
                    source.volume = 0f;
                    Eq.Attach(speaker);
                    if (Playing) music.Sync(true, source, Eq.OutputFilter, restart: true);
                }
                return false;
            }
            if (!clip || clip.loadState == AudioDataLoadState.Failed)
                throw new IOException("Active audio clip lost");
            if (Time.unscaledTime - lastRecovery > 3)
                recoveries = 0;
            if (++recoveries > 3)
                throw new IOException("Repeated loss of audio output");
            lastRecovery = Time.unscaledTime;
            PlayClip(Elapsed, Paused);
            return true;
        }

        public void Spectrum(float[] values)
        {
            if (Playing && source)
                source.GetSpectrumData(values, 0, FFTWindow.BlackmanHarris);
            else
                Array.Clear(values, 0, values.Length);
        }
        public void Save()
        {
            try
            {
                music.Level.Save();
                Eq.Save();
            }
            catch (Exception e) { app.Warn("Cannot save settings: " + e); }
        }
        public void Scan() => nextScan = 0;
        public void Poll()
        {
            music.Level.Refresh();
            if (scan != null && scan.IsCompleted)
            {
                var job = scan;
                scan = null;
                if (job.IsFaulted)
                    app.Warn(job.Exception.GetBaseException().Message);
                else
                {
                    var r = job.Result;
                    if (r.MusicError != null && r.MusicError != folderError)
                        app.Warn("Music: " + r.MusicError);
                    if (r.PresetError != null && r.PresetError != presetError)
                        app.Warn("Presets: " + r.PresetError);
                    folderError = r.MusicError;
                    presetError = r.PresetError;
                    foreach (var warning in r.Warnings)
                        app.Warn(warning);
                    if (r.Presets != null)
                        Eq.ReplaceChoices(r.Presets);
                    if (r.Music != null)
                        Merge(r.Music);
                    if (Time.realtimeSinceStartup >= 1)
                        firstScan = false;
                }
            }
            float now = Time.realtimeSinceStartup;
            if (scan != null || now < nextScan)
                return;
            nextScan = now + 1f;
            Eq.RefreshRate();
            scan = Task.Run(() => index.Scan(now));
        }
        void Merge(List<Track> files)
        {
            var current = Current;
            int match = files.FindIndex(f => f.Name == (current?.Name ?? last.Value));
            if (match >= 0 && current != null)
            {
                files[match] = current;
                List = files;
                Index = match;
                order.Sync(List, Current.File);
                if (!Active)
                    playbackError = false;
                return;
            }
            int position = Index;
            Stop();
            List = files;
            Index = files.Count == 0 ? -1 : match >= 0 ? match : position >= 0 && position < files.Count ? position : 0;
            order.Reset(List, Current?.File);
        }
        public void Toggle()
        {
            if (Loading)
            {
                Stop();
                return;
            }
            if (!Playing && !Paused)
            {
                if (Current != null)
                    Start(Index);
                else
                    Scan();
                return;
            }
            try
            {
                RestoreOutput();
                if (Playing)
                {
                    Elapsed = source.time;
                    source.Pause();
                    music.Restore();
                    Paused = true;
                    Playing = false;
                }
                else
                {
                    music.Sync(true, source, Eq.OutputFilter, restart: true);
                    source.UnPause();
                    Paused = false;
                    Playing = true;
                    started = lastHeardAt = Time.unscaledTime;
                    heard = source.isPlaying;
                }
            }
            catch (Exception e) { Fail(e.ToString()); }
        }
        public void Seek(float f)
        {
            if ((!Playing && !Paused) || Length <= 0)
                return;
            try
            {
                RestoreOutput();
                Elapsed = Mathf.Clamp(f * Length, 0, Math.Max(0, Length - .05f));
                source.time = Elapsed;
                lastHeardAt = Time.unscaledTime;
            }
            catch (Exception e) { Fail(e.ToString()); }
        }
        int Adjacent(int direction) => Shuffle ? order.Next(List, Index, direction) : (Index + direction + List.Count) % List.Count;
        public void Step(int direction)
        {
            if (List.Count == 0)
                return;
            Start(Adjacent(direction));
        }
        void Release()
        {
            tags = null;
            var request = pending;
            pending = null;
            if (request != null)
            {
                if (!request.isDone)
                    request.Abort();
                request.Dispose();
            }
            Paused = Playing = false;
            Length = Elapsed = 0;
            recoveries = 0;
            if (source)
            {
                source.Stop();
                source.clip = null;
            }
            if (clip)
                UnityEngine.Object.Destroy(clip);
            clip = null;
        }
        public void Stop()
        {
            Release();
            music.Restore();
            heard = false;
            playbackError = false;
        }
        public void ResetSession()
        {
            Stop();
            order.Reset(List, Current?.File);
        }
        public void Play(int i)
        {
            if (i < 0 || i >= List.Count)
                return;
            order.Reset(List, List[i].File);
            Start(i);
        }
        void Start(int i)
        {
            if (i < 0 || i >= List.Count || !app.OwnsDevice())
            {
                Stop();
                return;
            }
            Release();
            if (i != Index)
                Current?.ClearCover();
            Index = i;
            playbackError = false;
            string file = Current.File;
            try
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                var codec = ext == ".ogg" ? AudioType.OGGVORBIS : ext == ".wav" ? AudioType.WAV : AudioType.MPEG;
                if (!File.Exists(file))
                    throw new FileNotFoundException(Current.Name);
                pending = UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.GetFullPath(file)).AbsoluteUri, codec);
                // Do not stream from a request that is disposed on completion.
                ((DownloadHandlerAudioClip)pending.downloadHandler).streamAudio = false;
                pending.timeout = 25;
                pending.SendWebRequest();
                tags = Task.Run(() => { var track = new Track(file); track.Tags(); return track; });
                started = Time.unscaledTime;
            }
            catch (Exception e) { Fail(e.ToString()); }
        }
        void Complete()
        {
            if (Time.unscaledTime - started > 30)
            {
                Fail("Audio load timed out");
                return;
            }
            if (!app.OwnsDevice())
            {
                Stop();
                return;
            }
            if (!pending.isDone)
                return;
            if (pending.result != UnityWebRequest.Result.Success)
                throw new IOException($"UnityWebRequest {pending.result}, HTTP {pending.responseCode}, {pending.error}");
            if (!clip)
                clip = DownloadHandlerAudioClip.GetContent(pending);
            if (!clip || clip.loadState == AudioDataLoadState.Failed)
                throw new IOException("Audio decoder failed");
            if (clip.loadState == AudioDataLoadState.Loading)
                return;
            if (!(clip.length > 0) || float.IsInfinity(clip.length))
                throw new IOException("Invalid audio duration");
            Length = clip.length;
            PlayClip(0, false);
            pending.Dispose();
            pending = null;
            PublishTags();
            try { last.Value = Current.Name; }
            catch (Exception e) { app.Warn("Cannot save track: " + e); }
        }

        void PublishTags()
        {
            if (tags == null || !tags.IsCompleted)
                return;
            var task = tags;
            tags = null;
            if (task.IsFaulted)
                app.Warn("Metadata: " + task.Exception.GetBaseException());
            else if (!task.IsCanceled && Current?.File == task.Result.File)
                List[Index] = task.Result;
        }

        void Fail(string message)
        {
            app.Warn($"Playback failed [{Current?.Name}] host={(speaker ? "alive" : "missing")} source={(source ? "alive" : "missing")} clip={(clip ? "alive" : "missing")} | {message}");
            Release();
            heard = false;
            music.Restore();
            playbackError = true;
        }
        public void Update()
        {
            try
            {
                if (pending != null)
                {
                    Complete();
                    return;
                }
                if (!Playing && !Paused)
                    return;
                PublishTags();
                if (AudioListener.pause)
                {
                    started = lastHeardAt = Time.unscaledTime;
                    return;
                }
                if (RestoreOutput() || Paused)
                    return;
                if (clip.loadState == AudioDataLoadState.Failed)
                    throw new IOException("Audio decoder stopped");
                float now = Time.unscaledTime;
                if (source.isPlaying)
                {
                    heard = true;
                    lastHeardAt = now;
                    Elapsed = Mathf.Clamp(source.time, 0, Length);
                    return;
                }
                if (!heard)
                {
                    if (now - started > 3)
                        Fail("AudioSource did not start");
                    return;
                }
                // Unity resets time to zero at EOF. Never skip a file just because isPlaying fell.
                if (Elapsed + (now - lastHeardAt) + .12f < Length)
                {
                    Fail("Playback interrupted before the end of the track");
                    return;
                }
                if (Repeat)
                {
                    source.time = 0;
                    PlayClip(0, false);
                }
                else
                    Step(1);
            }
            catch (Exception e) { Fail(e.ToString()); }
        }
        public void Dispose()
        {
            Save();
            Stop();
            if (speaker) UnityEngine.Object.Destroy(speaker);
        }
    }
}
