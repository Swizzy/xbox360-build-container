namespace Xbox360Build.Wine;

/// <summary>
/// Passes a program's lines on, but shows long repetitions only in part. Also recognizes a program that asks
/// the same question without end, because nobody can answer it.
/// </summary>
public sealed class RepeatedOutput
{
    // A question or a repeated warning may take several lines.
    private const int MaximumBlockLines = 20;
    private const int MaximumShownRepeats = 200;

    // Working programs also repeat themselves, so this is far above what one of them writes.
    private const int StuckRepeats = 1_000_000;

    private readonly Action<string> _reportLine;
    private readonly Queue<string> _recentLines = new();
    private int _repeats;

    public RepeatedOutput(Action<string> reportLine) => _reportLine = reportLine;

    public bool IsStuck => _repeats >= StuckRepeats;

    public void Add(string line)
    {
        if (_recentLines.Contains(line))
        {
            _repeats++;
            if (_repeats <= MaximumShownRepeats)
            {
                _reportLine(line);
            }

            return;
        }

        Finish();
        _reportLine(line);
        _recentLines.Enqueue(line);

        if (_recentLines.Count > MaximumBlockLines)
        {
            _recentLines.Dequeue();
        }
    }

    /// <summary>Tells how many lines were left out since the last new line.</summary>
    public void Finish()
    {
        if (_repeats > MaximumShownRepeats)
        {
            _reportLine($"(repeated lines left out: {_repeats - MaximumShownRepeats})");
        }

        _repeats = 0;
    }
}
