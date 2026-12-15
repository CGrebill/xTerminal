using XTerminal.Extensibility;

namespace XTerminal.Modules.Files;

/// <summary>A line diff (§7.8 <c>Compare</c>): Myers' O((N+M)D) algorithm in its linear-space form, which splits the
/// problem at the middle snake, with GNU diff's cost limit. Lines are interned to integers, and the common prefix and suffix are trimmed first. In
/// house, so no package is needed (D-011). It stays in the Files module until a second consumer needs it.</summary>
internal static class LineDiff
{
    /// <summary>The lines of context around a change (<c>diff -u</c>).</summary>
    public const int Context = 3;

    /// <summary>The smallest number of edit steps a middle-snake search takes before its cost limit can stop it.</summary>
    internal const int MinCostLimit = 256;

    /// <summary>Every line of both sides in order: context, removed and added, with removed lines before added ones in
    /// each change. The number of removed and added lines is minimal unless the files differ in more than a few hundred
    /// lines, where a cost limit keeps the time near linear and the result close to minimal.</summary>
    public static IReadOnlyList<DiffLine> Compute(IReadOnlyList<string> left, IReadOnlyList<string> right, CancellationToken cancellationToken) =>
        Compute(left, right, cancellationToken, out _);

    /// <summary>As <see cref="Compute(IReadOnlyList{string}, IReadOnlyList{string}, CancellationToken)"/>, and counts the
    /// search's steps, so a test can bound its cost without timing it.</summary>
    internal static IReadOnlyList<DiffLine> Compute(IReadOnlyList<string> left, IReadOnlyList<string> right, CancellationToken cancellationToken,
        out long steps)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        int[] a = [.. left.Select(Intern)];
        int[] b = [.. right.Select(Intern)];
        var state = new State(a, b, cancellationToken);
        state.Split(0, a.Length, 0, b.Length);
        steps = state.Steps;

        var lines = new List<DiffLine>(Math.Max(a.Length, b.Length));
        int i = 0;
        int j = 0;
        while (i < a.Length || j < b.Length)
        {
            if (i < a.Length && state.Removed[i])
            {
                lines.Add(new DiffLine(DiffLineKind.Removed, left[i], i + 1, null));
                i++;
            }
            else if (j < b.Length && state.Added[j])
            {
                lines.Add(new DiffLine(DiffLineKind.Added, right[j], null, j + 1));
                j++;
            }
            else
            {
                lines.Add(new DiffLine(DiffLineKind.Context, left[i], i + 1, j + 1));
                i++;
                j++;
            }
        }

        return lines;

        int Intern(string line)
        {
            if (!ids.TryGetValue(line, out int id))
            {
                id = ids.Count;
                ids.Add(line, id);
            }

            return id;
        }
    }

    /// <summary>The changes as hunks with <paramref name="context"/> lines around each; hunks merge when their context
    /// overlaps or touches, as <c>diff -u</c> does.</summary>
    public static IReadOnlyList<DiffHunk> Hunks(IReadOnlyList<DiffLine> lines, string path, int context = Context)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var hunks = new List<DiffHunk>();
        int index = 0;
        int counted = 0;
        int leftBefore = 0;
        int rightBefore = 0;
        while (index < lines.Count)
        {
            int change = Next(lines, index);
            if (change < 0)
            {
                break;
            }

            int start = Math.Max(index, change - context);
            int end = change;
            while (true)
            {
                // Past the change, then on while the next change is within two contexts.
                while (end < lines.Count && lines[end].Kind != DiffLineKind.Context)
                {
                    end++;
                }

                int next = Next(lines, end);
                if (next < 0 || next - end > 2 * context)
                {
                    break;
                }

                end = next;
            }

            end = Math.Min(lines.Count, end + context);
            for (; counted < start; counted++)
            {
                leftBefore += lines[counted].Kind != DiffLineKind.Added ? 1 : 0;
                rightBefore += lines[counted].Kind != DiffLineKind.Removed ? 1 : 0;
            }

            hunks.Add(Hunk(lines, start, end, path, leftBefore, rightBefore));
            index = end;
        }

        return hunks;
    }

    private static int Next(IReadOnlyList<DiffLine> lines, int from)
    {
        for (int i = from; i < lines.Count; i++)
        {
            if (lines[i].Kind != DiffLineKind.Context)
            {
                return i;
            }
        }

        return -1;
    }

    private static DiffHunk Hunk(IReadOnlyList<DiffLine> lines, int start, int end, string path, int leftBefore, int rightBefore)
    {
        var slice = new DiffLine[end - start];
        for (int i = start; i < end; i++)
        {
            slice[i - start] = lines[i];
        }

        int leftCount = slice.Count(l => l.Kind != DiffLineKind.Added);
        int rightCount = slice.Count(l => l.Kind != DiffLineKind.Removed);

        // A side with no lines starts at the line before the change, as diff -u writes it.
        int leftStart = leftCount == 0 ? leftBefore : leftBefore + 1;
        int rightStart = rightCount == 0 ? rightBefore : rightBefore + 1;
        return new DiffHunk(path, leftStart, leftCount, rightStart, rightCount, slice);
    }

    private sealed class State(int[] a, int[] b, CancellationToken cancellationToken)
    {
        private readonly int[] _down = new int[(2 * (a.Length + b.Length)) + 4];
        private readonly int[] _up = new int[(2 * (a.Length + b.Length)) + 4];
        private long _steps;

        public long Steps => _steps;

        public bool[] Removed { get; } = new bool[a.Length];

        public bool[] Added { get; } = new bool[b.Length];

        /// <summary>Marks the changes between a[lowA..highA) and b[lowB..highB).</summary>
        public void Split(int lowA, int highA, int lowB, int highB)
        {
            while (lowA < highA && lowB < highB && a[lowA] == b[lowB])
            {
                lowA++;
                lowB++;
            }

            while (lowA < highA && lowB < highB && a[highA - 1] == b[highB - 1])
            {
                highA--;
                highB--;
            }

            if (lowA == highA)
            {
                Array.Fill(Added, true, lowB, highB - lowB);
            }
            else if (lowB == highB)
            {
                Array.Fill(Removed, true, lowA, highA - lowA);
            }
            else
            {
                (int x, int y) = MiddleSnake(lowA, highA, lowB, highB);
                Split(lowA, x, lowB, y);
                Split(x, highA, y, highB);
            }
        }

        /// <summary>The point where a shortest edit script crosses the middle (Myers 1986, section 4b).</summary>
        private (int X, int Y) MiddleSnake(int lowA, int highA, int lowB, int highB)
        {
            int max = a.Length + b.Length + 1;
            int downK = lowA - lowB;
            int upK = highA - highB;
            int delta = (highA - lowA) - (highB - lowB);
            bool odd = (delta & 1) != 0;
            int downOffset = max - downK;
            int upOffset = max - upK;
            int maxD = ((highA - lowA + highB - lowB) / 2) + 1;

            // The cost limit (GNU diff's "too expensive" heuristic): past it, the search stops at the furthest forward
            // point, so two long, very different files take about O((N+M) * limit) instead of O((N+M) * D).
            int limit = Math.Max(MinCostLimit, (int)Math.Sqrt(highA - lowA + highB - lowB) * 8);

            _down[downOffset + downK + 1] = lowA;
            _up[upOffset + upK - 1] = highA;
            for (int d = 0; d <= maxD; d++)
            {
                for (int k = downK - d; k <= downK + d; k += 2)
                {
                    int x;
                    if (k == downK - d)
                    {
                        x = _down[downOffset + k + 1];
                    }
                    else
                    {
                        x = _down[downOffset + k - 1] + 1;
                        if (k < downK + d && _down[downOffset + k + 1] >= x)
                        {
                            x = _down[downOffset + k + 1];
                        }
                    }

                    int y = x - k;
                    while (x < highA && y < highB && a[x] == b[y])
                    {
                        x++;
                        y++;
                        Step();
                    }

                    _down[downOffset + k] = x;
                    if (odd && upK - d < k && k < upK + d && _up[upOffset + k] <= _down[downOffset + k])
                    {
                        return (_down[downOffset + k], _down[downOffset + k] - k);
                    }

                    Step();
                }

                for (int k = upK - d; k <= upK + d; k += 2)
                {
                    int x;
                    if (k == upK + d)
                    {
                        x = _up[upOffset + k - 1];
                    }
                    else
                    {
                        x = _up[upOffset + k + 1] - 1;
                        if (k > upK - d && _up[upOffset + k - 1] < x)
                        {
                            x = _up[upOffset + k - 1];
                        }
                    }

                    int y = x - k;
                    while (x > lowA && y > lowB && a[x - 1] == b[y - 1])
                    {
                        x--;
                        y--;
                        Step();
                    }

                    _up[upOffset + k] = x;
                    if (!odd && downK - d <= k && k <= downK + d && _up[upOffset + k] <= _down[downOffset + k])
                    {
                        return (_down[downOffset + k], _down[downOffset + k] - k);
                    }

                    Step();
                }

                if (d >= limit && FurthestForward(lowA, highA, lowB, highB, downK, downOffset, d) is { } split)
                {
                    return split;
                }
            }

            throw new InvalidOperationException("The middle snake wasn't found.");
        }

        /// <summary>When the search grows too costly, the point a forward path has reached that is furthest along: a
        /// split that keeps the script valid but may not be minimal. Null when no point inside the box splits it.</summary>
        private (int X, int Y)? FurthestForward(int lowA, int highA, int lowB, int highB, int downK, int downOffset, int d)
        {
            (int X, int Y)? best = null;
            for (int k = downK - d; k <= downK + d; k += 2)
            {
                int x = _down[downOffset + k];
                int y = x - k;
                bool inside = x >= lowA && x <= highA && y >= lowB && y <= highB && !(x == highA && y == highB) && x + y > lowA + lowB;
                if (inside && (best is not { } b || x + y > b.X + b.Y))
                {
                    best = (x, y);
                }
            }

            return best;
        }

        /// <summary>Checks for cancellation every 1,024 steps.</summary>
        private void Step()
        {
            if ((++_steps & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
        }
    }
}
