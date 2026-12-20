using System;
using System.Collections.Generic;
using System.Linq;

namespace Nana
{
    internal sealed class PlaybackOrder
    {
        readonly Random random;
        readonly List<string> bag = new List<string>(), history = new List<string>();
        HashSet<string> files = new HashSet<string>();
        int cursor;
        public PlaybackOrder(Random rng = null)
        {
            random = rng ?? new Random();
        }
        public void Reset(List<Track> tracks, string current)
        {
            history.Clear();
            if (current != null)
                history.Add(current);
            cursor = history.Count - 1;
            bag.Clear();
            files.Clear();
            Sync(tracks, current);
        }
        public void Sync(List<Track> tracks, string current)
        {
            var live = new HashSet<string>(tracks.Select(t => t.File));
            for (int i = history.Count - 1; i >= 0; --i)
            {
                if (live.Contains(history[i]))
                    continue;
                history.RemoveAt(i);
                if (i <= cursor)
                    --cursor;
            }
            bag.RemoveAll(x => !live.Contains(x));
            foreach (string file in live)
            {
                if (file == current || files.Contains(file))
                    continue;
                bag.Add(file);
                SwapLast(random.Next(bag.Count));
            }
            files = live;
        }
        void SwapLast(int i)
        {
            int last = bag.Count - 1;
            var t = bag[last];
            bag[last] = bag[i];
            bag[i] = t;
        }
        public int Next(List<Track> tracks, int current, int dir)
        {
            if (tracks.Count < 2)
                return current;
            if (dir < 0 && cursor > 0)
            {
                string previous = history[--cursor];
                return tracks.FindIndex(t => t.File == previous);
            }
            if (dir < 0)
                return current;
            if (cursor + 1 < history.Count)
            {
                string forward = history[++cursor];
                return tracks.FindIndex(t => t.File == forward);
            }
            if (bag.Count == 0)
            {
                foreach (var t in tracks)
                {
                    bag.Add(t.File);
                    SwapLast(random.Next(bag.Count));
                }
                if (bag[bag.Count - 1] == tracks[current].File)
                    SwapLast(random.Next(bag.Count - 1));
            }
            string next = bag[bag.Count - 1];
            bag.RemoveAt(bag.Count - 1);
            if (history.Count >= 512)
                history.RemoveAt(0);
            history.Add(next);
            cursor = history.Count - 1;
            return tracks.FindIndex(t => t.File == next);
        }
    }
}
