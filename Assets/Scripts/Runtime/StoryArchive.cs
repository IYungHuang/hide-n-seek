using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>One frame of the keys the archive reads.</summary>
    public struct ArchiveInput
    {
        public bool Escape, Up, Down, PlayVideo;
    }

    /// <summary>Where the archive's parts sit on a screen. Pure: tests check it without drawing.</summary>
    public struct ArchiveRects
    {
        public Rect Header, List, Body, BodyLeft, BodyRight;

        /// <summary>Font units of the document text (2 when a whole page fits, else 1).</summary>
        public int Units;
    }

    /// <summary>
    /// The archive (box 1 spec, 4.4): a full-screen read-only overlay, opened from the home page or, between floors, with A.
    /// Opening or switching to an entry counts as reading it (<see cref="StoryBox.Opened"/>). While it is open, and on the frame
    /// it closes, <see cref="BlocksInput"/> keeps every other screen's keys to itself.
    /// </summary>
    public static class StoryArchive
    {
        public static bool IsOpen { get; private set; }

        static int openedFrame = -1;
        static int closedFrame = -1;
        static int selected;
        static float listScrollY;
        static int lastShown = -1;

        /// <summary>The archive has the keys: open, or closed within this very frame (the Esc that closed it must not also quit).</summary>
        public static bool BlocksInput => IsOpen || closedFrame == Time.frameCount;

        public static void ResetForScene()
        {
            IsOpen = false;
            openedFrame = -1;
            closedFrame = -1;
            selected = 0;
            listScrollY = 0f;
            lastShown = -1;
        }

        /// <summary>The entries the player has received, in catalog order.</summary>
        public static List<StoryEntry> ReceivedEntries()
        {
            List<StoryEntry> list = new List<StoryEntry>();
            for (int i = 0; i < StoryCatalog.Entries.Count; i++)
            {
                if (StoryBox.Received(StoryCatalog.Entries[i]))
                {
                    list.Add(StoryCatalog.Entries[i]);
                }
            }

            return list;
        }

        public static StoryEntry Selected
        {
            get
            {
                List<StoryEntry> list = ReceivedEntries();
                return list.Count == 0 ? null : list[Mathf.Clamp(selected, 0, list.Count - 1)];
            }
        }

        public static void Open()
        {
            if (IsOpen)
            {
                return;
            }

            IsOpen = true;
            openedFrame = Time.frameCount;
            listScrollY = 0f;
            lastShown = -1;
            List<StoryEntry> list = ReceivedEntries();
            selected = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (StoryBox.IsUnread(list[i]))
                {
                    selected = i;
                    break;
                }
            }

            if (list.Count > 0)
            {
                StoryBox.Opened(list[selected]);
            }
        }

        public static void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            closedFrame = Time.frameCount;
        }

        public static ArchiveInput ReadInput()
        {
            GamepadMenuInput.MenuNav nav = GamepadMenuInput.Read();
            return new ArchiveInput
            {
                Escape = Input.GetKeyDown(KeyCode.Escape) || nav.Cancel,
                Up = Input.GetKeyDown(KeyCode.UpArrow) || nav.Up,
                Down = Input.GetKeyDown(KeyCode.DownArrow) || nav.Down,
                PlayVideo = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || nav.Confirm,
            };
        }

        public static void Tick(ArchiveInput input)
        {
            if (StoryVideoOverlay.BlocksInput)
            {
                if (StoryVideoOverlay.IsPlaying)
                {
                    StoryVideoOverlay.Tick();
                }

                return;
            }

            if (!IsOpen || Time.frameCount == openedFrame)
            {
                return;
            }

            if (input.Escape)
            {
                Close();
                return;
            }

            if (input.PlayVideo)
            {
                StoryEntry cur = Selected;
                string vf = cur != null ? StoryVideoCatalog.VideoFileForEntry(cur.Id) : null;
                if (vf != null)
                {
                    StoryVideoOverlay.Play(vf, cur.Title);
                    return;
                }
            }

            int step = input.Up ? -1 : input.Down ? 1 : 0;
            if (step != 0)
            {
                List<StoryEntry> list = ReceivedEntries();
                if (list.Count > 0)
                {
                    Select((selected + step + list.Count) % list.Count);
                }
            }
        }

        static void Select(int index)
        {
            List<StoryEntry> list = ReceivedEntries();
            if (index < 0 || index >= list.Count)
            {
                return;
            }

            selected = index;
            StoryBox.Opened(list[index]);
        }

        // ---- layout ----

        const float OuterInset = 24f;

        public static ArchiveRects Layout(Rect screen)
        {
            int s = TacticalUI.ScaleFor(screen.height);
            Rect inner = new Rect(screen.x + OuterInset * s, screen.y + OuterInset * s, screen.width - 2f * OuterInset * s, screen.height - 2f * OuterInset * s);
            float headerH = 36f * s;
            float gap = 12f * s;
            float listW = Mathf.Min(320f * s, inner.width * 0.34f);

            ArchiveRects r = new ArchiveRects();
            r.Header = new Rect(inner.x, inner.y, inner.width, headerH);
            float top = inner.y + headerH + gap;
            r.List = new Rect(inner.x, top, listW, inner.yMax - top);
            r.Body = new Rect(r.List.xMax + gap, top, inner.xMax - r.List.xMax - gap, inner.yMax - top);

            // A page is PageColumns cells of half the font's width and PageLines lines, with its title row and a 15 % margin.
            r.Units = 1;
            for (int u = 2; u >= 1; u--)
            {
                float cell = TacticalUI.UnitSize(u) * s * 0.5f;
                float line = (TacticalUI.UnitSize(u) + 4f) * s;
                float needW = StoryCatalog.PageColumns * cell * 1.15f;
                float needH = (StoryCatalog.PageLines + 2) * line * 1.15f;
                if (needW <= r.Body.width && needH <= r.Body.height)
                {
                    r.Units = u;
                    break;
                }
            }

            float half = (r.Body.width - gap) * 0.5f;
            r.BodyLeft = new Rect(r.Body.x, r.Body.y, half, r.Body.height);
            r.BodyRight = new Rect(r.Body.x + half + gap, r.Body.y, half, r.Body.height);
            return r;
        }

        // ---- drawing ----

        /// <summary>Draws the whole archive over everything and answers clicks on its list.</summary>
        public static void Draw()
        {
            if (StoryVideoOverlay.IsPlaying)
            {
                StoryVideoOverlay.Draw();
                return;
            }

            Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);
            int s = TacticalUI.ScaleFor(screen.height);
            ArchiveRects r = Layout(screen);

            Color old = GUI.color;
            GUI.color = new Color(0.01f, 0.05f, 0.04f, 1f);
            GUI.DrawTexture(screen, TacticalUI.WhiteTexture);
            GUI.color = old;
            TacticalUI.DrawDeviceFrame(new Rect(14f, 14f, screen.width - 28f, screen.height - 28f));

            GUI.Label(r.Header, "檔案庫 · ARCHIVE", TacticalUI.MakeStyle(2, TacticalUI.Phosphor, TextAnchor.MiddleLeft));
            StoryEntry current = Selected;
            string hint = current != null && StoryVideoCatalog.HasVideo(current.Id)
                ? "[↑/↓] 選擇 · [Enter] 播放錄影 · " + InputDeviceTracker.CancelLabel() + " 關閉"
                : "[↑/↓] 選擇 · " + InputDeviceTracker.CancelLabel() + " 關閉";
            GUI.Label(r.Header, hint, TacticalUI.MakeStyle(1, TacticalUI.TextMuted, TextAnchor.MiddleRight));

            List<StoryEntry> list = ReceivedEntries();
            TacticalUI.DrawGlassPanel(r.List, TacticalUI.BgDark, TacticalUI.PhosphorDim);
            if (list.Count == 0)
            {
                GUI.Label(r.List, "尚無紀錄", TacticalUI.MakeStyle(2, TacticalUI.TextMuted, TextAnchor.MiddleCenter));
                return;
            }

            int shown = Mathf.Clamp(selected, 0, list.Count - 1);
            DrawList(r.List, list, shown, s);
            DrawBody(r, list[shown], s);
        }

        static void DrawList(Rect area, List<StoryEntry> list, int shown, int s)
        {
            float rowH = 26f * s;
            float headerStep = 18f * s;
            float contentH = 8f * s;
            float shownTop = 0f;
            float shownBottom = rowH;
            for (int g = 0; g < StoryCatalog.Groups.Length; g++)
            {
                bool any = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Group != StoryCatalog.Groups[g])
                    {
                        continue;
                    }

                    if (!any)
                    {
                        any = true;
                        contentH += headerStep;
                    }

                    if (i == shown)
                    {
                        shownTop = contentH;
                        shownBottom = contentH + rowH;
                    }

                    contentH += rowH + 2f * s;
                }

                if (any)
                {
                    contentH += 6f * s;
                }
            }

            contentH += 8f * s;
            float maxScroll = Mathf.Max(0f, contentH - area.height);
            Event e = Event.current;
            if (e != null && e.type == EventType.ScrollWheel && area.Contains(e.mousePosition))
            {
                listScrollY += e.delta.y * 28f * s;
                e.Use();
            }

            if (shown != lastShown)
            {
                lastShown = shown;
                if (shownTop - headerStep < listScrollY)
                {
                    listScrollY = Mathf.Max(0f, shownTop - headerStep);
                }
                else if (shownBottom + 8f * s > listScrollY + area.height)
                {
                    listScrollY = shownBottom + 8f * s - area.height;
                }
            }

            listScrollY = Mathf.Clamp(listScrollY, 0f, maxScroll);

            GUIStyle group = TacticalUI.MakeStyle(1, TacticalUI.TextMuted, TextAnchor.MiddleLeft);
            GUI.BeginGroup(area);
            float y = 8f * s - listScrollY;
            for (int g = 0; g < StoryCatalog.Groups.Length; g++)
            {
                bool any = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i].Group != StoryCatalog.Groups[g])
                    {
                        continue;
                    }

                    if (!any)
                    {
                        any = true;
                        float labelH = 16f * s;
                        if (y + labelH >= 0f && y <= area.height)
                        {
                            GUI.Label(new Rect(10f * s, y, area.width - 20f * s, labelH), StoryCatalog.Groups[g], group);
                        }

                        y += headerStep;
                    }

                    Rect row = new Rect(4f * s, y, area.width - 8f * s, rowH);
                    if (row.yMax >= 0f && row.y <= area.height)
                    {
                        bool on = i == shown;
                        if (on)
                        {
                            Color old = GUI.color;
                            GUI.color = new Color(TacticalUI.Phosphor.r, TacticalUI.Phosphor.g, TacticalUI.Phosphor.b, 0.88f);
                            GUI.DrawTexture(row, TacticalUI.WhiteTexture);
                            GUI.color = old;
                        }

                        GUIStyle st = TacticalUI.MakeStyle(1, on ? new Color(0.01f, 0.06f, 0.045f, 1f) : TacticalUI.Phosphor, TextAnchor.MiddleLeft);
                        st.fontSize = TacticalUI.UnitSize(2) * s;
                        string mark = StoryBox.IsUnread(list[i]) ? "● " : "  ";
                        GUI.Label(new Rect(row.x + 6f * s, row.y, row.width - 12f * s, row.height), mark + list[i].Title, st);
                        if (e != null && e.type == EventType.MouseDown
                            && e.mousePosition.y >= 0f && e.mousePosition.y <= area.height
                            && row.Contains(e.mousePosition))
                        {
                            e.Use();
                            Select(i);
                        }
                    }

                    y += rowH + 2f * s;
                }

                if (any)
                {
                    y += 6f * s;
                }
            }

            GUI.EndGroup();
        }

        static Color TextColor(StoryDocKind kind)
        {
            switch (kind)
            {
                case StoryDocKind.Box: return TacticalUI.Notice;
                case StoryDocKind.Note: return TacticalUI.TextWhite;
                default: return TacticalUI.Phosphor;
            }
        }

        static Color FrameColor(StoryDocKind kind)
        {
            return kind == StoryDocKind.Box ? TacticalUI.Notice : TacticalUI.PhosphorDim;
        }

        static void DrawBody(ArchiveRects r, StoryEntry entry, int s)
        {
            int units = r.Units;
            GUIStyle title = TacticalUI.MakeStyle(1, TacticalUI.TextMuted, TextAnchor.MiddleLeft);
            float line = (TacticalUI.UnitSize(units) + 4f) * s;
            bool hasVideo = StoryVideoCatalog.HasVideo(entry.Id);
            float titleW = hasVideo ? Mathf.Max(40f * s, r.Body.width - 128f * s) : r.Body.width;
            GUI.Label(new Rect(r.Body.x, r.Body.y, titleW, line), entry.Group + " · " + entry.Title, title);
            if (hasVideo)
            {
                Rect btnRect = new Rect(r.Body.xMax - 120f * s, r.Body.y, 120f * s, line);
                GUIStyle btnStyle = TacticalUI.MakeStyle(1, TacticalUI.Notice, TextAnchor.MiddleCenter);
                TacticalUI.DrawGlassPanel(btnRect, TacticalUI.BgCard, TacticalUI.Notice);
                if (GUI.Button(btnRect, "[播放錄影]", btnStyle))
                {
                    StoryVideoOverlay.Play(StoryVideoCatalog.VideoFileForEntry(entry.Id), entry.Title);
                }
            }

            bool pair = entry.DocIds.Length == 2;
            for (int d = 0; d < entry.DocIds.Length; d++)
            {
                StoryDoc doc = StoryCatalog.Doc(entry.DocIds[d]);
                if (doc == null || !StoryStore.Progress.Has(doc.Id))
                {
                    continue;
                }

                Rect area = pair ? (d == 0 ? r.BodyLeft : r.BodyRight) : r.Body;
                float top = area.y + line * 1.5f;
                Rect page = new Rect(area.x, top, area.width, area.yMax - top);
                if (pair && !string.IsNullOrEmpty(doc.VersionLabel))
                {
                    GUI.Label(new Rect(area.x, top, area.width, line), doc.VersionLabel, TacticalUI.MakeStyle(units, TacticalUI.TextMuted, TextAnchor.MiddleLeft));
                    page.y += line;
                    page.height -= line;
                }

                DrawDoc(page, doc, pair ? StoryCatalog.PairColumns : StoryCatalog.PageColumns, units, s);
            }
        }

        static void DrawDoc(Rect page, StoryDoc doc, int maxColumns, int units, int s)
        {
            GUIStyle style = TacticalUI.MakeStyle(units, TextColor(doc.Kind), TextAnchor.MiddleLeft);
            float cell = style.CalcSize(new GUIContent("國")).x * 0.5f;
            if (cell < 1f)
            {
                cell = TacticalUI.UnitSize(units) * s * 0.5f;
            }

            float pad = 10f * s;
            int columns = Mathf.Max(2, Mathf.Min(maxColumns, Mathf.FloorToInt((page.width - 2f * pad) / cell)));
            float line = (TacticalUI.UnitSize(units) + 4f) * s;
            string body = StoryCatalog.Fill(doc.Body, StoryStore.Progress);
            List<List<StorySpan>> lines = StoryText.Layout(body, columns);

            Rect frame = new Rect(page.x, page.y, columns * cell + 2f * pad, Mathf.Min(page.height, lines.Count * line + 2f * pad));
            TacticalUI.DrawGlassPanel(frame, TacticalUI.BgCard, FrameColor(doc.Kind));
            for (int l = 0; l < lines.Count; l++)
            {
                float x = frame.x + pad;
                float y = frame.y + pad + l * line;
                for (int k = 0; k < lines[l].Count; k++)
                {
                    StorySpan span = lines[l][k];
                    if (span.RedactWidth > 0)
                    {
                        float w = span.RedactWidth * 2f * cell;
                        Rect box = new Rect(x, y + line * 0.1f, w, line * 0.8f);
                        TacticalUI.DrawGlassPanel(box, Color.black, TacticalUI.PhosphorDim);
                        x += w;
                    }
                    else
                    {
                        // Measured, so a black box after mixed ASCII and CJK text starts where the text really ends.
                        float w = style.CalcSize(new GUIContent(span.Text)).x;
                        if (w <= 0f)
                        {
                            w = StoryText.Cells(span.Text) * cell;
                        }
                        GUI.Label(new Rect(x, y, w + cell * 2f, line), span.Text, style);
                        x += w;
                    }
                }
            }
        }

        /// <summary>The one-line notice (a delivery's title), faded by <see cref="StoryBox.Flash"/>; drops to the small size when it would not fit.</summary>
        public static void DrawFlash(Rect r, StoryScreen screen, int units)
        {
            float alpha = StoryBox.Flash.Alpha(screen, Time.unscaledTimeAsDouble);
            if (alpha <= 0f)
            {
                return;
            }

            string text = StoryBox.Flash.Text;
            Color c = TacticalUI.Notice;
            c.a *= alpha;
            GUIStyle style = TacticalUI.MakeStyle(units, c, TextAnchor.MiddleCenter);
            if (units > 1 && style.CalcSize(new GUIContent(text)).x > r.width)
            {
                style = TacticalUI.MakeStyle(1, c, TextAnchor.MiddleCenter);
            }

            GUI.Label(r, text, style);
        }
    }
}
