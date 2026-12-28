using BepInEx.Configuration;
using Comfort.Common;
using EFT.Settings;
using EFT.Settings.Sound;
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Nana
{
    // EFT owns the only volume setting. Never seed it from the old gPod config.
    internal sealed class MusicLevel
    {
        readonly Plugin app;
        SettingsManager owner;
        SoundSettingsGroup group;
        int? queued, requested;
        bool updating, saving, dirty, flush, reported;
        float saveAt;
        int maximum;
        readonly ConfigEntry<int> precision;
        int tenths = -1;
        bool fineDirty;

        public MusicLevel(Plugin app)
        {
            this.app = app;
            precision = app.Config.Bind("Player", "MusicFineTenths", -1);
        }
        public bool Available => group != null && maximum > 0;

        // A nonzero gPod position always maps to a nonzero game step. Zero is unambiguous.
        int NativeStep(int value) => value == 0 ? 0 : Math.Max(1, (value * maximum + 500) / 1000);
        bool Matches(int index) => tenths >= 0 && tenths <= 1000 && NativeStep(tenths) == index;
        public float Value
        {
            get
            {
                if (!Available) return 0f;
                int index = requested ?? Index;
                return Matches(index) ? tenths / 1000f : (float)index / maximum;
            }
        }
        int Index => Math.Max(0, Math.Min(maximum, group.MusicVolume.Value));

        public void Refresh()
        {
            try
            {
                var current = Singleton<SettingsManager>.Instantiated ? Singleton<SettingsManager>.Instance : null;
                var settings = current?.Sound?.Settings;
                if (settings?.MusicVolume == null)
                    settings = null;
                if (settings != group || current != owner)
                {
                    owner = current;
                    group = settings;
                    queued = requested = null;
                    dirty = flush = false;
                    maximum = group == null ? 0 : SoundSettingsGroup.ClampIndex(int.MaxValue);
                    if (maximum < 1 || maximum > 1000)
                        maximum = 0;
                    tenths = precision.Value;
                    fineDirty = false;
                }
                // A change from EFT supersedes the last fractional position. It never writes back.
                if (Available && !updating && tenths != -1 && !Matches(Index))
                {
                    tenths = -1;
                    fineDirty = true;
                }
                if ((dirty || fineDirty) && Time.unscaledTime >= saveAt)
                    Save();
            }
            catch (Exception e)
            {
                group = null;
                if (!reported) app.Warn("Cannot read EFT music setting: " + e);
                reported = true;
            }
        }

        public void Set(float fraction)
        {
            Refresh();
            if (!Available || float.IsNaN(fraction)) return;
            int fine = Mathf.RoundToInt(Mathf.Clamp01(fraction) * 1000f);
            if (fine == tenths) return;
            tenths = fine;
            fineDirty = true;
            saveAt = Time.unscaledTime + .45f;
            int next = NativeStep(fine);
            if (next == (requested ?? Index)) return;
            requested = queued = next;
            if (!updating) _ = ApplyPending();
        }

        // Serialize EFT's async setters. A fast drag only queues the most recent step.
        async Task ApplyPending()
        {
            updating = true;
            try
            {
                while (queued.HasValue && Available)
                {
                    var setting = group;
                    int index = queued.Value;
                    queued = null;
                    try
                    {
                        await setting.MusicVolume.SetValue(index);
                        if (setting == group) dirty = true;
                    }
                    catch (Exception e) { app.Warn("Cannot set EFT music volume: " + e.Message); }
                }
            }
            finally
            {
                updating = false;
                requested = null;
                if (flush) Save();
            }
        }

        public void Save()
        {
            if (updating || saving) { flush = true; return; }
            flush = false;
            if (!Available || owner?.Sound?.Settings != group) return;
            if (fineDirty)
            {
                fineDirty = false;
                // Keep sub-step precision only while it belongs to the actual EFT setting.
                try { precision.Value = Matches(Index) ? tenths : -1; }
                catch (Exception e) { app.Warn("Cannot save gPod slider precision: " + e.Message); }
            }
            if (!dirty) return;
            dirty = false;
            _ = Commit(owner);
        }

        async Task Commit(SettingsManager manager)
        {
            saving = true;
            try { await manager.Sound.Save(); }
            catch (Exception e) { app.Warn("Cannot save EFT music volume: " + e.Message); }
            finally
            {
                saving = false;
                if (flush) Save();
            }
        }
    }
}
