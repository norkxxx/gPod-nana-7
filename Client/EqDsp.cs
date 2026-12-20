using System;
using System.Collections.Generic;
using System.Threading;

namespace Nana
{
    // One bank per gPod AudioSource. Only the mixer thread touches filter memory.
    internal sealed class EqDsp
    {
        struct Filter
        {
            public double B0, B1, B2, A1, A2;
        }
        sealed class Bank
        {
            readonly double gain;
            readonly Filter[] filters;
            readonly double[] z1, z2;
            public Bank(EqPreset preset, int rate)
            {
                gain = Math.Pow(10, preset.Preamp / 20d);
                var coefficients = new List<Filter>();
                var hz = preset.Hz;
                for (int i = 0; i < hz.Length; i++)
                {
                    if (Math.Abs(preset.Db[i]) < .001 || hz[i] >= rate * .5)
                        continue;
                    double lower = i == 0 ? (double)hz[1] / hz[0] : (double)hz[i] / hz[i - 1];
                    double upper = i == hz.Length - 1 ? lower : (double)hz[i + 1] / hz[i];
                    double ratio = Math.Sqrt(lower * upper);
                    double q = Math.Sqrt(ratio) / (ratio - 1);
                    double w = 2 * Math.PI * hz[i] / rate;
                    double a = Math.Pow(10, preset.Db[i] / 40d);
                    double alpha = Math.Sin(w) / (2 * q);
                    double norm = 1 / (1 + alpha / a);
                    double common = -2 * Math.Cos(w) * norm;
                    coefficients.Add(new Filter
                    {
                        B0 = (1 + alpha * a) * norm,
                        B1 = common,
                        B2 = (1 - alpha * a) * norm,
                        A1 = common,
                        A2 = (1 - alpha / a) * norm
                    });
                }
                filters = coefficients.ToArray();
                z1 = new double[8 * filters.Length];
                z2 = new double[z1.Length];
            }
            public float Sample(float input, int channel)
            {
                double x = input * gain;
                int state = channel * filters.Length;
                for (int i = 0; i < filters.Length; ++i, ++state)
                {
                    ref var f = ref filters[i];
                    double y = x * f.B0 + z1[state];
                    z1[state] = x * f.B1 - y * f.A1 + z2[state];
                    z2[state] = x * f.B2 - y * f.A2;
                    x = y;
                }
                double peak = Math.Abs(x);
                if (peak > .95)
                    x = Math.Sign(x) * (1 - .0025 / (peak - .9));
                return (float)x;
            }
        }
        Bank requested, running;
        public void Set(EqPreset p, bool enabled, int rate)
        {
            bool active = enabled && (p.Preamp != 0 || Array.Exists(p.Db, v => v != 0));
            Volatile.Write(ref requested, active ? new Bank(p, rate > 0 ? rate : 48000) : null);
        }
        // Crossfade the first buffer after a change. No allocations, locks or Unity API on the audio thread.
        public void Process(float[] data, int channels)
        {
            if (channels < 1 || channels > 8 || data.Length == 0 || data.Length % channels != 0)
                return;
            var target = Volatile.Read(ref requested);
            if (target == null && running == null)
                return;
            int fade = running == target ? 0 : Math.Min(256, data.Length / channels);
            for (int i = 0, frame = 0; i < data.Length; frame++)
            {
                for (int c = 0; c < channels; ++c, ++i)
                {
                    float input = data[i];
                    if (float.IsNaN(input) || float.IsInfinity(input))
                        input = 0;
                    float output = target == null ? input : target.Sample(input, c);
                    if (frame < fade)
                    {
                        float previous = running == null ? input : running.Sample(input, c);
                        output = previous + (output - previous) * ((frame + 1f) / fade);
                    }
                    data[i] = output;
                }
            }
            running = target;
        }
    }
}
