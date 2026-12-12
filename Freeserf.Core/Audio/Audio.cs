/*
 * Audio.cs - Music and sound effects playback base.
 *
 * Copyright (C) 2015-2017  Wicked_Digger<wicked_digger@mail.ru>
 * Copyright (C) 2018       Robert Schneckenhaus<robert.schneckenhaus@web.de>
 *
 * This file is part of freeserf.net.freeserf.net is based on freeserf.
 *
 * freeserf.net is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * freeserf.net is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with freeserf.net. If not, see<http://www.gnu.org/licenses/>.
 */

using System.Collections.Generic;

namespace Freeserf.Audio
{
    public class ExceptionAudio : ExceptionFreeserf
    {
        public ExceptionAudio(string description)
            : base(description)
        {

        }

        public virtual string Platform => "Abstract";

        public override ErrorSystemType System => ErrorSystemType.Audio;

        public override string Message => "[" + System + ":" + Platform + "]" + Description;
    }

    public abstract class Audio
    {
        public enum TypeSfx
        {
            Message = 1,
            Accepted = 2,
            NotAccepted = 4,
            PathScrolling = 6,
            Click = 8,
            Fight01 = 10,
            Fight02 = 14,
            Fight03 = 18,
            Fight04 = 22,
            ResourceFound = 26,
            PickBlow = 28,
            MetalHammering = 30,
            AxeBlow = 32,
            TreeFall = 34,
            WoodHammering = 36,
            Elevator = 38,
            HammerBlow = 40,
            Sawing = 42,
            MillGrinding = 43,
            BackswordBlow = 44,
            GeologistSampling = 46,
            Planting = 48,
            Digging = 50,
            Mowing = 52,
            FishingRodReel = 54,
            Hmpf = 58,
            PigOink = 60,
            GoldBoils = 62,
            Rowing = 64,
            Crush = 66,
            SerfDying = 69,
            BirdChirp0 = 70,
            BirdChirp1 = 74,
            Ahhh = 76,
            BirdChirp2 = 78,
            BirdChirp3 = 82,
            Burning = 84,
            Waves = 86,
            WindBlowing = 88
        }

        /// <summary>
        ///   Tells whether a sound effect is a loop of the original game.
        ///   Those are repeated seamlessly while their source keeps asking for them.
        ///   Every other effect is a one-shot: it has to sound once per trigger and
        ///   must not be repeated while its sample is still playing, or a single axe
        ///   blow is heard as two or three of them.
        /// </summary>
        public static bool IsLoopingSfx(TypeSfx type)
        {
            switch (type)
            {
                case TypeSfx.Sawing:
                case TypeSfx.MillGrinding:
                case TypeSfx.GoldBoils:
                case TypeSfx.FishingRodReel:
                case TypeSfx.Burning:
                    return true;
                default:
                    return false;
            }
        }

        // Only track 0 is used at the moment? What's with the other ones?
        public enum TypeMidi
        {
            None = -1,
            Track0 = 0,
            Track1 = 1,
            Track2 = 2,
            Track3 = 4,
            TrackLast = Track3,
        }

        public interface IVolumeController
        {
            float Volume { get; }
            void SetVolume(float volume);
            void VolumeUp();
            void VolumeDown();
        }

        public interface ITrack
        {
            // A track that is still sounding must not be started again: every sound
            // effect is backed by a single BASS stream, so a restart cuts the running
            // sample off and starts over.
            bool IsPlaying { get; }

            void Play(Player player);
        }

        public abstract class Player
        {
            protected Dictionary<int, ITrack> trackCache = new Dictionary<int, ITrack>();

            public virtual void PlayTrack(int trackID)
            {
                ITrack track;

                if (!trackCache.ContainsKey(trackID))
                {
                    track = CreateTrack(trackID);

                    if (track != null)
                    {
                        trackCache[trackID] = track;
                    }
                }
                else
                {
                    track = trackCache[trackID];
                }

                // Do not retrigger a sound that is still playing. Sounds that are
                // requested every frame (sawing, hammering, burning) would otherwise
                // restart themselves constantly and end up chopped into fragments.
                if (track != null && !track.IsPlaying)
                {
                    track.Play(this);
                }
            }

            // Several objects can produce the same sound at the same time (three
            // smiths hammering on screen). The caller passes itself as the source, so
            // the player can keep one voice per source and let those sounds overlap
            // instead of being swallowed by the first object that got the track.
            public virtual void PlayTrack(int trackID, object source)
            {
                PlayTrack(trackID);
            }

            // Same as above, but the caller states whether the effect has to be
            // repeated seamlessly (a work loop) or played once per trigger.
            public virtual void PlayTrack(int trackID, object source, bool loop)
            {
                PlayTrack(trackID, source);
            }

            // Stops the sound of a single source. Without a source the whole player
            // is stopped.
            public virtual void StopTrack(object source)
            {
                Stop();
            }

            // Called once per game tick. Players with several voices use it to end
            // voices whose source stopped asking for the sound.
            public virtual void Maintain()
            {

            }

            public abstract bool Enabled
            {
                get;
                set;
            }

            public abstract IVolumeController GetVolumeController();

            protected abstract ITrack CreateTrack(int trackID);

            public abstract void Stop();
        }

        protected float volume = 0.75f;

        // Common audio. 

        public abstract IVolumeController GetVolumeController();
        public abstract Player GetSoundPlayer();
        public abstract Player GetMusicPlayer();
    }

    public interface IAudioFactory
    {
        Audio GetAudio();
    }
}
