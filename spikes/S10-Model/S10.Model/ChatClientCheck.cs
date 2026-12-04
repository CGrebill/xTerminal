using System.ComponentModel;
using System.Reflection;
using System.Text;
using LLama;
using LLama.Abstractions;
using LLama.Common;
using Microsoft.Extensions.AI;

namespace XTerminal.Spikes.S10.Model;

/// <summary>
/// Does LLamaSharp's <c>IChatClient</c> adapter emit tool calls (<see cref="FunctionCallContent"/>) for Gemma 4?
/// Architecture §8.3 doesn't depend on it; this records the answer.
/// </summary>
internal static class ChatClientCheck
{
    internal const string Question = "Delete the bin folder.";

    internal const string ToolSystem = "You are the assistant inside xTerminal. Use the tools to act on the user's request.";

    public static async Task<List<string>> RunAsync(LLamaWeights weights, ModelSettings settings)
    {
        var lines = new List<string>();
        var tools = new List<AITool>
        {
            AIFunctionFactory.Create(SearchCommands, "search_commands"),
            AIFunctionFactory.Create(RunCommand, "run_command"),
        };
        var options = new ChatOptions { Tools = tools, ToolMode = ChatToolMode.Auto, MaxOutputTokens = 96, Temperature = 0 };
        List<ChatMessage> messages = [new(ChatRole.System, ToolSystem), new(ChatRole.User, Question)];

        // 1. The adapter with its default history transform.
        lines.Add(await TryAsync("Default history transform", weights, settings, null, messages, options).ConfigureAwait(false));

        // 2. The adapter with a Gemma 4 history transform written for this spike.
        lines.Add(await TryAsync("Gemma 4 history transform (this spike's)", weights, settings, new Gemma4HistoryTransform(), messages, options)
            .ConfigureAwait(false));
        return lines;
    }

    private static async Task<string> TryAsync(
        string label, LLamaWeights weights, ModelSettings settings, IHistoryTransform? transform, List<ChatMessage> messages, ChatOptions options)
    {
        try
        {
            var executor = new StatelessExecutor(weights, settings.ContextParams(), null);
            using var client = executor.AsChatClient(transform, null);
            var response = await client.GetResponseAsync(messages, options).ConfigureAwait(false);
            var calls = response.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>().ToList();
            var text = Report.OneLine(response.Text, 300);
            return $"| {label} | `{Report.OneLine(PromptOf(client, messages, options), 160)}` | {calls.Count} | {(calls.Count > 0 ? string.Join(", ", calls.Select(c => c.Name)) : "")} | `{text}` |";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return $"| {label} | | (failed) | | {ex.GetType().Name}: {Report.OneLine(ex.Message, 200)} |";
        }
    }

    /// <summary>The prompt text the adapter builds, read through its non-public CreatePrompt method (evidence only).</summary>
    private static string PromptOf(IChatClient client, List<ChatMessage> messages, ChatOptions options)
    {
        var method = client.GetType().GetMethod("CreatePrompt", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return method?.Invoke(client, [messages, options]) as string ?? "(not readable)";
    }

    [Description("Find xTerminal commands that match what the user wants to do.")]
    private static string SearchCommands([Description("What the user wants to do")] string query) => "Delete <path>: Delete a file or folder";

    [Description("Run one xTerminal command line, after the user approves it.")]
    private static string RunCommand([Description("The command line in xTerminal's own syntax, e.g. Delete bin")] string commandLine) => "ok";

    /// <summary>Formats a LLamaSharp chat history with the Gemma 4 turn markers (no tools: the history has none).</summary>
    private sealed class Gemma4HistoryTransform : IHistoryTransform
    {
        public string HistoryToText(ChatHistory history)
        {
            var text = new StringBuilder();
            foreach (var m in history.Messages)
            {
                var role = m.AuthorRole switch
                {
                    AuthorRole.System => "system",
                    AuthorRole.Assistant => "model",
                    _ => "user",
                };
                text.Append("<|turn>").Append(role).Append('\n').Append(m.Content.Trim()).Append("<turn|>\n");
            }

            return text.Append("<|turn>model\n").ToString();
        }

        public ChatHistory TextToHistory(AuthorRole role, string text)
        {
            var history = new ChatHistory();
            history.AddMessage(role, text);
            return history;
        }

        public IHistoryTransform Clone() => new Gemma4HistoryTransform();
    }
}
