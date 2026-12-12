using System.Collections.Generic;

namespace Freeserf.Audio.Bass
{
    /// <summary>
    ///   Keeps the voices of one sound effect.
    ///   The game requests a work sound once per tick for every object that produces
    ///   it. With a single stream per sound every further object was swallowed by the
    ///   first one, so several smiths on screen sounded like one smith. Here every
    ///   source gets its own voice: identical sounds from different sources overlap,
    ///   while a source that keeps requesting its sound keeps it running seamlessly.
    /// </summary>
    internal class SfxVoices
    {
        /// <summary>Ticks a voice survives without a request.</summary>
        const int IdleTicks = 2;

        /// <summary>Upper limit of voices for one sound.</summary>
        const int MaxVoices = 8;

        class Voice
        {
            public object Source;
            public Music Music;
            public int Idle;
            public bool Continued;
            public bool Silenced;
        }

        readonly MusicPlayer player;
        readonly int trackID;
        readonly List<Voice> voices = new List<Voice>();

        /// <summary>True if this sound is repeated seamlessly instead of once.</summary>
        bool loop;

        public SfxVoices(MusicPlayer player, int trackID)
        {
            this.player = player;
            this.trackID = trackID;
        }

        /// <summary>A source keeps producing its sound.</summary>
        public void Play(object source, bool loop)
        {
            this.loop = loop;

            var voice = Find(source);

            if (voice == null)
            {
                if (voices.Count >= MaxVoices)
                {
                    // More sources than voices: take over the one that has been
                    // silent the longest.
                    voice = voices[0];

                    foreach (var candidate in voices)
                    {
                        if (candidate.Idle > voice.Idle)
                            voice = candidate;
                    }

                    voice.Source = source;
                    Replay(voice);
                    return;
                }

                voice = new Voice { Source = source };
                voice.Music = player.CreateSfxVoice(trackID);
                voices.Add(voice);
            }

            voice.Idle = 0;

            if (voice.Silenced)
            {
                Replay(voice);
            }
            else if (voice.Music != null && voice.Music.IsPlaying)
            {
                // A work loop is repeated at its end, otherwise the pause of a
                // stopped and restarted stream stays audible. A one-shot effect (an
                // axe blow, a hammer stroke) must play exactly once per trigger:
                // repeating it here made every stroke sound two or three times.
                if (loop && !voice.Continued)
                {
                    voice.Music.RequestContinue();
                    voice.Continued = true;
                }
            }
            else
            {
                Replay(voice);
            }
        }

        /// <summary>The source stopped producing its sound.</summary>
        public void Stop(object source)
        {
            var voice = Find(source);

            if (voice != null)
                Silence(voice);
        }

        /// <summary>Called once per tick, releases voices whose source went silent.</summary>
        public void Maintain()
        {
            for (int i = voices.Count - 1; i >= 0; --i)
            {
                var voice = voices[i];

                if (voice.Silenced)
                {
                    if (voice.Music == null || !voice.Music.IsPlaying)
                        Free(voice, i);

                    continue;
                }

                if (voice.Idle < IdleTicks)
                {
                    ++voice.Idle;
                    continue;
                }

                Silence(voice);
            }
        }

        public void SetVolume(float volume)
        {
            foreach (var voice in voices)
            {
                if (voice.Music != null && voice.Music.Channel != 0)
                    BassLib.SetVolume(voice.Music.Channel, volume);
            }
        }

        public void FreeAll()
        {
            for (int i = voices.Count - 1; i >= 0; --i)
                Free(voices[i], i);
        }

        Voice Find(object source)
        {
            foreach (var voice in voices)
            {
                if (ReferenceEquals(voice.Source, source))
                    return voice;
            }

            return null;
        }

        void Replay(Voice voice)
        {
            voice.Idle = 0;
            voice.Silenced = false;
            voice.Continued = false;

            if (voice.Music == null)
            {
                voice.Music = player.CreateSfxVoice(trackID);

                if (voice.Music == null)
                    return;
            }

            voice.Music.Play(player);
        }

        void Silence(Voice voice)
        {
            voice.Idle = IdleTicks;
            voice.Silenced = true;

            // The sample ends at the next end instead of being cut off.
            if (voice.Music != null)
                voice.Music.RequestStop();
        }

        void Free(Voice voice, int index)
        {
            if (voice.Music != null)
                voice.Music.Dispose();

            voices.RemoveAt(index);
        }
    }
}
