using System.Collections.Generic;

namespace CST
{
	/// <summary>
	/// A separately titled work inside a book's file, shown in the book tree under its own title (#1065). It opens at
	/// <see cref="DivId"/>, the id of the work's <c>&lt;div type="book"&gt;</c> in the XML.
	/// </summary>
	public sealed record BookWork(string NavPath, string DivId);

	/// <summary>
	/// One entry of the book tree: a whole book, or one work in it. The book is still the unit that is opened,
	/// searched and stored; an entry only says where in the tree it is shown and where it opens.
	/// </summary>
	public sealed record BookEntry(Book Book, string NavPath, string? DivId)
	{
		/// <summary>The entry's name in <see cref="Books.DisplayAfter"/>: the file name, and for a work
		/// "file#div id".</summary>
		public string Key => DivId is null ? Book.FileName : Book.FileName + "#" + DivId;

		internal static IEnumerable<BookEntry> Of(Book book)
		{
			if (book.Works is { Count: > 0 } works)
				foreach (var w in works)
					yield return new BookEntry(book, w.NavPath, w.DivId);
			else
				yield return new BookEntry(book, book.LongNavPath, null);
		}
	}
}
