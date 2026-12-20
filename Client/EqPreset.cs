using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;

namespace Nana
{
    internal sealed class EqPreset
    {
        public static readonly int[] Winamp = { 60, 170, 310, 600, 1000, 3000, 6000, 12000, 14000, 16000 };
        public static readonly int[] Octave = { 31, 63, 125, 250, 500, 1000, 2000, 4000, 8000, 16000 };
        public static readonly int[] Legacy = { 31, 63, 87, 125, 175, 250, 350, 500, 700, 1000, 1400, 2000, 2800, 4000, 5600, 8000, 11200, 16000 };
        public static readonly int[] Wide = { 31, 43, 63, 87, 125, 175, 250, 350, 500, 700, 1000, 1400, 2000, 2800, 4000, 5600, 8000, 11200, 16000, 22000 };
        static readonly int[][] layouts = { Octave, Winamp, Legacy, Wide };
        public string Name;
        public readonly int[] Hz;
        public readonly float[] Db;
        public float Preamp;
        public EqPreset(string name, int[] hz, float[] db, float preamp = 0)
        {
            Name = name;
            Hz = hz;
            Db = db;
            Preamp = preamp;
        }
        public bool SameCurve(EqPreset other)
        {
            if (other == null || Hz != other.Hz || Preamp != other.Preamp || Name != other.Name)
                return false;
            for (int i = 0; i < Db.Length; ++i)
                if (Db[i] != other.Db[i])
                    return false;
            return true;
        }
        public EqPreset Copy() => new EqPreset(Name, Hz, (float[])Db.Clone(), Preamp);
        public static EqPreset Flat() => new EqPreset("Ровно", Octave, new float[10]);
        public static bool Accepts(string extension) => extension.ToLowerInvariant() is ".eqf" or ".q1" or ".ini" or ".eqp";
        public string Encode() => Array.IndexOf(layouts, Hz) + "|" + string.Join("|", new[] { Preamp }.Concat(Db).Select(x => x.ToString("R", CultureInfo.InvariantCulture)));
        public static EqPreset Decode(string data, string name)
        {
            var fields = data.Split('|');
            if (fields.Length < 3 || !int.TryParse(fields[0], out int id) || id < 0 || id >= layouts.Length || fields.Length != layouts[id].Length + 2)
                return Flat();
            float[] values = new float[fields.Length - 1];
            for (int i = 0; i < values.Length; ++i)
                if (!TryDb(fields[i + 1], out values[i]))
                    return Flat();
            return new EqPreset(name, layouts[id], values.Skip(1).ToArray(), values[0]);
        }
        static bool TryDb(string s, out float value)
        {
            if (!float.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || float.IsNaN(value) || float.IsInfinity(value))
                return false;
            value = Math.Max(-15, Math.Min(15, value));
            return true;
        }
        static string Text(byte[] b, int offset, int length)
        {
            if (length >= 2 && b[offset] == 255 && b[offset + 1] == 254)
                return Encoding.Unicode.GetString(b, offset + 2, length - 2);
            if (length >= 2 && b[offset] == 254 && b[offset + 1] == 255)
                return Encoding.BigEndianUnicode.GetString(b, offset + 2, length - 2);
            try
            {
                return new UTF8Encoding(false, true).GetString(b, offset, length).TrimStart('\ufeff');
            }
            catch (DecoderFallbackException)
            {
                try
                {
                    return Encoding.GetEncoding(1251).GetString(b, offset, length);
                }
                catch (Exception)
                {
                    var chars = new char[length];
                    for (int i = 0; i < length; i++)
                    {
                        byte c = b[offset + i];
                        chars[i] = c == 168 ? 'Ё' : c == 184 ? 'ё' : c >= 192 ? (char)('А' + c - 192) : (char)c;
                    }
                    return new string(chars);
                }
            }
        }
        public static List<EqPreset> Read(FileStream stream)
        {
            if (stream.Length < 4 || stream.Length > 2097152)
                throw new InvalidDataException("Preset file size outside limits");
            using var reader = new BinaryReader(stream, Encoding.UTF8, true);
            var data = reader.ReadBytes((int)stream.Length);
            var list = new List<EqPreset>();
            var stem = Path.GetFileNameWithoutExtension(stream.Name);
            const string magic = "Winamp EQ library file v1.1\u001a!--";
            if (data.Length >= 31 && Encoding.ASCII.GetString(data, 0, 31) == magic)
            {
                if ((data.Length - 31) % 268 != 0)
                    throw new InvalidDataException("Truncated Winamp file");
                for (int i = 31; i + 268 <= data.Length && list.Count < 4096; i += 268)
                {
                    int n = 0;
                    while (n < 257 && data[i + n] != 0)
                        n++;
                    var name = Text(data, i, n).Trim().Replace('\r', ' ').Replace('\n', ' ');
                    if (name == "" || name.Equals("Entry1", StringComparison.OrdinalIgnoreCase))
                        name = stem;
                    var values = new float[11];
                    bool valid = true;
                    for (int j = 0; j < 11; j++)
                    {
                        int raw = data[i + 257 + j];
                        if (raw > 63)
                            valid = false;
                        values[j] = raw <= 31 ? (31 - raw) * (12f / 31f) : (31 - raw) * (12f / 32f);
                    }
                    if (valid)
                        list.Add(new EqPreset(name, Winamp, values.Take(10).ToArray(), values[10]));
                }
            }
            else
            {
                if (Path.GetExtension(stream.Name).Equals(".q1", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unknown Winamp header");
                using var lines = new StringReader(Text(data, 0, data.Length));
                var bands = new Dictionary<int, float>();
                string name = stem;
                float preamp = 0;
                bool invalid = false;
                void Commit()
                {
                    int[] hz = bands.Count switch
                    {
                        10 => Octave,
                        18 => Legacy,
                        20 => Wide,
                        _ => null
                    };
                    if (!invalid && hz != null && Enumerable.Range(0, hz.Length).All(bands.ContainsKey) && list.Count < 4096)
                        list.Add(new EqPreset(name == "" ? stem : name, hz, Enumerable.Range(0, hz.Length).Select(i => bands[i]).ToArray(), preamp));
                    bands.Clear();
                    invalid = false;
                    preamp = 0;
                }
                string line;
                while ((line = lines.ReadLine()) != null && list.Count < 4096)
                {
                    line = line.Trim();
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        Commit();
                        name = line.Substring(1, line.Length - 2).Trim();
                        if (name.Length > 160)
                            name = name.Substring(0, 160);
                        continue;
                    }
                    var split = line.IndexOf('=');
                    if (split <= 0)
                        continue;
                    string key = line.Substring(0, split).Trim().ToLowerInvariant();
                    string value = line.Substring(split + 1);
                    if (key == "preamp" || key == "preamplification")
                    {
                        if (!TryDb(value, out preamp))
                            invalid = true;
                    }
                    if (key.StartsWith("band") && int.TryParse(key.Substring(4), out int band))
                    {
                        if (band < 0 || band >= 20 || !TryDb(value, out float gain))
                            invalid = true;
                        else
                            bands[band] = gain;
                    }
                }
                Commit();
            }
            if (list.Count == 0)
                throw new InvalidDataException("No valid Winamp or AIMP presets");
            return list;
        }
    }
}
