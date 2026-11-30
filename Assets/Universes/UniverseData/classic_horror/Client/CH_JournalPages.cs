using System;
using System.Collections.Generic;

namespace Universes.UniverseData.classic_horror.Client {
    /// <summary>
    /// What the field journal holds and which of it is new. Pages are remembered by their text, not by count: tonight's
    /// pages are inserted ahead of the Choir Book and a radio log page grows as lines arrive, so "the last N are new" would
    /// open on the wrong page. A page the investigator has had open is read; one added silently (the Choir Book arriving
    /// from the save) is read already.
    /// </summary>
    public sealed class CH_JournalPages {
        readonly HashSet<string> read = new(StringComparer.Ordinal);
        string[] pages = Array.Empty<string>();
        bool nightOpening = true;

        public IReadOnlyList<string> Pages => pages;
        public int Count => pages.Length;
        /// <summary>The page on show (kept within the pages).</summary>
        public int Current { get; private set; }

        /// <summary>
        /// Replaces the pages. Returns true when something unread arrived and should be announced: never for a silent
        /// update, nor for the first pages a journal gets (the night opening is not news). A silent update counts only
        /// the pages it brings as read: a page already waiting unread (tonight's sermon page, filed a moment before the
        /// save brings the same page into the Choir Book) stays news. The reader stays on the page they had open, found
        /// by its text, when pages are inserted ahead of it.
        /// </summary>
        public bool Set(IReadOnlyList<string> next, bool announce) {
            bool opening = nightOpening;
            nightOpening = false;
            string reading = pages.Length > 0 ? pages[Current] : null;
            var before = new HashSet<string>(pages, StringComparer.Ordinal);
            pages = next == null ? Array.Empty<string>() : new List<string>(next).ToArray();
            int kept = reading == null ? -1 : Array.IndexOf(pages, reading);
            Current = Clamp(kept >= 0 ? kept : Current);
            bool fresh = FirstUnread() >= 0;
            if (!announce)
                foreach (string page in pages)
                    if (!before.Contains(page)) read.Add(page);
            return announce && fresh && !opening;
        }

        /// <summary>Opening: show the first unread page (else stay where the reader was) and count everything as read.</summary>
        public int Open() {
            int unread = FirstUnread();
            if (unread >= 0) Current = unread;
            MarkAllRead();
            return Current;
        }

        /// <summary>The pages changed while the journal was open: the reader has them in front of them.</summary>
        public void MarkAllRead() {
            foreach (string page in pages) read.Add(page);
        }

        public void Turn(int by) => Current = Clamp(Current + by);

        /// <summary>
        /// A new night starts on its first page, and its first pages are no news (like the very first night's). What was
        /// read stays read: the Choir Book is no news tonight.
        /// </summary>
        public void NewNight() {
            Current = 0;
            nightOpening = true;
            pages = Array.Empty<string>(); // last night's pages are not a place to keep the reader on
        }

        public bool HasUnread => FirstUnread() >= 0;

        int FirstUnread() {
            for (int i = 0; i < pages.Length; i++) if (!read.Contains(pages[i])) return i;
            return -1;
        }

        int Clamp(int page) => pages.Length == 0 ? 0 : Math.Clamp(page, 0, pages.Length - 1);
    }
}
