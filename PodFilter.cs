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
        readonly ConfigEntry<bool> on, customFile;
        bool importedName;
        public string DisplayName => UiText.PresetName(Current.Name, !importedName);
        PodFilter filter;
        public bool Attached => filter;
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
