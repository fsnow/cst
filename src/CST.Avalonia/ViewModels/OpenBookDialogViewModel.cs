using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Threading;
using CST.Avalonia.Commands;
using CST.Avalonia.Models;
using CST.Avalonia.Services;
using CST.Avalonia.ViewModels.Dock;
using CST.Conversion;
using CstBook = CST.Book;
using Microsoft.Extensions.Logging;
using ReactiveUI;

namespace CST.Avalonia.ViewModels;

/// <summary>
/// ViewModel for the Open Book dialog - replacement for FormSelectBook
/// Provides hierarchical tree navigation of the Pāli texts with state persistence
/// </summary>
public class OpenBookDialogViewModel : ReactiveTool, IDisposable
{
    private readonly ILocalizationService _localizationService;
    private readonly IScriptService _scriptService;
    private readonly IFontService _fontService;
    private readonly IApplicationStateService _stateService;
    private readonly TreeStateService _treeStateService;
    private readonly ILogger<OpenBookDialogViewModel> _logger;

    public OpenBookDialogViewModel(
        ILocalizationService localizationService,
        IScriptService scriptService,
        IFontService fontService,
        IApplicationStateService stateService,
        TreeStateService treeStateService,
        ILogger<OpenBookDialogViewModel> logger)
    {
        _localizationService = localizationService;
        _scriptService = scriptService;
        _fontService = fontService;
        _stateService = stateService;
        _treeStateService = treeStateService;
        _logger = logger;

        // Configure Dock properties
        Id = "OpenBookTool";
        Title = "Open a Book";
        CanPin = false;     // Prevent pinning (vertical text issues)
        CanClose = false;   // Keep book tree always available
        CanFloat = true;    // Allow floating to separate window
        CanDrag = true;     // Allow dragging

        BookTree = new ObservableCollection<BookTreeNode>();
        SelectedNodes = new ObservableCollection<BookTreeNode>();

        // Initialize commands
        OpenBookCommand = new SimpleCommand<BookTreeNode>(OpenBook, CanOpenBook);
        RefreshCommand = new SimpleCommand(async () => await RefreshTreeAsync());
        ExpandAllCommand = new SimpleCommand(ExpandAll);
        CollapseAllCommand = new SimpleCommand(CollapseAll);
        CloseCommand = new SimpleCommand(Close);

        // Subscribe to script changes
        _scriptService.ScriptChanged += OnScriptChanged;
        
        // Subscribe to font changes
        _fontService.FontSettingsChanged += OnFontSettingsChanged;

        // Tree initialization is deferred until application state has finished loading; App calls
        // InitializeFromState() once the load settles. See that method and SCRIPT-5. (The old approach
        // was a ctor Task.Delay(100) guess that raced the state load — on a slow load the tree built
        // against empty ExpandedNodeKeys, the restore skipped, and the user's first expand/collapse then
        // clobbered the persisted expansion.)
    }

    // Guards InitializeFromState so the deterministic startup build runs exactly once. Refresh and
    // script-change rebuilds call BuildBookTreeAsync directly and are unaffected.
    private bool _initializeStarted;

    /// <summary>
    /// Deterministic initialization entry point. Called by <c>App.LoadApplicationStateAsync</c> once the
    /// application state load has settled (success or failure), so the tree builds and restores against the
    /// real loaded ExpandedNodeKeys instead of racing a fixed delay. Idempotent; must be called on the UI
    /// thread. (SCRIPT-5)
    /// </summary>
    public void InitializeFromState()
    {
        if (_initializeStarted)
            return;
        _initializeStarted = true;
        _ = InitializeAsync();
    }

    // Properties
    public ObservableCollection<BookTreeNode> BookTree { get; }
    public ObservableCollection<BookTreeNode> SelectedNodes { get; }

    private BookTreeNode? _selectedNode;
    public BookTreeNode? SelectedNode
    {
        get => _selectedNode;
        set
        {
            _selectedNode = value;
            this.RaisePropertyChanged();
            this.RaisePropertyChanged(nameof(SelectedBookInfo));
            ((SimpleCommand<BookTreeNode>)OpenBookCommand).RaiseCanExecuteChanged();
        }
    }

    private string _statusText = "Loading books...";
    public string StatusText
    {
        get => _statusText;
        set
        {
            _statusText = value;
            this.RaisePropertyChanged();
        }
    }

    private int _totalBooks = 0;
    public int TotalBooks
    {
        get => _totalBooks;
        set
        {
            _totalBooks = value;
            this.RaisePropertyChanged();
        }
    }

    private bool _isLoading = true;
    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            _isLoading = value;
            this.RaisePropertyChanged();
        }
    }

    public string SelectedBookInfo
    {
        get
        {
            if (SelectedNode?.CstBook != null)
            {
                var cstBook = SelectedNode.CstBook;
                return $"Selected: {SelectedNode.DisplayName}\n" +
                       $"File: {cstBook.FileName}\n" +
                       $"Collection: {cstBook.Pitaka}\n" +
                       $"Type: {cstBook.Matn}";
            }
            else if (SelectedNode != null)
            {
                return $"Category: {SelectedNode.DisplayName}\n" +
                       $"Contains: {SelectedNode.Children.Count} items";
            }
            return "No selection";
        }
    }

    // Font properties for tree display  
    public string CurrentScriptFontFamily => _fontService.GetScriptFontFamily(_scriptService.CurrentScript) ?? "Helvetica";
    public int CurrentScriptFontSize => _fontService.GetScriptFontSize(_scriptService.CurrentScript);

    // Commands
    public ICommand OpenBookCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ExpandAllCommand { get; }
    public ICommand CollapseAllCommand { get; }
    public ICommand CloseCommand { get; }

    // Events
    /// <summary>A book to open, and the anchor to open it at: a work's div for a work's entry (#1065), else null.</summary>
    public event Action<CstBook, string?>? BookOpenRequested;
    public event Action? CloseRequested;

    // Script properties
    public Script CurrentScript 
    { 
        get => _scriptService.CurrentScript;
        set => _scriptService.CurrentScript = value;
    }
    public IReadOnlyList<Script> AvailableScripts => _scriptService.AvailableScripts;

    // Methods
    private async Task InitializeAsync()
    {
        try
        {
            IsLoading = true;
            StatusText = "Loading book collection...";
            _logger.LogInformation("InitializeAsync started. Current script from ScriptService: {Script}", _scriptService.CurrentScript);

            // Books are loaded automatically via CST.Books.Inst
            await BuildBookTreeAsync();

            StatusText = $"Ready - {TotalBooks} books available";
            _logger.LogInformation("Open Book dialog initialized with {BookCount} books using script {Script}", TotalBooks, _scriptService.CurrentScript);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize Open Book dialog");
            StatusText = "Failed to load books";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task BuildBookTreeAsync()
    {
        // In display order, not Index order: a book appended to the list can be shown elsewhere in its folder. One
        // entry per book, or one per work for a book whose file holds several (#1065).
        var entries = CST.Books.Inst.TreeEntries;
        
        var rootNodes = await Task.Run(() =>
        {
            var nodes = new Dictionary<string, BookTreeNode>();

            // Build tree exactly like FormSelectBook does
            foreach (var entry in entries)
            {
                string[] parts = entry.NavPath.Split('/');
                
                // Add root node if it doesn't exist
                BookTreeNode? node = null;
                if (nodes.TryGetValue(parts[0], out node) == false)
                {
                    node = new BookTreeNode
                    {
                        OriginalDevanagariText = parts[0],
                        DisplayName = GetNodeText(parts[0]),
                        FullPath = parts[0],
                        Level = 0,
                        NodeType = BookTreeNodeType.Category
                    };
                    nodes[parts[0]] = node;
                }

                // Add everything under the root
                for (int i = 1; i < parts.Length; i++)
                {
                    BookTreeNode? node2 = node.Children.FirstOrDefault(n => n.OriginalDevanagariText == parts[i]);
                    if (node2 == null)
                    {
                        node2 = new BookTreeNode
                        {
                            OriginalDevanagariText = parts[i],
                            DisplayName = GetNodeText(parts[i]),
                            FullPath = string.Join("/", parts.Take(i + 1)),
                            Level = i,
                            Parent = node,
                            NodeType = (i == parts.Length - 1) ? BookTreeNodeType.Book : BookTreeNodeType.Category
                        };

                        // If this is a leaf node, attach the book, and the work's div where the entry is one
                        if (i == parts.Length - 1)
                        {
                            node2.CstBook = entry.Book;
                            node2.DivId = entry.DivId;
                        }

                        node.Children.Add(node2);
                    }
                    
                    node = node2;
                }
            }
            
            return nodes;
        });

        Dispatcher.UIThread.Post(() =>
        {
            BookTree.Clear();
            
            // Maintain insertion order like CST4 - don't sort alphabetically
            var orderedRootNodes = new List<BookTreeNode>();
            var seenRootNames = new HashSet<string>();
            
            // Iterate through books in order to preserve root node insertion order
            foreach (var entry in entries)
            {
                string rootName = entry.NavPath.Split('/')[0];
                if (!seenRootNames.Contains(rootName))
                {
                    seenRootNames.Add(rootName);
                    orderedRootNodes.Add(rootNodes[rootName]);
                }
            }
            
            foreach (var rootNode in orderedRootNodes)
            {
                BookTree.Add(rootNode);
            }

            TotalBooks = CST.Books.Inst.Count;
            CalculateChildCounts();
            
            // Debug logging
            _logger.LogInformation("BookTree populated with {Count} root nodes", BookTree.Count);
            
            // Trigger property change to ensure UI updates
            this.RaisePropertyChanged(nameof(BookTree));

            // Persist expansion on every expand/collapse. The panel is always-open (CanClose=false) so it
            // never fires Close(); this subscription is the real save trigger that makes restore work. (#64)
            SubscribeExpansionTracking(BookTree);

            // Restore tree expansion state after tree is built
            _ = RestoreTreeExpansionState();
        });
    }


    private void CalculateChildCounts()
    {
        foreach (var rootNode in BookTree)
        {
            CalculateChildCountRecursive(rootNode);
        }
    }

    // A folder's count is the books (files) under it, each once: a file that holds several works has an entry
    // for each, all in one folder (#1065), so counting entries would no longer add up to TotalBooks.
    internal static HashSet<int> CalculateChildCountRecursive(BookTreeNode node)
    {
        if (node.NodeType == BookTreeNodeType.Book)
        {
            node.BookCount = 1;
            return node.CstBook != null ? new HashSet<int> { node.CstBook.Index } : new HashSet<int>();
        }

        var books = new HashSet<int>();
        foreach (var child in node.Children)
        {
            books.UnionWith(CalculateChildCountRecursive(child));
        }

        node.BookCount = books.Count;
        return books;
    }

    private async Task RefreshTreeAsync()
    {
        try
        {
            _logger.LogInformation("Refreshing book tree");
            await BuildBookTreeAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refresh book tree");
        }
    }

    private void ExpandAll()
    {
        foreach (var rootNode in BookTree)
        {
            ExpandNodeRecursive(rootNode);
        }
        _logger.LogInformation("Expanded all tree nodes");
    }

    private void CollapseAll()
    {
        foreach (var rootNode in BookTree)
        {
            CollapseNodeRecursive(rootNode);
        }
        _logger.LogInformation("Collapsed all tree nodes");
    }

    private void ExpandNodeRecursive(BookTreeNode node)
    {
        node.IsExpanded = true;
        foreach (var child in node.Children)
        {
            ExpandNodeRecursive(child);
        }
    }

    private void CollapseNodeRecursive(BookTreeNode node)
    {
        node.IsExpanded = false;
        foreach (var child in node.Children)
        {
            CollapseNodeRecursive(child);
        }
    }

    private bool CanOpenBook(BookTreeNode? node)
    {
        return node?.NodeType == BookTreeNodeType.Book && node.CstBook != null;
    }

    private void OpenBook(BookTreeNode? node)
    {
        _logger.LogDebug("[OpenBookDialog] OpenBook method called for: {FileName}", node?.CstBook?.FileName ?? "null");
        
        if (!CanOpenBook(node) || node?.CstBook == null)
        {
            _logger.LogDebug("[OpenBookDialog] Cannot open book - CanOpenBook: {CanOpen}, CstBook: {HasBook}", 
                CanOpenBook(node), node?.CstBook != null);
            return;
        }

        _logger.LogInformation("Opening book: {BookFileName}", node.CstBook.FileName);
        _logger.LogDebug("[OpenBookDialog] Invoking BookOpenRequested event for: {FileName}", node.CstBook.FileName);
        BookOpenRequested?.Invoke(node.CstBook, node.DivId);
        _logger.LogDebug("[OpenBookDialog] BookOpenRequested event invocation completed");
    }

    private void Close()
    {
        _logger.LogInformation("Closing Open Book dialog");
        
        // Save current tree state before closing - equivalent to CST4 FormBookOpen_FormClosing
        SaveTreeExpansionState();
        
        CloseRequested?.Invoke();
    }

    /// <summary>
    /// Save current tree expansion state - equivalent to CST4 GetNodeStates()
    /// </summary>
    private void SaveTreeExpansionState()
    {
        try
        {
            if (BookTree.Count == 0)
                return;

            var expandedKeys = _treeStateService.CollectExpandedKeys(BookTree);
            _stateService.SetExpandedNodeKeys(expandedKeys);

            // Also save selected book path for restoration
            if (SelectedNode?.CstBook != null)
            {
                var dialogState = _stateService.Current.OpenBookDialog;
                // The entry's path, which for a work is not its book's (#1065).
                dialogState.SelectedBookPath = SelectedNode.FullPath;
                _stateService.UpdateOpenBookDialogState(dialogState);
            }

            _logger.LogDebug("Saved {Count} expanded tree node keys", expandedKeys.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save tree expansion state");
        }
    }

    // True while RestoreTreeExpansionState applies saved state, so the resulting IsExpanded changes don't
    // trigger a redundant save. (#64)
    private bool _suppressExpansionSave;

    // Subscribe to every node so an expand/collapse persists immediately (debounced by the state
    // service's dirty-timer + shutdown save). The always-open panel never closes, so this - not Close() -
    // is what actually saves the tree's expansion. (#64)
    private void SubscribeExpansionTracking(IEnumerable<BookTreeNode> nodes)
    {
        foreach (var node in nodes)
        {
            node.PropertyChanged -= OnNodeExpansionChanged;
            node.PropertyChanged += OnNodeExpansionChanged;
            if (node.Children.Count > 0)
                SubscribeExpansionTracking(node.Children);
        }
    }

    private void OnNodeExpansionChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (!_suppressExpansionSave && e.PropertyName == nameof(BookTreeNode.IsExpanded))
            SaveTreeExpansionState();
    }

    /// <summary>
    /// Restore tree expansion state - equivalent to CST4 SetNodeStates()
    /// </summary>
    private async Task RestoreTreeExpansionState()
    {
        try
        {
            if (BookTree.Count == 0)
                return;

            var dialogState = _stateService.Current.OpenBookDialog;
            var savedKeys = dialogState.ExpandedNodeKeys;

            if (savedKeys.Count == 0)
            {
                _logger.LogDebug("No saved tree expansion keys found");
                return;
            }

            // Identity-keyed restore: surviving nodes keep their expansion even if the tree gained or
            // reordered entries (no all-or-nothing structure check anymore). (#64)
            // Suppress the change-tracking save while we apply, so the restore doesn't re-save itself.
            _suppressExpansionSave = true;
            try
            {
                var restored = _treeStateService.ApplyExpandedKeys(BookTree, savedKeys);
                _logger.LogDebug("Restored expansion for {Restored} of {Saved} saved node keys", restored, savedKeys.Count);

                // Try to restore selected book
                await RestoreSelectedBook(dialogState.SelectedBookPath);
            }
            finally
            {
                _suppressExpansionSave = false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to restore tree expansion state");
        }
    }

    /// <summary>
    /// Restore selected book by navigation path
    /// </summary>
    private async Task RestoreSelectedBook(string? selectedBookPath)
    {
        if (string.IsNullOrEmpty(selectedBookPath))
            return;

        try
        {
            await Task.Run(() =>
            {
                var bookNode = FindBookNodeByPath(BookTree, selectedBookPath);
                if (bookNode != null)
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        SelectedNode = bookNode;
                        _logger.LogDebug("Restored book selection: {BookPath}", selectedBookPath);
                    });
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to restore selected book: {BookPath}", selectedBookPath);
        }
    }

    /// <summary>
    /// Find a book node by its navigation path
    /// </summary>
    private BookTreeNode? FindBookNodeByPath(IEnumerable<BookTreeNode> nodes, string path)
    {
        foreach (var node in nodes)
        {
            if (node.CstBook != null && node.FullPath == path)
                return node;
                
            if (node.Children.Count > 0)
            {
                var found = FindBookNodeByPath(node.Children, path);
                if (found != null)
                    return found;
            }
        }
        return null;
    }

    /// <summary>
    /// Convert Devanagari text to current script - equivalent to FormSelectBook.GetNodeText()
    /// </summary>
    private string GetNodeText(string devanagariText)
    {
        return _scriptService.ConvertToCurrentScript(devanagariText);
    }
    
    /// <summary>
    /// Update the tree display to use the specified script
    /// </summary>
    public void UpdateTreeScript(Script newScript)
    {
        // Update all nodes in the tree to display the new script
        UpdateNodeScripts(BookTree, newScript);
    }
    
    private void UpdateNodeScripts(IEnumerable<BookTreeNode> nodes, Script script)
    {
        foreach (var node in nodes)
        {
            // If node has original Devanagari text, convert it to the selected script
            if (!string.IsNullOrEmpty(node.OriginalDevanagariText))
            {
                if (script == Script.Devanagari)
                {
                    node.DisplayName = node.OriginalDevanagariText;
                }
                else
                {
                    // Convert from Devanagari to the target script
                    node.DisplayName = ScriptConverter.Convert(node.OriginalDevanagariText, Script.Devanagari, script);
                }
            }
            
            // Recursively update children
            if (node.Children.Any())
            {
                UpdateNodeScripts(node.Children, script);
            }
        }
    }

    /// <summary>
    /// Handle script changes - equivalent to FormSelectBook.ChangeScript()
    /// </summary>
    private void OnScriptChanged(Script newScript)
    {
        _logger.LogInformation("Script changed to {Script}, updating tree display", newScript);
        
        // Update all node display names
        Dispatcher.UIThread.Post(() =>
        {
            UpdateNodeDisplayNamesRecursive(BookTree);
            this.RaisePropertyChanged(nameof(CurrentScript));
            this.RaisePropertyChanged(nameof(CurrentScriptFontFamily));
            this.RaisePropertyChanged(nameof(CurrentScriptFontSize));
        });
    }
    
    private void OnFontSettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            this.RaisePropertyChanged(nameof(CurrentScriptFontFamily));
            this.RaisePropertyChanged(nameof(CurrentScriptFontSize));
        });
    }

    /// <summary>
    /// Update display names for all nodes recursively - equivalent to FormSelectBook.ChangeScript(TreeNodeCollection)
    /// </summary>
    private void UpdateNodeDisplayNamesRecursive(IEnumerable<BookTreeNode> nodes)
    {
        foreach (var node in nodes)
        {
            // Convert the original Devanagari text to current script
            node.DisplayName = GetNodeText(node.OriginalDevanagariText);
            
            // Recursively update children
            if (node.Children.Count > 0)
            {
                UpdateNodeDisplayNamesRecursive(node.Children);
            }
        }
    }

    public void Dispose()
    {
        _scriptService.ScriptChanged -= OnScriptChanged;
        _fontService.FontSettingsChanged -= OnFontSettingsChanged;
    }
}

/// <summary>
/// Tree node for hierarchical book navigation
/// </summary>
public class BookTreeNode : INotifyPropertyChanged
{
    private bool _isExpanded = false;
    private bool _isSelected = false;
    private string _displayName = string.Empty;

    public string DisplayName 
    { 
        get => _displayName;
        set
        {
            _displayName = value;
            OnPropertyChanged();
        }
    }
    
    public string OriginalDevanagariText { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public int Level { get; set; }
    public BookTreeNodeType NodeType { get; set; }
    public int BookCount { get; set; }

    // Data references  
    public CstBook? CstBook { get; set; }

    /// <summary>The div a work's entry opens at, or null for an entry that is a whole book (#1065).</summary>
    public string? DivId { get; set; }

    // Tree structure
    public BookTreeNode? Parent { get; set; }
    public ObservableCollection<BookTreeNode> Children { get; } = new();

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            // Guarded: every raise costs a full-tree CollectExpandedKeys walk plus a StateChanged broadcast
            // (OpenBookDialogViewModel.OnNodeExpansionChanged). The TreeViewItem's TwoWay binding and
            // ExpandAncestors both write the value they already hold, so an unguarded setter turns one
            // Cmd+O into a save per ancestor. (#646)
            if (_isExpanded == value)
                return;

            _isExpanded = value;
            OnPropertyChanged();
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Expands every ancestor of this node, so its TreeViewItem container can be realised. Fluent binds
    /// <c>PART_ItemsPresenter</c> to <c>IsExpanded</c>, so a node inside a collapsed branch has no container
    /// at all — nothing to focus, scroll to, or highlight. Ancestors only: expanding the node itself would
    /// open a category the user had deliberately closed. (#646)
    /// </summary>
    public void ExpandAncestors()
    {
        for (var ancestor = Parent; ancestor != null; ancestor = ancestor.Parent)
            ancestor.IsExpanded = true;
    }

    // Computed properties
    public bool HasChildren => Children.Count > 0;
    public bool IsCategory => NodeType == BookTreeNodeType.Category;
    public bool IsBook => NodeType == BookTreeNodeType.Book;
    public string IconKey => IsBook ? "BookIcon" : (IsExpanded ? "FolderOpenIcon" : "FolderClosedIcon");
    public string NodeInfo => IsBook ? $"Book: {DisplayName}" : $"Category: {DisplayName} ({BookCount} books)";

    // INotifyPropertyChanged implementation
    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>
/// Type of tree node
/// </summary>
public enum BookTreeNodeType
{
    Category,   // Folder/container node
    Book        // Leaf node representing an actual book
}