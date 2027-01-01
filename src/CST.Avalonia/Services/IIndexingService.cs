using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CST.Lucene;
using Lucene.Net.Index;

namespace CST.Avalonia.Services
{
    public interface IIndexingService
    {
        Task<bool> IsIndexValidAsync();
        Task BuildIndexAsync(IProgress<IndexingProgress> progress);
        Task UpdateIndexAsync(List<int> changedBooks, IProgress<IndexingProgress> progress);
        Task OptimizeIndexAsync();
        string IndexDirectory { get; }
        Task InitializeAsync();

        /// <summary>
        /// Whether any <see cref="BuildIndexAsync"/> since the app started has indexed books. Searches run before it
        /// finished saw the index as it was, so a caller can re-run what it restored. (#1049) Any, not the last: at
        /// startup an update of the texts builds the index, then the index check runs a build that finds nothing.
        /// </summary>
        bool HasIndexedBooks { get; }

        /// <summary>
        /// Returns a reference-counted, up-to-date <see cref="DirectoryReader"/> for highlighting, or null
        /// if none is available. The caller MUST release it with <c>DecRef()</c> in a finally. The reader is
        /// refreshed when the index changes, so it never serves stale term vectors after a re-index (SRCH-6).
        /// </summary>
        DirectoryReader? GetIndexReader();

        /// <summary>
        /// Raised just before the index files are deleted for a rebuild from scratch (an IPE-version change or a
        /// corrupt index). Anything holding a reader must release it here: on Windows an open reader's files
        /// cannot be deleted, and the rebuild then fails writing over them. (#1054)
        /// </summary>
        event EventHandler? IndexResetting;
    }
}