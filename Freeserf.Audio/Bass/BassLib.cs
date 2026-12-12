using ManagedBass;
using ManagedBass.Midi;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using MBass = ManagedBass.Bass;

namespace Freeserf.Audio.Bass
{
    internal static class BassLib
    {
        public static bool Initialized { get; private set; } = false;
        private const string SoundFontResource = "Freeserf.Audio.Bass.ChoriumRevA.SF2";
        private static int soundFont = 0;
        private static Dictionary<int, Music.Type> createdChannels = new Dictionary<int, Music.Type>();
        private static Dictionary<int, WaveStreamProvider> streamProviders = new Dictionary<int, WaveStreamProvider>();
        private static FileProcedures soundFontProcs = null;

        public static void EnsureBass()
        {
            if (!Initialized)
            {
                Initialized = MBass.Init(-1, 44100, 0u, 0, IntPtr.Zero);
                if (!Initialized)
                    Log.Error.Write(ErrorSystemType.Audio, "BASS init failed: " + MBass.LastError);
                else
                    MBass.Start(); // ensure the output device is actually started
            }
        }

        public static void FreeBass()
        {
            if (Initialized)
            {
                foreach (var createdChannel in createdChannels.ToList())
                {
                    switch (createdChannel.Value)
                    {
                        case Music.Type.Mod:
                            FreeModMusic(createdChannel.Key);
                            break;
                        case Music.Type.Sfx:
                            FreeSfxMusic(createdChannel.Key);
                            break;
                        case Music.Type.Midi:
                            FreeMidiMusic(createdChannel.Key);
                            break;
                    }
                }

                streamProviders.Clear();

                // The sound font uses managed file callbacks. If it is not freed here, BASSMIDI
                // calls them when it is unloaded at process exit (after the .NET runtime is gone).
                if (soundFont != 0)
                {
                    ManagedBass.Midi.BassMidi.FontFree(soundFont);
                    soundFont = 0;
                    soundFontProcs = null;
                }

                MBass.Free();

                // Reset the state so a later EnsureBass() performs a clean
                // re-initialization (e.g. after the app was closed and the
                // activity is recreated on Android). The sound font was reset above.
                Initialized = false;
            }
        }

        public static int LoadModMusic(byte[] data)
        {
            const BassFlags MusicPT1Mod = BassFlags.MusicPT1Mod;

            int music = MBass.MusicLoad(
                Memory: data,
                Offset: 0,
                Length: data.Length,
                Flags: MusicPT1Mod,
                Frequency: 44100
            );

            createdChannels.Add(music, Music.Type.Mod);
            return music;
        }

        public static int LoadSfxMusic(byte[] data)
        {
            // Your original flag 0x0002u = BASS_SAMPLE_MONO
            const BassFlags Mono = BassFlags.Mono;

            var streamProvider = new WaveStreamProvider(data);

            // ManagedBass uses the same delegate type. Keep the provider itself in
            // the dictionary (not only the delegate) so its read position can be
            // reset whenever BASS restarts the stream.
            StreamProcedure streamProc = streamProvider.StreamProcedure;

            int stream = MBass.CreateStream(
                Frequency: 8000,
                Channels: 1,
                Flags: Mono,
                Procedure: streamProc,
                User: IntPtr.Zero
            );

            streamProviders.Add(stream, streamProvider);
            createdChannels.Add(stream, Music.Type.Sfx);

            return stream;
        }

        public static int LoadMidiMusic(ManagedBass.Midi.MidiEvent[] events, int pulsesPerQuarterNote, uint frequency)
        {
            try
            {
                // Initialize SoundFont once
                if (soundFont == 0)
                {
                    var assembly = Assembly.GetExecutingAssembly();
                    var stream = assembly.GetManifestResourceStream(SoundFontResource); // do NOT dispose

                    soundFontProcs = new FileProcedures
                    {
                        Close = user => { },
                        Length = user => stream.Length,
                        Read = (IntPtr buffer, int length, IntPtr user) =>
                        {
                            unsafe
                            {
                                var span = new Span<byte>((void*)buffer, length);
                                return stream.Read(span);
                            }
                        },
                        Seek = (offset, user) =>
                        {
                            stream.Seek((long)offset, SeekOrigin.Begin);
                            return true;
                        }
                    };

                    soundFont = ManagedBass.Midi.BassMidi.FontInit(soundFontProcs, IntPtr.Zero, 0);
                }

                // Create the MIDI stream from events
                int music = ManagedBass.Midi.BassMidi.CreateStream(
                    events,
                    pulsesPerQuarterNote,
                    BassFlags.Loop,
                    (int)frequency
                );

                if (music == 0)
                {
                    Log.Warn.Write(ErrorSystemType.Audio, "Failed to create MIDI stream: " + MBass.LastError);
                    return 0;
                }

                // Assign the SoundFont
                var fonts = new ManagedBass.Midi.MidiFont[]
                {
                    new ManagedBass.Midi.MidiFont
                    {
                        Handle = soundFont,
                        Preset = -1,
                        Bank = 0
                    }
                };

                ManagedBass.Midi.BassMidi.StreamSetFonts(music, fonts, fonts.Length);

                return music;
            }
            catch (Exception ex)
            {
                // e.g. DllNotFoundException when libbassmidi.so is not bundled
                // (Android). MIDI music is unavailable, but SFX and MOD music
                // keep working.
                Log.Warn.Write(ErrorSystemType.Audio, "MIDI music unavailable: " + ex.Message);
                return 0;
            }
        }

        public static void FreeModMusic(int music)
        {
            createdChannels.Remove(music);
            MBass.MusicFree(music);
        }


        public static void FreeSfxMusic(int music)
        {
            createdChannels.Remove(music);
            streamProviders.Remove(music); // the provider would otherwise pile up
            MBass.StreamFree(music);
        }

        public static void FreeMidiMusic(int music)
        {
            createdChannels.Remove(music);
            MBass.StreamFree(music);
        }

        public static void StartAll()
        {
            MBass.Start();
        }

        public static void StopAll()
        {
            MBass.Stop();
        }

        public static void PauseAll()
        {
            MBass.Pause();
        }

        public static void Play(int music, bool restart)
        {
            // BASS restarts the stream at position 0, but a custom stream keeps its
            // own read position. Without rewinding it the restarted sample would
            // begin somewhere in the middle and end far too early.
            if (restart && streamProviders.TryGetValue(music, out var provider))
                provider.Rewind();

            MBass.ChannelPlay(music, restart);
        }

        public static bool IsPlaying(int music)
        {
            return MBass.ChannelIsActive(music) == PlaybackState.Playing;
        }

        // Lets the stream continue at the sample end instead of stopping there. As
        // long as the render layer keeps asking for the sound, the sample is repeated
        // without the gap that a restart in the next frame would leave.
        public static void RequestContinue(int music)
        {
            if (streamProviders.TryGetValue(music, out var provider))
                provider.RequestContinue();
        }

        // Ends the stream at the next sample end. Used when the source stopped
        // producing the sound.
        public static void RequestStop(int music)
        {
            if (streamProviders.TryGetValue(music, out var provider))
                provider.RequestStop();
        }

        // True once the stream reached its end. ChannelIsActive alone is not enough:
        // an ended custom stream can still be reported as playing until the next
        // buffer is requested.
        public static bool IsFinished(int music)
        {
            WaveStreamProvider provider;

            return streamProviders.TryGetValue(music, out provider) && provider.Finished;
        }

        public static void Stop(int music)
        {
            MBass.ChannelStop(music);
        }

        public static void Pause(int music)
        {
            MBass.ChannelPause(music);
        }


        public static void SetVolume(int music, float volume)
        {
            MBass.ChannelSetAttribute(music, ChannelAttribute.Volume, volume);
        }

        public static string LastError => MBass.LastError.ToString();


        private class WaveStreamProvider
        {
            const int STREAM_END = -2147483648;
            static readonly byte[] Silence = new byte[8192];
            byte[] data;
            int offset = 0;
            volatile bool continueAtEnd = false;
            bool finished = false;

            public WaveStreamProvider(byte[] data)
            {
                this.data = data;
            }

            public bool Finished => finished;

            public void Rewind()
            {
                offset = 0;
                continueAtEnd = false;
                finished = false;
            }

            public void RequestContinue()
            {
                continueAtEnd = true;
                finished = false;
            }

            public void RequestStop()
            {
                continueAtEnd = false;
            }

            public int StreamProcedure(int handle, IntPtr buffer, int length, IntPtr user)
            {
                if (data.Length == 0)
                {
                    finished = true;
                    return STREAM_END;
                }

                int filled = 0;

                // Fill the whole block. As long as the source keeps asking for the
                // sound the read position wraps around inside the block, so a looped
                // sample is repeated without the gap a restart would leave.
                while (filled < length)
                {
                    if (offset >= data.Length)
                    {
                        if (!continueAtEnd)
                            break;

                        offset = 0;
                    }

                    int chunk = Math.Min(length - filled, data.Length - offset);
                    Marshal.Copy(data, offset, IntPtr.Add(buffer, filled), chunk);
                    offset += chunk;
                    filled += chunk;
                }

                if (filled == 0)
                {
                    // Sample finished. Reset for the next playback and tell BASS
                    // that this one-shot stream reached its end.
                    offset = 0;
                    finished = true;
                    return STREAM_END;
                }

                if (filled < length)
                {
                    // BASS expects the whole block to be filled. A short return is
                    // treated as end of stream and cuts the tail of the sample off,
                    // so the remainder is padded with silence.
                    IntPtr target = IntPtr.Add(buffer, filled);
                    int padding = length - filled;

                    while (padding > 0)
                    {
                        int chunk = Math.Min(padding, Silence.Length);
                        Marshal.Copy(Silence, 0, target, chunk);
                        target = IntPtr.Add(target, chunk);
                        padding -= chunk;
                    }
                }

                return length;
            }
        }
    }
}
