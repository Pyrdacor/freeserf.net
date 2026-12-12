using Freeserf.Data;

namespace Freeserf.Audio.Bass
{
    internal class WavePlayer : MusicPlayer
    {
        public WavePlayer(DataSource dataSource)
            : base(dataSource)
        {

        }

        unsafe protected override Audio.ITrack CreateTrack(int trackID)
        {
            bool dos = DataSource.DosSounds(dataSource);
            int level = dos ? -32 : 0;
            var soundData = dataSource.GetSound((uint)trackID);

            if (trackID == 62 && dos)
            {
                // The smelter clip is the only one not centred on 32: its samples
                // lie in 0..15 around 8, followed by silence padding at 32. Played
                // as is, the offset and the jump to the padding give a loud click on
                // every repeat. Centre it on 8.
                level = -8;
            }

            if (dos)
            {
                // The DOS clips end with silence padding (byte 32). A looped sound
                // repeats that padding as an audible pause, so it is cut off here.
                // Work sounds are loops in the original game, where the padding was
                // not part of the loop either.
                uint size = soundData.Size;

                while (size > 0 && soundData.PeekByte(size - 1) == 32)
                {
                    --size;
                }

                if (size > 0 && size < soundData.Size)
                    soundData = soundData.GetSubBuffer(0, size);
            }

            short[] data = SFX.ConvertToWav(soundData, level);
            byte[] byteData = new byte[data.Length * sizeof(short)];
            System.Buffer.BlockCopy(data, 0, byteData, 0, byteData.Length);

            return new WaveMusic(byteData);
        }
    }
}
