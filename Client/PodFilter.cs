using BepInEx.Configuration;
using UnityEngine;
using System.Collections.Generic;

namespace Nana
{
    public sealed class PodFilter : MonoBehaviour
    {
        internal readonly EqDsp Dsp = new EqDsp();
        void OnAudioFilterRead(float[] data, int channels) => Dsp.Process(data, channels);
    }

    internal sealed class Equalizer
    {
        readonly ConfigEntry<string> stored, name;
        readonly ConfigEntry<bool> on;
        readonly PodFilter filter;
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
        public Equalizer(Plugin app, GameObject speaker)
        {
            filter = speaker.AddComponent<PodFilter>();
            on = app.Config.Bind("Equalizer", "Enabled", false);
            stored = app.Config.Bind("Equalizer", "Curve", "");
            name = app.Config.Bind("Equalizer", "Name", "Ровно");
            Current = EqPreset.Decode(stored.Value, name.Value);
            Enabled = on.Value;
            ReplaceChoices(new List<EqPreset>());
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
            filter.Dsp.Set(Current, Enabled, sampleRate);
        }
        public void Save()
        {
            stored.Value = Current.Encode();
            name.Value = Current.Name;
            on.Value = Enabled;
        }
    }
}
