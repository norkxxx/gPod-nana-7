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
    internal sealed class Plugin(string root)
    {
        public readonly string Root = root;
        public readonly BepInEx.Configuration.ConfigFile Config = new();
        public bool Owned = true;
        public bool OwnsDevice() => Owned;
        public List<string> Warnings = new();
        internal void Warn(string message) => Warnings.Add(message);
    }
}
namespace EFT.UI
{
    public sealed class GUISounds : UnityEngine.Object
    {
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
        public static void Destroy(Object o) => o.Destroyed = true;
        public static void DontDestroyOnLoad(Object o)
        {
        }
    }
    public class MonoBehaviour : Object
    {
    }
    public class GameObject : Object
    {
        public GameObject(string name)
        {
        }
        public T AddComponent<T>() where T : new() => new T();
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
    public class AudioSource : Object
    {
        public static AudioSource Last;
        public AudioSource()
        {
            Last = this;
        }
        public AudioClip clip;
        public bool isPlaying, playOnAwake, loop;
        public float time, volume, spatialBlend, priority, dopplerLevel;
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
            return new AudioClip();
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
        public bool isDone, disposed, aborted;
        public int timeout;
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
