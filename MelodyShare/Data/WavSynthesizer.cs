namespace MelodyShare.Data;

/// <summary>Phong cách phối khí cho một bài nhạc mẫu.</summary>
public record SynthStyle(int Bpm, bool Minor, double Drums, double Brightness, int RootSemitone);

/// <summary>
/// Sinh một đoạn nhạc ngắn (WAV PCM 16-bit mono) hoàn toàn bằng thuật toán:
/// hoà âm theo vòng hợp âm + bass + giai điệu rải nốt + trống đơn giản.
/// Dùng để tạo dữ liệu mẫu có thể nghe được ngay mà không cần kèm file nhạc có bản quyền.
/// Cùng một seed luôn sinh ra cùng một bài (có thể tạo lại nếu file bị xoá).
/// </summary>
public static class WavSynthesizer
{
    public const int SampleRate = 16000;

    private static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly int[] Minor = { 0, 2, 3, 5, 7, 8, 10 };

    private static readonly int[][] Progressions =
    {
        new[] { 0, 5, 3, 4 },   // I - vi - IV - V
        new[] { 0, 4, 5, 3 },   // I - V - vi - IV
        new[] { 5, 3, 0, 4 },   // vi - IV - I - V
        new[] { 0, 3, 4, 3 },   // I - IV - V - IV
        new[] { 0, 2, 3, 4 }    // I - iii - IV - V
    };

    public static byte[] Generate(int seed, SynthStyle style, int seconds)
    {
        var random = new Random(seed);
        var total = SampleRate * seconds;
        var buffer = new float[total];

        var scale = style.Minor ? Minor : Major;
        var progression = Progressions[random.Next(Progressions.Length)];
        var beat = 60.0 / style.Bpm;
        var bar = beat * 4;
        var rootFreq = 220.0 * Math.Pow(2, style.RootSemitone / 12.0); // quanh A3

        // Mô-típ giai điệu 8 nốt móc đơn, lặp lại có biến tấu để nghe "có bài".
        var motif = Enumerable.Range(0, 8).Select(_ => random.Next(-1, 5)).ToArray();
        var rests = Enumerable.Range(0, 8).Select(_ => random.NextDouble() < 0.2).ToArray();

        var barIndex = 0;
        for (var t = 0.0; t < seconds - 0.5; t += bar, barIndex++)
        {
            var degree = progression[barIndex % progression.Length];
            var chord = new[] { NoteOf(scale, degree), NoteOf(scale, degree + 2), NoteOf(scale, degree + 4) };

            // Pad hợp âm (êm, tấn công chậm).
            foreach (var semi in chord)
            {
                AddTone(buffer, t, bar, Freq(rootFreq, semi), 0.06, attack: 0.25, release: 0.4, brightness: 0.1);
            }

            // Bass: nốt gốc ở phách 1 và 3.
            for (var b = 0; b < 4; b += 2)
            {
                AddTone(buffer, t + b * beat, beat * 1.8, Freq(rootFreq, chord[0] - 12), 0.22, attack: 0.01, release: 0.2, brightness: 0.05);
            }

            // Giai điệu: 8 nốt móc đơn / ô nhịp, theo mô-típ + nốt trong hợp âm.
            var variation = barIndex % 4 == 3 ? random.Next(-2, 3) : 0;
            for (var n = 0; n < 8; n++)
            {
                if (rests[n] && barIndex % 2 == 0)
                {
                    continue;
                }

                var step = motif[n] + variation;
                var semi = step % 2 == 0 ? chord[Math.Abs(step / 2) % 3] + 12 : NoteOf(scale, degree + step) + 12;
                AddTone(buffer, t + n * beat / 2, beat * 0.55, Freq(rootFreq, semi), 0.13, attack: 0.008, release: 0.12, brightness: style.Brightness);
            }

            // Trống.
            if (style.Drums > 0)
            {
                for (var b = 0; b < 4; b++)
                {
                    var at = t + b * beat;
                    if (b % 2 == 0) AddKick(buffer, at, 0.55 * style.Drums);
                    else AddNoise(buffer, at, 0.12, 0.22 * style.Drums, random, highPass: false);
                    AddNoise(buffer, at + beat / 2, 0.035, 0.07 * style.Drums, random, highPass: true);
                }
            }
        }

        ApplyFades(buffer);
        Normalize(buffer, 0.85f);
        return ToWav(buffer);
    }

    private static int NoteOf(int[] scale, int degree)
    {
        var octave = (int)Math.Floor(degree / 7.0);
        var index = ((degree % 7) + 7) % 7;
        return scale[index] + 12 * octave;
    }

    private static double Freq(double root, int semitone) => root * Math.Pow(2, semitone / 12.0);

    private static void AddTone(float[] buffer, double start, double duration, double freq, double volume,
        double attack, double release, double brightness)
    {
        var s0 = (int)(start * SampleRate);
        var len = (int)((duration + release) * SampleRate);
        for (var i = 0; i < len; i++)
        {
            var index = s0 + i;
            if (index >= buffer.Length) break;

            var time = (double)i / SampleRate;
            double env;
            if (time < attack) env = time / attack;
            else if (time < duration) env = 1.0 - 0.35 * (time - attack) / Math.Max(duration - attack, 0.001);
            else env = 0.65 * Math.Max(0, 1 - (time - duration) / release);

            var phase = 2 * Math.PI * freq * time;
            var sample = Math.Sin(phase) + brightness * Math.Sin(2 * phase) + brightness * 0.5 * Math.Sin(3 * phase);
            buffer[index] += (float)(sample * env * volume);
        }
    }

    private static void AddKick(float[] buffer, double start, double volume)
    {
        var s0 = (int)(start * SampleRate);
        var len = (int)(0.18 * SampleRate);
        var phase = 0.0;
        for (var i = 0; i < len && s0 + i < buffer.Length; i++)
        {
            var time = (double)i / SampleRate;
            var freq = 50 + 90 * Math.Exp(-time * 30);
            phase += 2 * Math.PI * freq / SampleRate;
            buffer[s0 + i] += (float)(Math.Sin(phase) * Math.Exp(-time * 18) * volume);
        }
    }

    private static void AddNoise(float[] buffer, double start, double duration, double volume, Random random, bool highPass)
    {
        var s0 = (int)(start * SampleRate);
        var len = (int)(duration * SampleRate);
        var previous = 0.0;
        for (var i = 0; i < len && s0 + i < buffer.Length; i++)
        {
            var noise = random.NextDouble() * 2 - 1;
            var value = highPass ? noise - previous : noise;
            previous = noise;
            var env = Math.Exp(-(double)i / len * 5);
            buffer[s0 + i] += (float)(value * env * volume);
        }
    }

    private static void ApplyFades(float[] buffer)
    {
        var fade = SampleRate; // 1 giây
        for (var i = 0; i < fade && i < buffer.Length; i++)
        {
            var k = (float)i / fade;
            buffer[i] *= k;
            buffer[buffer.Length - 1 - i] *= k;
        }
    }

    private static void Normalize(float[] buffer, float peak)
    {
        var max = buffer.Max(Math.Abs);
        if (max <= 0) return;
        var gain = peak / max;
        for (var i = 0; i < buffer.Length; i++)
        {
            buffer[i] *= gain;
        }
    }

    private static byte[] ToWav(float[] samples)
    {
        using var stream = new MemoryStream(44 + samples.Length * 2);
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + samples.Length * 2);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);              // PCM
        writer.Write((short)1);              // mono
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2);        // byte rate
        writer.Write((short)2);              // block align
        writer.Write((short)16);             // bits per sample
        writer.Write("data"u8);
        writer.Write(samples.Length * 2);
        foreach (var sample in samples)
        {
            writer.Write((short)Math.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue));
        }

        writer.Flush();
        return stream.ToArray();
    }
}
