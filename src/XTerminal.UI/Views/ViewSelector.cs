using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>How a block shows its rows (architecture §6.2).</summary>
public enum RowViewKind
{
    /// <summary>The table with the file glyph and D-088's columns: <see cref="FileEntry"/>.</summary>
    FileList,

    /// <summary>Rows grouped under file headers: <see cref="TextMatch"/> and other <see cref="IHasLocation"/> items.</summary>
    MatchList,

    /// <summary>A tree: <see cref="TreeNode"/>.</summary>
    Tree,

    /// <summary>Each item with its own view, one under another: code, diffs, images, links, properties, and the S2 items
    /// that have their own template.</summary>
    Items,

    /// <summary>The generic table, with the columns of the item type.</summary>
    Table,
}

/// <summary>Chooses a block's view from its row type, in §6.2's order: an exact type, then <see cref="IHasLocation"/>, then
/// the generic table.</summary>
public static class ViewSelector
{
    /// <summary>The view for rows of a type.</summary>
    /// <param name="rowType">The type of the block's rows (<c>ItemQueryView.RowType</c>).</param>
    public static RowViewKind Choose(Type rowType)
    {
        ArgumentNullException.ThrowIfNull(rowType);
        if (rowType == typeof(FileEntry))
        {
            return RowViewKind.FileList;
        }

        if (rowType == typeof(TextMatch))
        {
            return RowViewKind.MatchList;
        }

        if (rowType == typeof(TreeNode))
        {
            return RowViewKind.Tree;
        }

        if (rowType == typeof(CodeItem) || rowType == typeof(DiffDocument) || rowType == typeof(ImageResult) || rowType == typeof(LinkItem)
            || rowType == typeof(PropertiesItem) || rowType == typeof(PlannedChange) || rowType == typeof(UndoEntryInfo))
        {
            return RowViewKind.Items;
        }

        return typeof(IHasLocation).IsAssignableFrom(rowType) ? RowViewKind.MatchList : RowViewKind.Table;
    }
}
