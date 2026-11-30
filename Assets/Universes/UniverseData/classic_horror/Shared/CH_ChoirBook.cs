using System.Collections.Generic;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// The Choir Book: what an investigator has learned about Hollowmere over every night they have played, kept in their
    /// save (<see cref="CH_ProgressBroadcast.singersMet"/>, <see cref="CH_ProgressBroadcast.endingsSeen"/>,
    /// <see cref="CH_ProgressBroadcast.sermonPages"/>) and read in the field journal after the night's own pages. A singer's
    /// page opens when their hymn has been sung; an unread page says whose it is, never what it holds. Crane's own sermon
    /// pages follow (<see cref="CH_SermonBook"/>).
    /// </summary>
    public static class CH_ChoirBook {
        /// <summary>One page per singer, in <see cref="CH_Story.Singers"/> order. A page is "HEADING / text" as the journal draws it.</summary>
        static readonly string[] SingerPages = {
            "AGNES PELL / Organist. She played the last hymn with the water at her knees, so the choir would not hear it come. Crane says her fingers are still on the keys.",
            "THOMAS HALE / The ferryman. He rowed eleven people to the chapel that evening and was told to stay. He stayed. The oars still hang by the jetty, dry.",
            "RUTH ELLERY / Midwife. She counted the children twice before the doors were barred. The second count was one short, and she never forgave the Father for it.",
            "ELIAS GREY / Gravedigger. He dug the choir's graves early, \"for the spring\". He did not mean for them. The earth is still turned.",
            "MARGARET LOWE / Crane's sister. She carried the keys, and she gave them up. Her photograph is the only one of him smiling."
        };

        /// <summary>A page for each ending, in <see cref="CH_Story"/> Ending* order (index 0 unused), read after it has been seen.</summary>
        static readonly string[] EndingPages = {
            null,
            "SHE CAME HOME / Lily's box is shut at last. On clear nights the jetty steps are dry, and somebody is humming on them.",
            "OUT ON THE WATER / You left, and he rang the bell once behind you. The village does not follow. It waits for the next boat.",
            "THE CHOIR SINGS ON / The water keeps its voices. In the morning the hymn board shows one number more."
        };

        /// <summary>
        /// Pages the journal shows after the night's own: one for each singer (read or sealed), each ending seen, then the
        /// sermon pages read and a line on how many are left.
        /// </summary>
        public static List<string> Pages(int singersMet, int endingsSeen, int sermonPages = 0) {
            var pages = new List<string>(CH_Story.SingerCount + CH_Story.EndingCount + CH_SermonBook.Count + 1);
            for (int singer = 0; singer < CH_Story.SingerCount; singer++)
                pages.Add(IsMet(singersMet, singer) ? SingerPages[singer] : $"{CH_Story.Singers[singer].ToUpperInvariant()} / Sing for them to read this page.");
            for (int ending = CH_Story.EndingTrue; ending < CH_Story.EndingCount; ending++)
                if ((endingsSeen & (1 << ending)) != 0) pages.Add(EndingPages[ending]);
            CH_SermonBook.AddChoirBookPages(pages, sermonPages);
            return pages;
        }

        /// <summary>
        /// The book's first page: how much of it is open, so the reader knows what is left to find before paging through it.
        /// </summary>
        public static string Contents(int singersMet, int endingsSeen, int sermonPages) {
            int singers = 0, endings = 0;
            for (int singer = 0; singer < CH_Story.SingerCount; singer++) if (IsMet(singersMet, singer)) singers++;
            for (int ending = CH_Story.EndingTrue; ending < CH_Story.EndingCount; ending++) if ((endingsSeen & (1 << ending)) != 0) endings++;
            // Written as the book's own front page, in the island's voice, not as a stat sheet. It counts across every night
            // (the objective card counts tonight's singers), so it says so.
            int found = CH_SermonBook.CountFound(sermonPages);
            return $"{Title} / Crane's choir was {Number(CH_Story.SingerCount)} voices. Over your nights you have met "
                + $"{(singers == 0 ? "none" : Number(singers))} of them.\n"
                + $"There are {Number(CH_Story.EndingCount - 1)} ways a night here can end, and you have seen {(endings == 0 ? "none" : Number(endings))}.\n"
                + $"Crane wrote {Number(CH_SermonBook.Count)} pages of sermons, and {(found == 0 ? "none have" : found == 1 ? "one has" : Number(found) + " have")} come back to you.";
        }

        public const string Title = "THE CHOIR BOOK";

        static readonly string[] Numbers = { "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };

        /// <summary>A small count as a word, as a book is written; larger ones as digits.</summary>
        public static string Number(int count) => count >= 0 && count < Numbers.Length ? Numbers[count] : count.ToString();

        /// <summary>How many of the book's pages are open (singers and endings; the sermon pages count on their own).</summary>
        public static int PagesRead(int singersMet, int endingsSeen) {
            int read = 0;
            for (int singer = 0; singer < CH_Story.SingerCount; singer++) if (IsMet(singersMet, singer)) read++;
            for (int ending = CH_Story.EndingTrue; ending < CH_Story.EndingCount; ending++) if ((endingsSeen & (1 << ending)) != 0) read++;
            return read;
        }

        static bool IsMet(int singersMet, int singer) => (singersMet & (1 << singer)) != 0;
    }
}
