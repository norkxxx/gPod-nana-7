using BepInEx.Configuration;
using UnityEngine;
using System.Collections.Generic;
using System.Threading;

namespace Nana
{
    public sealed class PodFilter : MonoBehaviour
    {
        internal readonly EqDsp Dsp = new EqDsp();
        readonly OutputFader fader = new OutputFader();
        AudioSource source;

        internal void Route(AudioSource output, float level, bool restart)
        {
            source = output;
            // Keep the source-local EQ and fader active, outside EFT's mixer and listener FX.
            if (output.outputAudioMixerGroup) output.outputAudioMixerGroup = null;
            if (!output.bypassListenerEffects) output.bypassListenerEffects = true;
            if (!output.bypassReverbZones) output.bypassReverbZones = true;
            if (output.bypassEffects) output.bypassEffects = false;
            fader.Set(level, AudioSettings.outputSampleRate, restart);
            if (output.volume != 1f) output.volume = 1f;
        }

        // If Unity removes the DSP, don't leave a full-scale source running.
        void OnDisable()
        {
            if (source) source.volume = 0f;
        }

        void OnAudioFilterRead(float[] data, int channels) => Process(data, channels);
        internal void Process(float[] data, int channels)
        {
            Dsp.Process(data, channels);
            fader.Process(data, channels);
        }
    }

    // Only the audio thread touches the ramp. No Unity calls or allocations in Process.
    internal sealed class OutputFader
    {
        float target;
        int rate = 48000, reset, seen;
        double current, end, increment;
        int remaining;

        public void Set(float fraction, int sampleRate, bool restart)
        {
            float value = fraction > 0f ? System.Math.Min(fraction, 1f) : 0f;
            Volatile.Write(ref rate, sampleRate > 0 ? sampleRate : 48000);
            Volatile.Write(ref target, value);
            if (restart) Interlocked.Increment(ref reset);
        }

        public void Process(float[] data, int channels)
        {
            if (channels < 1 || data.Length % channels != 0)
            {
                System.Array.Clear(data, 0, data.Length);
                return;
            }
            int serial = Volatile.Read(ref reset);
            if (serial != seen)
            {
                current = end = 0;
                remaining = 0;
                seen = serial;
            }
            double desired = Volatile.Read(ref target);
            if (desired != end)
            {
                end = desired;
                // Take more time to turn up than to turn down. Zero gets a short de-click.
                double seconds = end == 0 ? .012 : end > current ? .120 : .060;
                remaining = System.Math.Max(1, (int)System.Math.Round(seconds * Volatile.Read(ref rate)));
                increment = (end - current) / remaining;
            }
            if (remaining == 0 && current == 1) return;
            if (remaining == 0 && current == 0)
            {
                System.Array.Clear(data, 0, data.Length);
                return;
            }
            for (int i = 0; i < data.Length; )
            {
                if (remaining > 0)
                    current = --remaining == 0 ? end : current + increment;
                // Quadratic taper gives finer amplitude control near silence.
                float gain = (float)(current * current);
                for (int c = 0; c < channels; ++c, ++i)
                    data[i] = gain == 0 ? 0f : data[i] * gain;
            }
        }
    }

    internal sealed class Equalizer
    {
        readonly ConfigEntry<string> stored, name;
        readonly ConfigEntry<bool> on, customFile;
        bool importedName;
        public string DisplayName => UiText.PresetName(Current.Name, !importedName);
        PodFilter filter;
        public bool Attached => filter;
        public PodFilter OutputFilter => filter;
        public EqPreset Current
        {
            get; private set;
        }
        public List<EqPreset> Choices
        {
            get; private set;
        }
        public bool Enabled
        {
            get; private set;
        }
        int sampleRate;
        public Equalizer(Plugin app, GameObject speaker = null)
        {
            on = app.Config.Bind("Equalizer", "Enabled", false);
            stored = app.Config.Bind("Equalizer", "Curve", "");
            name = app.Config.Bind("Equalizer", "Name", "Ровно");
            customFile = app.Config.Bind("Equalizer", "ExternalName", false);
            importedName = customFile.Value;
            Current = EqPreset.Decode(stored.Value, name.Value);
            Enabled = on.Value;
            ReplaceChoices(new List<EqPreset>());
            if (speaker)
                Attach(speaker);
        }
        public void Attach(GameObject speaker)
        {
            if (!filter || filter.gameObject != speaker)
                filter = speaker.AddComponent<PodFilter>();
            if (!filter)
                throw new System.InvalidOperationException("Cannot attach gPod equalizer");
            Apply();
        }
        public void ReplaceChoices(List<EqPreset> imported)
        {
            Choices = new List<EqPreset> {
                EqPreset.Flat(),
                new EqPreset("Бас", EqPreset.Octave, new float[] { 4, 5, 3, 1, 0, 0, 0, 0, 0, 0 }, -6),
                new EqPreset("Вокал", EqPreset.Octave, new float[] { -3, -2, -1, 0, 1, 2, 3, 1, 0, -1 }, -4),
                new EqPreset("Рок", EqPreset.Octave, new float[] { 3, 4, 2, 0, -2, -1, 1, 3, 3, 2 }, -5)
            };
            Choices.AddRange(imported);
        }
        public void Select(EqPreset preset)
        {
            importedName = Choices.IndexOf(preset) >= 4;
            Current = preset.Copy();
            Enabled = true;
            Apply();
        }
        public void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }
        public void Change(int band, float value)
        {
            if (band < 0)
                Current.Preamp = value;
            else
                Current.Db[band] = value;
            importedName = false;
            Current.Name = "Свой";
            Enabled = true;
            Apply();
        }
        public void RefreshRate()
        {
            if (sampleRate != AudioSettings.outputSampleRate)
                Apply();
        }
        public void Apply()
        {
            sampleRate = AudioSettings.outputSampleRate;
            if (filter)
                filter.Dsp.Set(Current, Enabled, sampleRate);
        }
        public void Save()
        {
            stored.Value = Current.Encode();
            name.Value = Current.Name;
            customFile.Value = importedName;
            on.Value = Enabled;
        }
    }
}
