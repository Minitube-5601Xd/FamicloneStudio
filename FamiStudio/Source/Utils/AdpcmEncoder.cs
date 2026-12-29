using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace FamiStudio
{
    // ------------------------------------------------------------------------------------
    // FamiStudio: Dream Update : ADPCM encoders for the NEC uPD7756C, the OKI MSM6585, the VT32, the 3-bit ADPCM, the WR550400 and the VT369.
    //
    // The chips only decode, the data has to be prepared ahead of time (in a mask ROM for
    // the uPD7756C, streamed by the CPU for the MSM6585). The encoders search for the nibble
    // sequence that, decoded by the exact same algorithm as the emulators (Upd7756Apu.cs,
    // Msm6585Apu.cs), stays the closest to the wave : a beam search that keeps the best
    // decoder states (value + step) at each sample, much better than picking the best
    // nibble one sample at a time.
    // ------------------------------------------------------------------------------------
    public static class AdpcmEncoder
    {
        private const int BeamWidth = 24;

        // ------------------------------------------------------------------------
        // Common.
        // ------------------------------------------------------------------------

        // Resamples "wave" (meant to be heard at "waveRate") to "targetRate", with a fade
        // to 0 of "tailSeconds" at the end.
        public static short[] Prepare(short[] wave, float waveRate, float targetRate, float tailSeconds)
        {
            if (wave == null || wave.Length == 0)
                return new short[0];

            var ratio = targetRate / waveRate;
            var source = wave;

            if (ratio < 0.95f)
            {
                source = (short[])wave.Clone();
                WaveUtils.LowPassFilter(ref source, 0.45f * ratio, Math.Max(0.1f * ratio, 0.005f), 127);
            }

            var numSamples = Math.Max(1, (int)Math.Round(wave.Length * ratio));
            var resampled = new short[numSamples];
            WaveUtils.Resample(source, 0, source.Length, resampled);

            if (tailSeconds <= 0.0f)
                return resampled;

            // Fade to 0 so that the chip can end without a click.
            var tail = Math.Max(4, (int)(targetRate * tailSeconds));
            var result = new short[numSamples + tail];
            Array.Copy(resampled, result, numSamples);
            var last = resampled[numSamples - 1];
            for (int i = 0; i < tail; i++)
                result[numSamples + i] = (short)(last * (tail - 1 - i) / tail);

            return result;
        }

        // FamicloneStudio : the same for a loop, without a fade. The end has to continue at the start, so the filter goes around and the
        // loop is repeated until it fits in a multiple of "grid" samples without changing the note.
        public static short[] PrepareLoop(short[] wave, double waveRate, double targetRate, int grid)
        {
            if (wave == null || wave.Length == 0)
                return new short[0];

            var single  = wave.Length * targetRate / waveRate;
            var maximum = Math.Max(single, targetRate * 2.0);
            var best    = (length: 0, times: 1, cents: double.MaxValue);

            for (int times = 1; times * single <= maximum; times++)
            {
                var length = Math.Max(1, (int)Math.Round(times * single / grid)) * grid;
                var cents  = Math.Abs(1200.0 * Math.Log2(length / (times * single)));

                if (cents < best.cents)
                    best = (length, times, cents);
                if (cents < 0.5)
                    break;
            }

            if (best.times == 1 && best.length == wave.Length)
                return wave;

            var resampled = Resampling.ResampleLoop(Array.ConvertAll(wave, w => (double)w), best.times, best.length);
            return Array.ConvertAll(resampled, r => (short)Utils.Clamp((int)Math.Round(r), short.MinValue, short.MaxValue));
        }

        // Beam search over the decoder states. "Decode" gives the new value and step for a
        // nibble, or returns false if the nibble is not allowed (out of range).
        // These are structs so that each chip gets its own version of the search, that's twice as fast as calling a function for each nibble.
        private interface INibbleDecoder
        {
            bool Decode(int value, int step, int nibble, out int newValue, out int newStep);
        }

        private struct Upd7756Nibbles : INibbleDecoder
        {
            public bool Decode(int value, int step, int nibble, out int newValue, out int newStep) => DecodeUpd7756(value, step, nibble, out newValue, out newStep);
        }

        private struct Msm6585Nibbles : INibbleDecoder
        {
            public bool Decode(int value, int step, int nibble, out int newValue, out int newStep) => DecodeMsm6585(value, step, nibble, out newValue, out newStep);
        }

        private struct Vt32Nibbles : INibbleDecoder
        {
            public bool Decode(int value, int step, int nibble, out int newValue, out int newStep) => DecodeVt32(value, step, nibble, out newValue, out newStep);
        }

        private struct Adpcm3BitNibbles : INibbleDecoder
        {
            public bool Decode(int value, int step, int nibble, out int newValue, out int newStep) => DecodeAdpcm3Bit(value, step, nibble, out newValue, out newStep);
        }

        private struct Wr550400Nibbles : INibbleDecoder
        {
            public bool Decode(int value, int step, int nibble, out int newValue, out int newStep) => DecodeWr550400(value, step, nibble, out newValue, out newStep);
        }

        // "forbidden" has the nibbles that can't be used at some positions (bit mask).
        // "endValue" : if it isn't -1, the last value must be exactly that one, with the smallest step. Returns null if there is no way.
        private static byte[] BeamSearch<T>(int[] target, int startValue, int startStep, T decoder, Dictionary<int, int> forbidden = null, int endValue = -1) where T : struct, INibbleDecoder
        {
            const int K = BeamWidth;

            var n = target.Length;
            var nibbles = new byte[n];

            if (n == 0)
                return nibbles;

            var parents = new byte[n * K];
            var choices = new byte[n * K];

            var curValue = new int[K];
            var curStep  = new int[K];
            var curCost  = new long[K];
            var curCount = 1;

            var newValue  = new int[K];
            var newStep   = new int[K];
            var newCost   = new long[K];
            var newParent = new int[K];
            var newNibble = new int[K];

            curValue[0] = startValue;
            curStep[0]  = startStep;
            curCost[0]  = 0;

            for (int i = 0; i < n; i++)
            {
                var count = 0;
                var t = target[i];
                var skip = 0;
                forbidden?.TryGetValue(i, out skip);

                for (int b = 0; b < curCount; b++)
                {
                    // They are sorted, so nothing that comes from here on can be better than what there is.
                    if (count == K && curCost[b] >= newCost[K - 1])
                        break;

                    for (int nib = 0; nib < 16; nib++)
                    {
                        if ((skip & (1 << nib)) != 0)
                            continue;

                        if (!decoder.Decode(curValue[b], curStep[b], nib, out var v, out var s))
                            continue;

                        var err = (long)(t - v);
                        var cost = curCost[b] + err * err;

                        if (count == K && cost >= newCost[K - 1])
                            continue;

                        // Keep only the best path to each decoder state.
                        var dup = -1;
                        for (int j = 0; j < count; j++)
                        {
                            if (newValue[j] == v && newStep[j] == s)
                            {
                                dup = j;
                                break;
                            }
                        }

                        if (dup >= 0)
                        {
                            if (cost >= newCost[dup])
                                continue;

                            for (int j = dup; j < count - 1; j++)
                            {
                                newValue[j] = newValue[j + 1]; newStep[j] = newStep[j + 1]; newCost[j] = newCost[j + 1];
                                newParent[j] = newParent[j + 1]; newNibble[j] = newNibble[j + 1];
                            }
                            count--;
                        }

                        // Sorted insertion.
                        var pos = Math.Min(count, K - 1);
                        while (pos > 0 && newCost[pos - 1] > cost)
                        {
                            if (pos < K)
                            {
                                newValue[pos] = newValue[pos - 1]; newStep[pos] = newStep[pos - 1]; newCost[pos] = newCost[pos - 1];
                                newParent[pos] = newParent[pos - 1]; newNibble[pos] = newNibble[pos - 1];
                            }
                            pos--;
                        }

                        newValue[pos] = v; newStep[pos] = s; newCost[pos] = cost; newParent[pos] = b; newNibble[pos] = nib;
                        count = Math.Min(count + 1, K);
                    }
                }

                // Should never happen, but never get stuck.
                if (count == 0)
                {
                    newValue[0] = startValue; newStep[0] = startStep; newCost[0] = curCost[0]; newParent[0] = 0; newNibble[0] = 0;
                    count = 1;
                }

                for (int k = 0; k < count; k++)
                {
                    parents[i * K + k] = (byte)newParent[k];
                    choices[i * K + k] = (byte)newNibble[k];
                    curValue[k] = newValue[k];
                    curStep[k]  = newStep[k];
                    curCost[k]  = newCost[k];
                }

                curCount = count;

                // Keep the costs small.
                var minCost = curCost[0];
                for (int k = 0; k < curCount; k++)
                    curCost[k] -= minCost;
            }

            // Backtrack from the best final candidate.
            var idx = 0;

            if (endValue >= 0)
            {
                while (idx < curCount && (curValue[idx] != endValue || curStep[idx] != 0))
                    idx++;
                if (idx == curCount)
                    return null;
            }

            for (int i = n - 1; i >= 0; i--)
            {
                nibbles[i] = choices[i * K + idx];
                idx = parents[i * K + idx];
            }

            return nibbles;
        }

        // ------------------------------------------------------------------------
        // NEC uPD7756C.
        // ------------------------------------------------------------------------

        // Picks the divider (f + 1, 9 to 32) whose rate is the closest to "rate".
        public static int GetUpd7756Divider(float rate)
        {
            var div = (int)Math.Round(Upd7756Apu.ChipClock / 4.0 / rate);
            return Utils.Clamp(div, Upd7756Apu.MinDivider, Upd7756Apu.MaxDivider);
        }

        public static float GetUpd7756Rate(int divider)
        {
            return Upd7756Apu.ChipClock / 4.0f / divider;
        }

        private static bool DecodeUpd7756(int value, int step, int nibble, out int newValue, out int newStep)
        {
            newValue = value + Upd7756Apu.StepTable[step, nibble];
            newStep = Utils.Clamp(step + Upd7756Apu.StateTable[nibble], 0, 15);
            return newValue >= -256 && newValue <= 255; // 9-bit DAC.
        }

        // Builds a stand-alone mode ROM with a single sample (sample 0), as it would be in the
        // mask ROM of the chip. "wave" is meant to be heard at "waveRate".
        // Header (5) + offset (2) + dummy byte (1) + end (1), and each 256-nibble block takes 129 bytes.
        private const int Upd7756MaxNibbles = (Upd7756Apu.RomSize - 9) / 129 * 256;
        private const float Upd7756TailSeconds = 0.003f;

        public static byte[] EncodeUpd7756Rom(short[] wave, float waveRate, out int divider)
        {
            divider = GetUpd7756Divider(waveRate);

            var chipRate = GetUpd7756Rate(divider);

            // The whole sample must fit in the 256 Kbit ROM : cut the wave before encoding, so that
            // it still fades out at the end.
            var maxChipSamples = Upd7756MaxNibbles - Math.Max(4, (int)(chipRate * Upd7756TailSeconds)) - 2;
            var maxWaveSamples = (int)(maxChipSamples * waveRate / chipRate);
            if (wave != null && wave.Length > maxWaveSamples)
            {
                var cut = new short[maxWaveSamples];
                Array.Copy(wave, cut, maxWaveSamples);
                wave = cut;
            }

            var prepared = Prepare(wave, waveRate, chipRate, Upd7756TailSeconds);
            var target = new int[prepared.Length];
            for (int i = 0; i < target.Length; i++)
                target[i] = Utils.Clamp((prepared[i] + 64) >> 7, -256, 255);

            var nibbles = BeamSearch(target, 0, 0, new Upd7756Nibbles());

            // Header, offset table (byte offsets on the uPD7756), dummy byte, blocks, end.
            var rom = new List<byte>(nibbles.Length / 2 + 64);
            rom.AddRange(new byte[] { 0x00, 0x5a, 0xa5, 0x69, 0x55 });
            rom.Add(0x00);
            rom.Add(0x07);
            rom.Add(0x00); // Dummy byte.

            var f = (byte)(divider - 1);
            var count = Math.Min(nibbles.Length & ~1, Upd7756MaxNibbles);
            var pos = 0;

            while (pos < count)
            {
                var blockLen = Math.Min(256, count - pos);

                if (blockLen == 256)
                {
                    rom.Add((byte)(0x40 | f));
                }
                else
                {
                    rom.Add((byte)(0x80 | f));
                    rom.Add((byte)(blockLen - 1));
                }

                for (int i = 0; i < blockLen; i += 2)
                    rom.Add((byte)((nibbles[pos + i] << 4) | (i + 1 < blockLen ? nibbles[pos + i + 1] : 0)));

                pos += blockLen;
            }

            rom.Add(0x00); // End.

            return rom.ToArray();
        }

        // ------------------------------------------------------------------------
        // OKI MSM6585.
        // ------------------------------------------------------------------------

        // Picks the rate (0 = 4 kHz, 1 = 8 kHz, 2 = 16 kHz, 3 = 32 kHz) closest to "rate".
        public static int GetMsm6585RateCode(float rate)
        {
            var best = 0;
            var bestDist = double.MaxValue;

            for (int i = 0; i < 4; i++)
            {
                var dist = Math.Abs(Math.Log(rate / Msm6585Apu.RatesHz[i]));
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = i;
                }
            }

            return best;
        }

        private static bool DecodeMsm6585(int value, int step, int nibble, out int newValue, out int newStep)
        {
            newValue = Utils.Clamp(value + Msm6585Apu.DiffLookup[step * 16 + nibble], -2048, 2047);
            newStep = Utils.Clamp(step + Msm6585Apu.IndexShift[nibble & 7], 0, 48);
            return true;
        }

        // Bytes to stream to the FIFO, 2 nibbles per byte, high nibble first.
        public static byte[] EncodeMsm6585(short[] wave, float waveRate, out int rateCode)
        {
            rateCode = GetMsm6585RateCode(waveRate);

            var prepared = Prepare(wave, waveRate, Msm6585Apu.RatesHz[rateCode], 0.004f);
            var target = new int[prepared.Length];
            for (int i = 0; i < target.Length; i++)
                target[i] = Utils.Clamp((prepared[i] + 8) >> 4, -2048, 2047);

            var nibbles = BeamSearch(target, 0, 0, new Msm6585Nibbles());

            var bytes = new byte[(nibbles.Length + 1) / 2];
            for (int i = 0; i < nibbles.Length; i += 2)
                bytes[i / 2] = (byte)((nibbles[i] << 4) | (i + 1 < nibbles.Length ? nibbles[i + 1] : 0x08));

            return bytes;
        }

        // ------------------------------------------------------------------------
        // V.R. Technology VT32.
        // ------------------------------------------------------------------------

        private const float Vt32TailSeconds = 0.004f;

        private static bool DecodeVt32(int value, int step, int nibble, out int newValue, out int newStep)
        {
            Vt32Apu.Decode(value, step, nibble, out newValue, out newStep);
            return true;
        }

        // Bytes for the ADPCM mode, 2 nibbles per byte, high nibble first. $00 $00 $FF ends the sample, so
        // these 3 bytes can't be in the middle of the data.
        public static byte[] EncodeVt32Adpcm(short[] wave, float waveRate, float chipRate, bool seamless = false)
        {
            var prepared = seamless ? PrepareLoop(wave, waveRate, chipRate, 2) : Prepare(wave, waveRate, chipRate, Vt32TailSeconds);
            var target = new int[(prepared.Length + 1) & ~1];
            for (int i = 0; i < prepared.Length; i++)
                target[i] = Utils.Clamp((prepared[i] + 8) >> 4, -2048, 2047);

            var bytes = new byte[target.Length / 2 + 3];
            var forbidden = new Dictionary<int, int>();

            for (int pass = 0; ; pass++)
            {
                var nibbles = BeamSearch(target, 0, 0, new Vt32Nibbles(), forbidden);
                for (int i = 0; i < nibbles.Length; i += 2)
                    bytes[i / 2] = (byte)((nibbles[i] << 4) | nibbles[i + 1]);

                var clean = true;
                for (int i = 0; i < target.Length / 2 - 2; i++)
                {
                    if (Vt32Apu.IsAdpcmEnd(bytes, i))
                    {
                        // Encode again without it. If that takes too long, use the closest nibble (-0 instead of +0).
                        forbidden[i * 2 + 1] = 1 << 0;
                        if (pass >= 20)
                            bytes[i] = 0x08;
                        else
                            clean = false;
                    }
                }

                if (clean)
                    break;
            }

            bytes[bytes.Length - 1] = 0xff; // After 2 zeros.

            return bytes;
        }

        // Bytes for the PCM mode, 8 bits, unsigned. $FF ends the sample.
        public static byte[] EncodeVt32Pcm(short[] wave, float waveRate, float chipRate, bool seamless = false)
        {
            var prepared = seamless ? PrepareLoop(wave, waveRate, chipRate, 1) : Prepare(wave, waveRate, chipRate, Vt32TailSeconds);
            var bytes = new byte[prepared.Length + 1];
            for (int i = 0; i < prepared.Length; i++)
                bytes[i] = (byte)Utils.Clamp(((prepared[i] + 128) >> 8) + 0x80, 0x00, 0xfe);

            bytes[bytes.Length - 1] = 0xff;

            return bytes;
        }

        // ------------------------------------------------------------------------
        // UMC UM5100. 1 bit per sample, so what counts is the wave after the filter of the board, not each step.
        // ------------------------------------------------------------------------

        private const int   Um5100BeamWidth   = 48;
        private const int   Um5100Delay       = 3; // In bits. The filter needs some time to move.
        private const float Um5100TailSeconds = 0.004f;

        // Picks the speed of the cartridge (0 = slow, 1 = fast) that is the closest to "rate".
        public static int GetUm5100RateCode(float rate)
        {
            return rate * rate < (double)Um5100Apu.RatesHz[0] * Um5100Apu.RatesHz[1] ? 0 : 1;
        }

        private struct Um5100Path
        {
            public Um5100Apu.Decoder Decoder;
            public double Filter1;
            public double Filter2;
            public double Cost;
            public int    Parent;
            public int    Bit;

            public bool IsAlmostEqual(in Um5100Path o)
            {
                return Decoder.LastBit == o.Decoder.LastBit && Decoder.Run == o.Decoder.Run && Math.Abs(Filter2 - o.Filter2) < 2e-4 &&
                       Math.Abs(Filter1 - o.Filter1) < 4e-4 && Math.Abs(Decoder.Step - o.Decoder.Step) < 1e-3;
            }
        }

        // High bit first.
        public static byte[] EncodeUm5100(short[] wave, float waveRate, out int rateCode)
        {
            const int K = Um5100BeamWidth;

            rateCode = GetUm5100RateCode(waveRate);

            var rate = Um5100Apu.RatesHz[rateCode];
            var stepSpeed = Um5100Apu.GetStepSpeed(rate);
            var x = 1.0 / (rate * Um5100Apu.FilterSeconds);
            var decay = Math.Exp(-x);
            var cross = x * decay;

            var target = Prepare(wave, waveRate, rate, Um5100TailSeconds);
            var n = Math.Min((target.Length + Um5100Delay + 7) & ~7, Um5100Apu.MaxDataSize * 8);
            var fadeStart = n - Um5100Delay - (int)(rate * Um5100TailSeconds); // Only used if the sample is cut.
            var isCut = target.Length + Um5100Delay > n;

            var parents = new byte[n * K];
            var bits    = new byte[n * K];
            var paths   = new Um5100Path[K];
            var next    = new Um5100Path[K * 2];
            var costs   = new double[K * 2];
            var order   = new int[K * 2];
            var count   = 1;

            for (int i = 0; i < n; i++)
            {
                var j = i - Um5100Delay;
                var t = j >= 0 && j < target.Length ? target[j] / 32768.0 : 0.0;

                if (isCut && j > fadeStart)
                    t *= Math.Max(0.0, (n - 1 - i) / (rate * Um5100TailSeconds));

                for (int p = 0; p < count; p++)
                {
                    for (int bit = 0; bit < 2; bit++)
                    {
                        var path = paths[p];
                        var level = path.Decoder.Clock(bit, stepSpeed);
                        var d1 = path.Filter1 - level;
                        var d2 = path.Filter2 - level;
                        path.Filter1 = level + d1 * decay;
                        path.Filter2 = level + d2 * decay + d1 * cross;
                        path.Cost += (t - path.Filter2) * (t - path.Filter2);
                        path.Parent = p;
                        path.Bit = bit;

                        var idx = p * 2 + bit;
                        next[idx] = path;
                        costs[idx] = path.Cost;
                        order[idx] = idx;
                    }
                }

                Array.Sort(costs, order, 0, count * 2);

                var total = count * 2;
                var minCost = costs[0];
                count = 0;

                for (int c = 0; c < total && count < K; c++)
                {
                    ref var path = ref next[order[c]];
                    var repeated = false;

                    for (int p = 0; p < count && !repeated; p++)
                        repeated = path.IsAlmostEqual(paths[p]);

                    if (!repeated)
                    {
                        parents[i * K + count] = (byte)path.Parent;
                        bits[i * K + count] = (byte)path.Bit;
                        paths[count] = path;
                        paths[count++].Cost -= minCost;
                    }
                }
            }

            var bytes = new byte[n / 8];

            for (int i = n - 1, idx = 0; i >= 0; i--)
            {
                bytes[i >> 3] |= (byte)(bits[i * K + idx] << (7 - (i & 7)));
                idx = parents[i * K + idx];
            }

            return bytes;
        }

        // 8-bit PCM, the middle is $80 (DRIPGAME). Without the fade at the end, a loop keeps its length.
        public static byte[] EncodePcm8(short[] wave, float waveRate, float chipRate, bool fade = true, bool seamless = false)
        {
            var prepared = seamless ? PrepareLoop(wave, waveRate, chipRate, 1) : Prepare(wave, waveRate, chipRate, fade ? 0.002f : 0.0f);
            var bytes = new byte[prepared.Length];
            for (int i = 0; i < prepared.Length; i++)
                bytes[i] = (byte)Utils.Clamp(((prepared[i] + 128) >> 8) + 0x80, 0x00, 0xff);

            return bytes;
        }

        // The same with a sign and at the rate it has, for a chip that has its own interpolation (MXM-1).
        public static byte[] EncodeSignedPcm8(short[] wave, float rate, bool fade)
        {
            var bytes = EncodePcm8(wave, rate, rate, fade);
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] ^= 0x80;

            return bytes;
        }

        // ------------------------------------------------------------------------
        // 3-bit ADPCM (Taikee TK-8007).
        // ------------------------------------------------------------------------

        private static bool DecodeAdpcm3Bit(int value, int step, int code, out int newValue, out int newStep)
        {
            newValue = value;
            newStep = step;

            if (code >= Adpcm3BitApu.NumCodes)
                return false;

            Adpcm3BitApu.Decode(value, step, code, out newValue, out newStep);
            return true;
        }

        // Frames of 8 bytes, 21 codes each. The decoder is back to 0 at the end, with its smallest step, so
        // that it stays silent and can loop.
        public static byte[] EncodeAdpcm3Bit(short[] wave, float waveRate, float chipRate)
        {
            const int CodesPerFrame = Adpcm3BitApu.CodesPerFrame;

            var prepared = Prepare(wave, waveRate, chipRate, 0.004f);
            var numFrames = (prepared.Length + CodesPerFrame - 1) / CodesPerFrame;

            while (true)
            {
                var target = new int[numFrames * CodesPerFrame];
                for (int i = 0; i < prepared.Length; i++)
                    target[i] = Utils.Clamp((prepared[i] + 128) >> 8, -128, 127);

                var codes = BeamSearch(target, 0, 0, new Adpcm3BitNibbles());
                var bytes = new byte[numFrames * Adpcm3BitApu.BytesPerFrame];
                var value = 0;
                var step = 0;

                for (int i = 0; i < numFrames; i++)
                {
                    var frame = 0UL;
                    for (int j = 0; j < CodesPerFrame; j++)
                    {
                        var code = codes[i * CodesPerFrame + j];
                        frame |= (ulong)code << (j * 3);
                        Adpcm3BitApu.Decode(value, step, code, out value, out step);
                    }
                    BitConverter.GetBytes(frame).CopyTo(bytes, i * Adpcm3BitApu.BytesPerFrame);
                }

                if (value == 0 && step == 0)
                    return bytes;

                numFrames++; // A bit more silence.
            }
        }

        // ------------------------------------------------------------------------
        // 4-bit DAC (City Fighter IV).
        // ------------------------------------------------------------------------

        // One sample per byte, the closest of the 16 levels, that aren't evenly spaced.
        public static byte[] EncodeCf4Dac(short[] wave, float waveRate, float chipRate)
        {
            var prepared = Prepare(wave, waveRate, chipRate, 0.004f);
            var data = new byte[prepared.Length];
            var middle = Cf4DacApu.Levels[Cf4DacApu.MiddleCode];

            for (int i = 0; i < data.Length; i++)
            {
                var level = middle + prepared[i] / 65536.0;
                var best = 0;

                for (int j = 1; j < Cf4DacApu.NumLevels; j++)
                {
                    if (Math.Abs(Cf4DacApu.Levels[j] - level) < Math.Abs(Cf4DacApu.Levels[best] - level))
                        best = j;
                }

                data[i] = (byte)best;
            }

            return data;
        }

        // ------------------------------------------------------------------------
        // WR550400 / WR550402.
        // ------------------------------------------------------------------------

        // The voices of the real chips never go out of the 12 bits, so nobody knows what happens then. Never do it.
        private static bool DecodeWr550400(int value, int step, int nibble, out int newValue, out int newStep)
        {
            var next = value + Msm6585Apu.DiffLookup[step * 16 + nibble];
            Wr550400Apu.Decode(value, step, nibble, out newValue, out newStep);
            return newValue == next;
        }

        // Same as the real voices : ends at exactly "end", with the smallest step. Adds codes until it can, and only
        // encodes the last part again each time.
        private static byte[] EncodeWr550400Block(List<int> target, int start, int end)
        {
            const int TailCodes = 64;

            var split = Math.Max(0, target.Count - TailCodes);
            var body  = BeamSearch(target.GetRange(0, split).ToArray(), start, 0, new Wr550400Nibbles());
            var tail  = target.GetRange(split, target.Count - split);
            var value = start;
            var step  = 0;

            foreach (var code in body)
                Wr550400Apu.Decode(value, step, code, out value, out step);

            byte[] codes;
            while ((codes = BeamSearch(tail.ToArray(), value, step, new Wr550400Nibbles(), null, end)) == null)
                tail.Add(end);

            var result = new byte[body.Length + codes.Length];
            body.CopyTo(result, 0);
            codes.CopyTo(result, body.Length);
            return result;
        }

        private static byte[] EncodeWr550400Ramp(int start, int end)
        {
            var target = new List<int>();
            for (int i = 1; i <= Wr550400Apu.RampCodes; i++)
                target.Add(start + (end - start) * Math.Min(i, Wr550400Apu.RampCodes - 8) / (Wr550400Apu.RampCodes - 8));
            return EncodeWr550400Block(target, start, end);
        }

        private static readonly byte[] Wr550400RampUp   = EncodeWr550400Ramp(0, Wr550400Apu.MiddleValue);
        private static readonly byte[] Wr550400RampDown = EncodeWr550400Ramp(Wr550400Apu.MiddleValue, 0);

        // A mask ROM in the format of the chip, whose 8 inputs play the same voice : ramp up, the voice in blocks of up to 16384
        // codes, ramp down.
        public static byte[] EncodeWr550400Rom(short[] wave, float waveRate, float chipRate)
        {
            const int DataStart = 0x1000;
            const int MaxCodes  = (Wr550400Apu.SilentAddress - DataStart) / Wr550400Apu.BitsPerCode - Wr550400Apu.RampCodes * 3;

            var prepared = Prepare(wave, waveRate, chipRate, 0.004f);
            var target = new List<int>();
            for (int i = 0; i < Math.Min(prepared.Length, MaxCodes); i++)
                target.Add(Utils.Clamp(Wr550400Apu.MiddleValue + ((prepared[i] + 8) >> 4), 0, Wr550400Apu.MaxValue));

            var voice = EncodeWr550400Block(target, Wr550400Apu.MiddleValue, Wr550400Apu.MiddleValue);
            var blocks = new List<byte[]>();
            blocks.Add(Wr550400RampUp);
            for (int i = 0; i < voice.Length; i += Wr550400Apu.CodesPerBlock)
                blocks.Add(voice.AsSpan(i, Math.Min(Wr550400Apu.CodesPerBlock, voice.Length - i)).ToArray());
            blocks.Add(Wr550400RampDown);

            var numCodes = 0;
            foreach (var block in blocks)
                numCodes += Utils.RoundUp(block.Length, 2);

            var rom = new byte[(DataStart + numCodes * Wr550400Apu.BitsPerCode) / 8];

            void WriteBits(int address, int value, int count)
            {
                for (int i = 0; i < count; i++, address++)
                {
                    if ((value & (1 << i)) != 0)
                        rom[address >> 3] |= (byte)(1 << (address & 7));
                }
            }

            var entry = Wr550400Apu.NumSounds * Wr550400Apu.PointerBits;
            var data = DataStart;

            for (int i = 0; i < Wr550400Apu.NumSounds; i++)
                WriteBits(i * Wr550400Apu.PointerBits, entry, Wr550400Apu.PointerBits);

            foreach (var block in blocks)
            {
                WriteBits(entry, ((block.Length * Wr550400Apu.BitsPerCode - 1) << 4) | Wr550400Apu.EntryFlags, 20);
                WriteBits(entry + 20, data, 20);
                entry += Wr550400Apu.EntryBits;

                for (int i = 0; i < block.Length; i++)
                    WriteBits(data + i * Wr550400Apu.BitsPerCode, block[i], Wr550400Apu.BitsPerCode);
                data += Utils.RoundUp(block.Length, 2) * Wr550400Apu.BitsPerCode; // The data of the real chips always starts at a whole byte.
            }

            return rom;
        }

        // ------------------------------------------------------------------------
        // V.R. Technology VT369.
        // ------------------------------------------------------------------------

        // Each frame of 48 samples has a header with 2 bits for the predictor, 4 for the step size,
        // and 2 to change the step size in the middle of the frame. All the headers are tried for
        // each frame with a quick search, then the best ones with a proper beam search, starting
        // from the best few ways to encode what came before.
        private const int Vt369FrameBeam  = 3;  // Encodings kept from one frame to the next.
        private const int Vt369Headers    = 6;  // Headers that get the full search.
        private const int Vt369SampleBeam = 12;

        private class Vt369Path
        {
            public int Y1;
            public int Y2;
            public long Cost;
            public byte[] Frame;
            public Vt369Path Prev;
        }

        // The closest that the chip can get to each target (-128 to 127), for each row of the step table and each prediction. Everything
        // wraps at 8 bits, so 1 MB has all the answers. Looking for the best of the 16 codes every time was most of the work.
        private static class Vt369Closest
        {
            public static readonly sbyte[] Table = Build();

            private static sbyte[] Build()
            {
                var table = new sbyte[16 * 256 * 256];
                Span<int> values = stackalloc int[16];

                for (int row = 0; row < 16; row++)
                {
                    for (int prediction = 0; prediction < 256; prediction++)
                    {
                        for (int c = 0; c < 16; c++)
                            values[c] = (sbyte)(Vt369Apu.StepTable[row, c] + prediction);

                        for (int target = -128; target < 128; target++)
                        {
                            var best = values[0];
                            foreach (var v in values)
                            {
                                if (Math.Abs(target - v) < Math.Abs(target - best))
                                    best = v;
                            }

                            table[(row << 16) | (prediction << 8) | (target + 128)] = (sbyte)best;
                        }
                    }
                }

                return table;
            }
        }

        // What Vt369Apu.Decode adds the step to.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int PredictVt369(int mode, int y1, int y2)
        {
            switch (mode)
            {
                case 0:  return 0;
                case 1:  return y1;
                case 2:  return y1 * 2 - y2;
                default: return y1 - (y2 >> 1);
            }
        }

        // Follows the target with the best code each time. Returns the error.
        private static long FollowVt369(int mode, int row, ReadOnlySpan<int> target, ref int y1, ref int y2)
        {
            var table = new ReadOnlySpan<sbyte>(Vt369Closest.Table, row << 16, 0x10000);
            var cost = 0L;

            foreach (var t in target)
            {
                int y = table[((PredictVt369(mode, y1, y2) & 0xff) << 8) | (t + 128)];
                cost += (t - y) * (t - y);
                y2 = y1;
                y1 = y;
            }

            return cost;
        }

        private static Vt369Path EncodeVt369Frame(int[] target, int offset, int header, Vt369Path prev)
        {
            const int N = Vt369Apu.FrameCodes;
            const int K = Vt369SampleBeam;

            var mode = (header >> 4) & 3;
            var parents = new byte[N * K];
            var choices = new byte[N * K];
            var cur = new (int y1, int y2, long cost)[K];
            var next = new (int y1, int y2, long cost)[K];
            var count = 1;
            Span<int> steps = stackalloc int[16];

            cur[0] = (prev.Y1, prev.Y2, 0);

            for (int i = 0; i < N; i++)
            {
                var t = target[offset + i];
                var newCount = 0;

                if (i % (N / 2) == 0)
                {
                    var row = Vt369Apu.GetRow(header, i / (N / 2));
                    for (int c = 0; c < 16; c++)
                        steps[c] = Vt369Apu.StepTable[row, c];
                }

                for (int b = 0; b < count; b++)
                {
                    // They are sorted, so nothing that comes from here on can be better than what there is.
                    if (newCount == K && cur[b].cost >= next[K - 1].cost)
                        break;

                    var prediction = PredictVt369(mode, cur[b].y1, cur[b].y2);

                    for (int c = 0; c < steps.Length; c++)
                    {
                        int y = (sbyte)(steps[c] + prediction);
                        var cost = cur[b].cost + (t - y) * (t - y);

                        if (newCount == K && cost >= next[K - 1].cost)
                            continue;

                        // Same state, keep the best one only.
                        var dup = -1;
                        for (int j = 0; j < newCount; j++)
                        {
                            if (next[j].y1 == y && next[j].y2 == cur[b].y1)
                            {
                                dup = j;
                                break;
                            }
                        }

                        if (dup >= 0 && next[dup].cost <= cost)
                            continue;

                        var pos = dup >= 0 ? dup : Math.Min(newCount, K - 1);
                        while (pos > 0 && next[pos - 1].cost > cost)
                        {
                            next[pos] = next[pos - 1];
                            parents[i * K + pos] = parents[i * K + pos - 1];
                            choices[i * K + pos] = choices[i * K + pos - 1];
                            pos--;
                        }

                        next[pos] = (y, cur[b].y1, cost);
                        parents[i * K + pos] = (byte)b;
                        choices[i * K + pos] = (byte)c;

                        if (dup < 0)
                            newCount = Math.Min(newCount + 1, K);
                    }
                }

                (cur, next) = (next, cur);
                count = newCount;
            }

            var frame = new byte[Vt369Apu.FrameBytes];
            frame[0] = (byte)header;

            var idx = 0;
            for (int i = N - 1; i >= 0; i--)
            {
                frame[1 + i / 2] |= (byte)(choices[i * K + idx] << ((i & 1) * 4)); // Low nibble first.
                idx = parents[i * K + idx];
            }

            return new Vt369Path() { Y1 = cur[0].y1, Y2 = cur[0].y2, Cost = prev.Cost + cur[0].cost, Frame = frame, Prev = prev };
        }

        // "wave" is meant to be heard at "waveRate". With "loop", the first frame doesn't use the values before it.
        public static byte[] EncodeVt369(short[] wave, float waveRate, float chipRate, bool loop = false, bool seamless = false)
        {
            const int N = Vt369Apu.FrameCodes;

            var prepared = seamless ? PrepareLoop(wave, waveRate, chipRate, N) : Prepare(wave, waveRate, chipRate, 0.004f);
            var numFrames = (prepared.Length + N - 1) / N;
            var target = new int[numFrames * N];
            for (int i = 0; i < prepared.Length; i++)
                target[i] = Utils.Clamp((prepared[i] + 128) >> 8, -128, 127);

            var paths = new List<Vt369Path>() { new Vt369Path() };
            var tries = new List<(long cost, int header, Vt369Path path)>();

            for (int f = 0; f < numFrames; f++)
            {
                var offset = f * N;
                tries.Clear();

                // Quick search, one sample at a time.
                foreach (var path in paths)
                {
                    for (int low = 0; low < (loop && f == 0 ? 16 : 64); low++) // Predictor and step size.
                    {
                        var mode = low >> 4;
                        var midY1 = path.Y1;
                        var midY2 = path.Y2;
                        var midCost = path.Cost + FollowVt369(mode, low & 15, target.AsSpan(offset, N / 2), ref midY1, ref midY2);

                        for (int high = 0; high < 4; high++) // Step size of the second half.
                        {
                            var header = low | (high << 6);
                            if (header == Vt369Apu.EndMarker)
                                continue;

                            var y1 = midY1;
                            var y2 = midY2;
                            var cost = midCost + FollowVt369(mode, Vt369Apu.GetRow(header, 1), target.AsSpan(offset + N / 2, N / 2), ref y1, ref y2);

                            tries.Add((cost, header, path));
                        }
                    }
                }

                tries.Sort((a, b) => a.cost != b.cost ? a.cost.CompareTo(b.cost) : a.header.CompareTo(b.header));

                // Full search with the best headers.
                var newPaths = new List<Vt369Path>();
                for (int i = 0; i < Math.Min(Vt369Headers, tries.Count); i++)
                    newPaths.Add(EncodeVt369Frame(target, offset, tries[i].header, tries[i].path));

                newPaths.Sort((a, b) => a.Cost.CompareTo(b.Cost));
                if (newPaths.Count > Vt369FrameBeam)
                    newPaths.RemoveRange(Vt369FrameBeam, newPaths.Count - Vt369FrameBeam);

                paths = newPaths;
            }

            var bytes = new byte[numFrames * Vt369Apu.FrameBytes + 1];
            var p = paths[0];
            for (int f = numFrames - 1; f >= 0; f--)
            {
                Array.Copy(p.Frame, 0, bytes, f * Vt369Apu.FrameBytes, Vt369Apu.FrameBytes);
                p = p.Prev;
            }
            bytes[bytes.Length - 1] = Vt369Apu.EndMarker;

            return bytes;
        }

        // Decoders, to measure the quality of the encoders (tests). Values are in DAC units.
        public static int[] DecodeVt369(byte[] data)
        {
            var output = new List<int>();
            var y1 = 0;
            var y2 = 0;

            for (int pos = 0; pos + Vt369Apu.FrameBytes <= data.Length && data[pos] != Vt369Apu.EndMarker; pos += Vt369Apu.FrameBytes)
            {
                for (int i = 0; i < Vt369Apu.FrameCodes; i++)
                {
                    var code = (data[pos + 1 + i / 2] >> ((i & 1) * 4)) & 15;
                    var y = Vt369Apu.Decode((data[pos] >> 4) & 3, Vt369Apu.StepTable[Vt369Apu.GetRow(data[pos], i / (Vt369Apu.FrameCodes / 2)), code], y1, y2);
                    y2 = y1;
                    y1 = y;
                    output.Add(y);
                }
            }

            return output.ToArray();
        }

    }
}
