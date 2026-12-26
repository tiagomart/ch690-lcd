using System.Numerics;
using Ch690.Imaging;

namespace Ch690.Audio;

/// <summary>Turns sound into the levels that are drawn. Quiet and loud music look alike, because the levels follow the peaks.</summary>
public sealed class SoundAnalyzer
{
    public const int SampleRate = 48000;

    /// <summary>How many samples are analyzed at a time. It must be a power of two.</summary>
    public const int WindowLength = 2048;

    private const float LowestFrequency = 40;
    private const float HighestFrequency = 14000;

    /// <summary>In decibels below the recent peak, what is drawn as nothing.</summary>
    private const float Range = 38;

    /// <summary>In decibels, so noise that nobody hears is not enlarged.</summary>
    private const float LowestPeak = -55;
    private const float PeakFall = 0.2f;

    /// <summary>In decibels per octave. Music is weaker in the high sounds, which would hardly be seen.</summary>
    private const float Tilt = 3.5f;

    private const float Rise = 0.75f;
    private const float Fall = 0.07f;

    private static readonly float[] Window =
        [.. Enumerable.Range(0, WindowLength).Select(i => 0.5f - 0.5f * MathF.Cos(MathF.Tau * i / WindowLength))];

    private readonly Complex[] _spectrum = new Complex[WindowLength];
    private float _peak = LowestPeak;
    private SoundFrame _frame = SoundFrame.Silent;

    /// <summary>To be called at every drawing.</summary>
    /// <param name="samples">The last ones, from -1 to 1 and the newest at the end.</param>
    public SoundFrame Analyze(ReadOnlySpan<float> samples)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(samples.Length, WindowLength);
        for (int i = 0; i < samples.Length; i++)
            _spectrum[i] = samples[i] * Window[i];
        Transform(_spectrum);

        var decibels = new float[SoundFrame.BandCount];
        for (int band = 0; band < decibels.Length; band++)
            decibels[band] = Measure(GetFrequency(band), GetFrequency(band + 1));
        _peak = Math.Max(Math.Max(_peak - PeakFall, LowestPeak), decibels.Max());

        var levels = new float[SoundFrame.BandCount];
        for (int band = 0; band < levels.Length; band++)
        {
            float level = MathF.Pow(Math.Clamp(1 + (decibels[band] - _peak) / Range, 0, 1), 1.5f);
            float previous = _frame.Levels[band];
            levels[band] = level > previous ? previous + (level - previous) * Rise : Math.Max(level, previous - Fall);
        }

        if (levels.All(level => level == 0) && _frame.Rows.All(row => row.All(level => level == 0)))
            return _frame;

        float step = 0.06f + 0.3f * levels.Take(6).Average();
        _frame = new SoundFrame([levels, .. _frame.Rows.Take(SoundFrame.RowCount - 1)], (_frame.Phase + step) % MathF.Tau);
        return _frame;
    }

    private static float GetFrequency(int band) =>
        LowestFrequency * MathF.Pow(HighestFrequency / LowestFrequency, (float)band / SoundFrame.BandCount);

    /// <summary>The strongest sound between two frequencies, in decibels; a pure tone at full volume is 0 before the tilt.</summary>
    private float Measure(float from, float to)
    {
        const float width = (float)SampleRate / WindowLength;
        const float full = WindowLength / 4f;
        float first = from / width, last = to / width;

        // The lowest bands are narrower than what can be told apart, so they blend their neighbors.
        double strongest = Math.Max(GetMagnitude(first), GetMagnitude(last));
        for (int i = (int)first + 1; i < last; i++)
            strongest = Math.Max(strongest, _spectrum[i].Magnitude);
        return strongest == 0
            ? float.NegativeInfinity
            : 20 * MathF.Log10((float)strongest / full) + Tilt * MathF.Log2(from / LowestFrequency);
    }

    private double GetMagnitude(float position)
    {
        int index = (int)position;
        double next = position - index;
        return _spectrum[index].Magnitude * (1 - next) + _spectrum[index + 1].Magnitude * next;
    }

    /// <summary>The fast Fourier transform, in place.</summary>
    private static void Transform(Span<Complex> values)
    {
        int bits = BitOperations.Log2((uint)values.Length);
        for (int i = 0; i < values.Length; i++)
        {
            int mirrored = 0;
            for (int bit = 0; bit < bits; bit++)
                mirrored |= ((i >> bit) & 1) << (bits - 1 - bit);
            if (mirrored > i)
                (values[i], values[mirrored]) = (values[mirrored], values[i]);
        }

        for (int half = 1; half < values.Length; half *= 2)
        {
            Complex turn = Complex.FromPolarCoordinates(1, -Math.PI / half);
            for (int start = 0; start < values.Length; start += 2 * half)
            {
                Complex factor = 1;
                for (int i = start; i < start + half; i++)
                {
                    Complex odd = values[i + half] * factor;
                    values[i + half] = values[i] - odd;
                    values[i] += odd;
                    factor *= turn;
                }
            }
        }
    }
}
