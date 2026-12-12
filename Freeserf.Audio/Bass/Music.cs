using System;

namespace Freeserf.Audio.Bass
{
    internal abstract class Music : Audio.ITrack, IDisposable
    {
        public enum Type
        {
            Midi,
            Mod,
            Sfx
        }

        int channel = 0;
        bool disposed = false;
        Type kind;

        protected Music(byte[] data, Type type)
        {
            kind = type;

            switch (type)
            {
                case Type.Mod:
                    channel = BassLib.LoadModMusic(data);
                    break;
                case Type.Sfx:
                    channel = BassLib.LoadSfxMusic(data);
                    break;
            }

            if (channel == 0)
                Log.Warn.Write(ErrorSystemType.Audio, $"Failed to load music from data: {BassLib.LastError}");
        }

        protected Music(int channel)
        {
            this.channel = channel;
        }

        public int Channel => channel;

        public bool IsPlaying => !disposed && channel != 0 && BassLib.Initialized && BassLib.IsPlaying(channel) && !BassLib.IsFinished(channel);

        // Lets the sample continue at its end instead of stopping there. Only sound
        // effects are backed by a stream provider that can wrap around; music keeps
        // its old behaviour.
        public void RequestContinue()
        {
            if (!disposed && channel != 0 && kind == Type.Sfx)
                BassLib.RequestContinue(channel);
        }

        // Ends the sample at its next end, used when its source went silent.
        public void RequestStop()
        {
            if (!disposed && channel != 0 && kind == Type.Sfx)
                BassLib.RequestStop(channel);
        }

        public void Play(Audio.Player player)
        {
            if (!disposed && channel != 0 && BassLib.Initialized)
            {
                (player as MusicPlayer).SetCurrentChannel(channel);

                if (player.Enabled)
                    BassLib.Play(channel, true);
            }
        }

        protected abstract void FreeMusic(int channel);

        public void Dispose()
        {
            if (!disposed)
            {
                if (channel != 0)
                {
                    FreeMusic(channel);
                    channel = 0;
                }

                disposed = true;
            }
        }
    }
}
