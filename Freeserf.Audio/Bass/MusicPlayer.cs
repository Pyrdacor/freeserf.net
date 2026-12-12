using System.Collections.Generic;
using Freeserf.Data;

namespace Freeserf.Audio.Bass
{
    internal abstract class MusicPlayer : Audio.Player, Audio.IVolumeController
    {
        protected DataSource dataSource = null;
        bool enabled = true;
        int currentChannel = 0;
        float volume = 1.0f;
        readonly Dictionary<int, SfxVoices> sfxVoices = new Dictionary<int, SfxVoices>();

        public MusicPlayer(DataSource dataSource)
        {
            this.dataSource = dataSource;
        }

        public override bool Enabled
        {
            get => enabled;
            set
            {
                if (enabled == value)
                    return;

                enabled = value;

                if (enabled && currentChannel != 0)
                {
                    BassLib.Play(currentChannel, true);
                    BassLib.StartAll();
                }
                else if (!enabled)
                {
                    // The voices of the sound effects are not restarted by StartAll,
                    // so they are released here.
                    foreach (var voices in sfxVoices.Values)
                        voices.FreeAll();

                    BassLib.Stop(currentChannel);
                }
            }
        }

        public float Volume
        {
            get => volume;
            set
            {
                volume = Misc.Clamp(0.0f, value, 1.0f);

                if (currentChannel != 0)
                    BassLib.SetVolume(currentChannel, volume);

                foreach (var voices in sfxVoices.Values)
                    voices.SetVolume(volume);
            }
        }

        public override Audio.IVolumeController GetVolumeController()
        {
            return this;
        }

        public void SetVolume(float volume)
        {
            Volume = volume;
        }

        public override void Stop()
        {
            if (enabled && currentChannel != 0)
                BassLib.Stop(currentChannel);
        }

        /// <summary>Plays a sound for a specific source (building, serf, game).</summary>
        public override void PlayTrack(int trackID, object source)
        {
            PlayTrack(trackID, source, false);
        }

        /// <summary>Plays a sound for a specific source, as a loop or as a one-shot.</summary>
        public override void PlayTrack(int trackID, object source, bool loop)
        {
            if (source == null)
            {
                PlayTrack(trackID);
                return;
            }

            SfxVoices voices;

            if (!sfxVoices.TryGetValue(trackID, out voices))
            {
                voices = new SfxVoices(this, trackID);
                sfxVoices.Add(trackID, voices);
            }

            voices.Play(source, loop);
        }

        /// <summary>Stops the sound of a specific source.</summary>
        public override void StopTrack(object source)
        {
            if (source == null)
            {
                Stop();
                return;
            }

            foreach (var voices in sfxVoices.Values)
                voices.Stop(source);
        }

        /// <summary>Called once per tick, releases voices whose source went silent.</summary>
        public override void Maintain()
        {
            foreach (var voices in sfxVoices.Values)
                voices.Maintain();
        }

        internal Music CreateSfxVoice(int trackID)
        {
            return CreateTrack(trackID) as Music;
        }

        internal void SetCurrentChannel(int channel)
        {
            currentChannel = channel;

            if (currentChannel != 0) // use set volume for the new channel
                BassLib.SetVolume(currentChannel, Volume);
        }

        public void VolumeDown()
        {
            SetVolume(Volume - 0.1f);
        }

        public void VolumeUp()
        {
            SetVolume(Volume + 0.1f);
        }
    }
}
