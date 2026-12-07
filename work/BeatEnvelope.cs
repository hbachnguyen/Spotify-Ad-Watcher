using System;

internal sealed class BeatEnvelope
{
    float baseline, previous, pulse;
    bool initialized;

    internal float Sample(float peak)
    {
        if (!initialized) { baseline = previous = peak; initialized = true; }
        float rise = peak - previous;
        float excess = peak - baseline;
        // Suppress small fluctuations around the recent level, even in quiet passages.
        float onset = Math.Max(0, Math.Min(excess - (.016f + baseline * .09f),
                                           2.5f * (rise - .008f)));
        float accent = Math.Min(1, onset / (.19f + baseline * .26f));
        pulse = Math.Max(accent, pulse * .78f);
        baseline += (peak - baseline) * .10f;
        previous = peak;
        if (peak < .001f) return 0;
        return Math.Min(1, pulse + .10f * peak * peak);
    }

    internal void Reset() { initialized = false; pulse = 0; }
}
