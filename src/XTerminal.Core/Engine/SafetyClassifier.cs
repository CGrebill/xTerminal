using XTerminal.Extensibility;

namespace XTerminal.Core.Engine;

/// <summary>Raises a bound command's safety from what its values name (architecture §3.4). It may only raise.</summary>
public interface ISafetyClassifier
{
    /// <summary>Classifies.</summary>
    /// <param name="command">The bound command.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns>The command, or a copy with a higher <see cref="BoundCommand.EffectiveSafety"/> and its reasons.</returns>
    ValueTask<BoundCommand> ClassifyAsync(BoundCommand command, CancellationToken cancellationToken);
}

/// <summary>The S2 classifier: a <c>Modifies</c> command that recycles a path the Recycle Bin can't take is
/// Destructive, because the delete would be permanent (§3.4, §3.6). A missing target is left for the command to
/// report.</summary>
public sealed class SafetyClassifier : ISafetyClassifier
{
    private readonly IFileQueries _files;
    private readonly IRecycleBin _recycleBin;

    /// <summary>Creates the classifier.</summary>
    /// <param name="files">Reads the targets' sizes.</param>
    /// <param name="recycleBin">Says whether a target can be recycled.</param>
    public SafetyClassifier(IFileQueries files, IRecycleBin recycleBin)
    {
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _recycleBin = recycleBin ?? throw new ArgumentNullException(nameof(recycleBin));
    }

    /// <inheritdoc/>
    public async ValueTask<BoundCommand> ClassifyAsync(BoundCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.EffectiveSafety != Safety.Modifies)
        {
            // ReadOnly has nothing to recycle; Destructive (Permanently) is already confirmed, so it isn't re-checked.
            return command;
        }

        var reasons = new List<string>();
        var services = new FileServices(_files, new PhysicalFileOperations(), _recycleBin, new BasicFileErrorExplainer(), BlobStore.For(null));
        foreach ((ParameterDescriptor parameter, object value) in command.Values)
        {
            if (!parameter.Recycles || parameter.Values is null)
            {
                continue;
            }

            IEnumerable<object> values = value is System.Collections.IEnumerable list and not string ? list.Cast<object>() : [value];
            foreach (object item in values)
            {
                string path = parameter.Values.Format(item);
                if (await _files.GetAsync(path, cancellationToken).ConfigureAwait(false) is not { } entry)
                {
                    continue;
                }

                long size = await services.SizeAsync(entry, cancellationToken).ConfigureAwait(false);
                RecycleCheck check = await _recycleBin.CanRecycleAsync(path, size, cancellationToken).ConfigureAwait(false);
                if (!check.CanRecycle)
                {
                    reasons.Add($"{path}: permanent: {check.Reason}");
                }
            }
        }

        return reasons.Count == 0 ? command : command.Raise(Safety.Destructive, reasons);
    }
}
