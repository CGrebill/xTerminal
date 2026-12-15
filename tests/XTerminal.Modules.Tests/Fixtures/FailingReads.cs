using XTerminal.Extensibility;

namespace XTerminal.Modules.Tests.Fixtures;

/// <summary>File queries whose content reads fail for some files: at the open, or after some bytes have been read (a
/// locked file, a file without access, a network drive that went away).</summary>
/// <param name="inner">The queries for everything else.</param>
internal sealed class FailingReads(IFileQueries inner) : IFileQueries
{
    private readonly Dictionary<string, (Exception Error, int? After)> _failures = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Makes reading a file fail: at the open, or after <paramref name="after"/> bytes.</summary>
    public FailingReads Fail(string path, Exception error, int? after = null)
    {
        _failures[path] = (error, after);
        return this;
    }

    public ValueTask<FileEntry?> GetAsync(string path, CancellationToken cancellationToken) => inner.GetAsync(path, cancellationToken);

    public IAsyncEnumerable<FileEntry> ListAsync(string folder, FileListOptions options, CancellationToken cancellationToken) =>
        inner.ListAsync(folder, options, cancellationToken);

    public string? ParentOf(string folder) => inner.ParentOf(folder);

    public async ValueTask<Stream> OpenReadAsync(string path, CancellationToken cancellationToken)
    {
        if (!_failures.TryGetValue(path, out (Exception Error, int? After) failure))
        {
            return await inner.OpenReadAsync(path, cancellationToken).ConfigureAwait(false);
        }

        if (failure.After is not { } after)
        {
            throw failure.Error;
        }

        return new FailingStream(await inner.OpenReadAsync(path, cancellationToken).ConfigureAwait(false), after, failure.Error);
    }

    private sealed class FailingStream(Stream inner, int after, Exception error) : Stream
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

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (_read >= after)
            {
                throw error;
            }

            int read = inner.Read(buffer[..(int)Math.Min(buffer.Length, after - _read)]);
            _read += read;
            return read;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Read(buffer.Span));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            Task.FromResult(Read(buffer.AsSpan(offset, count)));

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
}
