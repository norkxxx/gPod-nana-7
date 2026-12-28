// Test doubles only. The production plugin compiles against the actual API assemblies.
namespace BepInEx.Configuration
{
    internal sealed class ConfigEntry<T>
    {
        public T Value;
    }
    internal sealed class ConfigFile
    {
        readonly Dictionary<string, object> values = new();
        public ConfigEntry<T> Bind<T>(string section, string field, T value)
        {
            values.TryAdd(section + field, new ConfigEntry<T> { Value = value });
            return (ConfigEntry<T>)values[section + field];
        }
    }
}
namespace Nana
{
    internal sealed class Plugin(string root) : UnityEngine.MonoBehaviour
    {
        public readonly string Root = root;
        public readonly BepInEx.Configuration.ConfigFile Config = new();
        public bool Owned = true;
        public bool OwnsDevice() => Owned;
        public List<string> Warnings = new();
        internal void LogMusic(string message) { }
        internal void Warn(string message) => Warnings.Add(message);
    }
}
namespace Comfort.Common
{
    static class Singleton<T> where T : class, new()
    {
        public static T Instance = new();
        public static bool Instantiated => Instance != null;
    }
}
namespace EFT.Settings
{
    public sealed class SettingsManager
    {
        public readonly AudioProvider Sound = new();
        public sealed class AudioProvider
        {
            public Sound.SoundSettingsGroup Settings = new();
            public int Saves;
            public Task Save() { Saves++; return Task.CompletedTask; }
        }
    }
}
namespace EFT.Settings.Sound
{
    public class SoundSettingsController
    {
        public static UnityEngine.Audio.AudioMixer MasterMixer { get; set; }
    }
    public sealed class SoundSettingsGroup
    {
        public static int Max = 100;
        public static int ClampIndex(int i) => Math.Clamp(i, 0, Max);
        public int GetRealSoundValue(int i) => i == 0 ? -80 : (i - Max) * 2;
        public sealed class Level
        {
            public int Value = 23;
            public int Writes;
            public Task Gate;
            public async Task SetValue(int value)
            {
                Writes++;
                if (Gate != null) await Gate;
                Value = ClampIndex(value);
            }
        }
        public readonly Level MusicVolume = new();
    }
}
namespace UnityEngine.Audio
{
    public sealed class AudioMixerGroup : UnityEngine.Object
    {
        public string name;
    }
    public sealed class AudioMixer : UnityEngine.Object
    {
        public AudioMixerGroup[] Groups = { new AudioMixerGroup { name = "Music" } };
        public AudioMixerGroup[] FindMatchingGroups(string query) => Groups.Where(g => g.name.Contains(query)).ToArray();
    }
}
namespace EFT.UI
{
    public sealed class GUISounds : UnityEngine.Object
    {
        public UnityEngine.Audio.AudioMixer MasterMixer = new();
        public bool isActiveAndEnabled = true;
        public UnityEngine.AudioClip[] _mainMenuMusic;
        public UnityEngine.AudioSource audioSource_2;
        public readonly List<UnityEngine.AudioSource> Children = new();
        public void GetComponentsInChildren<T>(bool inactive, List<T> buffer) => buffer.AddRange(Children.OfType<T>());
        public bool BackgroundMusicActive
        {
            get; set;
        }
    }
}
namespace UnityEngine
{
    public class Object
    {
        public static Object Found;
        public static T FindObjectOfType<T>() where T : Object => Found as T;
        public bool Destroyed;
        public static implicit operator bool(Object o) => o != null && !o.Destroyed;
        public static void Destroy(Object o)
        {
            if (o == null) return;
            o.Destroyed = true;
            if (o is GameObject host)
                foreach (var component in host.Components)
                    component.Destroyed = true;
        }
        public static void DontDestroyOnLoad(Object o)
        {
        }
    }
    public class Transform
    {
        public Transform Parent;
        public void SetParent(Transform owner, bool worldPositionStays) => Parent = owner;
    }
    public class MonoBehaviour : Object
    {
        public readonly Transform transform = new();
        public bool isActiveAndEnabled = true;
        public GameObject gameObject;
    }
    public class GameObject : Object
    {
        public GameObject(string name)
        {
        }
        public readonly Transform transform = new();
        public bool isActiveAndEnabled = true;
        public readonly List<Object> Components = new();
        public T AddComponent<T>() where T : MonoBehaviour, new()
        {
            if (Destroyed) throw new InvalidOperationException("Dead audio host");
            var component = new T { gameObject = this };
            Components.Add(component);
            return component;
        }
    }
    public enum FFTWindow
    {
        BlackmanHarris
    }
    public enum AudioType
    {
        WAV, MPEG, OGGVORBIS
    }
    public enum AudioDataLoadState
    {
        Loaded, Loading, Failed
    }
    public class AudioClip : Object
    {
        public float length = 120;
        public AudioDataLoadState loadState;
    }
    public static class AudioListener
    {
        public static bool pause;
    }
    public static class AudioSettings
    {
        public static int outputSampleRate = 48000;
    }
    public class AudioSource : MonoBehaviour
    {
        public static AudioSource Last;
        public AudioSource()
        {
            Last = this;
        }
        AudioClip assigned;
        float gain;
        public AudioClip clip
        {
            get => Destroyed ? throw new NullReferenceException("Dead AudioSource.clip") : assigned;
            set { if (Destroyed) throw new NullReferenceException(); assigned = value; time = 0; }
        }
        public float volume
        {
            get => Destroyed ? throw new NullReferenceException("Dead AudioSource.volume") : gain;
            set { if (Destroyed) throw new NullReferenceException(); gain = value; }
        }
        public bool isPlaying, playOnAwake, loop, mute, bypassEffects, bypassListenerEffects, bypassReverbZones;
        public UnityEngine.Audio.AudioMixerGroup outputAudioMixerGroup;
        public float time, spatialBlend, priority, dopplerLevel;
        public void GetSpectrumData(float[] f, int n, FFTWindow w)
        {
        }
        public void Play()
        {
            isPlaying = true;
        }
        public void Pause()
        {
            isPlaying = false;
        }
        public void UnPause()
        {
            isPlaying = true;
        }
        public void Stop()
        {
            time = 0;
            isPlaying = false;
        }
    }
    public static class Mathf
    {
        public static int RoundToInt(float x) => (int)Math.Round(x);
        public static float Clamp01(float x) => Math.Clamp(x, 0, 1);
        public static float Clamp(float x, float a, float b) => Math.Clamp(x, a, b);
    }
    public static class Time
    {
        public static float unscaledTime;
        public static float realtimeSinceStartup => unscaledTime;
    }
}
namespace UnityEngine.Networking
{
    public class DownloadHandlerAudioClip
    {
        public bool streamAudio;
        public static AudioClip GetContent(UnityWebRequest request)
        {
            if (request.disposed)
                throw new ObjectDisposedException("Late request");
            return request.Clip;
        }
    }
    public sealed class UnityWebRequest : IDisposable
    {
        public static int Issued, Released;
        public static UnityWebRequest Latest;
        public enum Result
        {
            Success, DataProcessingError
        }
        public readonly DownloadHandlerAudioClip downloadHandler = new();
        public readonly AudioClip Clip = new();
        public bool isDone, disposed, aborted;
        public int timeout;
        public long responseCode => result == Result.Success ? 200 : 0;
        public Result result;
        public string error = "Simulated decode error";
        public void SendWebRequest()
        {
            Issued++;
            Latest = this;
        }
        public void Abort()
        {
            aborted = true;
        }
        public void Dispose()
        {
            if (disposed)
                throw new Exception("Double dispose");
            disposed = true;
            Released++;
        }
    }
    public static class UnityWebRequestMultimedia
    {
        public static UnityWebRequest GetAudioClip(string uri, AudioType codec)
        {
            if (!File.Exists(new Uri(uri).LocalPath))
                throw new Exception("Escaped file path mismatch");
            return new UnityWebRequest
            {
                isDone = true,
                result = uri.Contains("broken") ?
                UnityWebRequest.Result.DataProcessingError : UnityWebRequest.Result.Success
            };
        }
    }
}
