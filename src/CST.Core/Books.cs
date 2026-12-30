using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CST
{
	public class Books : IEnumerable<Book>
	{
		// Thread-safe lazy init: background indexing (BookIndexer on Task.Run) can race UI startup
		// restore for the first access. An unlocked "if (books == null) books = new Books()" could
		// construct two instances, so DocIds written to one wouldn't be visible on the other. (CORE-1)
		private static readonly Lazy<Books> instance = new(() => new Books());

		public static Books Inst => instance.Value;


		public Books()
		{
			bookList = new List<Book>();
			booksByFile = new Dictionary<string, Book>();
			booksByDocId = new Dictionary<int, Book>();

			PopulateBookList();
			CalculateBitArrays();
		}

		private List<Book> bookList;
		private Dictionary<string, Book> booksByFile;
		private Dictionary<int, Book> booksByDocId;

		// Guards booksByDocId (and the Book.DocId it indexes). The search path re-syncs DocIds and the
		// indexer writes them, both off the UI thread; concurrent Dictionary writes are undefined
		// behavior in .NET. (CORE-1)
		private readonly object docIdLock = new();

		public void SetDocId(string file, int docId)
		{
			lock (docIdLock)
			{
				Book book = booksByFile[file];
				book.DocId = docId;
				booksByDocId[book.DocId] = book;
			}
		}

		public Book FromDocId(int docId)
		{
			lock (docIdLock)
			{
				return booksByDocId[docId];
			}
		}

		public IEnumerator<Book> GetEnumerator()
		{
			foreach (Book b in bookList)
			{
				yield return b;
			}
		}

		System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
		{
			return GetEnumerator();
		}

		private void PopulateBookList()
		{
			Book book;

			book = new Book();
			book.Index = 0;
			book.FileName = "s0101m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/दीघ निकाय/सीलक्खन्धवग्गपाळि";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/सीलक्खन्धवग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,sutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 1;
			book.FileName = "s0102m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/दीघ निकाय/महावग्गपाळि";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/महावग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,sutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 2;
			book.FileName = "s0103m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/दीघ निकाय/पाथिकवग्गपाळि";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/पाथिकवग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,sutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 3;
			book.FileName = "s0201m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/मज्झिम निकाय/मूलपण्णासपाळि";
			book.ShortNavPath = "सु॰ पि॰/म॰ नि॰/मूलपण्णासपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 4;
			book.FileName = "s0202m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/मज्झिम निकाय/मज्झिमपण्णासपाळि";
			book.ShortNavPath = "सु॰ पि॰/म॰ नि॰/मज्झिमपण्णासपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 5;
			book.FileName = "s0203m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/मज्झिम निकाय/उपरिपण्णासपाळि";
			book.ShortNavPath = "सु॰ पि॰/म॰ नि॰/उपरिपण्णासपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 6;
			book.FileName = "s0301m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/संयुत्त निकाय/सगाथावग्गपाळि";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/सगाथावग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 7;
			book.FileName = "s0302m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/संयुत्त निकाय/निदानवग्गपाळि";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/निदानवग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 8;
			book.FileName = "s0303m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/संयुत्त निकाय/खन्धवग्गपाळि";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/खन्धवग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 9;
			book.FileName = "s0304m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/संयुत्त निकाय/सळायतनवग्गपाळि";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/सळायतनवग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 10;
			book.FileName = "s0305m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/संयुत्त निकाय/महावग्गपाळि";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/महावग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 11;
			book.FileName = "s0401m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/एककनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/एककनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 12;
			book.FileName = "s0402m1.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/दुकनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/दुकनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,pannasaka,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 13;
			book.FileName = "s0402m2.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/तिकनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/तिकनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,pannasaka,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 14;
			book.FileName = "s0402m3.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/चतुक्कनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/चतुक्कनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,pannasaka,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 15;
			book.FileName = "s0403m1.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/पञ्चकनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/पञ्चकनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,pannasaka,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 16;
			book.FileName = "s0403m2.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/छक्कनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/छक्कनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,pannasaka,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 17;
			book.FileName = "s0403m3.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/सत्तकनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/सत्तकनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,pannasaka,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 18;
			book.FileName = "s0404m1.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/अट्ठकनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/अट्ठकनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,pannasaka,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 19;
			book.FileName = "s0404m2.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/नवकनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/नवकनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,pannasaka,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 20;
			book.FileName = "s0404m3.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/दसकनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/दसकनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,pannasaka,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 21;
			book.FileName = "s0404m4.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/अङ्गुत्तर निकाय/एकादसकनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/एकादसकनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 22;
			book.FileName = "s0501m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/खुद्दकपाठपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/खुद्दकपाठपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 23;
			book.FileName = "s0502m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/धम्मपदपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/धम्मपदपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 24;
			book.FileName = "s0503m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/उदानपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/उदानपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 25;
			book.FileName = "s0504m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/इतिवुत्तकपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/इतिवुत्तकपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 26;
			book.FileName = "s0505m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/सुत्तनिपातपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/सुत्तनिपातपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 27;
			book.FileName = "s0506m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/विमानवत्थुपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/विमानवत्थुपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vimana";
			bookList.Add(book);

			book = new Book();
			book.Index = 28;
			book.FileName = "s0507m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/पेतवत्थुपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/पेतवत्थुपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 29;
			book.FileName = "s0508m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/थेरगाथापाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/थेरगाथापाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 30;
			book.FileName = "s0509m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/थेरीगाथापाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/थेरीगाथापाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 31;
			book.FileName = "s0510m1.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/अपदानपाळि-१";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/अपदानपाळि-१";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 32;
			book.FileName = "s0510m2.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/अपदानपाळि-२";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/अपदानपाळि-२";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 33;
			book.FileName = "s0511m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/बुद्धवंसपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/बुद्धवंसपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 34;
			book.FileName = "s0512m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/चरियापिटकपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/चरियापिटकपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 35;
			book.FileName = "s0513m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/जातकपाळि-१";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/जातकपाळि-१";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 36;
			book.FileName = "s0514m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/जातकपाळि-२";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/जातकपाळि-२";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 37;
			book.FileName = "s0515m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/महानिद्देसपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/महानिद्देसपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 38;
			book.FileName = "s0516m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/चूळनिद्देसपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/चूळनिद्देसपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 39;
			book.FileName = "s0517m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/पटिसम्भिदामग्गपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/पटिसम्भिदामग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 40;
			book.FileName = "s0519m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/नेत्तिप्पकरणपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/नेत्तिप्पकरणपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 41;
			book.FileName = "s0518m.nrf.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/मिलिन्दपञ्हपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/मिलिन्दपञ्हपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 42;
			book.FileName = "s0520m.nrf.xml";
			book.LongNavPath = "तिपिटक (मूल)/सुत्त पिटक/खुद्दक निकाय/पेटकोपदेसपाळि";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/पेटकोपदेसपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Sutta;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 43;
			book.FileName = "vin01m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/विनय पिटक/पाराजिकपाळि";
			book.ShortNavPath = "वि॰ पि॰/पाराजिकपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,kanda";
			bookList.Add(book);

			book = new Book();
			book.Index = 44;
			book.FileName = "vin02m1.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/विनय पिटक/पाचित्तियपाळि";
			book.ShortNavPath = "वि॰ पि॰/पाचित्तियपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,subbook,kanda";
			bookList.Add(book);

			book = new Book();
			book.Index = 45;
			book.FileName = "vin02m2.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/विनय पिटक/महावग्गपाळि";
			book.ShortNavPath = "वि॰ पि॰/महावग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,khandaka";
			bookList.Add(book);

			book = new Book();
			book.Index = 46;
			book.FileName = "vin02m3.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/विनय पिटक/चूळवग्गपाळि";
			book.ShortNavPath = "वि॰ पि॰/चूळवग्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,khandaka";
			bookList.Add(book);

			book = new Book();
			book.Index = 47;
			book.FileName = "vin02m4.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/विनय पिटक/परिवारपाळि";
			book.ShortNavPath = "वि॰ पि॰/परिवारपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 48;
			book.FileName = "abh01m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/धम्मसङ्गणीपाळि";
			book.ShortNavPath = "अभि॰ पि॰/धम्मसङ्गणीपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,kanda,section";
			bookList.Add(book);

			book = new Book();
			book.Index = 49;
			book.FileName = "abh02m.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/विभङ्गपाळि";
			book.ShortNavPath = "अभि॰ पि॰/विभङ्गपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,vibhanga";
			bookList.Add(book);

			book = new Book();
			book.Index = 50;
			book.FileName = "abh03m1.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/धातुकथापाळि";
			book.ShortNavPath = "अभि॰ पि॰/धातुकथापाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,matika,naya";
			bookList.Add(book);

			book = new Book();
			book.Index = 51;
			book.FileName = "abh03m2.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/पुग्गलपञ्ञत्तिपाळि";
			book.ShortNavPath = "अभि॰ पि॰/पुग्गलपञ्ञत्तिपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,matika,uddesa,niddesa,pannatti";
			bookList.Add(book);

			book = new Book();
			book.Index = 52;
			book.FileName = "abh03m3.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/कथावत्थुपाळि";
			book.ShortNavPath = "अभि॰ पि॰/कथावत्थुपाळि";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 53;
			book.FileName = "abh03m4.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/यमकपाळि-१";
			book.ShortNavPath = "अभि॰ पि॰/यमकपाळि-१";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,yamaka,vara";
			bookList.Add(book);

			book = new Book();
			book.Index = 54;
			book.FileName = "abh03m5.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/यमकपाळि-२";
			book.ShortNavPath = "अभि॰ पि॰/यमकपाळि-२";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,yamaka,vara";
			bookList.Add(book);

			book = new Book();
			book.Index = 55;
			book.FileName = "abh03m6.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/यमकपाळि-३";
			book.ShortNavPath = "अभि॰ पि॰/यमकपाळि-३";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,yamaka,vara";
			bookList.Add(book);

			book = new Book();
			book.Index = 56;
			book.FileName = "abh03m7.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/पट्ठानपाळि-१";
			book.ShortNavPath = "अभि॰ पि॰/पट्ठानपाळि-१";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,patthana,tika,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 57;
			book.FileName = "abh03m8.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/पट्ठानपाळि-२";
			book.ShortNavPath = "अभि॰ पि॰/पट्ठानपाळि-२";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,patthana,tika";
			bookList.Add(book);

			book = new Book();
			book.Index = 58;
			book.FileName = "abh03m9.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/पट्ठानपाळि-३";
			book.ShortNavPath = "अभि॰ पि॰/पट्ठानपाळि-३";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,patthana,gocchaka";
			bookList.Add(book);

			book = new Book();
			book.Index = 59;
			book.FileName = "abh03m10.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/पट्ठानपाळि-४";
			book.ShortNavPath = "अभि॰ पि॰/पट्ठानपाळि-४";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,patthana,gocchaka,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 60;
			book.FileName = "abh03m11.mul.xml";
			book.LongNavPath = "तिपिटक (मूल)/अभिधम्म पिटक/पट्ठानपाळि-५";
			book.ShortNavPath = "अभि॰ पि॰/पट्ठानपाळि-५";
			book.Matn = CommentaryLevel.Mula;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,patthana";
			bookList.Add(book);

			book = new Book();
			book.Index = 61;
			book.FileName = "s0101a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/दीघ निकाय (अट्ठकथा)/सीलक्खन्धवग्ग-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/सीलक्खन्धवग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,sutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 62;
			book.FileName = "s0102a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/दीघ निकाय (अट्ठकथा)/महावग्ग-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/महावग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,sutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 63;
			book.FileName = "s0103a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/दीघ निकाय (अट्ठकथा)/पाथिकवग्ग-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/पाथिकवग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,sutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 64;
			book.FileName = "s0201a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/मज्झिम निकाय (अट्ठकथा)/मूलपण्णास-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/म॰ नि॰/मूलपण्णास-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 65;
			book.FileName = "s0202a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/मज्झिम निकाय (अट्ठकथा)/मज्झिमपण्णास-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/म॰ नि॰/मज्झिमपण्णास-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 66;
			book.FileName = "s0203a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/मज्झिम निकाय (अट्ठकथा)/उपरिपण्णास-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/म॰ नि॰/उपरिपण्णास-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 67;
			book.FileName = "s0301a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/संयुत्त निकाय (अट्ठकथा)/सगाथावग्ग-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/सगाथावग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 68;
			book.FileName = "s0302a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/संयुत्त निकाय (अट्ठकथा)/निदानवग्ग-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/निदानवग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 69;
			book.FileName = "s0303a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/संयुत्त निकाय (अट्ठकथा)/खन्धवग्ग-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/खन्धवग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 70;
			book.FileName = "s0304a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/संयुत्त निकाय (अट्ठकथा)/सळायतनवग्ग-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/सळायतनवग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 71;
			book.FileName = "s0305a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/संयुत्त निकाय (अट्ठकथा)/महावग्ग-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/महावग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 72;
			book.FileName = "s0401a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/अङ्गुत्तर निकाय (अट्ठकथा)/एककनिपात-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/एककनिपात-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,intro,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 73;
			book.FileName = "s0402a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/अङ्गुत्तर निकाय (अट्ठकथा)/दुक-तिक-चतुक्कनिपात-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/दुक-तिक-चतुक्कनिपात-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Multi;
			book.ChapterListTypes = "book,pannasaka,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 74;
			book.FileName = "s0403a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/अङ्गुत्तर निकाय (अट्ठकथा)/पञ्चक-छक्क-सत्तकनिपात-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/पञ्चक-छक्क-सत्तकनिपात-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Multi;
			book.ChapterListTypes = "book,pannasaka,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 75;
			book.FileName = "s0404a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/अङ्गुत्तर निकाय (अट्ठकथा)/अट्ठकादिनिपात-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/अट्ठकादिनिपात-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Multi;
			book.ChapterListTypes = "book,pannasaka,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 76;
			book.FileName = "s0501a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/खुद्दकपाठ-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/खुद्दकपाठ-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 77;
			book.FileName = "s0502a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/धम्मपद-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/धम्मपद-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 78;
			book.FileName = "s0503a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/उदान-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/उदान-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 79;
			book.FileName = "s0504a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/इतिवुत्तक-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/इतिवुत्तक-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 80;
			book.FileName = "s0505a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/सुत्तनिपात-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/सुत्तनिपात-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 81;
			book.FileName = "s0506a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/विमानवत्थु-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/विमानवत्थु-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vimana";
			bookList.Add(book);

			book = new Book();
			book.Index = 82;
			book.FileName = "s0507a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/पेतवत्थु-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/पेतवत्थु-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 83;
			book.FileName = "s0508a1.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/थेरगाथा-अट्ठकथा-१";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/थेरगाथा-अट्ठकथा-१";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 84;
			book.FileName = "s0508a2.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/थेरगाथा-अट्ठकथा-२";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/थेरगाथा-अट्ठकथा-२";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 85;
			book.FileName = "s0509a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/थेरीगाथा-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/थेरीगाथा-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 86;
			book.FileName = "s0510a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/अपदान-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/अपदान-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 87;
			book.FileName = "s0511a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/बुद्धवंस-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/बुद्धवंस-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 88;
			book.FileName = "s0512a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/चरियापिटक-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/चरियापिटक-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 89;
			book.FileName = "s0513a1.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/जातक-अट्ठकथा-१";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/जातक-अट्ठकथा-१";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 90;
			book.FileName = "s0513a2.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/जातक-अट्ठकथा-२";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/जातक-अट्ठकथा-२";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 91;
			book.FileName = "s0513a3.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/जातक-अट्ठकथा-३";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/जातक-अट्ठकथा-३";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);


			book = new Book();
			book.Index = 92;
			book.FileName = "s0513a4.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/जातक-अट्ठकथा-४";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/जातक-अट्ठकथा-४";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 93;
			book.FileName = "s0514a1.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/जातक-अट्ठकथा-५";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/जातक-अट्ठकथा-५";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 94;
			book.FileName = "s0514a2.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/जातक-अट्ठकथा-६";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/जातक-अट्ठकथा-६";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 95;
			book.FileName = "s0514a3.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/जातक-अट्ठकथा-७";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/जातक-अट्ठकथा-७";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Split;
			book.ChapterListTypes = "book,nipata";
			bookList.Add(book);

			book = new Book();
			book.Index = 96;
			book.FileName = "s0515a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/महानिद्देस-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/महानिद्देस-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 97;
			book.FileName = "s0516a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/चूळनिद्देस-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/चूळनिद्देस-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 98;
			book.FileName = "s0517a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/पटिसम्भिदामग्ग-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/पटिसम्भिदामग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 99;
			book.FileName = "s0519a.att.xml";
			book.LongNavPath = "अट्ठकथा/सुत्त पिटक (अट्ठकथा)/खुद्दक निकाय (अट्ठकथा)/नेत्तिप्पकरण-अट्ठकथा";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/नेत्तिप्पकरण-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 100;
			book.FileName = "vin01a.att.xml";
			book.LongNavPath = "अट्ठकथा/विनय पिटक (अट्ठकथा)/पाराजिककण्ड-अट्ठकथा";
			book.ShortNavPath = "वि॰ पि॰/पाराजिककण्ड-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Whole;
			bookList.Add(book);

			book = new Book();
			book.Index = 101;
			book.FileName = "vin02a1.att.xml";
			book.LongNavPath = "अट्ठकथा/विनय पिटक (अट्ठकथा)/पाचित्तिय-अट्ठकथा";
			book.ShortNavPath = "वि॰ पि॰/पाचित्तिय-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Whole;
			bookList.Add(book);

			book = new Book();
			book.Index = 102;
			book.FileName = "vin02a2.att.xml";
			book.LongNavPath = "अट्ठकथा/विनय पिटक (अट्ठकथा)/महावग्ग-अट्ठकथा";
			book.ShortNavPath = "वि॰ पि॰/महावग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Whole;
			bookList.Add(book);

			book = new Book();
			book.Index = 103;
			book.FileName = "vin02a3.att.xml";
			book.LongNavPath = "अट्ठकथा/विनय पिटक (अट्ठकथा)/चूळवग्ग-अट्ठकथा";
			book.ShortNavPath = "वि॰ पि॰/चूळवग्ग-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Whole;
			bookList.Add(book);

			book = new Book();
			book.Index = 104;
			book.FileName = "vin02a4.att.xml";
			book.LongNavPath = "अट्ठकथा/विनय पिटक (अट्ठकथा)/परिवार-अट्ठकथा";
			book.ShortNavPath = "वि॰ पि॰/परिवार-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Whole;
			bookList.Add(book);

			book = new Book();
			book.Index = 105;
			book.FileName = "abh01a.att.xml";
			book.LongNavPath = "अट्ठकथा/अभिधम्म पिटक (अट्ठकथा)/धम्मसङ्गणि-अट्ठकथा";
			book.ShortNavPath = "अभि॰ पि॰/धम्मसङ्गणि-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,intro,kanda,section";
			bookList.Add(book);

			book = new Book();
			book.Index = 106;
			book.FileName = "abh02a.att.xml";
			book.LongNavPath = "अट्ठकथा/अभिधम्म पिटक (अट्ठकथा)/सम्मोहविनोदनी-अट्ठकथा";
			book.ShortNavPath = "अभि॰ पि॰/सम्मोहविनोदनी-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,vibhanga";
			bookList.Add(book);

			book = new Book();
			book.Index = 107;
			book.FileName = "abh03a.att.xml";
			book.LongNavPath = "अट्ठकथा/अभिधम्म पिटक (अट्ठकथा)/पञ्चपकरण-अट्ठकथा";
			book.ShortNavPath = "अभि॰ पि॰/पञ्चपकरण-अट्ठकथा";
			book.Matn = CommentaryLevel.Atthakatha;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,intro,matika,naya,niddesa,pannatti,vagga,yamaka,vara,tika,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 108;
			book.FileName = "s0101t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/दीघ निकाय (टीका)/सीलक्खन्धवग्ग-टीका";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/सीलक्खन्धवग्ग-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,sutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 109;
			book.FileName = "s0102t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/दीघ निकाय (टीका)/महावग्ग-टीका";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/महावग्ग-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,sutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 110;
			book.FileName = "s0103t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/दीघ निकाय (टीका)/पाथिकवग्ग-टीका";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/पाथिकवग्ग-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,sutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 111;
			book.FileName = "s0104t.nrf.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/दीघ निकाय (टीका)/सीलक्खन्धवग्ग-अभिनवटीका-१";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/सीलक्खन्धवग्ग-अभिनवटीका-१";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			bookList.Add(book);

			book = new Book();
			book.Index = 112;
			book.FileName = "s0105t.nrf.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/दीघ निकाय (टीका)/सीलक्खन्धवग्ग-अभिनवटीका-२";
			book.ShortNavPath = "सु॰ पि॰/दी॰ नि॰/सीलक्खन्धवग्ग-अभिनवटीका-२";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			bookList.Add(book);

			book = new Book();
			book.Index = 113;
			book.FileName = "s0201t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/मज्झिम निकाय (टीका)/मूलपण्णास-टीका";
			book.ShortNavPath = "सु॰ पि॰/म॰ नि॰/मूलपण्णास-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 114;
			book.FileName = "s0202t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/मज्झिम निकाय (टीका)/मज्झिमपण्णास-टीका";
			book.ShortNavPath = "सु॰ पि॰/म॰ नि॰/मज्झिमपण्णास-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 115;
			book.FileName = "s0203t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/मज्झिम निकाय (टीका)/उपरिपण्णास-टीका";
			book.ShortNavPath = "सु॰ पि॰/म॰ नि॰/उपरिपण्णास-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 116;
			book.FileName = "s0301t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/संयुत्त निकाय (टीका)/सगाथावग्ग-टीका";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/सगाथावग्ग-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 117;
			book.FileName = "s0302t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/संयुत्त निकाय (टीका)/निदानवग्ग-टीका";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/निदानवग्ग-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 118;
			book.FileName = "s0303t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/संयुत्त निकाय (टीका)/खन्धवग्ग-टीका";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/खन्धवग्ग-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 119;
			book.FileName = "s0304t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/संयुत्त निकाय (टीका)/सळायतनवग्ग-टीका";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/सळायतनवग्ग-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 120;
			book.FileName = "s0305t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/संयुत्त निकाय (टीका)/महावग्ग-टीका";
			book.ShortNavPath = "सु॰ पि॰/सं॰ नि॰/महावग्ग-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,samyutta";
			bookList.Add(book);

			book = new Book();
			book.Index = 121;
			book.FileName = "s0401t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/अङ्गुत्तरनिकाय (टीका)/एककनिपात-टीका";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/एककनिपात-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Whole;
			book.ChapterListTypes = "book,intro,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 122;
			book.FileName = "s0402t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/अङ्गुत्तरनिकाय (टीका)/दुक-तिक-चतुक्कनिपात-टीका";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/दुक-तिक-चतुक्कनिपात-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Multi;
			book.ChapterListTypes = "book,pannasaka,vagga,peyyala";
			bookList.Add(book);

			book = new Book();
			book.Index = 123;
			book.FileName = "s0403t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/अङ्गुत्तरनिकाय (टीका)/पञ्चक-छक्क-सत्तकनिपात-टीका";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/पञ्चक-छक्क-सत्तकनिपात-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Multi;
			book.ChapterListTypes = "book,pannasaka,vagga";
			bookList.Add(book);

			book = new Book();
			book.Index = 124;
			book.FileName = "s0404t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/अङ्गुत्तरनिकाय (टीका)/अट्ठकादिनिपात-टीका";
			book.ShortNavPath = "सु॰ पि॰/अ॰ नि॰/अट्ठकादिनिपात-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.BookType = BookType.Multi;
			book.ChapterListTypes = "book,pannasaka,vagga";
			bookList.Add(book);

			// The filenames of this book and the next are out of order, but this is the order
			// in which the books are listed in CSCD3
			book = new Book();
			book.Index = 125;
			book.FileName = "s0519t.tik.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/खुद्दकनिकाय (टीका)/नेत्तिप्पकरण-टीका";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/नेत्तिप्पकरण-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 126;
			book.FileName = "s0501t.nrf.xml";
			book.LongNavPath = "टीका/सुत्त पिटक (टीका)/खुद्दकनिकाय (टीका)/नेत्तिविभाविनी";
			book.ShortNavPath = "सु॰ पि॰/खु॰ नि॰/नेत्तिविभाविनी";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Sutta;
			book.ChapterListTypes = "book,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 127;
			book.FileName = "vin01t1.tik.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/सारत्थदीपनी-टीका-१";
			book.ShortNavPath = "वि॰ पि॰/सारत्थदीपनी-टीका-१";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Split;
			bookList.Add(book);

			book = new Book();
			book.Index = 128;
			book.FileName = "vin01t2.tik.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/सारत्थदीपनी-टीका-२";
			book.ShortNavPath = "वि॰ पि॰/सारत्थदीपनी-टीका-२";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Split;
			bookList.Add(book);

			book = new Book();
			book.Index = 129;
			book.FileName = "vin02t.tik.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/सारत्थदीपनी-टीका-३";
			book.ShortNavPath = "वि॰ पि॰/सारत्थदीपनी-टीका-३";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			book.BookType = BookType.Multi;
			bookList.Add(book);

			book = new Book();
			book.Index = 130;
			book.FileName = "vin04t.nrf.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/द्वेमातिकापाळि";
			book.ShortNavPath = "वि॰ पि॰/द्वेमातिकापाळि";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			// Each work in the file has its own tree entry, opening at its book div (VipassanaTech/tipitaka-xml#3418, #1065).
			book.Works = Works(VinayaTikaFolder,
				("भिक्खुपातिमोक्खपाळि", "vin04t_1"),
				("भिक्खुनीपातिमोक्खपाळि", "vin04t_2"),
				("कङ्खावितरणी-अट्ठकथा", "vin04t_3"));
			bookList.Add(book);

			book = new Book();
			book.Index = 131;
			book.FileName = "vin05t.nrf.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/विनयसङ्गह-अट्ठकथा";
			book.ShortNavPath = "वि॰ पि॰/विनयसङ्गह-अट्ठकथा";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			bookList.Add(book);

			book = new Book();
			book.Index = 132;
			book.FileName = "vin06t.nrf.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/वजिरबुद्धि-टीका";
			book.ShortNavPath = "वि॰ पि॰/वजिरबुद्धि-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			bookList.Add(book);

			book = new Book();
			book.Index = 133;
			book.FileName = "vin07t.nrf.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/विमतिविनोदनी-टीका";
			book.ShortNavPath = "वि॰ पि॰/विमतिविनोदनी-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			bookList.Add(book);

			book = new Book();
			book.Index = 134;
			book.FileName = "vin08t.nrf.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/विनयालङ्कार-टीका";
			book.ShortNavPath = "वि॰ पि॰/विनयालङ्कार-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			bookList.Add(book);

			book = new Book();
			book.Index = 135;
			book.FileName = "vin09t.nrf.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/कङ्खावितरणीपुराण-टीका";
			book.ShortNavPath = "वि॰ पि॰/कङ्खावितरणीपुराण-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			book.Works = Works(VinayaTikaFolder,
				("कङ्खावितरणीपुराण-टीका", "vin09t_1"),
				("कङ्खावितरणी-अभिनवटीका", "vin09t_2"));
			// Each ṭīkā's Bhikkhu half is a subbook with no head, so it is not
			// listed and its kaṇḍas sit beside the Ganthārambhakathā; the
			// Bhikkhunī half has a head and its kaṇḍas sit under it
			// (tipitaka-xml#3418, #1065).
			book.ChapterListTypes = "book,subbook,kanda";
			bookList.Add(book);

			book = new Book();
			book.Index = 136;
			book.FileName = "vin10t.nrf.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/विनयविनिच्छय-उत्तरविनिच्छय";
			book.ShortNavPath = "वि॰ पि॰/विनयविनिच्छय-उत्तरविनिच्छय";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			book.Works = Works(VinayaTikaFolder,
				("विनयविनिच्छयो", "vin10t_1"),
				("उत्तरविनिच्छयो", "vin10t_2"));
			bookList.Add(book);

			book = new Book();
			book.Index = 137;
			book.FileName = "vin11t.nrf.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/विनयविनिच्छय-टीका";
			book.ShortNavPath = "वि॰ पि॰/विनयविनिच्छय-टीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			book.Works = Works(VinayaTikaFolder,
				("विनयविनिच्छय-टीका", "vin11t_1"),
				("उत्तरविनिच्छय-टीका", "vin11t_2"));
			bookList.Add(book);

			book = new Book();
			book.Index = 138;
			book.FileName = "vin12t.nrf.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/पाचित्यादियोजनापाळि";
			book.ShortNavPath = "वि॰ पि॰/पाचित्यादियोजनापाळि";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			bookList.Add(book);

			book = new Book();
			book.Index = 139;
			book.FileName = "vin13t.nrf.xml";
			book.LongNavPath = "टीका/विनयपिटक (टीका)/खुद्दसिक्खा-मूलसिक्खा";
			book.ShortNavPath = "वि॰ पि॰/खुद्दसिक्खा-मूलसिक्खा";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Vinaya;
			book.Works = Works(VinayaTikaFolder,
				("खुद्दसिक्खा", "vin13t_1"),
				("खुद्दसिक्खा-पुराणटीका", "vin13t_2"),
				("खुद्दसिक्खा-अभिनवटीका", "vin13t_3"),
				("मूलसिक्खा", "vin13t_4"),
				("मूलसिक्खा-टीका", "vin13t_5"));
			bookList.Add(book);

			book = new Book();
			book.Index = 140;
			book.FileName = "abh01t.tik.xml";
			book.LongNavPath = "टीका/अभिधम्म पिटक (टीका)/धम्मसङ्गणी-मूलटीका";
			book.ShortNavPath = "अभि॰ पि॰/धम्मसङ्गणी-मूलटीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,intro,kanda,section";
			bookList.Add(book);

			book = new Book();
			book.Index = 141;
			book.FileName = "abh02t.tik.xml";
			book.LongNavPath = "टीका/अभिधम्म पिटक (टीका)/विभङ्ग-मूलटीका";
			book.ShortNavPath = "अभि॰ पि॰/विभङ्ग-मूलटीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,vibhanga";
			bookList.Add(book);

			book = new Book();
			book.Index = 142;
			book.FileName = "abh03t.tik.xml";
			book.LongNavPath = "टीका/अभिधम्म पिटक (टीका)/पञ्चपकरण-मूलटीका";
			book.ShortNavPath = "अभि॰ पि॰/पञ्चपकरण-मूलटीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,intro,matika,naya,niddesa,pannatti,vagga,yamaka,vara,tika,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 143;
			book.FileName = "abh04t.nrf.xml";
			book.LongNavPath = "टीका/अभिधम्म पिटक (टीका)/धम्मसङ्गणी-अनुटीका";
			book.ShortNavPath = "अभि॰ पि॰/धम्मसङ्गणी-अनुटीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,intro,kanda,section";
			bookList.Add(book);

			book = new Book();
			book.Index = 144;
			book.FileName = "abh05t.nrf.xml";
			book.LongNavPath = "टीका/अभिधम्म पिटक (टीका)/पञ्चपकरण-अनुटीका";
			book.ShortNavPath = "अभि॰ पि॰/पञ्चपकरण-अनुटीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Abhidhamma;
			book.ChapterListTypes = "book,intro,matika,naya,niddesa,pannatti,vagga,yamaka,vara,tika,chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 145;
			book.FileName = "abh06t.nrf.xml";
			book.LongNavPath = "टीका/अभिधम्म पिटक (टीका)/अभिधम्मावतारो-नामरूपपरिच्छेदो";
			book.ShortNavPath = "अभि॰ पि॰/अभिधम्मावतारो-नामरूपपरिच्छेदो";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Abhidhamma;
			// Each work in the file is a book div (VipassanaTech/tipitaka-xml#3412), listed by its title (#1065).
			book.ChapterListTypes = "book";
			bookList.Add(book);

			book = new Book();
			book.Index = 146;
			book.FileName = "abh07t.nrf.xml";
			book.LongNavPath = "टीका/अभिधम्म पिटक (टीका)/अभिधम्मत्थसङ्गहो";
			book.ShortNavPath = "अभि॰ पि॰/अभिधम्मत्थसङ्गहो";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Abhidhamma;
			bookList.Add(book);

			book = new Book();
			book.Index = 147;
			book.FileName = "abh08t.nrf.xml";
			book.LongNavPath = "टीका/अभिधम्म पिटक (टीका)/अभिधम्मावतार-पुराणटीका";
			book.ShortNavPath = "अभि॰ पि॰/अभिधम्मावतार-पुराणटीका";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Abhidhamma;
			bookList.Add(book);

			book = new Book();
			book.Index = 148;
			book.FileName = "abh09t.nrf.xml";
			book.LongNavPath = "टीका/अभिधम्म पिटक (टीका)/अभिधम्ममातिकापाळि";
			book.ShortNavPath = "अभि॰ पि॰/अभिधम्ममातिकापाळि";
			book.Matn = CommentaryLevel.Tika;
			book.Pitaka = Pitaka.Abhidhamma;
			// Each work in the file is a book div (VipassanaTech/tipitaka-xml#3412), listed by its title (#1065).
			book.ChapterListTypes = "book";
			bookList.Add(book);

			book = new Book();
			book.Index = 149;
			book.FileName = "e0101n.mul.xml";
			book.LongNavPath = "अञ्‍ञ/विसुद्धिमग्ग/विसुद्धिमग्ग-१";
			book.ShortNavPath = "विसुद्धिमग्ग/विसुद्धिमग्ग-१";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 150;
			book.FileName = "e0102n.mul.xml";
			book.LongNavPath = "अञ्‍ञ/विसुद्धिमग्ग/विसुद्धिमग्ग-२";
			book.ShortNavPath = "विसुद्धिमग्ग/विसुद्धिमग्ग-२";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 151;
			book.FileName = "e0103n.att.xml";
			book.LongNavPath = "अञ्‍ञ/विसुद्धिमग्ग/विसुद्धिमग्ग-महाटीका-१";
			book.ShortNavPath = "विसुद्धिमग्ग/विसुद्धिमग्ग-महाटीका-१";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 152;
			book.FileName = "e0104n.att.xml";
			book.LongNavPath = "अञ्‍ञ/विसुद्धिमग्ग/विसुद्धिमग्ग-महाटीका-२";
			book.ShortNavPath = "विसुद्धिमग्ग/विसुद्धिमग्ग-महाटीका-२";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 153;
			book.FileName = "e0105n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/विसुद्धिमग्ग/विसुद्धिमग्ग-निदानकथा";
			book.ShortNavPath = "विसुद्धिमग्ग/विसुद्धिमग्ग-निदानकथा";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 154;
			book.FileName = "e0901n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/संगायन-पुच्छा विस्सज्‍जना/दीघनिकाय (पु-वि)";
			book.ShortNavPath = "संगायन-पुच्छा विस्सज्‍जना/दीघनिकाय (पु-वि)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 155;
			book.FileName = "e0902n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/संगायन-पुच्छा विस्सज्‍जना/मज्झिमनिकाय (पु-वि)";
			book.ShortNavPath = "संगायन-पुच्छा विस्सज्‍जना/मज्झिमनिकाय (पु-वि)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 156;
			book.FileName = "e0903n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/संगायन-पुच्छा विस्सज्‍जना/संयुत्तनिकाय (पु-वि)";
			book.ShortNavPath = "संगायन-पुच्छा विस्सज्‍जना/संयुत्तनिकाय (पु-वि)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 157;
			book.FileName = "e0904n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/संगायन-पुच्छा विस्सज्‍जना/अङ्गुत्तरनिकाय (पु-वि)";
			book.ShortNavPath = "संगायन-पुच्छा विस्सज्‍जना/अङ्गुत्तरनिकाय (पु-वि)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 158;
			book.FileName = "e0905n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/संगायन-पुच्छा विस्सज्‍जना/विनयपिटक (पु-वि)";
			book.ShortNavPath = "संगायन-पुच्छा विस्सज्‍जना/विनयपिटक (पु-वि)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 159;
			book.FileName = "e0906n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/संगायन-पुच्छा विस्सज्‍जना/अभिधम्मपिटक (पु-वि)";
			book.ShortNavPath = "संगायन-पुच्छा विस्सज्‍जना/अभिधम्मपिटक (पु-वि)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 160;
			book.FileName = "e0907n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/संगायन-पुच्छा विस्सज्‍जना/अट्ठकथा (पु-वि)";
			book.ShortNavPath = "संगायन-पुच्छा विस्सज्‍जना/अट्ठकथा (पु-वि)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 161;
			book.FileName = "e0201n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/लेडी सयाडो गन्थ-सङ्गहो/निरुत्तिदीपनी";
			book.ShortNavPath = "लेडी सयाडो/निरुत्तिदीपनी";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 162;
			book.FileName = "e0301n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/लेडी सयाडो गन्थ-सङ्गहो/परमत्थदीपनी सङ्गहमहाटीकापाठ";
			book.ShortNavPath = "लेडी सयाडो/परमत्थदीपनी सङ्गहमहाटीकापाठ";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 163;
			book.FileName = "e0401n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/लेडी सयाडो गन्थ-सङ्गहो/अनुदीपनीपाठ";
			book.ShortNavPath = "लेडी सयाडो/अनुदीपनीपाठ";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 164;
			book.FileName = "e0501n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/लेडी सयाडो गन्थ-सङ्गहो/पट्ठानुद्देसदीपनीपाठ";
			book.ShortNavPath = "लेडी सयाडो/पट्ठानुद्देसदीपनीपाठ";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 165;
			book.FileName = "e0601n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/बुद्ध-वन्दना गन्थ-सङ्गहो/नमक्‍कारटीका";
			book.ShortNavPath = "बुद्ध-वन्दना/नमक्‍कारटीका";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 166;
			book.FileName = "e0602n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/बुद्ध-वन्दना गन्थ-सङ्गहो/महापणामपाठ";
			book.ShortNavPath = "बुद्ध-वन्दना/महापणामपाठ";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 167;
			book.FileName = "e0603n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/बुद्ध-वन्दना गन्थ-सङ्गहो/लक्खणातो बुद्धथोमनागाथा";
			book.ShortNavPath = "बुद्ध-वन्दना/लक्खणातो बुद्धथोमनागाथा";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 168;
			book.FileName = "e0604n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/बुद्ध-वन्दना गन्थ-सङ्गहो/सुतवन्दना";
			book.ShortNavPath = "बुद्ध-वन्दना/सुतवन्दना";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 169;
			book.FileName = "e0605n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/बुद्ध-वन्दना गन्थ-सङ्गहो/जिनालङ्कार";
			book.ShortNavPath = "बुद्ध-वन्दना/जिनालङ्कार";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 170;
			book.FileName = "e0606n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/बुद्ध-वन्दना गन्थ-सङ्गहो/कमलाञ्‍जलि";
			book.ShortNavPath = "बुद्ध-वन्दना/कमलाञ्‍जलि";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 171;
			book.FileName = "e0607n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/बुद्ध-वन्दना गन्थ-सङ्गहो/पज्‍जमधु";
			book.ShortNavPath = "बुद्ध-वन्दना/पज्‍जमधु";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 172;
			book.FileName = "e0608n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/बुद्ध-वन्दना गन्थ-सङ्गहो/बुद्धगुणगाथावली";
			book.ShortNavPath = "बुद्ध-वन्दना/बुद्धगुणगाथावली";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 173;
			book.FileName = "e0701n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/वंस-गन्थ-सङ्गहो/चूळगन्थवंस";
			book.ShortNavPath = "वंस/चूळगन्थवंस";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 174;
			book.FileName = "e0702n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/वंस-गन्थ-सङ्गहो/सासनवंस";
			book.ShortNavPath = "वंस/सासनवंस";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 175;
			book.FileName = "e0703n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/वंस-गन्थ-सङ्गहो/महावंस";
			book.ShortNavPath = "वंस/महावंस";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 176;
			book.FileName = "e0801n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/मोग्गल्‍लानब्याकरणं";
			book.ShortNavPath = "ब्याकरण/मोग्गल्‍लानब्याकरणं";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 177;
			book.FileName = "e0802n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/कच्‍चायनब्याकरणं";
			book.ShortNavPath = "ब्याकरण/कच्‍चायनब्याकरणं";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 178;
			book.FileName = "e0803n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/सद्दनीतिप्पकरणं (पदमाला)";
			book.ShortNavPath = "ब्याकरण/सद्दनीतिप्पकरणं (पदमाला)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 179;
			book.FileName = "e0804n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/सद्दनीतिप्पकरणं (धातुमाला)";
			book.ShortNavPath = "ब्याकरण/सद्दनीतिप्पकरणं (धातुमाला)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 180;
			book.FileName = "e0805n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/पदरूपसिद्धि";
			book.ShortNavPath = "ब्याकरण/पदरूपसिद्धि";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 181;
			book.FileName = "e0806n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/मोग्गल्‍लानपञ्‍चिकाटीका";
			book.ShortNavPath = "ब्याकरण/मोग्गल्‍लानपञ्‍चिकाटीका";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 182;
			book.FileName = "e0807n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/पयोगसिद्धिपाठ";
			book.ShortNavPath = "ब्याकरण/पयोगसिद्धिपाठ";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 183;
			book.FileName = "e0808n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/वुत्तोदयपाठ";
			book.ShortNavPath = "ब्याकरण/वुत्तोदयपाठ";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 184;
			book.FileName = "e0809n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/अभिधानप्पदीपिकापाठ";
			book.ShortNavPath = "ब्याकरण/अभिधानप्पदीपिकापाठ";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 185;
			book.FileName = "e0810n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/अभिधानप्पदीपिकाटीका";
			book.ShortNavPath = "ब्याकरण/अभिधानप्पदीपिकाटीका";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 186;
			book.FileName = "e0811n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/सुबोधालङ्कारपाठ";
			book.ShortNavPath = "ब्याकरण/सुबोधालङ्कारपाठ";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 187;
			book.FileName = "e0812n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/सुबोधालङ्कारटीका";
			book.ShortNavPath = "ब्याकरण/सुबोधालङ्कारटीका";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 188;
			book.FileName = "e0813n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/बालावतार गण्ठिपदत्थविनिच्छयसार";
			book.ShortNavPath = "ब्याकरण/बालावतार गण्ठिपदत्थविनिच्छयसार";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			// Both volumes, with a chapter div per kaṇḍa (VipassanaTech/tipitaka-xml#3413).
			book.ChapterListTypes = "chapter";
			bookList.Add(book);

			book = new Book();
			book.Index = 189;
			book.FileName = "e1001n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/नीति-गन्थ-सङ्गहो/कविदप्पणनीति";
			book.ShortNavPath = "नीति/कविदप्पणनीति";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 190;
			book.FileName = "e1002n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/नीति-गन्थ-सङ्गहो/नीतिमञ्‍जरी";
			book.ShortNavPath = "नीति/नीतिमञ्‍जरी";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 191;
			book.FileName = "e1003n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/नीति-गन्थ-सङ्गहो/धम्मनीति";
			book.ShortNavPath = "नीति/धम्मनीति";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 192;
			book.FileName = "e1004n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/नीति-गन्थ-सङ्गहो/महारहनीति";
			book.ShortNavPath = "नीति/महारहनीति";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 193;
			book.FileName = "e1005n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/नीति-गन्थ-सङ्गहो/लोकनीति";
			book.ShortNavPath = "नीति/लोकनीति";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 194;
			book.FileName = "e1006n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/नीति-गन्थ-सङ्गहो/सुत्तन्तनीति";
			book.ShortNavPath = "नीति/सुत्तन्तनीति";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 195;
			book.FileName = "e1007n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/नीति-गन्थ-सङ्गहो/सूरस्सतिनीति";
			book.ShortNavPath = "नीति/सूरस्सतिनीति";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 196;
			book.FileName = "e1008n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/नीति-गन्थ-सङ्गहो/चाणक्यनीति";
			book.ShortNavPath = "नीति/चाणक्यनीति";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 197;
			book.FileName = "e1009n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/नीति-गन्थ-सङ्गहो/नरदक्खदीपनी";
			book.ShortNavPath = "नीति/नरदक्खदीपनी";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 198;
			book.FileName = "e1010n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/नीति-गन्थ-सङ्गहो/चतुरारक्खदीपनी";
			book.ShortNavPath = "नीति/चतुरारक्खदीपनी";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 199;
			book.FileName = "e1101n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/पकिण्णक-गन्थ-सङ्गहो/रसवाहिनी";
			book.ShortNavPath = "पकिण्णक/रसवाहिनी";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 200;
			book.FileName = "e1102n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/पकिण्णक-गन्थ-सङ्गहो/सीमविसोधनीपाठ";
			book.ShortNavPath = "पकिण्णक/सीमविसोधनीपाठ";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 201;
			book.FileName = "e1103n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/पकिण्णक-गन्थ-सङ्गहो/वेस्सन्तरगीति";
			book.ShortNavPath = "पकिण्णक/वेस्सन्तरगीति";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 202;
			book.FileName = "e1201n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/मोग्गल्‍लान वुत्तिविवरणपञ्‍चिका";
			book.ShortNavPath = "सिहळ/मोग्गल्‍लान वुत्तिविवरणपञ्‍चिका";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 203;
			book.FileName = "e1202n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/थूपवंस";
			book.ShortNavPath = "सिहळ/थूपवंस";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 204;
			book.FileName = "e1203n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/दाठवंस";
			book.ShortNavPath = "सिहळ/दाठवंस";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 205;
			book.FileName = "e1204n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/धातुपाठविलासिनिया";
			book.ShortNavPath = "सिहळ/धातुपाठविलासिनिया";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 206;
			book.FileName = "e1205n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/धातुवंस";
			book.ShortNavPath = "सिहळ/धातुवंस";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 207;
			book.FileName = "e1206n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/हत्थवनगल्‍लविहारवंस";
			book.ShortNavPath = "सिहळ/हत्थवनगल्‍लविहारवंस";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 208;
			book.FileName = "e1207n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/जिनचरितय";
			book.ShortNavPath = "सिहळ/जिनचरितय";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 209;
			book.FileName = "e1208n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/जिनवंसदीपं";
			book.ShortNavPath = "सिहळ/जिनवंसदीपं";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 210;
			book.FileName = "e1209n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/तेलकटाहगाथा";
			book.ShortNavPath = "सिहळ/तेलकटाहगाथा";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 211;
			book.FileName = "e1210n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/मिलिदटीका";
			book.ShortNavPath = "सिहळ/मिलिदटीका";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 212;
			book.FileName = "e1211n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/पदमञ्‍जरी";
			book.ShortNavPath = "सिहळ/पदमञ्‍जरी";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 213;
			book.FileName = "e1212n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/पदसाधनं";
			book.ShortNavPath = "सिहळ/पदसाधनं";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 214;
			book.FileName = "e1213n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/सद्दबिन्दुपकरणं";
			book.ShortNavPath = "सिहळ/सद्दबिन्दुपकरणं";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 215;
			book.FileName = "e1214n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/कच्‍चायनधातुमञ्‍जुसा";
			book.ShortNavPath = "सिहळ/कच्‍चायनधातुमञ्‍जुसा";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			book = new Book();
			book.Index = 216;
			book.FileName = "e1215n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/सिहळ-गन्थ-सङ्गहो/सामन्तकूटवण्णना";
			book.ShortNavPath = "सिहळ/सामन्तकूटवण्णना";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			// Saddanītippakaraṇaṃ (Suttamālā), added 2026-12 (VipassanaTech/tipitaka-xml#2540). Index 217 at the end of
			// the list: Index is the list position and is stored (open windows, recent books, Assistant sessions, chapter
			// lists), so books are never renumbered. It is shown after the Dhātumālā, beside the other two parts of the
			// Saddanīti (see DisplayAfter).
			book = new Book();
			book.Index = 217;
			book.FileName = "e0814n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/सद्दनीतिप्पकरणं (सुत्तमाला)";
			book.ShortNavPath = "ब्याकरण/सद्दनीतिप्पकरणं (सुत्तमाला)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			// Chakesadhātuvaṃsa, added 2026-12 (VipassanaTech/tipitaka-xml#3420), transcribed from a Myanmar-script
			// print. Index 218 at the end of the list, so it is the last book in the Vaṃsa folder, after the Mahāvaṃsa;
			// no DisplayAfter entry. [fsnow, 2026-12-15] "Wouldn't it go after Mahāvaṃsa by default ?" Its Myanmar
			// page markers stand at the page boundaries, not in footnote position (#1222).
			book = new Book();
			book.Index = 218;
			book.FileName = "e0704n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/वंस-गन्थ-सङ्गहो/छकेसधातुवंस";
			book.ShortNavPath = "वंस/छकेसधातुवंस";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			// Mukhamattadīpanī (Nyāsa), added 2026-12. Index 219 at the end of the list; shown after the Kaccāyana
			// (see DisplayAfter). [fsnow, 2026-12-18] "placed after Kaccāyana in the grammars"
			book = new Book();
			book.Index = 219;
			book.FileName = "e0815n.nrf.xml";
			book.LongNavPath = "अञ्‍ञ/ब्याकरण गन्थ-सङ्गहो/मुखमत्तदीपनी (न्यास)";
			book.ShortNavPath = "ब्याकरण/मुखमत्तदीपनी (न्यास)";
			book.Matn = CommentaryLevel.Other;
			book.Pitaka = Pitaka.Other;
			bookList.Add(book);

			foreach (Book book2 in bookList)
			{
				booksByFile[book2.FileName] = book2;
			}

			AssignDisplayOrder();
		}

		/// <summary>
		/// Tree entries shown somewhere other than their place in the list: key = the entry, value = the entry it is
		/// shown after. An entry is a book's file name, or "file#div id" for one of its works (<see cref="Book.Works"/>).
		/// A book can only be appended to the list (its Index is stored), so this is how a new book takes its proper
		/// place in the tree, and how works from different files are grouped (#1065).
		/// </summary>
		internal static readonly IReadOnlyDictionary<string, string> DisplayAfter = new Dictionary<string, string>
		{
			// Suttamālā goes with the Padamālā (e0803n) and Dhātumālā (e0804n). [fsnow, 2026-12-15] "Exactly there",
			// answering whether it belongs after the Dhātumālā.
			["e0814n.nrf.xml"] = "e0804n.nrf.xml",

			// Mukhamattadīpanī (Nyāsa), the commentary on the Kaccāyana. [fsnow, 2026-12-18] "placed after Kaccāyana in
			// the grammars"
			["e0815n.nrf.xml"] = "e0802n.nrf.xml",

			// The Vinaya ṭīkā folder, in the order agreed for #1065 (2026-12-16): the Samantapāsādikā's ṭīkās, then
			// each other text followed by its commentary and its ṭīkās, so that related works sit together though
			// they are in different files. A reviewer: "related works may be spread across different XML files, but
			// their tree entries should be grouped together."
			["vin06t.nrf.xml"] = "vin02t.tik.xml",
			["vin07t.nrf.xml"] = "vin06t.nrf.xml",
			["vin12t.nrf.xml"] = "vin07t.nrf.xml",
			["vin09t.nrf.xml#vin09t_1"] = "vin04t.nrf.xml#vin04t_3",
			["vin09t.nrf.xml#vin09t_2"] = "vin09t.nrf.xml#vin09t_1",
			["vin08t.nrf.xml"] = "vin05t.nrf.xml",
			["vin11t.nrf.xml#vin11t_1"] = "vin10t.nrf.xml#vin10t_1",
			["vin10t.nrf.xml#vin10t_2"] = "vin11t.nrf.xml#vin11t_1",
			["vin11t.nrf.xml#vin11t_2"] = "vin10t.nrf.xml#vin10t_2",
		};

		/// <summary>
		/// Texts whose paragraph numbers do not each name one place, so a link into them goes by order: key = the file,
		/// value = which of its ¶1s (1 = the first) starts the run that is counted. A link for ¶N opens the page on which
		/// the run's Nth numbered paragraph starts (<see cref="CST.Navigation.LinkLanding.ByOrder"/>, #174), where the
		/// file is the link's only target.
		///
		/// <para>e0802n, the Kaccāyana, holds its rules twice: a list of them before the grammar, then the grammar, both
		/// numbered 1-673 and without divs, so para{N} opens the list. The grammar holds the rules in order, one paragraph
		/// each, and eight of them carry another rule's number [observed, 2026-12-20], so the Nyāsa's rule N is the
		/// grammar's Nth paragraph. [fsnow, 2026-12-20] "I accept your suggestion of "landing by rule order"", and on the
		/// eight: "those 8 numbers might be errors in transcription".</para>
		/// </summary>
		public static readonly IReadOnlyDictionary<string, int> LinkByOrder = new Dictionary<string, int>
		{
			["e0802n.nrf.xml"] = 2,
		};

		/// <summary>
		/// Places whose counterpart in the linked texts is the end of a section: key = "file#section", the innermost
		/// section being read; value = the section whose last numbered paragraph a link opens
		/// (<see cref="CST.Navigation.LinkLanding.EndOf"/>, #1269).
		///
		/// <para>The Moggallāna books number their rules from 1 in each kaṇḍa. Neither commentary covers e0801n's seventh, so
		/// its rule 5 would open the unrelated rule 5 of the sixth; and the numbered closing verses, directly in mog, would
		/// open the first rules of the first kaṇḍa. [fsnow, 2026-12-28] "yes", asked whether both should open the end of
		/// kaṇḍa 6.</para>
		/// </summary>
		public static readonly IReadOnlyDictionary<string, string> LinkToEndOfSection = new Dictionary<string, string>
		{
			["e0801n.nrf.xml#mog_7"] = "mog_6",
			["e0801n.nrf.xml#mog"] = "mog_6",
			["e0806n.nrf.xml#mog"] = "mog_6",
		};

		/// <summary>
		/// Pairs of texts ("file" or "file#div") whose links, in either direction, look for the reader's paragraph number
		/// inside the chapter being read (<see cref="CST.Navigation.LinkLanding.ByChapter"/>, #174): pairs where a number
		/// alone finds the wrong copy, because one text repeats its numbers without divs to tell the copies apart, but whose
		/// <c>rend="chapter"</c> headings are numbered alike.
		///
		/// <para>[observed, 2026-12-21] The Vinayasaṅgaha (vin05t) and the Vinayālaṅkāra-ṭīkā (vin08t) head the same 34
		/// chapters; both restart at ¶1 in chapter 34, and every number they share is in the same chapter in both (241 of
		/// 241). abh06t's Abhidhammāvatāra and abh08t head the same 24 paricchedas, abh08t twice: the purāṇaṭīkā (from ¶8),
		/// then the abhinavaṭīkā (from ¶1), whose closing verses number ¶1-5 a third time. The purāṇaṭīkā numbers 164
		/// paragraphs as ranges ("14-5") and skips numbers, and 146 of the Abhidhammāvatāra's numbers are exact only in the
		/// abhinavaṭīkā, so by number alone a link from the Abhidhammāvatāra often opened the abhinavaṭīkā.</para>
		/// </summary>
		public static readonly IReadOnlyList<(string, string)> LinkByChapter = new List<(string, string)>
		{
			("vin08t.nrf.xml", "vin05t.nrf.xml"),
			("abh08t.nrf.xml", "abh06t.nrf.xml#abh06t_1"),
		};

		/// <summary>
		/// What comments on what: the data the Links menu is worked out from (<see cref="BookLinks"/>, #174). Each entry
		/// is a commentary, the text or texts it comments on, and its name where its level holds more than one text.
		/// A text is a file, or "file#div id" for one work in a file. Which part of a multi-volume base a commentary
		/// covers needs no entry here: it follows from the book div ids, which are the same at every level.
		///
		/// <para>The links the books used to carry (MulaIndex, AtthakathaIndex, TikaIndex) became the first entries.
		/// Inside a book div they now reach the volume holding it, where the old index named one volume for all (AN,
		/// vin02t, abh03a); and s0510m2's Therī-apadāna (kn11) no longer offers s0510a, which covers only the
		/// Thera-apadāna (kn10). Added with them, all measured in docs/research/book-relationships: the DN1 Abhinavaṭīkā, the
		/// Netti-ṭīkā, the Nettivibhāvinī, the Dhammasaṅgaṇī mūlaṭīkā and anuṭīkā, the Pañcapakaraṇa anuṭīkā, the
		/// Vajirabuddhi and the Vimativinodanī, and the Vibhaṅga anuṭīkā as its own work in abh02t.
		/// [fsnow, 2026-12-19] "ok, all 8 of those we want to include", and "yes" to the names, to "Anuṭīkā" for the
		/// fourth level, to the Nettivibhāvinī under Ṭīkā, and to texts that are parts of files.</para>
		/// </summary>
		public static readonly IReadOnlyList<Commentary> Commentaries = new[]
		{
			C("s0101a.att.xml", on: "s0101m.mul.xml"),
			C("s0102a.att.xml", on: "s0102m.mul.xml"),
			C("s0103a.att.xml", on: "s0103m.mul.xml"),
			C("s0201a.att.xml", on: "s0201m.mul.xml"),
			C("s0202a.att.xml", on: "s0202m.mul.xml"),
			C("s0203a.att.xml", on: "s0203m.mul.xml"),
			C("s0301a.att.xml", on: "s0301m.mul.xml"),
			C("s0302a.att.xml", on: "s0302m.mul.xml"),
			C("s0303a.att.xml", on: "s0303m.mul.xml"),
			C("s0304a.att.xml", on: "s0304m.mul.xml"),
			C("s0305a.att.xml", on: "s0305m.mul.xml"),
			C("s0401a.att.xml", on: "s0401m.mul.xml"),
			C("s0402a.att.xml", on: "s0402m1.mul.xml s0402m2.mul.xml s0402m3.mul.xml"),
			C("s0403a.att.xml", on: "s0403m1.mul.xml s0403m2.mul.xml s0403m3.mul.xml"),
			C("s0404a.att.xml", on: "s0404m1.mul.xml s0404m2.mul.xml s0404m3.mul.xml s0404m4.mul.xml"),
			C("s0501a.att.xml", on: "s0501m.mul.xml"),
			C("s0502a.att.xml", on: "s0502m.mul.xml"),
			C("s0503a.att.xml", on: "s0503m.mul.xml"),
			C("s0504a.att.xml", on: "s0504m.mul.xml"),
			C("s0505a.att.xml", on: "s0505m.mul.xml"),
			C("s0506a.att.xml", on: "s0506m.mul.xml"),
			C("s0507a.att.xml", on: "s0507m.mul.xml"),
			C("s0508a1.att.xml", on: "s0508m.mul.xml"),
			C("s0508a2.att.xml", on: "s0508m.mul.xml"),
			C("s0509a.att.xml", on: "s0509m.mul.xml"),
			C("s0510a.att.xml", on: "s0510m1.mul.xml s0510m2.mul.xml"),
			C("s0511a.att.xml", on: "s0511m.mul.xml"),
			C("s0512a.att.xml", on: "s0512m.mul.xml"),
			C("s0513a1.att.xml", on: "s0513m.mul.xml"),
			C("s0513a2.att.xml", on: "s0513m.mul.xml"),
			C("s0513a3.att.xml", on: "s0513m.mul.xml"),
			C("s0513a4.att.xml", on: "s0513m.mul.xml"),
			C("s0514a1.att.xml", on: "s0514m.mul.xml"),
			C("s0514a2.att.xml", on: "s0514m.mul.xml"),
			C("s0514a3.att.xml", on: "s0514m.mul.xml"),
			C("s0515a.att.xml", on: "s0515m.mul.xml"),
			C("s0516a.att.xml", on: "s0516m.mul.xml"),
			C("s0517a.att.xml", on: "s0517m.mul.xml"),
			C("s0519a.att.xml", on: "s0519m.mul.xml"),
			C("s0519t.tik.xml", on: "s0519a.att.xml", name: "Netti-\u1E6D\u012Bk\u0101"),
			// on the Netti itself, not its aṭṭhakathā
			C("s0501t.nrf.xml", on: "s0519m.mul.xml", name: "Nettivibh\u0101vin\u012B"),
			C("vin01a.att.xml", on: "vin01m.mul.xml"),
			C("vin02a1.att.xml", on: "vin02m1.mul.xml"),
			C("vin02a2.att.xml", on: "vin02m2.mul.xml"),
			C("vin02a3.att.xml", on: "vin02m3.mul.xml"),
			C("vin02a4.att.xml", on: "vin02m4.mul.xml"),
			C("abh01a.att.xml", on: "abh01m.mul.xml"),
			// Dhammasaṅgaṇī mūlaṭīkā
			C("abh01t.tik.xml", on: "abh01a.att.xml"),
			// Dhammasaṅgaṇī anuṭīkā, on the mūlaṭīkā
			C("abh04t.nrf.xml", on: "abh01t.tik.xml", level: LinkLevel.Anutika),
			C("abh02a.att.xml", on: "abh02m.mul.xml"),
			C("abh03a.att.xml", on: "abh03m1.mul.xml abh03m2.mul.xml abh03m3.mul.xml abh03m4.mul.xml abh03m5.mul.xml abh03m6.mul.xml abh03m7.mul.xml abh03m8.mul.xml abh03m9.mul.xml abh03m10.mul.xml abh03m11.mul.xml"),
			C("s0101t.tik.xml", on: "s0101a.att.xml", name: "L\u012Bnatthappak\u0101san\u0101"),
			// DN1 Abhinavaṭīkā, in two files: ¶1-149 and ¶150-559.
			C("s0104t.nrf.xml s0105t.nrf.xml", on: "s0101a.att.xml", name: "Abhinava\u1E6D\u012Bk\u0101"),
			C("s0102t.tik.xml", on: "s0102a.att.xml"),
			C("s0103t.tik.xml", on: "s0103a.att.xml"),
			C("s0201t.tik.xml", on: "s0201a.att.xml"),
			C("s0202t.tik.xml", on: "s0202a.att.xml"),
			C("s0203t.tik.xml", on: "s0203a.att.xml"),
			C("s0301t.tik.xml", on: "s0301a.att.xml"),
			C("s0302t.tik.xml", on: "s0302a.att.xml"),
			C("s0303t.tik.xml", on: "s0303a.att.xml"),
			C("s0304t.tik.xml", on: "s0304a.att.xml"),
			C("s0305t.tik.xml", on: "s0305a.att.xml"),
			C("s0401t.tik.xml", on: "s0401a.att.xml"),
			C("s0402t.tik.xml", on: "s0402a.att.xml"),
			C("s0403t.tik.xml", on: "s0403a.att.xml"),
			C("s0404t.tik.xml", on: "s0404a.att.xml"),
			// the Sāratthadīpanī on the Pārājika aṭṭhakathā, in two files
			C("vin01t1.tik.xml vin01t2.tik.xml", on: "vin01a.att.xml", name: "S\u0101ratthad\u012Bpan\u012B"),
			// its book divs vin2-vin5 are the four aṭṭhakathā volumes
			C("vin02t.tik.xml", on: "vin02a1.att.xml vin02a2.att.xml vin02a3.att.xml vin02a4.att.xml", name: "S\u0101ratthad\u012Bpan\u012B"),
			C("vin06t.nrf.xml", on: "vin01a.att.xml vin02a1.att.xml vin02a2.att.xml vin02a3.att.xml vin02a4.att.xml", name: "Vajirabuddhi"),
			C("vin07t.nrf.xml", on: "vin01a.att.xml vin02a1.att.xml vin02a2.att.xml vin02a3.att.xml vin02a4.att.xml", name: "Vimativinodan\u012B"),
			// abh02t holds two works: the Vibhaṅga mūlaṭīkā (abh2) and its anuṭīkā (abh2a)
			C("abh02t.tik.xml#abh2", on: "abh02a.att.xml"),
			C("abh02t.tik.xml#abh2a", on: "abh02t.tik.xml#abh2", level: LinkLevel.Anutika),
			C("abh03t.tik.xml", on: "abh03a.att.xml"),
			// Pañcapakaraṇa anuṭīkā, on the mūlaṭīkā
			C("abh05t.nrf.xml", on: "abh03t.tik.xml", level: LinkLevel.Anutika),
			// ---- Texts outside the canon's mūla, aṭṭhakathā and ṭīkā sequence (#174, the "islands"). Each is shown by
			// its name alone (LinkLevel.Other); the names are the tree's, in Latin transliteration. A base text is named
			// with T before the commentaries on it, which also sets the menu's order. Each pair was measured by
			// matching ṭīkā lemmas against the base paragraph of the same number (docs/research/book-relationships).
			// Not linked: the Abhidhammatthasaṅgaha and its Vibhāvinī share abh07t without book divs, so they cannot be
			// linked to each other; the Visuddhimagga-nidānakathā (e0105n) is a separate work.
			T("e0101n.mul.xml e0102n.mul.xml", "Visuddhimagga"),
			Other("e0103n.att.xml e0104n.att.xml", on: "e0101n.mul.xml e0102n.mul.xml", "Visuddhimagga-mah\u0101\u1E6D\u012Bk\u0101"),
			// Moggallāna: the rules with their vutti, the pañcikā on them, and the ṭīkā on the pañcikā (#1269). All three have
			// the divs mog and mog_1 to mog_6 (the kaṇḍas), and a paragraph's number is its rule's, from 1 in each kaṇḍa.
			T("e0801n.nrf.xml", "Moggall\u0101naby\u0101kara\u1E47a"),
			Other("e1201n.nrf.xml", on: "e0801n.nrf.xml", "Moggall\u0101na Vuttivivara\u1E47apa\u00F1cik\u0101"),
			Other("e0806n.nrf.xml", on: "e1201n.nrf.xml", "Moggall\u0101napa\u00F1cik\u0101-\u1E6D\u012Bk\u0101"),
			T("e0811n.nrf.xml", "Subodh\u0101la\u1E45k\u0101ra"),
			Other("e0812n.nrf.xml", on: "e0811n.nrf.xml", "Subodh\u0101la\u1E45k\u0101ra-\u1E6D\u012Bk\u0101"),
			T("e0802n.nrf.xml", "Kacc\u0101yana"),
			Other("e0815n.nrf.xml", on: "e0802n.nrf.xml", "Mukhamattad\u012Bpan\u012B (Ny\u0101sa)"),
			// Numbered by rule within each kaṇḍa in the pātimokkhas, not at all in the aṭṭhakathā and the purāṇaṭīkā, and
			// only in its closing verses in the abhinavaṭīkā: no ¶ landings, only shared sections or the work's start.
			T("vin04t.nrf.xml#vin04t_1", "Bhikkhup\u0101timokkha", byNumber: false),
			T("vin04t.nrf.xml#vin04t_2", "Bhikkhun\u012Bp\u0101timokkha", byNumber: false),
			Other("vin04t.nrf.xml#vin04t_3", on: "vin04t.nrf.xml#vin04t_1 vin04t.nrf.xml#vin04t_2", "Ka\u1E45kh\u0101vitara\u1E47\u012B-a\u1E6D\u1E6Dhakath\u0101", byNumber: false),
			Other("vin09t.nrf.xml#vin09t_1", on: "vin04t.nrf.xml#vin04t_3", "Ka\u1E45kh\u0101vitara\u1E47\u012B-pur\u0101\u1E47a\u1E6D\u012Bk\u0101", byNumber: false),
			Other("vin09t.nrf.xml#vin09t_2", on: "vin04t.nrf.xml#vin04t_3", "Ka\u1E45kh\u0101vitara\u1E47\u012B-abhinava\u1E6D\u012Bk\u0101", byNumber: false),
			T("vin05t.nrf.xml", "Vinayasa\u1E45gaha-a\u1E6D\u1E6Dhakath\u0101"),
			Other("vin08t.nrf.xml", on: "vin05t.nrf.xml", "Vinay\u0101la\u1E45k\u0101ra-\u1E6D\u012Bk\u0101"),
			T("vin10t.nrf.xml#vin10t_1", "Vinayavinicchaya"),
			Other("vin11t.nrf.xml#vin11t_1", on: "vin10t.nrf.xml#vin10t_1", "Vinayavinicchaya-\u1E6D\u012Bk\u0101"),
			T("vin10t.nrf.xml#vin10t_2", "Uttaravinicchaya"),
			Other("vin11t.nrf.xml#vin11t_2", on: "vin10t.nrf.xml#vin10t_2", "Uttaravinicchaya-\u1E6D\u012Bk\u0101"),
			T("vin13t.nrf.xml#vin13t_1", "Khuddasikkh\u0101"),
			Other("vin13t.nrf.xml#vin13t_2", on: "vin13t.nrf.xml#vin13t_1", "Khuddasikkh\u0101-pur\u0101\u1E47a\u1E6D\u012Bk\u0101"),
			Other("vin13t.nrf.xml#vin13t_3", on: "vin13t.nrf.xml#vin13t_1", "Khuddasikkh\u0101-abhinava\u1E6D\u012Bk\u0101"),
			T("vin13t.nrf.xml#vin13t_4", "M\u016Blasikkh\u0101"),
			Other("vin13t.nrf.xml#vin13t_5", on: "vin13t.nrf.xml#vin13t_4", "M\u016Blasikkh\u0101-\u1E6D\u012Bk\u0101"),
			// abh08t holds the purāṇaṭīkā and, after it, the abhinavaṭīkā, without book divs: one entry, by the tree's name.
			T("abh06t.nrf.xml#abh06t_1", "Abhidhamm\u0101vat\u0101ra"),
			Other("abh08t.nrf.xml", on: "abh06t.nrf.xml#abh06t_1", "Abhidhamm\u0101vat\u0101ra-pur\u0101\u1E47a\u1E6D\u012Bk\u0101"),
			T("e0809n.nrf.xml", "Abhidh\u0101nappad\u012Bpik\u0101"),
			Other("e0810n.nrf.xml", on: "e0809n.nrf.xml", "Abhidh\u0101nappad\u012Bpik\u0101-\u1E6D\u012Bk\u0101"),
			// The Milindaṭīkā numbers 19 paragraphs, the Milindapañha restarts in each vagga: no ¶ landings.
			T("s0518m.nrf.xml", "Milindapa\u00F1ha", byNumber: false),
			Other("e1210n.nrf.xml", on: "s0518m.nrf.xml", "Milinda\u1E6D\u012Bk\u0101", byNumber: false),
			// abh07t is linked as a whole, opening at its start, which is the Saṅgaha; the Paramatthadīpanī's ¶ numbers
			// do not follow abh07t's (lemma hit rate 9% against a control of 11%).
			T("abh07t.nrf.xml", "Abhidhammatthasa\u1E45gaha", byNumber: false),
			Other("e0301n.nrf.xml", on: "abh07t.nrf.xml", "Paramatthad\u012Bpan\u012B (Sa\u1E45gahamah\u0101\u1E6D\u012Bk\u0101)", byNumber: false),
			T("abh09t.nrf.xml#abh09t_1", "Abhidhammam\u0101tik\u0101"),
			Other("abh09t.nrf.xml#abh09t_2", on: "abh09t.nrf.xml#abh09t_1", "Mohavicchedan\u012B"),
		};

		// A commentary: its text or texts and what it comments on, each a space-separated list of files or "file#div".
		private static Commentary C(string texts, string on, string? name = null, LinkLevel? level = null) =>
			new(Split(texts), Split(on), name, level);

		// A text outside the canon's levels (LinkLevel.Other), shown by its name alone.
		private static Commentary Other(string texts, string on, string name, bool byNumber = true) =>
			new(Split(texts), Split(on), name, LinkLevel.Other, byNumber);

		// The name of a base text at LinkLevel.Other, which comments on nothing in the data.
		private static Commentary T(string texts, string name, bool byNumber = true) =>
			new(Split(texts), Array.Empty<LinkText>(), name, LinkLevel.Other, byNumber);

		private static LinkText[] Split(string list) =>
			list.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(LinkText.Parse).ToArray();

		private const string VinayaTikaFolder = "टीका/विनयपिटक (टीका)";

		private static BookWork[] Works(string folder, params (string Title, string DivId)[] works) =>
			works.Select(w => new BookWork(folder + "/" + w.Title, w.DivId)).ToArray();

		private void AssignDisplayOrder()
		{
			var entries = bookList.SelectMany(BookEntry.Of).ToList();
			var byKey = new Dictionary<string, BookEntry>();
			foreach (var e in entries)
				if (!byKey.TryAdd(e.Key, e))
					throw new InvalidOperationException($"Two tree entries are named {e.Key}");

			var following = new Dictionary<string, List<BookEntry>>();
			foreach (var (key, after) in DisplayAfter)
			{
				if (!byKey.ContainsKey(key))
					throw new InvalidOperationException($"DisplayAfter: {key} is not a tree entry");
				if (!byKey.ContainsKey(after))
					throw new InvalidOperationException($"DisplayAfter: {key} follows {after}, which is not a tree entry");
				if (!following.TryGetValue(after, out var list))
					following[after] = list = new List<BookEntry>();
				list.Add(byKey[key]);
			}
			foreach (var list in following.Values)
				list.Sort((a, b) => entries.IndexOf(a).CompareTo(entries.IndexOf(b)));

			var placed = new List<BookEntry>(entries.Count);
			void Place(BookEntry e)
			{
				placed.Add(e);
				if (following.TryGetValue(e.Key, out var after))
					foreach (var f in after)
						Place(f);
			}
			foreach (var e in entries)
				if (!DisplayAfter.ContainsKey(e.Key))
					Place(e);
			if (placed.Count != entries.Count)
				throw new InvalidOperationException("DisplayAfter: an entry follows an entry that is never placed");

			treeEntries = placed;
			// A book is listed where its first entry is shown.
			displayList = placed.Select(e => e.Book).Distinct().ToList();
			for (int i = 0; i < displayList.Count; i++)
				displayList[i].DisplayOrder = i;

			foreach (var same in displayList.GroupBy(b => b.TitleOf(null)).Where(g => g.Count() > 1))
				foreach (var b in same)
					b.SharesTitle = true;
		}

		private List<BookEntry> treeEntries = null!;

		/// <summary>The entries of the book tree, in the order it shows them: one per book, or one per work for a
		/// book whose file holds several (#1065).</summary>
		public IReadOnlyList<BookEntry> TreeEntries => treeEntries;

		private List<Book> displayList = null!;

		/// <summary>The books in the order the book tree shows them. Enumerating Books itself gives Index order.</summary>
		public IReadOnlyList<Book> InDisplayOrder => displayList;

		public BitArray MulaBits
		{
			get { return mulaBits; }
			private set { mulaBits = value; }
		}
		private BitArray mulaBits = null!;

		public BitArray AtthaBits
		{
			get { return atthaBits; }
			private set { atthaBits = value; }
		}
		private BitArray atthaBits = null!;

		public BitArray TikaBits
		{
			get { return tikaBits; }
			private set { tikaBits = value; }
		}
		private BitArray tikaBits = null!;

		public BitArray SuttaBits
		{
			get { return suttaBits; }
			private set { suttaBits = value; }
		}
		private BitArray suttaBits = null!;

		public BitArray VinayaBits
		{
			get { return vinayaBits; }
			private set { vinayaBits = value; }
		}
		private BitArray vinayaBits = null!;

		public BitArray AbhiBits
		{
			get { return abhiBits; }
			private set { abhiBits = value; }
		}
		private BitArray abhiBits = null!;

		public BitArray OtherBits
		{
			get { return otherBits; }
			private set { otherBits = value; }
		}
		private BitArray otherBits = null!;


		private void CalculateBitArrays()
		{
			mulaBits = new BitArray(bookList.Count);
			atthaBits = new BitArray(bookList.Count);
			tikaBits = new BitArray(bookList.Count);
			suttaBits = new BitArray(bookList.Count);
			vinayaBits = new BitArray(bookList.Count);
			abhiBits = new BitArray(bookList.Count);
			otherBits = new BitArray(bookList.Count);

			int i = 0;
			foreach (Book book in bookList)
			{
				if (book.Matn == CommentaryLevel.Mula)
					mulaBits[i] = true;
				else if (book.Matn == CommentaryLevel.Atthakatha)
					atthaBits[i] = true;
				else if (book.Matn == CommentaryLevel.Tika)
					tikaBits[i] = true;

				if (book.Pitaka == Pitaka.Sutta)
					suttaBits[i] = true;
				else if (book.Pitaka == Pitaka.Vinaya)
					vinayaBits[i] = true;
				else if (book.Pitaka == Pitaka.Abhidhamma)
					abhiBits[i] = true;
				else if (book.Pitaka == Pitaka.Other)
					otherBits[i] = true;

				i++;
			}
		}

		public Book this[int index]
		{
			get
			{
				return bookList[index];
			}
		}

		public Book this[string file]
		{
			get
			{
				return booksByFile[file];
			}
		}

		public int Count
		{
			get
			{
				return bookList.Count;
			}
		}
	}

	public enum Pitaka
	{
		Vinaya,
		Sutta,
		Abhidhamma,
		Other
	}

	public enum CommentaryLevel
	{
		Mula,
		Atthakatha,
		Tika,
		Other
	}

	public enum BookType
	{
		Whole,
		Multi,
		Split,
		Unknown
	}
}
