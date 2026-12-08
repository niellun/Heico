namespace Heico.Core.Common;

public sealed class ProgressiveDelay
{
    public ProgressiveDelay(TimeSpan min, TimeSpan max)
    {
        if (min <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(min), "Minimum delay must be greater than zero");
        if (max < min)
            throw new ArgumentOutOfRangeException(nameof(max), "Maximum delay must be greater than minimum");

        _min = min;
        _max = max;
        _next = min;
    }

    public TimeSpan Next()
    {
        var result = _next;
        _next = result * 2;
        if (_next > _max)
            _next = _max;
        return result;
    }

    public void Reset()
    {
        _next = _min;
    }

    private readonly TimeSpan _min;
    private readonly TimeSpan _max;
    private TimeSpan _next;
}
