using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT.UI;
using UnityEngine;
using UnityEngine.Audio;

namespace Nana
{
    // Keep EFT's playlist and fade state intact. Mute only the actual music voices.
    internal sealed class GameMusic
    {
        const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo[] Voices = typeof(GUISounds).GetFields(Instance)
            .Where(f => f.FieldType == typeof(AudioSource)).ToArray();
        static readonly FieldInfo Tracks = typeof(GUISounds).GetField("_mainMenuMusic", Instance);
        readonly Plugin app;
        readonly List<AudioSource> owned = new List<AudioSource>(4);
        readonly List<AudioSource> voices = new List<AudioSource>(8);
        readonly List<AudioSource> songs = new List<AudioSource>(4);
        readonly HashSet<AudioMixerGroup> musicGroups = new HashSet<AudioMixerGroup>();
        public readonly MusicLevel Level;
        GUISounds gui;
        float refreshAt, retryAt;
        bool reported, active;
        int previousCount = -1;

        public GameMusic(Plugin app)
        {
            this.app = app;
            Level = new MusicLevel(app);
        }

        static bool MusicGroup(AudioMixerGroup group)
        {
            if (!group) return false;
            var name = group.name;
            return !string.IsNullOrEmpty(name) && name.IndexOf("music", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        void Discover(GUISounds hint)
        {
            var now = Time.unscaledTime;
            if (!hint && now < refreshAt) return;
            refreshAt = now + .5f;
            if (hint) gui = hint;
            else if (!gui || !gui.isActiveAndEnabled) gui = UnityEngine.Object.FindObjectOfType<GUISounds>();
            voices.Clear();
            if (gui)
            {
                gui.GetComponentsInChildren<AudioSource>(true, voices);
                foreach (var field in Voices)
                {
                    var voice = field.GetValue(gui) as AudioSource;
                    if (voice && !voices.Contains(voice)) voices.Add(voice);
                }
            }
            // Group names identify menu voices only. Never assign a game group to gPod.
            musicGroups.Clear();
            foreach (var voice in voices)
            {
                if (!voice) continue;
                var group = voice.outputAudioMixerGroup;
                if (MusicGroup(group))
                    musicGroups.Add(group);
            }
        }

        void Identify(AudioSource output)
        {
            var playlist = gui ? Tracks?.GetValue(gui) as AudioClip[] : null;
            songs.Clear();
            foreach (var voice in voices)
            {
                if (!voice || voice == output) continue;
                var group = voice.outputAudioMixerGroup;
                var clip = voice.clip;
                bool known = clip && playlist != null && Array.IndexOf(playlist, clip) >= 0;
                if (!known && (!group || !musicGroups.Contains(group))) continue;
                songs.Add(voice);
            }
            for (int i = owned.Count - 1; i >= 0; --i)
            {
                var voice = owned[i];
                if (voice && songs.Contains(voice)) continue;
                if (voice) voice.mute = false;
                owned.RemoveAt(i);
            }
            foreach (var voice in songs)
            {
                if (voice.mute) continue;
                if (!owned.Contains(voice)) owned.Add(voice);
                voice.mute = true;
            }
        }

        public void Sync(bool playing, AudioSource output, PodFilter filter, GUISounds hint = null, bool restart = false)
        {
            if (!playing)
            {
                if (active) Restore();
                return;
            }
            active = true;
            try
            {
                Level.Refresh();
                Discover(hint);
                Identify(output);
                if (!output) return;
                if (!filter || !filter.isActiveAndEnabled || !Level.Available)
                {
                    output.volume = 0f;
                    if (Time.unscaledTime >= retryAt)
                    {
                        retryAt = Time.unscaledTime + 30f;
                        app.Warn(!Level.Available ? "Waiting for EFT music setting" : "Waiting for gPod audio filter");
                    }
                    return;
                }
                filter.Route(output, Level.Value, restart || output.volume == 0f);
                if (previousCount != songs.Count)
                {
                    app.LogMusic($"EFT MusicVolume sync | bus=direct | menu sources={songs.Count} | muted by gPod={owned.Count}");
                    previousCount = songs.Count;
                }
            }
            catch (Exception ex)
            {
                if (output) output.volume = 0;
                Restore();
                if (!reported) app.Warn("EFT music routing: " + ex);
                reported = true;
            }
        }

        public void Restore()
        {
            foreach (var voice in owned)
                if (voice) voice.mute = false;
            owned.Clear();
            songs.Clear();
            voices.Clear();
            musicGroups.Clear();
            previousCount = -1;
            active = false;
            gui = null;
            refreshAt = 0;
        }
    }
}
