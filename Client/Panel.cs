using BepInEx.Configuration;
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Nana
{
    internal sealed class Panel : IDisposable
    {
        readonly Plugin app;
        readonly Deck deck;
        readonly Texture2D face;
        Texture2D cover;
        Track coverTrack;
        readonly ConfigEntry<int> xShift, yShift;
        readonly Vector3[] corners = new Vector3[4];
        readonly float[] spectrum = new float[128];
        bool spectrumFailed;
        string drawError;
        GameObject veil;
        public bool Visible
        {
            get; private set;
        }
        int page, first, dx, dy, bandPage, presetFirst;
        readonly Dictionary<(int, Color, TextAnchor, bool), GUIStyle> styles = new Dictionary<(int, Color, TextAnchor, bool), GUIStyle>();
        readonly GUIContent measurement = new GUIContent();
        Track shown;
        float slideStart;
        int previousTime = -1, previousLength = -1;
        string timeLabel, lengthLabel;
        static readonly Color Ink = RGB(13, 32, 44), Pale = RGB(183, 208, 211), White = RGB(237, 249, 245),
            Aqua = RGB(101, 226, 205), Amber = RGB(255, 176, 102), Button = RGB(33, 62, 75);
        static Color RGB(byte r, byte g, byte b, byte a = 255) => new Color32(r, g, b, a);
        public Panel(Plugin p)
        {
            app = p;
            deck = p.deck;
            face = DeviceModel.Image(Path.Combine(p.Root, "face.png"));
            xShift = p.Config.Bind("Display", "OffsetX", 0);
            yShift = p.Config.Bind("Display", "OffsetY", 0);
            dx = xShift.Value;
            dy = yShift.Value;
        }
        // Block UGUI pointer events underneath IMGUI while the inventory player is open.
        void EnsureVeil()
        {
            if (veil)
                return;
            var img = Type.GetType("UnityEngine.UI.Image, UnityEngine.UI", true);
            var ray = Type.GetType("UnityEngine.UI.GraphicRaycaster, UnityEngine.UI", true);
            veil = new GameObject("gPod inventory shield", typeof(RectTransform), typeof(Canvas), ray);
            Object.DontDestroyOnLoad(veil);
            var canvas = veil.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;
            var overlay = new GameObject("Input shield", typeof(RectTransform), img);
            var tr = (RectTransform)overlay.transform;
            tr.SetParent(veil.transform, false);
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            img.GetProperty("color").SetValue(overlay.GetComponent(img), new Color(0, 0, 0, .002f));
        }
        public void Open()
        {
            try
            {
                EnsureVeil();
                veil.SetActive(true);
            }
            catch (Exception e) { app.Warn("Cannot block inventory clicks: " + e); if (veil) Object.Destroy(veil); veil = null; return; }
            deck.Scan();
            Visible = true;
            first = Math.Max(0, deck.Index - 3);
            page = 0;
        }
        public void Close()
        {
            if (!Visible)
                return;
            Visible = false;
            if (veil)
                veil.SetActive(false);
            deck.Save();
            try
            {
                xShift.Value = dx;
                yShift.Value = dy;
            }
            catch (Exception e) { app.Warn("Cannot save HUD position: " + e.Message); }
        }
        public void Dispose()
        {
            Close();
            if (veil)
                Object.Destroy(veil);
            if (face)
                Object.Destroy(face);
            if (cover) Object.Destroy(cover);
        }
        static void Box(Rect r, Color color)
        {
            var c = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = c;
        }
        GUIStyle Text(int size, Color c, TextAnchor align = TextAnchor.MiddleCenter, bool bold = false)
        {
            var key = (size, c, align, bold);
            if (styles.TryGetValue(key, out var cached))
                return cached;
            var s = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                alignment = align,
                richText = false,
                wordWrap = false,
                clipping = TextClipping.Clip,
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                padding = new RectOffset()
            };
            s.normal.textColor = c;
            styles[key] = s;
            return s;
        }
        void Label(Rect r, string value, int size, Color c, TextAnchor align = TextAnchor.MiddleCenter, bool bold = false, bool slide = false)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(value))
                return;
            var style = Text(size, c, align, bold);
            if (slide)
            {
                measurement.text = value;
                float extent = style.CalcSize(measurement).x + 2;
                if (extent > r.width)
                {
                    float t = (Time.unscaledTime - slideStart) * 28f;
                    float left = Mathf.Clamp(Mathf.Repeat(t, extent - r.width + 132) - 58, 0, extent - r.width);
                    GUI.BeginGroup(r);
                    GUI.Label(new Rect(-left, 0, extent, r.height), value, style);
                    GUI.EndGroup();
                    return;
                }
            }
            GUI.Label(r, value, style);
        }
        bool Key(float x, float y, float w, float h, string label, bool active = false, int size = 14)
        {
            var rect = new Rect(x, y, w, h);
            var hover = rect.Contains(Event.current.mousePosition);
            Box(rect, hover ? White : active ? Aqua : Button);
            Label(rect, label, size, hover || active ? Ink : White, TextAnchor.MiddleCenter, true);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }
        static float Bar(Rect r, float value, Color color, bool control)
        {
            value = Mathf.Clamp01(value);
            Box(new Rect(r.x, r.center.y - 1.5f, r.width, 3), RGB(94, 117, 123));
            if (value > 0)
                Box(new Rect(r.x, r.center.y - 1.5f, r.width * value, 3), color);
            if (!control)
                return value;
            Box(new Rect(r.x + value * r.width - 3, r.center.y - 6, 6, 12), color);
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive, r);
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
            }
            if (GUIUtility.hotControl == id && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag || e.type == EventType.MouseUp))
            {
                value = Mathf.Clamp01((e.mousePosition.x - r.x) / r.width);
                if (e.type == EventType.MouseUp)
                    GUIUtility.hotControl = 0;
                e.Use();
            }
            return value;
        }
        void Progress(float x, float y, float width, bool control)
        {
            float total = deck.Length, elapsed = deck.Elapsed;
            if (previousTime != (int)elapsed)
                timeLabel = Track.Time(previousTime = (int)elapsed);
            if (previousLength != (int)total)
                lengthLabel = Track.Time(previousLength = (int)total);
            float ratio = total > 0 ? elapsed / total : 0;
            float labelWidth = total >= 3600 ? 64 : 43;
            Label(new Rect(x, y, labelWidth, 22), timeLabel, 13, White, TextAnchor.MiddleLeft);
            float want = Bar(new Rect(x + labelWidth, y, width - labelWidth * 2, 22), ratio, control ? Aqua : Amber, control);
            if (control && Mathf.Abs(want - ratio) > .0001f)
                deck.Seek(want);
            Label(new Rect(x + width - labelWidth, y, labelWidth, 22), lengthLabel, 13, White, TextAnchor.MiddleRight);
        }
        void DrawHud(float scale)
        {
            float w = Screen.width / scale, h = Screen.height / scale;
            float x = 26, bottom = h - 168;
            if (app.anchor)
            {
                app.anchor.GetWorldCorners(corners);
                var canvas = app.anchor.GetComponentInParent<Canvas>();
                var camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                var top = RectTransformUtility.WorldToScreenPoint(camera, corners[1]) / scale;
                if (top.y > 45 && top.y < h * .55f && top.x < w * .45f)
                {
                    x = Mathf.Max(top.x, 12);
                    bottom = h - top.y - 9;
                }
            }
            x = Mathf.Clamp(x + dx, 4, w - 336);
            float y = Mathf.Clamp(bottom - 51 - dy, 4, h - 55);
            // Informational HUD only: no controls, no full-screen overlay.
            Box(new Rect(x, y, 332, 51), RGB(8, 13, 16, 182));
            Label(new Rect(x + 10, y + 3, 312, 21), deck.Current?.Caption ?? "gPod nana 7", 15, White, TextAnchor.MiddleLeft, false, true);
            Progress(x + 10, y + 23, 312, false);
        }
        void UpdateCover(Track track)
        {
            if (coverTrack == track) return;
            coverTrack = track;
            if (cover) { Object.Destroy(cover); cover = null; }
            if (track?.Cover == null) return;
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(t, track.Cover, true) || t.width > 2048 || t.height > 2048)
                {
                    Object.Destroy(t);
                    return;
                }
                t.wrapMode = TextureWrapMode.Clamp;
                t.filterMode = FilterMode.Bilinear;
                cover = t;
            }
            catch (Exception e) { app.Warn("Album cover: " + e.Message); }
        }
        public void Draw(bool inGame)
        {
            if (!Visible && (!inGame || !deck.Active || Event.current.type != EventType.Repaint))
                return;
            if (shown != deck.Current)
            {
                shown = deck.Current;
                UpdateCover(shown);
                slideStart = Time.unscaledTime;
            }
            var prev = GUI.matrix;
            var depth = GUI.depth;
            var old = GUI.color;
            GUI.color = Color.white;
            GUI.depth = -1100;
            try
            {
                float scale = Mathf.Max(.60f, Math.Min(Screen.width / 1250f, Screen.height / 960f));
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
                if (!Visible)
                {
                    DrawHud(scale);
                    return;
                }
                float width = Screen.width / scale, height = Screen.height / scale;
                // Keep the game inventory visible behind the player.
                // HUD is an in-raid informational overlay only; do not draw it over the player window.
                var bounds = new Rect((width - 336) / 2, (height - 640) / 2, 336, 640);
                if (Event.current.type == EventType.MouseDown && !bounds.Contains(Event.current.mousePosition))
                {
                    Close();
                    Event.current.Use();
                    return;
                }
                GUI.BeginGroup(bounds);
                try
                {
                    GUI.DrawTexture(new Rect(0, 0, 336, 640), face);
                    Box(new Rect(46, 66, 244, 436), Ink);
                    Label(new Rect(57, 73, 119, 26), "gPod nana 7", 15, White, TextAnchor.MiddleLeft, true);
                    if (Key(177, 74, 44, 25, "EQ", page >= 3 || deck.Eq.Enabled, 12))
                        page = page >= 3 ? 0 : 3;
                    if (Key(227, 74, 51, 25, "HUD", page == 2, 12))
                        page = page == 2 ? 0 : 2;
                    try
                    {
                        if (page == 0)
                            Main();
                        else if (page == 1)
                            Library();
                        else if (page == 2)
                            Settings();
                        else if (page == 3)
                            EqualizerPage();
                        else
                            Presets();
                        drawError = null;
                    }
                    catch (Exception ex)
                    {
                        // Never leave a blank screen without an actionable log entry.
                        if (drawError != ex.ToString())
                        {
                            drawError = ex.ToString();
                            app.Warn("Nana.Panel: " + drawError);
                        }
                        Label(new Rect(57, 282, 220, 80), "Ошибка интерфейса. См. BepInEx/LogOutput.log", 12, Amber);
                    }
                    if (GUI.Button(new Rect(124, 515, 88, 89), GUIContent.none, GUIStyle.none))
                    {
                        if (page == 0)
                            Close();
                        else
                            page = page == 4 ? 3 : 0;
                    }
                    Label(new Rect(61, 607, 214, 21), page == 0 ? "ЗАКРЫТЬ" : "НАЗАД", 12, Ink, TextAnchor.MiddleCenter, true);
                }
                finally { GUI.EndGroup(); }
            }
            catch (Exception ex)
            {
                if (drawError != ex.ToString())
                {
                    drawError = ex.ToString();
                    app.Warn("Nana.Panel.Draw: " + drawError);
                }
            }
            finally { GUI.matrix = prev; GUI.depth = depth; GUI.color = old; }
        }
        void Main()
        {
            var track = deck.Current;
            var status = deck.Notice != "" ? deck.Notice : deck.Playing ? "ВОСПРОИЗВЕДЕНИЕ" : deck.Paused ? "ПАУЗА" : "ОСТАНОВЛЕНО";
            Label(new Rect(57, 109, 222, 22), status, 12, Amber, TextAnchor.MiddleLeft, true);
            if (Event.current.type == EventType.Repaint)
            {
                if (deck.Playing && !spectrumFailed)
                {
                    try { deck.Spectrum(spectrum); }
                    catch (Exception ex)
                    {
                        spectrumFailed = true;
                        app.Warn("Nana.Panel spectrum: " + ex);
                    }
                }
                for (int i = 0; i < 37; i++)
                {
                    int k = 1 + (i * i) / 12;
                    float h = deck.Playing ? Mathf.Clamp(4 + Mathf.Sqrt(spectrum[k]) * 196, 4, 50) : 3;
                    Box(new Rect(59 + i * 6, 163 - h * .5f, 3.8f, h), i < 26 ? Aqua : Amber);
                }
            }
            if (cover && Event.current.type == EventType.Repaint)
            {
                var area = new Rect(145, 111, 84, 76);
                float ratio = (float)cover.width / cover.height;
                var image = ratio >= area.width / area.height
                    ? new Rect(area.x, area.y + (area.height - area.width / ratio) / 2, area.width, area.width / ratio)
                    : new Rect(area.x + (area.width - area.height * ratio) / 2, area.y, area.height * ratio, area.height);
                GUI.DrawTexture(image, cover, ScaleMode.ScaleToFit);
            }
            Label(new Rect(58, 193, 220, 26), track?.Title ?? "Music/", 18, White, TextAnchor.MiddleLeft, true, true);
            Label(new Rect(58, 220, 220, 21), track?.Artist, 15, Aqua, TextAnchor.MiddleLeft, false, true);
            Label(new Rect(58, 241, 220, 19), track?.Album, 13, Pale, TextAnchor.MiddleLeft, false, true);
            Progress(58, 265, 220, true);
            if (Key(58, 296, 49, 42, "|<", false, 17))
                deck.Step(-1);
            if (Key(112, 296, 112, 42, deck.Loading ? "Отмена" : deck.Playing ? "Пауза" : "Играть", true, 16))
                deck.Toggle();
            if (Key(229, 296, 49, 42, ">|", false, 17))
                deck.Step(1);
            Label(new Rect(58, 349, 112, 20), "Громкость", 14, Pale, TextAnchor.MiddleLeft);
            Label(new Rect(182, 349, 96, 20), Mathf.RoundToInt(deck.Volume * 100) + " %", 14, White, TextAnchor.MiddleRight);
            var volume = Bar(new Rect(60, 370, 216, 22), deck.Volume, Aqua, true);
            if (!Mathf.Approximately(volume, deck.Volume))
                deck.Volume = volume;
            if (Key(58, 402, 107, 30, "Случайно", deck.Shuffle, 13))
                deck.Shuffle = !deck.Shuffle;
            if (Key(171, 402, 107, 30, "Повтор", deck.Repeat, 13))
                deck.Repeat = !deck.Repeat;
            if (Key(58, 441, 134, 40, "Треки  ·  " + deck.List.Count))
                page = 1;
            if (Key(198, 441, 80, 40, "Выкл."))
                deck.Stop();
        }
        void Library()
        {
            int n = deck.List.Count;
            if (Key(58, 111, 113, 31, "Обновить"))
            {
                deck.Scan();
                n = deck.List.Count;
                first = 0;
            }
            if (Key(176, 111, 48, 31, "−"))
                first -= 8;
            if (Key(230, 111, 48, 31, "+"))
                first += 8;
            var e = Event.current;
            if (e.type == EventType.ScrollWheel)
            {
                first += Math.Sign(e.delta.y) * 2;
                e.Use();
            }
            first = Mathf.Clamp(first, 0, Math.Max(0, n - 8));
            for (int j = 0; j < 8 && j + first < n; j++)
            {
                int i = j + first;
                var row = new Rect(56, 153 + 37 * j, 224, 35);
                bool hit = row.Contains(e.mousePosition);
                Box(row, i == deck.Index ? Aqua : hit ? Pale : Button);
                Label(new Rect(row.x + 6, row.y, 212, 35), deck.List[i].Name, 14, i == deck.Index || hit ? Ink : White, TextAnchor.MiddleLeft, false, hit);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                {
                    deck.Play(i);
                    page = 0;
                    break;
                }
            }
            Label(new Rect(58, 452, 220, 30), n == 0 ? deck.Notice : $"{first + 1} – {Math.Min(n, first + 8)}   /   {n}", 14, Pale);
        }
        void Gain(int slot, int y)
        {
            var eq = deck.Eq;
            var p = eq.Current;
            float value = slot < 0 ? p.Preamp : p.Db[slot];
            int hz = slot < 0 ? 0 : p.Hz[slot];
            string label = slot < 0 ? "PRE" : hz < 1000 ? hz.ToString() : (hz / 1000f).ToString("0.#") + "k";
            Label(new Rect(58, y, 44, 32), label, 13, slot < 0 ? Amber : White, TextAnchor.MiddleLeft, true);
            Box(new Rect(159, y + 8, 1, 16), Pale);
            var position = Bar(new Rect(106, y, 106, 32), (value + 15) / 30f, slot < 0 ? Amber : Aqua, true);
            if (Mathf.Abs(position - (value + 15) / 30f) > .0001f)
                eq.Change(slot, Mathf.RoundToInt((position * 30 - 15) * 2) * .5f);
            Label(new Rect(216, y, 62, 32), value.ToString("+0.#;-0.#;0"), 13, Pale, TextAnchor.MiddleRight);
        }
        void EqualizerPage()
        {
            var eq = deck.Eq;
            var p = eq.Current;
            int pages = (p.Hz.Length + 4) / 5;
            bandPage = Mathf.Clamp(bandPage, 0, pages - 1);
            Label(new Rect(58, 104, 220, 25), p.Name, 15, Aqua, TextAnchor.MiddleLeft, true, true);
            if (Key(58, 135, 61, 29, eq.Enabled ? "ВКЛ" : "ВЫКЛ", eq.Enabled, 12))
                eq.Toggle();
            if (Key(124, 135, 91, 29, "Пресеты", false, 13))
                page = 4;
            if (Key(220, 135, 58, 29, "Сброс", false, 12))
            {
                eq.Select(new EqPreset("Ровно", p.Hz, new float[p.Hz.Length]));
                return;
            }
            Gain(-1, 173);
            Label(new Rect(58, 209, 220, 20), "Гц            −15        0        +15        дБ", 12, Pale);
            for (int j = 0; j < 5; j++)
            {
                int i = bandPage * 5 + j;
                if (i < p.Hz.Length)
                    Gain(i, 230 + j * 36);
            }
            if (Key(58, 418, 48, 30, "<"))
                bandPage = (bandPage + pages - 1) % pages;
            if (Key(230, 418, 48, 30, ">"))
                bandPage = (bandPage + 1) % pages;
            Label(new Rect(107, 418, 122, 30), (bandPage + 1) + " / " + pages, 14, White);
            Label(new Rect(58, 455, 220, 27), "Только звук gPod", 13, Pale);
        }
        void Presets()
        {
            var eq = deck.Eq;
            int n = eq.Choices.Count;
            if (Key(58, 111, 113, 31, "Обновить"))
                deck.Scan();
            if (Key(176, 111, 48, 31, "−"))
                presetFirst -= 8;
            if (Key(230, 111, 48, 31, "+"))
                presetFirst += 8;
            var e = Event.current;
            if (e.type == EventType.ScrollWheel)
            {
                presetFirst += Math.Sign(e.delta.y) * 2;
                e.Use();
            }
            presetFirst = Mathf.Clamp(presetFirst, 0, Math.Max(0, n - 8));
            for (int j = 0; j < 8 && j + presetFirst < n; j++)
            {
                var preset = eq.Choices[j + presetFirst];
                var row = new Rect(56, 153 + 37 * j, 224, 35);
                bool hit = row.Contains(e.mousePosition);
                bool selected = preset.SameCurve(eq.Current);
                Box(row, selected ? Aqua : hit ? White : Button);
                var ink = selected || hit ? Ink : White;
                Label(new Rect(62, row.y, 177, 35), preset.Name, 14, ink, TextAnchor.MiddleLeft, false, hit);
                Label(new Rect(241, row.y, 33, 35), preset.Hz.Length.ToString(), 12, ink);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                {
                    eq.Select(preset);
                    bandPage = 0;
                    page = 3;
                    break;
                }
            }
            Label(new Rect(58, 452, 220, 30), deck.PresetError ? "Presets недоступна" : $"Presets/   ·   {presetFirst + 1} – {Math.Min(n, presetFirst + 8)}   /   {n}", 13, Pale);
        }
        void Settings()
        {
            Label(new Rect(56, 145, 224, 32), "Строка над выносливостью", 14, Aqua, TextAnchor.MiddleCenter, true);
            Label(new Rect(56, 188, 224, 27), "По горизонтали    " + dx, 14, White);
            dx = Mathf.RoundToInt(Bar(new Rect(60, 219, 216, 26), (dx + 120) / 720f, Aqua, true) * 720 - 120);
            Label(new Rect(56, 265, 224, 27), "По вертикали    " + dy, 14, White);
            dy = Mathf.RoundToInt(Bar(new Rect(60, 294, 216, 26), (dy + 150) / 560f, Aqua, true) * 560 - 150);
            if (Key(58, 354, 220, 39, "Сбросить положение"))
                dx = dy = 0;
            if (Key(58, 407, 220, 39, "Готово", true))
                page = 0;
        }
    }
}
