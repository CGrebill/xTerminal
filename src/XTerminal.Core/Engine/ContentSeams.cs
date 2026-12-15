using XTerminal.Core.Language;
using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>A folder the special words name (architecture §4.1, §4.2).</summary>
public enum KnownFolder
{
    /// <summary>The user's Desktop.</summary>
    Desktop,

    /// <summary>The user's Downloads folder.</summary>
    Downloads,
}

/// <summary>Where the known folders are (architecture §2.5). Read once when the host is built, so binding never calls it
/// on the keystroke path (§4.2). Default: <see cref="HomeKnownFolders"/>; Windows has its own.</summary>
public interface IKnownFolders
{
    /// <summary>The folder's absolute Windows path, or null when this PC doesn't have one.</summary>
    /// <param name="folder">The folder.</param>
    string? Find(KnownFolder folder);
}

/// <summary>The known folders under the home folder: <c>Home\Desktop</c> and <c>Home\Downloads</c>.</summary>
/// <param name="home">The home folder, an absolute Windows path.</param>
public sealed class HomeKnownFolders(string home) : IKnownFolders
{
    /// <inheritdoc/>
    public string? Find(KnownFolder folder) => folder switch
    {
        KnownFolder.Desktop => WindowsPath.Full(home, "Desktop"),
        KnownFolder.Downloads => WindowsPath.Full(home, "Downloads"),
        _ => null,
    };
}

/// <summary>A shell that opens nothing: every call fails with <c>files.open-unavailable</c>. The App passes the Windows
/// one.</summary>
public sealed class NoShellOpen : IShellOpen
{
    /// <inheritdoc/>
    public ValueTask OpenAsync(string path, CancellationToken cancellationToken) =>
        throw new CommandException("Opening files in other apps isn't available here.", "files.open-unavailable");
}

/// <summary>The file queries a block's command sees (§3.4, AQ-85): reading a cloud placeholder's content would download
/// it, so a command that doesn't declare <see cref="Traits.ReadsContent"/> is refused. Listing and stat never open
/// content, so they pass through.</summary>
/// <param name="inner">The host's queries.</param>
/// <param name="readsContent">True when the command declares <see cref="Traits.ReadsContent"/>.</param>
/// <param name="word">The command's word in the user's words, for the message.</param>
internal sealed class ContentGuardFileQueries(IFileQueries inner, bool readsContent, string word) : IFileQueries
{
    public ValueTask<FileEntry?> GetAsync(string path, CancellationToken cancellationToken) => inner.GetAsync(path, cancellationToken);

    public IAsyncEnumerable<FileEntry> ListAsync(string folder, FileListOptions options, CancellationToken cancellationToken) =>
        inner.ListAsync(folder, options, cancellationToken);

    public string? ParentOf(string folder) => inner.ParentOf(folder);

    public async ValueTask<Stream> OpenReadAsync(string path, CancellationToken cancellationToken)
    {
        if (!readsContent && await inner.GetAsync(path, cancellationToken).ConfigureAwait(false) is { } entry
            && entry.Attributes.HasFlag(FileEntryAttributes.CloudPlaceholder))
        {
            throw new CommandException($"{entry.Name} is in the cloud and not on this PC, so {word} doesn't read it.", "files.cloud-only");
        }

        return await inner.OpenReadAsync(path, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>The shell a Preview pass sees (§3.5): a preview changes nothing, so it starts no app.</summary>
internal sealed class PreviewShellOpen : IShellOpen
{
    public static PreviewShellOpen Instance { get; } = new();

    public ValueTask OpenAsync(string path, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}
