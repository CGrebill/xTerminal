namespace XTerminal.Extensibility;

/// <summary>A yes-or-no question for the user, asked inline in the block (architecture §3.9, §6.1).</summary>
/// <param name="Question">The question, in plain words.</param>
/// <param name="ConfirmLabel">The label of the button that says yes, e.g. <c>Undo</c>.</param>
/// <param name="CancelLabel">The label of the button that says no.</param>
/// <param name="Safety">How much a yes changes. For Destructive the UI never accepts a bare Enter (§6.1).</param>
public sealed record ConfirmRequest(string Question, string ConfirmLabel, string CancelLabel = "Cancel",
    Safety Safety = Safety.Modifies);

/// <summary>Asks the user while a command runs (architecture §3.9). M1 asks only to confirm; text, choice and edit
/// prompts arrive later. Preview API (D-032, AQ-34).</summary>
public interface IUserInteraction
{
    /// <summary>Asks the user to confirm. The block waits for input until the user answers.</summary>
    /// <param name="request">The question.</param>
    /// <param name="cancellationToken">Cancels the question.</param>
    /// <returns>True when the user says yes. False when the user says no: the block is then cancelled, so the
    /// command's next cancellation check ends it. A live view never asks and gets false.</returns>
    /// <exception cref="InvalidOperationException">The block runs in Preview mode, where nothing may ask.</exception>
    ValueTask<bool> ConfirmAsync(ConfirmRequest request, CancellationToken cancellationToken);
}
