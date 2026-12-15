using XTerminal.Core.Processes;

namespace XTerminal.Core.Tests.Processes;

public sealed class BinaryTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "xt-binary-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void A_nul_in_the_sample_is_binary()
    {
        byte[] bytes = new byte[8000];
        bytes.AsSpan().Fill((byte)'a');
        bytes[7999] = 0;
        var detector = new BinaryDetector();

        Assert.True(detector.Inspect(bytes) || detector.Finish());
    }

    [Theory]
    [InlineData(88, true)]
    [InlineData(72, false)]
    public void Control_bytes_over_one_percent_are_binary(int controls, bool binary)
    {
        byte[] bytes = new byte[8000];
        bytes.AsSpan().Fill((byte)'a');
        for (int i = 0; i < controls; i++)
        {
            bytes[i * 50] = 0x01;
        }

        var detector = new BinaryDetector();
        bool inspected = detector.Inspect(bytes);

        Assert.Equal(binary, inspected || detector.Finish());
    }

    [Fact]
    public void Invalid_utf8_alone_is_text()
    {
        byte[] bytes = [.. Enumerable.Repeat((byte)0xE9, 3000), (byte)'\n'];
        var detector = new BinaryDetector();

        Assert.False(detector.Inspect(bytes));
        Assert.False(detector.Finish());
    }

    [Fact]
    public void Line_ends_tabs_and_escapes_are_not_control_bytes()
    {
        byte[] bytes = [.. Enumerable.Range(0, 2000).SelectMany(_ => "\e[1m\ta\r\n"u8.ToArray())];
        var detector = new BinaryDetector();

        Assert.False(detector.Inspect(bytes));
        Assert.False(detector.Finish());
    }

    [Fact]
    public void The_cache_file_holds_every_byte_up_to_the_cap()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "out.bin");
        var sink = new BinarySink(path, cap: 10);

        sink.Write([1, 2, 3, 4, 5, 6]);
        sink.Write([7, 8, 9, 10, 11, 12]);
        sink.Dispose();

        Assert.Equal(12, sink.Total);
        Assert.Equal(10, sink.Kept);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 10], File.ReadAllBytes(path));
    }

    [Fact]
    public void Without_a_data_folder_binary_output_is_only_counted()
    {
        var sink = new BinarySink(null, cap: 10);

        sink.Write([1, 2, 3]);
        sink.Dispose();

        Assert.Equal(3, sink.Total);
        Assert.Null(sink.Path);
    }
}
