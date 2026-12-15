using System.Text;
using XTerminal.Core.Processes;
using XTerminal.Extensibility;

namespace XTerminal.Core.Tests.Fakes;

// Shared by source link with XTerminal.Modules.Tests, XTerminal.UI.Tests and the latency bench, so it uses only the
// public API and nothing from xUnit.

/// <summary>A launcher that starts nothing: each launch makes a <see cref="FakeProcess"/> and runs the script registered
/// for the program's name (<c>git</c> for <c>C:\Tools\git.exe</c>; <c>cmd</c> for a batch file). A program with no
/// script exits 0 at once with no output.</summary>
internal sealed class FakeProcessLauncher : IProcessLauncher
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Func<FakeProcess, Task>> _scripts = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<FakeProcess> _processes = [];
    private int _nextId = 4000;

    /// <summary>When set, every launch throws it.</summary>
    public Exception? Failure { get; set; }

    /// <summary>What <see cref="FakeProcess.InterruptAsync"/> answers for new processes.</summary>
    public InterruptResult Interrupt { get; set; } = InterruptResult.Sent;

    /// <summary>The processes started, in order.</summary>
    public IReadOnlyList<FakeProcess> Processes
    {
        get
        {
            lock (_gate)
            {
                return [.. _processes];
            }
        }
    }

    /// <summary>The launch requests, in order.</summary>
    public IReadOnlyList<LaunchRequest> Requests => [.. Processes.Select(p => p.Request)];

    /// <summary>Registers what a program does once started.</summary>
    /// <param name="program">The file's name without its extension.</param>
    /// <param name="script">The script; it runs on the thread pool after the launch returns.</param>
    public FakeProcessLauncher On(string program, Func<FakeProcess, Task> script)
    {
        lock (_gate)
        {
            _scripts[program] = script;
        }

        return this;
    }

    /// <summary>Registers a program that writes <paramref name="stdout"/> and exits with <paramref name="exitCode"/>.</summary>
    public FakeProcessLauncher On(string program, string stdout, int exitCode = 0) => On(program, p =>
    {
        p.Out(stdout);
        p.Exit(exitCode);
        return Task.CompletedTask;
    });

    /// <summary>Registers a program that runs until it is interrupted or its input closes, then exits with
    /// <paramref name="exitCode"/>.</summary>
    public FakeProcessLauncher OnUntilStopped(string program, string? firstLine = null, int exitCode = -1073741510) => On(program, async p =>
    {
        if (firstLine is not null)
        {
            p.Out(firstLine + "\r\n");
        }

        await p.Interrupted.ConfigureAwait(false);
        p.Exit(exitCode);
    });

    /// <summary>The newest process of a program, waiting for it to start.</summary>
    public async Task<FakeProcess> WaitForAsync(string program, CancellationToken cancellationToken)
    {
        while (true)
        {
            if (Processes.LastOrDefault(p => string.Equals(p.Name, program, StringComparison.OrdinalIgnoreCase)) is { } process)
            {
                return process;
            }

            await Task.Delay(5, cancellationToken).ConfigureAwait(false);
        }
    }

    public ILaunchedProcess Launch(LaunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Failure is { } failure)
        {
            throw failure;
        }

        FakeProcess process;
        Func<FakeProcess, Task>? script;
        lock (_gate)
        {
            string name = Path.GetFileNameWithoutExtension(request.FileName.Replace('\\', '/'));
            process = new FakeProcess(++_nextId, request, name, Interrupt);
            _processes.Add(process);
            script = _scripts.GetValueOrDefault(Script(request, name));
        }

        _ = Task.Run(async () =>
        {
            try
            {
                if (script is null)
                {
                    process.Exit(0);
                    return;
                }

                await script(process).ConfigureAwait(false);
            }
#pragma warning disable CA1031 // A failing script ends its process, as a crash would.
            catch (Exception e)
#pragma warning restore CA1031
            {
                process.Err(e.Message + "\n");
                process.Exit(-1);
            }
        });
        return process;
    }

    /// <summary>A batch file's script is registered under the batch file's name, so <c>npm</c> is found for <c>npm.cmd</c>.</summary>
    private static string Script(LaunchRequest request, string name)
    {
        if (request.RawArguments is not { } raw || !string.Equals(name, "cmd", StringComparison.OrdinalIgnoreCase))
        {
            return name;
        }

        int open = raw.IndexOf("\"\"", StringComparison.Ordinal);
        int close = open < 0 ? -1 : raw.IndexOf('"', open + 2);
        return close < 0 ? name : Path.GetFileNameWithoutExtension(raw[(open + 2)..close].Replace('\\', '/'));
    }
}

/// <summary>A started fake program: tests write its output, read its input and end it.</summary>
internal sealed class FakeProcess : ILaunchedProcess
{
    private readonly FakePipe _stdout = new();
    private readonly FakePipe _stderr = new();
    private readonly FakePipe _stdin = new();
    private readonly TaskCompletionSource<int> _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _interrupted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object _gate = new();
    private List<LingeringProcess> _lingering = [];
    private int _interrupts;
    private int _terminates;

    public FakeProcess(int processId, LaunchRequest request, string name, InterruptResult interrupt)
    {
        ProcessId = processId;
        Request = request;
        Name = name;
        InterruptAnswer = interrupt;
        _stdin.Closed.ContinueWith(_ => _interrupted.TrySetResult(), TaskScheduler.Default);
    }

    public int ProcessId { get; }

    public LaunchRequest Request { get; }

    /// <summary>The file's name without its extension.</summary>
    public string Name { get; }

    public Stream StandardInput => _stdin;

    public Stream StandardOutput => _stdout;

    public Stream StandardError => _stderr;

    public int ConsoleCodePage { get; set; } = 437;

    public Task<int> RootExited => _exited.Task;

    /// <summary>What <see cref="InterruptAsync"/> answers.</summary>
    public InterruptResult InterruptAnswer { get; set; }

    /// <summary>When set, the root keeps the pipes open after it exits, as a build server that inherited them does.</summary>
    public bool PipesHeldAfterExit { get; set; }

    /// <summary>Completes at the first Ctrl+C or when the input closes.</summary>
    public Task Interrupted => _interrupted.Task;

    /// <summary>Completes when the input closes.</summary>
    public Task InputClosed => _stdin.Closed;

    /// <summary>Everything written to the input, as UTF-8.</summary>
    public string Input => Encoding.UTF8.GetString(_stdin.Written);

    /// <summary>Everything written to the input, as bytes.</summary>
    public byte[] InputBytes => _stdin.Written;

    /// <summary>Called with each write to the program's input, on the writer's thread, before the write returns.</summary>
    public event Action<string>? InputWritten
    {
        add => _stdin.Wrote += value;
        remove => _stdin.Wrote -= value;
    }

    public int Interrupts
    {
        get
        {
            lock (_gate)
            {
                return _interrupts;
            }
        }
    }

    public int Terminates
    {
        get
        {
            lock (_gate)
            {
                return _terminates;
            }
        }
    }

    public bool Disposed { get; private set; }

    /// <summary>Writes text to standard output as UTF-8.</summary>
    public void Out(string text) => _stdout.Feed(Encoding.UTF8.GetBytes(text));

    /// <summary>Output bytes written and not yet read by the run (the flood harness's back-pressure).</summary>
    public long OutputPending => _stdout.Pending;

    /// <summary>Writes bytes to standard output.</summary>
    public void Out(byte[] bytes) => _stdout.Feed(bytes);

    /// <summary>Writes text to standard error as UTF-8.</summary>
    public void Err(string text) => _stderr.Feed(Encoding.UTF8.GetBytes(text));

    /// <summary>Writes bytes to standard error.</summary>
    public void Err(byte[] bytes) => _stderr.Feed(bytes);

    /// <summary>Leaves processes in the job after the root exits.</summary>
    public void Linger(params LingeringProcess[] processes)
    {
        lock (_gate)
        {
            _lingering = [.. processes];
        }
    }

    /// <summary>The root exits; the pipes end unless <see cref="PipesHeldAfterExit"/>.</summary>
    public void Exit(int code)
    {
        if (!PipesHeldAfterExit)
        {
            ClosePipes();
        }

        _exited.TrySetResult(code);
    }

    /// <summary>Ends the output pipes, as the last holder exiting does.</summary>
    public void ClosePipes()
    {
        _stdout.Complete();
        _stderr.Complete();
    }

    public ValueTask<InterruptResult> InterruptAsync()
    {
        lock (_gate)
        {
            _interrupts++;
        }

        if (InterruptAnswer == InterruptResult.Sent)
        {
            _interrupted.TrySetResult();
        }

        return ValueTask.FromResult(InterruptAnswer);
    }

    public void Terminate()
    {
        lock (_gate)
        {
            _terminates++;
            _lingering = [];
        }

        ClosePipes();
        _exited.TrySetResult(1);
    }

    public IReadOnlyList<LingeringProcess> ListJob()
    {
        lock (_gate)
        {
            return [.. _lingering];
        }
    }

    public void Dispose() => Disposed = true;
}

/// <summary>One end of a pipe: reads block until bytes arrive or the pipe ends. As standard input it records the bytes
/// written and completes <see cref="Closed"/> when disposed.</summary>
internal sealed class FakePipe : Stream
{
    private readonly object _gate = new();
    private readonly Queue<byte[]> _chunks = new();
    private readonly MemoryStream _written = new();
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private byte[]? _current;
    private int _offset;
    private bool _complete;
    private long _pending;

    public Task Closed => _closed.Task;

    /// <summary>Bytes fed and not read yet: what a real pipe's buffer would hold.</summary>
    public long Pending
    {
        get
        {
            lock (_gate)
            {
                return _pending;
            }
        }
    }

    public byte[] Written
    {
        get
        {
            lock (_gate)
            {
                return _written.ToArray();
            }
        }
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public void Feed(byte[] bytes)
    {
        lock (_gate)
        {
            if (_complete)
            {
                return;
            }

            _chunks.Enqueue(bytes);
            _pending += bytes.Length;
            Monitor.PulseAll(_gate);
        }
    }

    public void Complete()
    {
        lock (_gate)
        {
            _complete = true;
            Monitor.PulseAll(_gate);
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        lock (_gate)
        {
            while (true)
            {
                if (_current is not null && _offset < _current.Length)
                {
                    int n = Math.Min(count, _current.Length - _offset);
                    Array.Copy(_current, _offset, buffer, offset, n);
                    _offset += n;
                    _pending -= n;
                    return n;
                }

                if (_chunks.TryDequeue(out byte[]? next))
                {
                    _current = next;
                    _offset = 0;
                    continue;
                }

                if (_complete)
                {
                    return 0;
                }

                Monitor.Wait(_gate);
            }
        }
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        lock (_gate)
        {
            if (_complete)
            {
                throw new IOException("The pipe is closed.");
            }

            _written.Write(buffer, offset, count);
        }

        Wrote?.Invoke(Encoding.UTF8.GetString(buffer, offset, count));
    }

    /// <summary>Raised on the writer's thread for each write, so a script can answer before the write returns.</summary>
    public event Action<string>? Wrote;

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Complete();
            _closed.TrySetResult();
        }

        base.Dispose(disposing);
    }
}
