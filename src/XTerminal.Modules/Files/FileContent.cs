using System.Globalization;
using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary>Reading file content for <c>View</c>, <c>Compare</c> and <c>Find "text"</c>: one read path
/// (<see cref="IFileQueries.OpenReadAsync"/>) and one codec (<see cref="CommandContext.Text"/>), §7.7.</summary>
internal static class FileContent
{
    /// <summary>Reads the first <see cref="ITextFileCodec.SampleSize"/> bytes and sniffs them.</summary>
    public static async Task<(ContentSniff Sniff, byte[] Head)> SniffAsync(CommandContext context, Stream content, long length,
        CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[(int)Math.Min(context.Text.SampleSize, Math.Max(length, 0) + 1)];
        int read = await content.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        byte[] head = buffer[..Math.Min(read, context.Text.SampleSize)];
        bool whole = read < buffer.Length;
        return (context.Text.Sniff(head, whole), head);
    }

    /// <summary>Opens a file's content. A failure to open or read it, at any point, is the plain
    /// <see cref="CommandException"/> of <see cref="Unreadable"/> for that file, never an internal error.</summary>
    public static async Task<Stream> OpenAsync(CommandContext context, string path, CancellationToken cancellationToken)
    {
        try
        {
            return new ReadGuard(await context.Files.OpenReadAsync(path, cancellationToken).ConfigureAwait(false), path);
        }
        catch (Exception e) when (IsReadFailure(e))
        {
            throw Unreadable(path, e);
        }
    }

    /// <summary>A reader over the whole content: the same stream rewound, or the file opened again.</summary>
    public static async Task<TextReader> ReaderAsync(CommandContext context, string path, Stream content, TextFormat format,
        CancellationToken cancellationToken)
    {
        if (content.CanSeek)
        {
            content.Position = 0;
            return context.Text.CreateReader(new NonClosing(content), format);
        }

        return context.Text.CreateReader(await OpenAsync(context, path, cancellationToken).ConfigureAwait(false), format);
    }

    /// <summary>True for the failures <see cref="Unreadable"/> explains: the file went away, access is denied, another
    /// program has it, or the disk failed.</summary>
    public static bool IsReadFailure(Exception e) => e is IOException or UnauthorizedAccessException;

    /// <summary>The plain error for a file or folder that couldn't be read, as Core's file operations word theirs.</summary>
    public static CommandException Unreadable(string path, Exception e) => e switch
    {
        FileNotFoundException or DirectoryNotFoundException => new($"There is no file {path}.", "files.not-found"),
        UnauthorizedAccessException => new($"xTerminal can't read {path}: access is denied.", "files.access-denied"),
        IOException io when io.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021) =>
            new($"xTerminal can't read {path}: another program is using it.", "files.in-use", "Close the program that has it open, then try again."),
        _ => new($"xTerminal couldn't read {path}: {e.Message}", code: null),
    };

    /// <summary>A file's time as the cards show it: local, to the minute.</summary>
    public static string Time(DateTimeOffset time) => time.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Lines with their numbers: <c>1 line</c>, <c>120 lines</c>.</summary>
    public static string Lines(int count) => PathParts.Count(count, "line");

    /// <summary>A line ending for a summary: <c>CRLF</c>, <c>LF</c>, <c>CR</c>, <c>mixed line ends</c>; null for none.</summary>
    public static string? Ending(LineEnding ending) => ending switch
    {
        LineEnding.CrLf => "CRLF",
        LineEnding.Lf => "LF",
        LineEnding.Cr => "CR",
        LineEnding.Mixed => "mixed line ends",
        _ => null,
    };

    /// <summary>A file's content whose read failures become the file's plain error.</summary>
    private sealed class ReadGuard(Stream inner, string path) : Stream
    {
        public override bool CanRead => inner.CanRead;

        public override bool CanSeek => inner.CanSeek;

        public override bool CanWrite => false;

        public override long Length => Guard(() => inner.Length);

        public override long Position
        {
            get => Guard(() => inner.Position);
            set => Guard(() => inner.Position = value);
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => Guard(() => inner.Read(buffer, offset, count));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            try
            {
                return await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e) when (IsReadFailure(e))
            {
                throw Unreadable(path, e);
            }
        }

        public override long Seek(long offset, SeekOrigin origin) => Guard(() => inner.Seek(offset, origin));

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }

        private T Guard<T>(Func<T> read)
        {
            try
            {
                return read();
            }
            catch (Exception e) when (IsReadFailure(e))
            {
                throw Unreadable(path, e);
            }
        }
    }

    /// <summary>The caller owns the stream; the reader must not close it.</summary>
    private sealed class NonClosing(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;

        public override bool CanSeek => inner.CanSeek;

        public override bool CanWrite => false;

        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            inner.ReadAsync(buffer, cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

/// <summary>A read-only view of a stream that ends after a number of bytes: <c>View</c> shows the first 64 MB.</summary>
internal sealed class BoundedStream(Stream inner, long limit) : Stream
{
    private long _read;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => _read;
        set => throw new NotSupportedException();
    }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        int read = inner.Read(buffer, offset, (int)Math.Min(count, limit - _read));
        _read += read;
        return read;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        int read = await inner.ReadAsync(buffer[..(int)Math.Min(buffer.Length, limit - _read)], cancellationToken).ConfigureAwait(false);
        _read += read;
        return read;
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }
}
