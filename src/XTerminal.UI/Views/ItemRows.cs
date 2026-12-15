using System.Collections;

namespace XTerminal.UI.Views;

/// <summary>A block's rows shown one under another, each with its own item view (code, diffs, images, links, properties):
/// the first rows of the block's view.</summary>
/// <param name="Items">The first rows.</param>
public sealed record ItemRows(IList Items);
