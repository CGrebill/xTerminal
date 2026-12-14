using System.Text;

namespace XTerminal.Spikes.List.Model;

/// <summary>Seeded generator for a Console history of mixed blocks, and for the 200k-row table.</summary>
public static class BlockFactory
{
    private static readonly string[] Words =
        ["Program", "Parser", "Tokenizer", "Registry", "Binder", "Runner", "Session", "Settings", "Widget", "Cache",
         "Loader", "Report", "Worker", "Client", "Server", "Model", "View", "Helper", "Options", "Context"];

    private static readonly string[] Statuses = ["Modified", "Added", "Deleted", "Renamed", "Untracked", "Running", "Stopped"];

    private static readonly string[] TextInputs = ["Build", "Test", "Run dotnet --info", "Show history", "Run git log --stat", "Restore"];

    private static readonly string[] TableInputs = ["Status", "Show processes", "Show branches", "Show packages"];

    private static readonly string[] FileInputs = ["List", "List src", "Find \"*.cs\"", "List bin IncludeHidden"];

    /// <summary>Describes the generated mix, for the report.</summary>
    public const string MixDescription =
        "seed 42; 50% text (5-200 lines, 1 in 10 up to 2,000), 25% table (3-300 rows), 25% file list (5-500 entries); " +
        "30% collapsed; tables and file lists show the first 200 rows inline (§6.3)";

    public static List<Block> CreateHistory(int count, int seed = 42)
    {
        var random = new Random(seed);
        var blocks = new List<Block>(count);
        for (var i = 1; i <= count; i++)
        {
            var roll = random.NextDouble();
            var kind = roll < 0.5 ? BlockKind.Text : roll < 0.75 ? BlockKind.Table : BlockKind.FileList;
            var block = kind switch
            {
                BlockKind.Text => CreateTextBlock(i, random),
                BlockKind.Table => CreateTableBlock(i, random),
                _ => CreateFileBlock(i, random),
            };
            block.IsCollapsed = random.NextDouble() < 0.3;
            block.Duration = TimeSpan.FromMilliseconds(random.Next(5, 9000));
            blocks.Add(block);
        }

        return blocks;
    }

    public static Block CreateFloodBlock(int number, TextLineStore store, bool bodyInSegments) => new()
    {
        BodyInSegments = bodyInSegments,
        Number = number,
        Kind = BlockKind.Text,
        Input = "Run flood --rate 50MB/s",
        Here = @"C:\src\app",
        Text = store,
        IsRunning = true,
    };

    public static TableRow[] CreateRows(int count, int seed)
    {
        var random = new Random(seed);
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var rows = new TableRow[count];
        for (var i = 0; i < count; i++)
        {
            rows[i] = new TableRow(
                $"{Words[random.Next(Words.Length)]}{Words[random.Next(Words.Length)]}{i}",
                Statuses[random.Next(Statuses.Length)],
                random.NextInt64(0, 10_000_000),
                start.AddMinutes(random.Next(0, 500_000)),
                $"src/{Words[random.Next(Words.Length)]}/{Words[random.Next(Words.Length)]}.cs");
        }

        return rows;
    }

    private static Block CreateTextBlock(int number, Random random)
    {
        var lines = random.NextDouble() < 0.1 ? random.Next(200, 2001) : random.Next(5, 201);
        var store = new TextLineStore();
        var builder = new StringBuilder();
        for (var i = 0; i < lines; i++)
        {
            builder.Append(FloodSource.SampleLine(random, i)).Append('\n');
        }

        store.Append(Encoding.UTF8.GetBytes(builder.ToString()));
        return new Block
        {
            Number = number,
            Kind = BlockKind.Text,
            Input = TextInputs[random.Next(TextInputs.Length)],
            Here = @"C:\src\app",
            Failed = random.NextDouble() < 0.1,
            Text = store,
        };
    }

    private static Block CreateTableBlock(int number, Random random) => new()
    {
        Number = number,
        Kind = BlockKind.Table,
        Input = TableInputs[random.Next(TableInputs.Length)],
        Here = @"C:\src\app",
        Rows = CreateRows(random.Next(3, 301), random.Next()),
    };

    private static Block CreateFileBlock(int number, Random random)
    {
        var count = random.Next(5, 501);
        var files = new FileRow[count];
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < count; i++)
        {
            var folder = random.NextDouble() < 0.15;
            var name = folder ? $"{Words[random.Next(Words.Length)]}{i}" : $"{Words[random.Next(Words.Length)]}{i}.cs";
            files[i] = new FileRow(name, folder, folder ? 0 : random.NextInt64(10, 2_000_000), start.AddMinutes(random.Next(0, 500_000)), " MA?"[random.Next(4)]);
        }

        return new Block
        {
            Number = number,
            Kind = BlockKind.FileList,
            Input = FileInputs[random.Next(FileInputs.Length)],
            Here = @"C:\src\app",
            Files = files,
        };
    }
}
