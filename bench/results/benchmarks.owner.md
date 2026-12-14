# Benchmarks: owner

BenchmarkDotNet (architecture §10.7 Performance row). One operation covers the units shown; "per unit" divides the mean by them. Times are the mean, median and p95 of BenchmarkDotNet's iteration means. Written by `bench/XTerminal.Benchmarks`.

| Benchmark | Units per op | Mean | Median | P95 | Per unit | Allocated per op |
| --- | --- | --- | --- | --- | --- | --- |
| InterpretBenchmarks.InterpretGoldenCorpus | 176 lines | 2.933 ms | 2.932 ms | 2.959 ms | 16.67 µs | 5.44 MB |
| TokenizerBenchmarks.TokenizeGoldenCorpus | 176 lines | 19.89 µs | 19.90 µs | 20.06 µs | 113.0 ns | 93.4 KB |
| VocabularyBenchmarks.BuildSnapshot | 1 build | 91.42 µs | 91.58 µs | 92.40 µs | 91.42 µs | 258.0 KB |
| VocabularyBenchmarks.BuildSnapshotWithUserLayer | 1 build | 104.08 µs | 104.45 µs | 105.08 µs | 104.08 µs | 277.1 KB |

| Environment | |
| --- | --- |
| Label | `owner` |
| Taken (UTC) | 2026-12-06T19:06:55Z |
| Commit | `997ce475b00a1527c23119f635b71de3123e3336` |
| OS | Microsoft Windows 10.0.26320 |
| Runtime | .NET 11.0.0 (X64) |
| Processor | AMD Ryzen 5 5600 6-Core Processor |
| Logical processors | 12 |
| Harness build | Release |
| Job | DefaultJob |
