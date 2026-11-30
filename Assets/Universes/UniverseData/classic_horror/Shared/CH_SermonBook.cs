using System.Collections.Generic;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// Father Crane's sermon book: eight torn pages that tell, in his own hand, how the choir came to drown. One page lies
    /// somewhere in Hollowmere each night, off the objective routes and with no arrow; whoever reads it reads it to the
    /// whole crew, and every investigator present keeps it (<see cref="CH_SaveData.sermonPages"/>). Once read, it falls
    /// apart in the hand and leaves the night. Read pages appear in the Choir Book.
    /// </summary>
    public static class CH_SermonBook {
        public const string Title = "Crane's sermon book";

        /// <summary>The pages in order, as "HEADING / text" (the journal's page format). Never reorder: saves keep a bit per index.</summary>
        static readonly string[] Pages = {
            "SEPTEMBER 1962 / The dam men say the wall is weeping and the valley must go. I told them the Lord does not move house.",
            "THE FERRY / Hale's boat runs all day, full of my flock and their chairs. A church with no voices is only a box of stones.",
            "THE LAST SERVICE / I have called one last service for the night of the storm. Agnes will play. Margaret keeps the keys.",
            "HIGH GROUND / The wall will not last the night. I told them the chapel stands highest. That is true. It is not high enough.",
            "THE VESTRY / Ruth asked why I barred the vestry. I said the wind. Thomas wanted to fetch his boat. I said, stay. He stayed.",
            "THE AISLE / The water is in the aisle, and they sing louder. Lily is gone through the vestry window. Let her run.",
            "THE BELL / While the bell rings, no voice may leave. I will ring it until the water shuts over the tower, and after.",
            "THE LAST PAGE / The ferry will bring more. It always brings someone. The hymnals are open at your page. Sing."
        };

        public static int Count => Pages.Length;

        /// <summary>Every page's bit, for masking a save.</summary>
        public static int AllPages => (1 << Count) - 1;

        /// <summary>Roman page numbers for the HUD's popup ("Page III").</summary>
        static readonly string[] Numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII" };

        public static string Numeral(int page) => page >= 0 && page < Numerals.Length ? Numerals[page] : (page + 1).ToString();

        public static bool IsValid(int page) => page >= 0 && page < Count;

        public static bool Has(int found, int page) => IsValid(page) && (found & (1 << page)) != 0;

        public static int CountFound(int found) {
            int count = 0;
            for (int page = 0; page < Count; page++) if (Has(found, page)) count++;
            return count;
        }

        /// <summary>A page as the journal shows it: its own heading under the book's name.</summary>
        public static string Entry(int page) {
            if (!IsValid(page)) return null;
            CH_StoryText.Split(Pages[page], out string heading, out string text);
            return $"{Title.ToUpperInvariant()}, PAGE {Numeral(page)}: {heading}{CH_StoryText.Separator}{text}";
        }

        /// <summary>
        /// The Choir Book's sermon section: a line on how many are read and still out there, then every page read. Nothing
        /// until the first page is found: the book is a discovery, not a checklist.
        /// </summary>
        public static void AddChoirBookPages(List<string> into, int found) {
            int read = CountFound(found);
            if (read == 0) return;
            into.Add(read == Count
                ? $"{Title.ToUpperInvariant()} / All {Count} pages read."
                : $"{Title.ToUpperInvariant()} / {read} of {Count} pages read. The rest are somewhere in Hollowmere.");
            for (int page = 0; page < Count; page++) if (Has(found, page)) into.Add(Entry(page));
        }

        /// <summary>
        /// Which page lies out tonight: the earliest page that somebody present has not read, so a crew reads the book in
        /// order and nobody's next page is skipped. When everyone has read all of them, a page picked by the night's seed
        /// (it still pays nothing, but the story is there to re-read).
        /// </summary>
        public static int PageForTonight(IEnumerable<int> foundByEachInvestigator, int seed) {
            int earliest = Count;
            if (foundByEachInvestigator != null)
                foreach (int found in foundByEachInvestigator)
                    for (int page = 0; page < earliest; page++)
                        if (!Has(found, page)) { earliest = page; break; }
            return earliest < Count ? earliest : (int)((uint)seed % (uint)Count);
        }
    }
}
