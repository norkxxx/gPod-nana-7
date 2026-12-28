using BepInEx.Configuration;
using System;
using static Nana.UiText;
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
        readonly Texture2D face, closeRu, closeEn;
        Texture2D cover;
        Track coverTrack;
        sealed class HudPosition
        {
            readonly ConfigEntry<int> horizontal, vertical;
            public int X, Y;
            public HudPosition(Plugin app, string prefix)
            {
                horizontal = app.Config.Bind("Display", prefix + "OffsetX", 0);
                vertical = app.Config.Bind("Display", prefix + "OffsetY", 0);
                X = Mathf.Clamp(horizontal.Value, -120, 600);
                Y = Mathf.Clamp(vertical.Value, -150, 410);
            }
            public void Save()
            {
                horizontal.Value = X;
                vertical.Value = Y;
            }
        }
        readonly HudPosition raidPosition, menuPosition;
        bool editRaid;
        readonly Vector3[] corners = new Vector3[4];
        readonly float[] spectrum = new float[128];
        bool spectrumFailed;
        string drawError, hudError;
        GameObject veil;
        public bool Visible
        {
            get; private set;
        }
        int page, first, bandPage, presetFirst;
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
            closeRu = LoadMark("home-ru.png");
            closeEn = LoadMark("home-en.png");
            // The original display offsets belong to the raid HUD.
            raidPosition = new HudPosition(p, "");
            menuPosition = new HudPosition(p, "Menu");
        }
        Texture2D LoadMark(string filename)
        {
            try { return DeviceModel.Image(Path.Combine(app.Root, filename)); }
            catch (Exception ex) { app.Warn("Home label: " + ex.Message); return null; }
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
        public void Open(bool inRaid)
        {
            try
            {
                EnsureVeil();
                veil.SetActive(true);
            }
            catch (Exception e) { app.Warn("Cannot block inventory clicks: " + e); if (veil) Object.Destroy(veil); veil = null; return; }
            deck.Scan();
            editRaid = inRaid;
            Visible = true;
            first = Math.Max(0, deck.Index - 3);
            page = 0;
        }
        public void Close()
        {
            if (!Visible)
                return;
            Visible = false;
            UpdateCover(null);
            if (veil)
                veil.SetActive(false);
            deck.Save();
            try
            {
                raidPosition.Save();
                menuPosition.Save();
            }
            catch (Exception e) { app.Warn("Cannot save HUD position: " + e.Message); }
        }
        public void Dispose()
        {
            Close();
            if (veil)
                Object.Destroy(veil);
            if (closeRu) Object.Destroy(closeRu);
            if (closeEn) Object.Destroy(closeEn);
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
                    try { GUI.Label(new Rect(-left, 0, extent, r.height), value, style); }
                    finally { GUI.EndGroup(); }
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
        void DrawHud(float scale, bool inRaid)
        {
            float w = Screen.width / scale, h = Screen.height / scale;
            var position = inRaid ? raidPosition : menuPosition;
            // Menu version is just above the bottom navigation. Keep both lines above it.
            float x = inRaid ? 26 : 10;
            float bottom = h - (inRaid ? 168 : Mathf.Max(57, 44 / scale));
            if (inRaid && app.anchor)
            {
                try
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
                catch (Exception e) when (!(e is ExitGUIException))
                {
                    // Render in the default position until the next BattleStancePanel.Show.
                    app.anchor = null;
                    app.Warn("HUD anchor unavailable: " + e.Message);
                }
            }
            x = Mathf.Clamp(x + position.X, 4, w - 336);
            float y = Mathf.Clamp(bottom - 51 - position.Y, 4, h - 55);
            // Informational HUD only: no controls, no full-screen overlay.
            Box(new Rect(x, y, 332, 51), RGB(8, 13, 16, 182));
            Label(new Rect(x + 10, y + 3, 312, 21), deck.Current?.Caption ?? "gPod nana 7", 15, White, TextAnchor.MiddleLeft, false, true);
            Progress(x + 10, y + 23, 312, false);
        }
        void SafeHud(float scale, bool inRaid)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            try
            {
                DrawHud(scale, inRaid);
                hudError = null;
            }
            catch (Exception ex) when (!(ex is ExitGUIException))
            {
                if (hudError != ex.ToString())
                {
                    hudError = ex.ToString();
                    app.Warn("Nana.Panel HUD: " + hudError);
                }
            }
        }
        void UpdateCover(Track track)
        {
            if (coverTrack == track)
                return;
            coverTrack = track;
            if (cover)
                Object.Destroy(cover);
            cover = null;
            if (track?.Cover == null)
                return;
            Texture2D t = null;
            try
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(t, track.Cover, true) || t.width > 2048 || t.height > 2048)
                    return;
                t.wrapMode = TextureWrapMode.Clamp;
                t.filterMode = FilterMode.Bilinear;
                cover = t;
                t = null;
            }
            catch (Exception e) { app.Warn("Album cover: " + e); }
            finally { if (t) Object.Destroy(t); }
        }
        public void Draw(bool inRaid, bool inventoryOpen)
        {
            if (!Visible && (!deck.Playing || (inRaid && inventoryOpen) || Event.current.type != EventType.Repaint))
                return;
            if (shown != deck.Current)
            {
                shown = deck.Current;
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
                    SafeHud(scale, inRaid);
                    return;
                }
                float width = Screen.width / scale, height = Screen.height / scale;
                // Keep the inventory visible. A failed preview cannot hide the settings or close controls.
                if (page == 2)
                    SafeHud(scale, editRaid);
                else if (!inRaid && deck.Playing)
                    SafeHud(scale, false);
                if (Event.current.type == EventType.Repaint)
                    UpdateCover(page == 0 ? shown : null);
                if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
                {
                    Close();
                    Event.current.Use();
                    return;
                }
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
                    GUI.DrawTexture(new Rect(8, 0, 320, 640), face);
                    var mark = Russian ? closeRu : closeEn;
                    if (mark)
                        GUI.DrawTexture(new Rect(123, 502, 90, 90), mark);
                    else
                        Label(new Rect(104, 512, 128, 16), T("ЗАКРЫТЬ", "CLOSE"), 11, Ink, TextAnchor.MiddleCenter, true);
                    if (page == 0)
                        Label(new Rect(57, 73, 119, 26), "gPod nana 7", 15, White, TextAnchor.MiddleLeft, true);
                    else if (Key(58, 74, 112, 25, T("‹  НАЗАД", "‹  BACK"), false, 12))
                        page = page == 4 ? 3 : 0;
                    if (Key(177, 74, 44, 25, "EQ", page >= 3 || deck.Eq.Enabled, 12))
                        page = page >= 3 ? 0 : 3;
                    if (Key(227, 74, 51, 25, "HUD", page == 2, 12))
                    {
                        editRaid = inRaid;
                        page = page == 2 ? 0 : 2;
                    }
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
                    catch (Exception ex) when (!(ex is ExitGUIException))
                    {
                        // Never leave a blank screen without an actionable log entry.
                        if (drawError != ex.ToString())
                        {
                            drawError = ex.ToString();
                            app.Warn("Nana.Panel: " + drawError);
                        }
                        Label(new Rect(57, 282, 220, 80), T("Ошибка меню. См. LogOutput.log", "Menu error. See LogOutput.log"), 12, Amber);
                    }
                    // Home always closes. On subpages the screen has a separate Back control.
                    if (GUI.Button(new Rect(126, 505, 84, 84), GUIContent.none, GUIStyle.none))
                        Close();
                }
                finally { GUI.EndGroup(); }
            }
            catch (Exception ex) when (!(ex is ExitGUIException))
            {
                if (drawError != ex.ToString())
                {
                    drawError = ex.ToString();
                    app.Warn("Nana.Panel.Draw: " + drawError);
                }
                if (Visible)
                    Close();
            }
            finally { GUI.matrix = prev; GUI.depth = depth; GUI.color = old; }
        }
        void Main()
        {
            var track = deck.Current;
            var status = deck.Notice != "" ? deck.Notice : deck.Playing ? T("ВОСПРОИЗВЕДЕНИЕ", "PLAYING") : deck.Paused ? T("ПАУЗА", "PAUSED") : T("ОСТАНОВЛЕНО", "STOPPED");
            Label(new Rect(57, 104, 222, 22), status, 12, Amber, TextAnchor.MiddleLeft, true, true);
            if (Event.current.type == EventType.Repaint)
            {
                if (deck.Playing && !spectrumFailed)
                {
                    try { deck.Spectrum(spectrum); }
                    catch (Exception ex) when (!(ex is ExitGUIException))
                    {
                        spectrumFailed = true;
                        app.Warn("Nana.Panel spectrum: " + ex);
                    }
                }
                int bars = cover ? 22 : 37;
                for (int i = 0; i < bars; i++)
                {
                    int k = 1 + (i * i) / 12;
                    float h = deck.Playing ? Mathf.Clamp(4 + Mathf.Sqrt(spectrum[k]) * 196, 4, 50) : 3;
                    Box(new Rect(59 + i * 6, 163 - h * .5f, 3.8f, h), i < bars * .7f ? Aqua : Amber);
                }
            }
            if (cover && Event.current.type == EventType.Repaint)
            {
                var area = new Rect(205, 127, 72, 64);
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
            if (Key(112, 296, 112, 42, deck.Loading ? T("Отмена", "Cancel") : deck.Playing ? T("Пауза", "Pause") : T("Играть", "Play"), true, 16))
                deck.Toggle();
            if (Key(229, 296, 49, 42, ">|", false, 17))
                deck.Step(1);
            Label(new Rect(58, 349, 152, 20), T("Громкость музыки EFT", "EFT Music Volume"), 13, Pale, TextAnchor.MiddleLeft);
            float current = deck.Volume;
            int tenths = Mathf.RoundToInt(current * 1000f);
            string label = tenths % 10 == 0 ? (tenths / 10) + " %" :
                (tenths / 10) + (Russian ? "," : ".") + (tenths % 10) + " %";
            Label(new Rect(212, 349, 66, 20), deck.VolumeAvailable ? label : "…",
                14, White, TextAnchor.MiddleRight);
            var slider = new Rect(60, 370, 216, 22);
            var volume = Bar(slider, current, Aqua, deck.VolumeAvailable);
            // Handle only this control on the visible player page. No global input polling.
            var wheel = Event.current;
            if (Visible && page == 0 && deck.VolumeAvailable && wheel.type == EventType.ScrollWheel &&
                slider.Contains(wheel.mousePosition) && wheel.delta.y != 0 && GUIUtility.hotControl == 0)
            {
                volume = Mathf.Clamp01((tenths - Math.Sign(wheel.delta.y)) / 1000f);
                wheel.Use();
            }
            if (deck.VolumeAvailable && !Mathf.Approximately(volume, current))
                deck.Volume = volume;
            if (Key(58, 402, 107, 30, T("Случайно", "Shuffle"), deck.Shuffle, 13))
                deck.Shuffle = !deck.Shuffle;
            if (Key(171, 402, 107, 30, T("Повтор", "Repeat"), deck.Repeat, 13))
                deck.Repeat = !deck.Repeat;
            if (Key(58, 441, 134, 40, T("Треки  ·  ", "Tracks  ·  ") + deck.List.Count))
                page = 1;
            if (Key(198, 441, 80, 40, T("Выкл.", "Stop")))
                deck.Stop();
        }
        void Library()
        {
            int n = deck.List.Count;
            if (Key(58, 111, 113, 31, T("Обновить", "Refresh")))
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
            Label(new Rect(58, 104, 220, 25), eq.DisplayName, 15, Aqua, TextAnchor.MiddleLeft, true, true);
            if (Key(58, 135, 61, 29, eq.Enabled ? T("ВКЛ", "ON") : T("ВЫКЛ", "OFF"), eq.Enabled, 12))
                eq.Toggle();
            if (Key(124, 135, 91, 29, T("Пресеты", "Presets"), false, 13))
                page = 4;
            if (Key(220, 135, 58, 29, T("Сброс", "Reset"), false, 12))
            {
                eq.Select(new EqPreset("Ровно", p.Hz, new float[p.Hz.Length]));
                return;
            }
            Gain(-1, 173);
            Label(new Rect(58, 209, 220, 20), T("Гц            −15        0        +15        дБ", "Hz            −15        0        +15        dB"), 12, Pale);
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
            Label(new Rect(58, 455, 220, 27), T("Только звук gPod", "gPod audio only"), 13, Pale);
        }
        void Presets()
        {
            var eq = deck.Eq;
            int n = eq.Choices.Count;
            if (Key(58, 111, 113, 31, T("Обновить", "Refresh")))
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
                Label(new Rect(62, row.y, 177, 35), UiText.PresetName(preset.Name, j + presetFirst < 4), 14, ink, TextAnchor.MiddleLeft, false, hit);
                Label(new Rect(241, row.y, 33, 35), preset.Hz.Length.ToString(), 12, ink);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                {
                    eq.Select(preset);
                    bandPage = 0;
                    page = 3;
                    break;
                }
            }
            Label(new Rect(58, 452, 220, 30), deck.PresetError ? T("Presets недоступна", "Presets unavailable") : $"Presets/   ·   {presetFirst + 1} – {Math.Min(n, presetFirst + 8)}   /   {n}", 13, Pale);
        }
        void Settings()
        {
            if (Key(58, 121, 106, 31, T("В рейде", "In raid"), editRaid, 13))
                editRaid = true;
            if (Key(170, 121, 108, 31, T("Вне рейда", "Out of raid"), !editRaid, 13))
                editRaid = false;
            var position = editRaid ? raidPosition : menuPosition;
            Label(new Rect(56, 154, 224, 26),
                editRaid ? T("Над выносливостью", "Above stamina") : T("Над версией SPT", "Above SPT version"),
                13, Aqua, TextAnchor.MiddleCenter, true);
            Label(new Rect(56, 188, 224, 27), T("По горизонтали    ", "Horizontal    ") + position.X, 14, White);
            position.X = Mathf.RoundToInt(Bar(new Rect(60, 219, 216, 26), (position.X + 120) / 720f, Aqua, true) * 720 - 120);
            Label(new Rect(56, 265, 224, 27), T("По вертикали    ", "Vertical    ") + position.Y, 14, White);
            position.Y = Mathf.RoundToInt(Bar(new Rect(60, 294, 216, 26), (position.Y + 150) / 560f, Aqua, true) * 560 - 150);
            if (Key(58, 354, 220, 39, T("Сбросить положение", "Reset position")))
                position.X = position.Y = 0;
            if (Key(58, 407, 220, 39, T("Готово", "Done"), true))
                page = 0;
        }
    }
}
