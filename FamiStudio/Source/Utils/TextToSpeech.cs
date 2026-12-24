using System;
using System.Reflection;
using System.Security;

namespace FamiStudio
{
    // FamiStudio: Dream Update : turns text into a recording, with the voices that come with Windows (SAPI 5).
    // A quick way to get a clean voice for the speech chips. On the other systems there are simply no voices.
    public static class TextToSpeech
    {
        public const int SampleRate = 22050;
        public const int MaxSpeed = 10; // Of SAPI, from -10 to 10.
        public const int MaxPitch = 10;

    #if FAMISTUDIO_WINDOWS
        private const int FormatPcm22kHz16BitMono = 22; // SAFT22kHz16BitMono
        private const int FlagAsync         = 1;        // SVSFlagsAsync
        private const int FlagStopPrevious  = 2;        // SVSFPurgeBeforeSpeak
        private const int FlagXml           = 8;        // SVSFIsXML

        private static object listenVoice;

        private static object Create(string progId)
        {
            var type = Type.GetTypeFromProgID(progId);
            return type != null ? Activator.CreateInstance(type) : null;
        }

        // Not with "dynamic" : it crashes when .NET is published without the parts that aren't used.
        private static object Invoke(object o, BindingFlags kind, string name, params object[] args) => o.GetType().InvokeMember(name, kind, null, o, args);
        private static object Call(object o, string name, params object[] args) => Invoke(o, BindingFlags.InvokeMethod, name, args);
        private static object Get(object o, string name) => Invoke(o, BindingFlags.GetProperty, name);
        private static void Set(object o, string name, object value) => Invoke(o, BindingFlags.SetProperty, name, value);

        // SAPI has a speed setting, but the pitch only exists as a tag in the text.
        private static string GetXml(string text, int pitch)
        {
            return $"<pitch absmiddle=\"{Utils.Clamp(pitch, -MaxPitch, MaxPitch)}\"/>{SecurityElement.Escape(text)}";
        }

        private static void Setup(object voice, int voiceIdx, int speed)
        {
            var voices = Call(voice, "GetVoices");
            if (voiceIdx >= 0 && voiceIdx < (int)Get(voices, "Count"))
                Invoke(voice, BindingFlags.PutRefDispProperty, "Voice", Call(voices, "Item", voiceIdx));
            Set(voice, "Rate", Utils.Clamp(speed, -MaxSpeed, MaxSpeed));
        }

        public static string[] GetVoiceNames()
        {
            try
            {
                var voice = Create("SAPI.SpVoice");
                if (voice == null)
                    return new string[0];

                var voices = Call(voice, "GetVoices");
                var names = new string[(int)Get(voices, "Count")];
                for (int i = 0; i < names.Length; i++)
                    names[i] = (string)Call(Call(voices, "Item", i), "GetDescription");
                return names;
            }
            catch
            {
                return new string[0];
            }
        }

        // Null if it didn't work.
        public static short[] Speak(string text, int voiceIdx, int speed, int pitch)
        {
            try
            {
                var voice  = Create("SAPI.SpVoice");
                var stream = Create("SAPI.SpMemoryStream");
                Set(Get(stream, "Format"), "Type", FormatPcm22kHz16BitMono);
                Set(voice, "AllowAudioOutputFormatChangesOnNextSet", false);
                Invoke(voice, BindingFlags.PutRefDispProperty, "AudioOutputStream", stream);
                Setup(voice, voiceIdx, speed);
                Call(voice, "Speak", GetXml(text, pitch), FlagXml);

                var bytes = (byte[])Call(stream, "GetData");
                var wave = new short[bytes.Length / 2];
                Buffer.BlockCopy(bytes, 0, wave, 0, wave.Length * 2);
                return TrimAndNormalize(wave);
            }
            catch (Exception e)
            {
                Log.LogMessage(LogSeverity.Error, e.Message);
                return null;
            }
        }

        // Plays it right away.
        public static void Listen(string text, int voiceIdx, int speed, int pitch)
        {
            try
            {
                listenVoice ??= Create("SAPI.SpVoice");
                Setup(listenVoice, voiceIdx, speed);
                Call(listenVoice, "Speak", GetXml(text, pitch), FlagXml | FlagAsync | FlagStopPrevious);
            }
            catch { }
        }

        public static void StopListening()
        {
            try { if (listenVoice != null) Call(listenVoice, "Speak", "", FlagAsync | FlagStopPrevious); } catch { }
        }
    #else
        public static string[] GetVoiceNames() => new string[0];
        public static short[] Speak(string text, int voiceIdx, int speed, int pitch) => null;
        public static void Listen(string text, int voiceIdx, int speed, int pitch) { }
        public static void StopListening() { }
    #endif

        // The voices leave some silence at both ends (0.1 to 0.8 seconds), and don't use the whole range.
        public static short[] TrimAndNormalize(short[] wave)
        {
            var peak = 0;
            foreach (var s in wave)
                peak = Math.Max(peak, Math.Abs((int)s));

            if (peak == 0)
                return null;

            var threshold = peak / 100;
            var margin = SampleRate / 100;
            var first = Array.FindIndex(wave, s => Math.Abs((int)s) > threshold);
            var last  = Array.FindLastIndex(wave, s => Math.Abs((int)s) > threshold);

            first = Math.Max(0, first - margin);
            last  = Math.Min(wave.Length - 1, last + margin * 3);

            var trimmed = new short[last - first + 1];
            for (int i = 0; i < trimmed.Length; i++)
                trimmed[i] = (short)Math.Round(wave[first + i] * 29491.0 / peak); // 90%.
            return trimmed;
        }
    }
}
