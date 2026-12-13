using System;

namespace Freeserf.Audio
{
    /// <summary>
    /// The music player of the Amiga version uses vertical blank timing. There the speed
    /// command (Fxx) always sets the ticks per row, also for values of 0x20 and above.
    /// ProTracker players like BASS use CIA timing instead, where these values set the BPM.
    /// The music then plays much slower after the first of these commands.
    /// </summary>
    public static class ModTiming
    {
        const int HeaderSize = 1084;
        const int OrderListOffset = 952;
        const int OrderListLength = 128;
        const int ChannelCount = 4;
        const int RowSize = ChannelCount * 4;
        const int PatternSize = 64 * RowSize;
        const int EffectSpeed = 0xF;
        const int MaxSpeed = 0x1F;
        const int MinBpm = 0x20;
        const int VBlankBpm = 125; // 50 ticks per second

        /// <summary>
        /// Converts the speed commands of 0x20 and above into a speed of 0x1F and a BPM which
        /// gives the row the same length. As the original BPM is always 125, every other speed
        /// command gets a BPM of 125 so the BPM is restored afterwards.
        /// </summary>
        public static byte[] ConvertVBlankSpeeds(byte[] module)
        {
            if (module.Length < HeaderSize)
                return module;

            var result = (byte[])module.Clone();
            int patternCount = 0;

            foreach (var pattern in result.AsSpan(OrderListOffset, OrderListLength))
                patternCount = Math.Max(patternCount, pattern + 1);

            patternCount = Math.Min(patternCount, (result.Length - HeaderSize) / PatternSize);

            for (int row = 0; row < patternCount * 64; ++row)
                ConvertRow(result.AsSpan(HeaderSize + row * RowSize, RowSize));

            return result;
        }

        static void ConvertRow(Span<byte> row)
        {
            int speed = 0;
            int freeChannel = -1;

            for (int channel = 0; channel < ChannelCount; ++channel)
            {
                var cell = row.Slice(channel * 4, 4);
                int effect = cell[2] & 0x0F;

                if (effect == EffectSpeed && cell[3] != 0)
                {
                    speed = cell[3];

                    if (speed > MaxSpeed)
                        cell[3] = MaxSpeed;
                }
                else if (effect == 0 && cell[3] == 0 && freeChannel == -1)
                {
                    freeChannel = channel;
                }
            }

            // without a free effect slot the BPM stays unchanged, so the row is just shorter
            if (speed == 0 || freeChannel == -1)
                return;

            // a row lasts speed * 2.5 / BPM seconds
            int bpm = speed > MaxSpeed
                ? Math.Max(MinBpm, (int)Math.Round(VBlankBpm * MaxSpeed / (double)speed))
                : VBlankBpm;
            var freeCell = row.Slice(freeChannel * 4, 4);
            freeCell[2] = (byte)((freeCell[2] & 0xF0) | EffectSpeed);
            freeCell[3] = (byte)bpm;
        }
    }
}
