using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary>The files module (architecture §2.2): listing, changing, finding, viewing, opening and comparing files.</summary>
public sealed class FilesModule : IModule
{
    /// <inheritdoc/>
    public ModuleInfo Info { get; } = new("files", ModuleVersion.Current);

    /// <inheritdoc/>
    public void Register(IModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddCommands(typeof(List), typeof(Copy), typeof(Move), typeof(Rename), typeof(Delete), typeof(CreateFolder),
                typeof(Find), typeof(FindText), typeof(View), typeof(Open), typeof(Compare))
            .AddAliases("files.teaching.jsonc")
            .AddItemType<FileEntry>("xt.files.entry", t => t.Noun("File")
                .Column("Name", f => f.Name)
                .Column("Size", f => f.Length, ColumnFormat.Bytes)
                .Column("Modified", f => f.LastWriteTime)
                .DefaultAction("files.open"))
            .AddItemType<TextMatch>("xt.files.text-match", t => t.Noun("Match")
                .Column("File", m => m.Path)
                .Column("Line", m => m.Line)
                .Column("Text", m => m.Preview)
                .DefaultAction("files.open"))

            // Owned here while every link is a path (build plan 6.10 q5).
            .AddItemType<LinkItem>("xt.link", t => t.Noun("Link").DefaultAction("files.open"));
    }
}
