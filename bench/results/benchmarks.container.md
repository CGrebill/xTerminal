# Benchmarks: container

BenchmarkDotNet (architecture §10.7 Performance row). One operation covers the units shown; "per unit" divides the mean by them. Times are the mean, median and p95 of BenchmarkDotNet's iteration means. Written by `bench/XTerminal.Benchmarks`.

| Benchmark | Units per op | Mean | Median | P95 | Per unit | Allocated per op |
| --- | --- | --- | --- | --- | --- | --- |
| InterpretBenchmarks.InterpretGoldenCorpus | 167 lines | 4.811 ms | 4.730 ms | 5.984 ms | 28.81 µs | 5.05 MB |
| TokenizerBenchmarks.TokenizeGoldenCorpus | 167 lines | 28.16 µs | 27.69 µs | 32.79 µs | 168.6 ns | 68.0 KB |
| VocabularyBenchmarks.BuildSnapshot | 1 build | 166.94 µs | 164.31 µs | 203.47 µs | 166.94 µs | 257.9 KB |
| VocabularyBenchmarks.BuildSnapshotWithUserLayer | 1 build | 186.17 µs | 183.00 µs | 238.76 µs | 186.17 µs | 277.0 KB |

| Environment | |
| --- | --- |
| Label | `container` |
| Taken (UTC) | 2026-12-04T09:42:11Z |
| Commit | `ad71786daa23d3d8a7576f168b8be5ec4211aaac` |
| OS | Ubuntu 24.04.5 LTS |
| Runtime | .NET 11.0.0 (X64) |
| Processor | Intel(R) Xeon(R) Processor @ 2.10GHz |
| Logical processors | 4 |
| Harness build | Release |
| Job | DefaultJob |
