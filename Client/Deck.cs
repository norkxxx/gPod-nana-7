using System;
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
        readonly GameObject speaker;
        AudioSource source;
        readonly ConfigEntry<float> vol;
        readonly ConfigEntry<string> last;
        readonly ConfigEntry<bool> shuffle, repeat;
        readonly PlaybackOrder order = new PlaybackOrder();
        readonly HashSet<string> failures = new HashSet<string>();
        readonly LibraryIndex index;
        Task<LibraryUpdate> scan;
        Task<Track> tags;
        UnityWebRequest pending;
        float nextScan, started;
        bool retry, heard, firstScan = true;
        string notice = "", folderError, presetError;
        public readonly Equalizer Eq;
        public List<Track> List { get; private set; } = new List<Track>();
        public Track Current => Index < 0 || Index >= List.Count ? null : List[Index];
        public int Index { get; private set; } = -1;
        public string Notice => Loading ? "Загрузка…" : notice != "" ? notice :
            folderError != null ? "Music недоступна" : List.Count == 0 ? (firstScan ? "Поиск музыки…" : "Папка Music пуста") : "";
        public bool PresetError => presetError != null;
        public bool Loading => pending != null || retry;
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
        public float Elapsed => source && source.clip ? source.time : 0;
        public float Length => source && source.clip ? source.clip.length : 0;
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
        public float Volume
        {
            get => source ? source.volume : (vol != null ? vol.Value : .23f);
            set { if (source) source.volume = Mathf.Clamp01(value); }
        }
        public Deck(Plugin p)
        {
            app = p;
            index = new LibraryIndex(p.Root);
            // BepInEx plugin host survives scene changes; scene-owned objects may not.
            speaker = new GameObject("gPod nana 7 - persistent audio");
            UnityEngine.Object.DontDestroyOnLoad(speaker);
            source = speaker.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = false;
            source.priority = 150;
            source.dopplerLevel = 0;
            Eq = new Equalizer(p, speaker);
            vol = p.Config.Bind("Player", "Volume", .23f);
            Volume = vol.Value;
            last = p.Config.Bind("Player", "LastFile", "");
            shuffle = p.Config.Bind("Player", "Shuffle", false);
            repeat = p.Config.Bind("Player", "RepeatTrack", false);
            Poll();
        }
        bool EnsureSource()
        {
            if (source) return true;
            if (!speaker)
            {
                app.Warn("Audio host destroyed; cannot recreate AudioSource");
                return false;
            }
            source = speaker.AddComponent<AudioSource>();
            if (!source)
            {
                app.Warn("AudioSource creation failed");
                return false;
            }
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = false;
            source.priority = 150;
            source.dopplerLevel = 0;
            source.volume = vol != null ? vol.Value : .23f;
            app.Warn("AudioSource recreated after Unity destroyed the previous component");
            return true;
        }
        public void Spectrum(float[] values) { if (source) source.GetSpectrumData(values, 0, FFTWindow.BlackmanHarris); }
        public void Save()
        {
            try
            {
                vol.Value = Volume;
                Eq.Save();
            }
            catch (Exception e) { app.Warn("Cannot save settings: " + e); }
        }
        public void Scan() => nextScan = 0;
        public void Poll()
        {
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
                    notice = "";
                return;
            }
            bool playNext = Playing || Loading;
            int position = Index;
            Stop();
            List = files;
            Index = files.Count == 0 ? -1 : match >= 0 ? match : position >= 0 && position < files.Count ? position : 0;
            order.Reset(List, Current?.File);
            if (playNext && Index >= 0)
                Start(Index);
        }
        public void Toggle()
        {
            if (Loading)
                Stop();
            else if (Playing)
            {
                if (!EnsureSource()) { Fail("AudioSource unavailable on pause"); return; }
                source.Pause();
                Paused = true;
                Playing = false;
            }
            else if (Paused)
            {
                if (!EnsureSource()) { Fail("AudioSource unavailable on resume"); return; }
                source.UnPause();
                Paused = false;
                Playing = true;
                started = Time.unscaledTime;
            }
            else if (Current != null)
            {
                failures.Clear();
                Start(Index);
            }
            else
                Scan();
        }
        public void Seek(float f)
        {
            if (source && source.clip)
                source.time = Mathf.Clamp(f * Length, 0, Math.Max(0, Length - .05f));
        }
        int Adjacent(int direction) => Shuffle ? order.Next(List, Index, direction) : (Index + direction + List.Count) % List.Count;
        public void Step(int direction)
        {
            if (List.Count == 0)
                return;
            failures.Clear();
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
            retry = Paused = Playing = false;
            if (!source)
                return;
            source.Stop();
            if (source.clip)
            {
                var clip = source.clip;
                source.clip = null;
                UnityEngine.Object.Destroy(clip);
            }
        }
        public void Stop()
        {
            Release();
            heard = false;
            failures.Clear();
            notice = "";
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
            failures.Clear();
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
            Index = i;
            notice = "";
            string file = Current.File;
            try
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                var codec = ext == ".ogg" ? AudioType.OGGVORBIS : ext == ".wav" ? AudioType.WAV : AudioType.MPEG;
                if (!File.Exists(file))
                    throw new FileNotFoundException(Current.Name);
                pending = UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri, codec);
                // Do not stream from a request that is disposed on completion.
                // Streaming used to invalidate the clip before Unity could play it.
                ((DownloadHandlerAudioClip)pending.downloadHandler).streamAudio = false;
                pending.timeout = 25;
                pending.SendWebRequest();
                tags = Task.Run(() => { var track = new Track(file); track.Tags(); return track; });
                started = Time.unscaledTime;
            }
            catch (Exception e) { Fail(e.Message); }
        }
        void Complete()
        {
            if (Time.unscaledTime - started > 30)
            {
                Fail("Timeout");
                return;
            }
            if (!pending.isDone || (tags != null && !tags.IsCompleted))
                return;
            if (!app.OwnsDevice())
            {
                Stop();
                return;
            }
            try
            {
                if (pending.result != UnityWebRequest.Result.Success)
                    throw new IOException("UnityWebRequest: " + pending.result + "; " + pending.error + "; HTTP " + pending.responseCode + "; " + Current.File);
                var clip = DownloadHandlerAudioClip.GetContent(pending);
                if (!clip || clip.loadState == AudioDataLoadState.Failed)
                {
                    if (clip)
                        UnityEngine.Object.Destroy(clip);
                    throw new IOException("Audio clip unavailable; state=" + (clip ? clip.loadState.ToString() : "null") + "; file=" + Current.File);
                }
                if (tags != null && tags.Status == TaskStatus.RanToCompletion) List[Index] = tags.Result;
                tags = null;
                pending.Dispose();
                pending = null;
                if (!EnsureSource()) throw new IOException("AudioSource unavailable; host=" + (speaker ? "alive" : "destroyed") + "; plugin=" + (app ? "alive" : "destroyed"));
                source.clip = clip;
                Eq.Apply();
                source.Play();
                started = Time.unscaledTime;
                Playing = true;
                heard = source.isPlaying;
            }
            catch (Exception e) { Fail(e.Message); return; }
            try
            {
                last.Value = Current.Name;
            }
            catch (Exception e) { app.Warn("Cannot save track: " + e.Message); }
        }
        void Fail(string message)
        {
            failures.Add(Current.File);
            app.Warn("Playback failed: " + Current.Name + "; " + (string.IsNullOrEmpty(message) ? "unknown error" : message));
            Release();
            heard = false;
            retry = false;
            notice = "Ошибка загрузки трека (см. LogOutput)";
        }
        public void Update()
        {
            if (retry)
            {
                int next = (Index + 1) % List.Count;
                for (int j = 0; j < List.Count && failures.Contains(List[next].File); j++)
                    next = (next + 1) % List.Count;
                order.Reset(List, List[next].File);
                Start(next);
                return;
            }
            if (pending != null)
            {
                Complete();
                return;
            }
            if (!Playing || AudioListener.pause)
                return;
            if (!EnsureSource()) { Fail("AudioSource unavailable during playback"); return; }
            if (source.isPlaying)
            {
                heard = true;
                return;
            }
            float age = Time.unscaledTime - started;
            if (age < .45f)
                return;
            if (!source.clip || source.clip.loadState == AudioDataLoadState.Failed ||
                (!heard && age >= 3) || (source.clip.loadState == AudioDataLoadState.Loading && age > 25))
            {
                Fail("Decoder unavailable");
                return;
            }
            if (!heard || source.clip.loadState == AudioDataLoadState.Loading)
                return;
            if (Repeat)
            {
                source.time = 0;
                source.Play();
                started = Time.unscaledTime;
                heard = source.isPlaying;
            }
            else
                Step(1);
        }
        public void Dispose()
        {
            if (source)
                Save();
            Stop();
            if (speaker) UnityEngine.Object.Destroy(speaker);
        }
    }
}
