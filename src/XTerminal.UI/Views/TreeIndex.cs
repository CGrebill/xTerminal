using System.Collections.ObjectModel;
using System.ComponentModel;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>One node of a <see cref="TreeIndex"/>: a <see cref="TreeNode"/> and the nodes under it.</summary>
public sealed class TreeIndexNode : INotifyPropertyChanged
{
    private bool _isExpanded;
    private int _folders;

    internal TreeIndexNode(TreeNode node, TreeIndexNode? parent, int depth)
    {
        Node = node;
        Parent = parent;
        Depth = depth;
        _isExpanded = depth == 0;
        IsFolder = node.Value is FileEntry { IsFolder: true };
        Name = node.Value is FileEntry entry ? entry.Name : node.Value.ToText();
        SizeText = node.Value is FileEntry { IsFolder: false, Length: { } length } ? ItemFormats.FormatSize(length) : string.Empty;
        string what = IsFolder ? "folder" : SizeText.Length > 0 ? SizeText : "file";
        AutomationName = node.Partial ? $"{Name}, {what}, not listed" : $"{Name}, {what}";
    }

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The node as the command wrote it.</summary>
    public TreeNode Node { get; }

    /// <summary>The node above, or null at the top.</summary>
    public TreeIndexNode? Parent { get; }

    /// <summary>0 at the top.</summary>
    public int Depth { get; }

    /// <summary>True for a folder.</summary>
    public bool IsFolder { get; }

    /// <summary>The name shown.</summary>
    public string Name { get; }

    /// <summary>A file's size in words; empty for a folder.</summary>
    public string SizeText { get; }

    /// <summary>The glyph before the name: the file list's.</summary>
    public string Glyph => IsFolder ? "▸" : "·";

    /// <summary>True when the node has children that weren't listed.</summary>
    public bool Partial => Node.Partial;

    /// <summary>The node for a screen reader: <c>src, folder</c> or <c>Program.cs, 2.0 KB</c>, with <c>, not listed</c>
    /// on a partial node.</summary>
    public string AutomationName { get; }

    /// <summary>The nodes under this one: folders first, then files, each in the order they arrived.</summary>
    public ObservableCollection<TreeIndexNode> Children { get; } = [];

    /// <summary>True while its children show. Top-level nodes start expanded, deeper ones collapsed.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (value != _isExpanded)
            {
                _isExpanded = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
            }
        }
    }

    /// <summary>Adds a child: a folder after the folders, a file at the end.</summary>
    internal void Insert(ObservableCollection<TreeIndexNode> siblings, TreeIndexNode child)
    {
        if (child.IsFolder)
        {
            siblings.Insert(_folders++, child);
        }
        else
        {
            siblings.Add(child);
        }
    }
}

/// <summary>A tree built from <see cref="TreeNode"/>s as they arrive (§6.2): a parent is always written before its
/// children. UI thread only.</summary>
public sealed class TreeIndex
{
    private readonly Dictionary<string, TreeIndexNode> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly TreeIndexNode _top = new(new TreeNode(string.Empty, null, new MessageItem(Severity.Info, string.Empty)), null, -1);

    /// <summary>The top-level nodes.</summary>
    public ObservableCollection<TreeIndexNode> Top { get; } = [];

    /// <summary>How many nodes it holds.</summary>
    public int Count => _byKey.Count;

    /// <summary>Adds a node under its parent. A node whose parent hasn't arrived goes to the top; a key seen before is
    /// ignored.</summary>
    /// <param name="node">The node.</param>
    public void Add(TreeNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (_byKey.ContainsKey(node.Key))
        {
            return;
        }

        TreeIndexNode? parent = node.ParentKey is { } key ? _byKey.GetValueOrDefault(key) : null;
        var added = new TreeIndexNode(node, parent, parent is null ? 0 : parent.Depth + 1);
        _byKey.Add(node.Key, added);
        if (parent is null)
        {
            _top.Insert(Top, added);
        }
        else
        {
            parent.Insert(parent.Children, added);
        }
    }

    /// <summary>The nodes beside a node, itself included, in order.</summary>
    /// <param name="node">A node of this tree.</param>
    public IList<TreeIndexNode> Siblings(TreeIndexNode node) => (node ?? throw new ArgumentNullException(nameof(node))).Parent?.Children ?? (IList<TreeIndexNode>)Top;

    /// <summary>The node shown after a node: its first child when it is expanded, otherwise the next sibling of it or of
    /// the nearest node above that has one; null at the end.</summary>
    /// <param name="node">A node of this tree.</param>
    public TreeIndexNode? Next(TreeIndexNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.IsExpanded && node.Children.Count > 0)
        {
            return node.Children[0];
        }

        for (TreeIndexNode? at = node; at is not null; at = at.Parent)
        {
            IList<TreeIndexNode> siblings = Siblings(at);
            int index = siblings.IndexOf(at);
            if (index + 1 < siblings.Count)
            {
                return siblings[index + 1];
            }
        }

        return null;
    }

    /// <summary>The node shown before a node: the last shown node under its previous sibling, or its parent; null at the
    /// start.</summary>
    /// <param name="node">A node of this tree.</param>
    public TreeIndexNode? Previous(TreeIndexNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        IList<TreeIndexNode> siblings = Siblings(node);
        int index = siblings.IndexOf(node);
        if (index <= 0)
        {
            return node.Parent;
        }

        TreeIndexNode previous = siblings[index - 1];
        while (previous.IsExpanded && previous.Children.Count > 0)
        {
            previous = previous.Children[^1];
        }

        return previous;
    }

    /// <summary>The node with a key, or null.</summary>
    /// <param name="key">The node's key.</param>
    public TreeIndexNode? Find(string key) => _byKey.GetValueOrDefault(key);
}
