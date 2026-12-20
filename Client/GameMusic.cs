using EFT.UI;
using UnityEngine;

namespace Nana
{
    // Track EFT's latest request while gPod owns the background music channel.
    // The global mixer, listener, ambience, UI sounds and profile settings stay untouched.
    internal sealed class GameMusic
    {
        GUISounds target;
        bool active, restore, writing;
        float retry;
        public void Set(bool playing)
        {
            if (!playing)
            {
                if (active && target && target.BackgroundMusicActive != restore)
                    Write(restore);
                target = null;
                active = false;
                retry = 0;
                return;
            }
            if (!target)
            {
                if (Time.unscaledTime < retry)
                    return;
                retry = Time.unscaledTime + .5f;
                target = UnityEngine.Object.FindObjectOfType<GUISounds>();
                if (!target)
                    return;
                restore = target.BackgroundMusicActive;
                active = true;
            }
            if (target.BackgroundMusicActive)
            {
                restore = true;
                Write(false);
            }
        }
        void Write(bool state)
        {
            writing = true;
            try
            {
                target.BackgroundMusicActive = state;
            }
            finally { writing = false; }
        }
        public void Requested(GUISounds source, ref bool value)
        {
            if (!active || writing || source != target)
                return;
            restore = value;
            value = false;
        }
    }
}
