using System.Collections.Generic;

namespace Universes.UniverseData.classic_horror {
    /// <summary>
    /// A story told in pieces that turn up one a night in Hollowmere, off the objective routes and with no arrow: Crane's
    /// sermon book (his own account) and Lily's drawings (what his daughter saw). Whoever reads tonight's piece reads it to the
    /// whole crew, every investigator present keeps it (<see cref="CH_SaveData"/>), and it leaves the night. Read pieces
    /// appear in the Choir Book; finishing a book earns a keepsake in Mara's shop (<see cref="CH_Shop"/>).
    /// </summary>
    public sealed class CH_StoryBook {
        /// <summary>The book's name, as the journal heads its pages ("Crane's sermon book").</summary>
        public readonly string Title;
        /// <summary>The item a piece of this book is in the night.</summary>
        public readonly CH_ItemKind Kind;
        /// <summary>The act in which tonight's piece is put out (its item is hidden until then).</summary>
        public readonly CH_Phase LiesOutFrom;
        /// <summary>How high above the item's foot a reader reaches for the sheet (m): it hangs above the grass.</summary>
        public readonly float ReachLift;
        /// <summary>What one piece is called ("Page", "Drawing").</summary>
        readonly string pieceNoun;
        /// <summary>The Choir Book's line for pieces still out there.</summary>
        readonly string stillOut;
        readonly bool romanNumbers;
        /// <summary>The voice lines that read each piece aloud are this prefix and the piece's number ("sermon_3").</summary>
        readonly string linePrefix;
        readonly string[] pieces;

        public CH_StoryBook(string title, CH_ItemKind kind, CH_Phase liesOutFrom, float reachLift, string pieceNoun, bool romanNumbers, string linePrefix,
            string stillOut, string[] pieces) {
            Title = title;
            Kind = kind;
            LiesOutFrom = liesOutFrom;
            ReachLift = reachLift;
            this.pieceNoun = pieceNoun;
            this.romanNumbers = romanNumbers;
            this.linePrefix = linePrefix;
            this.stillOut = stillOut;
            this.pieces = pieces;
        }

        public int Count => pieces.Length;

        /// <summary>Every piece's bit, for masking a save.</summary>
        public int AllPages => (1 << Count) - 1;

        static readonly string[] Numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII" };

        /// <summary>A piece's number as the book writes it: Roman in Crane's hand, plain in Lily's.</summary>
        public string Numeral(int page) =>
            romanNumbers && page >= 0 && page < Numerals.Length ? Numerals[page] : (page + 1).ToString();

        /// <summary>The piece's short name, for the callout over it and the HUD ("Page IV", "Drawing 3").</summary>
        public string Label(int page) => $"{pieceNoun} {Numeral(page)}";

        public bool IsValid(int page) => page >= 0 && page < Count;

        /// <summary>The voice line that reads <paramref name="page"/> to the crew (its writer's own voice), or null.</summary>
        public string VoiceLine(int page) => IsValid(page) ? $"{linePrefix}_{page + 1}" : null;

        public bool Has(int found, int page) => IsValid(page) && (found & (1 << page)) != 0;

        public bool IsComplete(int found) => (found & AllPages) == AllPages;

        public int CountFound(int found) {
            int count = 0;
            for (int page = 0; page < Count; page++) if (Has(found, page)) count++;
            return count;
        }

        /// <summary>A piece as the journal shows it: its own heading under the book's name.</summary>
        public string Entry(int page) {
            if (!IsValid(page)) return null;
            CH_StoryText.Split(pieces[page], out string heading, out string text);
            return $"{Title.ToUpperInvariant()}, {pieceNoun.ToUpperInvariant()} {Numeral(page)}: {heading}{CH_StoryText.Separator}{text}";
        }

        /// <summary>
        /// The Choir Book's section for this book: a line on how many are read and still out there, then every piece read.
        /// Nothing until the first is found: the book is a discovery, not a checklist.
        /// </summary>
        public void AddChoirBookPages(List<string> into, int found) {
            int read = CountFound(found);
            if (read == 0) return;
            into.Add(read == Count
                ? $"{Title.ToUpperInvariant()} / All {Count} read."
                : $"{Title.ToUpperInvariant()} / {read} of {Count} read. {stillOut}");
            for (int page = 0; page < Count; page++) if (Has(found, page)) into.Add(Entry(page));
        }

        /// <summary>
        /// Which piece lies out tonight: the earliest that somebody present has not read, so a crew reads the book in order and
        /// nobody's next piece is skipped. When everyone has read them all, one picked by the night's seed (it pays nothing,
        /// but the story is there to re-read).
        /// </summary>
        public int PageForTonight(IEnumerable<int> foundByEachInvestigator, int seed) {
            int earliest = Count;
            if (foundByEachInvestigator != null)
                foreach (int found in foundByEachInvestigator)
                    for (int page = 0; page < earliest; page++)
                        if (!Has(found, page)) { earliest = page; break; }
            return earliest < Count ? earliest : (int)((uint)seed % (uint)Count);
        }
    }

    /// <summary>The two books, and which item belongs to which.</summary>
    public static class CH_StoryBooks {
        /// <summary>
        /// Crane's own account of the autumn of 1962, nailed up around the village from Act I. Never reorder: saves keep a bit
        /// per index.
        /// </summary>
        public static readonly CH_StoryBook Sermon = new("Crane's sermon book", CH_ItemKind.SermonPage, CH_Phase.Stranded, 0.75f, "Page", true, "sermon",
            "The rest are somewhere in Hollowmere.", new[] {
                "SEPTEMBER 1962 / The dam men say the wall is weeping and the valley must go. I told them the Lord does not move house.",
                "THE FERRY / Hale's boat runs all day, full of my flock and their chairs. A church with no voices is only a box of stones.",
                "THE LAST SERVICE / I have called one last service for the night of the storm. Agnes will play. Margaret keeps the keys.",
                "HIGH GROUND / The wall will not last the night. I told them the chapel stands highest. That is true. It is not high enough.",
                "THE VESTRY / Ruth asked why I barred the vestry. I said the wind. Thomas wanted to fetch his boat. I said, stay. He stayed.",
                "THE AISLE / The water is in the aisle, and they sing louder. Lily is gone through the vestry window. Let her run.",
                "THE BELL / While the bell rings, no voice may leave. I will ring it until the water shuts over the tower, and after.",
                "THE LAST PAGE / The ferry will bring more. It always brings someone. The hymnals are open at your page. Sing."
            });

        /// <summary>
        /// Lily Crane's crayon drawings, tied up with her hair ribbon where she hid them, put out from Act II (when her music box
        /// turns up). The other side of his sermon book: what a child saw that autumn, and who tried to save her. The last one is
        /// drawn in lake mud. Never reorder: saves keep a bit per index.
        /// </summary>
        public static readonly CH_StoryBook Lily = new("Lily's drawings", CH_ItemKind.Drawing, CH_Phase.Choir, 0.62f, "Drawing", false, "drawing",
            "She hid the rest around the village.", new[] {
                "OUR HOUSE / Me and Papa and Aunt Margaret and the big bell. Papa says the bell is God's voice so I must never touch it.",
                "MR HALE'S BOAT / Mr Hale let me ring the little bell on his ferry. Papa saw. He says there is only one bell in Hollowmere.",
                "THE MEN IN HATS / Men came about the water. Papa shouted at them. Aunt Margaret cried in the kitchen and hid the big key in her apron.",
                "CHOIR PRACTICE / Everybody sings every night now. Papa says when the water comes we will all sing together for ever. I don't want for ever.",
                "THE LITTLE WINDOW / Miss Ruth showed me the window in the vestry. If the bell rings at night, run to the ferry and don't look back. Don't tell Papa.",
                "THE STEPS / Mr Hale's boat didn't come. The water is very cold. I left my music box so Papa can stop ringing and come home. (Drawn in mud.)"
            });

        public static readonly CH_StoryBook[] All = { Sermon, Lily };

        /// <summary>The book an item is a piece of, or null for an item that is carried rather than read.</summary>
        public static CH_StoryBook Of(CH_ItemKind kind) {
            foreach (CH_StoryBook book in All) if (book.Kind == kind) return book;
            return null;
        }

        /// <summary>The book a journal entry (<see cref="CH_StoryBook.Entry"/>) is a piece of, or null for any other entry.</summary>
        public static CH_StoryBook OfEntry(string entry) {
            if (string.IsNullOrEmpty(entry)) return null;
            foreach (CH_StoryBook book in All)
                if (entry.StartsWith(book.Title.ToUpperInvariant() + ", ", System.StringComparison.Ordinal)) return book;
            return null;
        }

        /// <summary>Read where it hangs, never carried.</summary>
        public static bool IsReadable(CH_ItemKind kind) => Of(kind) != null;
    }
}
