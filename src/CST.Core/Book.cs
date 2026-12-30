using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CST
{
	[Serializable()]
    public class Book
    {
        public Book()
        {
            DocId = -1;
			BookType = BookType.Unknown;
        }

        public string FileName
        {
            get { return fileName ?? string.Empty; }
            set { fileName = value ?? string.Empty; }
        }
        private string fileName = string.Empty;

        public string LongNavPath
        {
            get { return longNavPath ?? string.Empty; }
            set { longNavPath = value ?? string.Empty; }
        }
        private string longNavPath = string.Empty;

        public string ShortNavPath
        {
            get { return shortNavPath ?? string.Empty; }
            set { shortNavPath = value ?? string.Empty; }
        }
        private string shortNavPath = string.Empty;

        /// <summary>
        /// "sut", "abh", "vin" or "other"
        /// </summary>
        public string PitakaField
        {
            get
            {
                if (pitaka == Pitaka.Sutta)
                    return "sut";
                else if (pitaka == Pitaka.Vinaya)
                    return "vin";
                else if (pitaka == Pitaka.Abhidhamma)
                    return "abh";
                else
                    return "other";
            }
        }
        public Pitaka Pitaka
        {
            get { return pitaka; }
            set { pitaka = value; }
        }
        private Pitaka pitaka;
    
        /// <summary>
        /// "mul", "att", "tik" or "other"
        /// </summary>
        public string MatnField
        {
            get
            {
                if (matn == CommentaryLevel.Mula)
                    return "mul";
                else if (matn == CommentaryLevel.Atthakatha)
                    return "att";
                else if (matn == CommentaryLevel.Tika)
                    return "tik";
                else 
                    return "other";
            }
        }
        public CommentaryLevel Matn
        {
            get { return matn; }
            set { matn = value; }
        }
        private CommentaryLevel matn;

        public int Index
        {
            get { return index; }
            set { index = value; }
        }
        private int index;

        /// <summary>
        /// Where the book is shown in the book tree and in lists of books (search results, the Local API's
        /// book list). Usually the same as <see cref="Index"/>; Books.cs sets a different place for a book that
        /// was appended to the list but belongs elsewhere in its folder. Never store it: <see cref="Index"/> is
        /// the book's identity.
        /// </summary>
        public int DisplayOrder { get; internal set; }

        /// <summary>
        /// The separately titled works the book's file holds, each shown in the book tree under its own title and
        /// opening at its own div, in place of the book's single entry (#1065). Null for a book that is one entry.
        /// </summary>
        public IReadOnlyList<BookWork>? Works { get; internal set; }

        /// <summary>
        /// The work an anchor is in: a div id that is the work's div or inside it ("vin13t_3", "vin13t_3_2"), or a
        /// paragraph anchor qualified by it ("para12_vin13t_3"). Null when the book has no works or the anchor is
        /// in none of them.
        /// </summary>
        public BookWork? WorkAt(string? anchor)
        {
            if (Works is null || string.IsNullOrEmpty(anchor))
                return null;
            var id = anchor.StartsWith("para", StringComparison.Ordinal) && anchor.IndexOf('_') is int u and > 0
                ? anchor.Substring(u + 1)
                : anchor;
            foreach (var w in Works)
                if (id == w.DivId || id.StartsWith(w.DivId + "_", StringComparison.Ordinal))
                    return w;
            return null;
        }

        /// <summary>The work an anchor is in, else the book's first work: a book with works is always read as
        /// one of them. Null only for a book without works.</summary>
        public BookWork? WorkAtOrFirst(string? anchor) =>
            WorkAt(anchor) ?? (Works is { Count: > 0 } w ? w[0] : null);

        /// <summary>A work's own name, the last segment of its tree path; the book's when <paramref name="work"/>
        /// is null. Devanagari.</summary>
        public string TitleOf(BookWork? work)
        {
            var path = work?.NavPath ?? LongNavPath;
            return string.IsNullOrEmpty(path) ? "" : path.Substring(path.LastIndexOf('/') + 1);
        }

        /// <summary>Another book has the same title, as the Mahāvaggapāḷi of the Vinaya, Dīgha and Saṃyutta do.
        /// Set by <see cref="Books"/>.</summary>
        public bool SharesTitle { get; internal set; }

        /// <summary><see cref="TitleOf"/>, with the end of the short path before it where another book has the same
        /// title: "Dī. Ni./Mahāvaggapāḷi". Devanagari. (#1181)</summary>
        public string DistinctTitleOf(BookWork? work)
        {
            if (work is not null || !SharesTitle) return TitleOf(work);
            var parts = ShortNavPath.Split('/');
            return string.Join("/", parts.Skip(Math.Max(0, parts.Length - 2)));
        }

        public BookType BookType
        {
            get { return bookType; }
            set { bookType = value; }
        }
        private BookType bookType;

        public int DocId
        {
            get { return docId; }
            set { docId = value; }
        }
        private int docId;

        public string ChapterListTypes
        {
            get { return chapterListTypes ?? string.Empty; }
            set { chapterListTypes = value ?? string.Empty; }
        }
        private string chapterListTypes = string.Empty;
    }
}
