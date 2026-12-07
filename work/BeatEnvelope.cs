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
        // Measure rises against the local level so steady audio stays quiet.
        float onset = Math.Max(0, Math.Min(excess - (.009f + baseline * .06f),
                                           3f * (rise - .004f)));
        float accent = Math.Min(1, onset / (.14f + baseline * .21f));
        // Lift softer accents while keeping full-strength hits at the same height.
        accent *= 1.65f - .65f * accent;
        pulse = Math.Max(accent, pulse * .78f);
        baseline += (peak - baseline) * .10f;
        previous = peak;
        if (peak < .001f) return 0;
        return Math.Min(1, pulse + .10f * peak * peak);
    }

    internal void Reset() { initialized = false; pulse = 0; }
}
