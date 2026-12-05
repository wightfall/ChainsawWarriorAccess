using System;
using System.Diagnostics;
using System.Speech.Synthesis;

namespace CWAccess.SpeechHost
{
    /// <summary>JAWS through its COM API while JAWS runs; looked for every few seconds, so starting JAWS mid-game works.</summary>
    internal sealed class JawsVoice : IHostVoice
    {
        private object api;
        private DateTime nextCheck;
        private string problem = "JAWS is not running";

        public string Name => "jaws";

        public bool Ready(out string why)
        {
            if (DateTime.UtcNow >= nextCheck)
            {
                nextCheck = DateTime.UtcNow.AddSeconds(3);
                Check();
            }
            why = api == null ? problem : null;
            return api != null;
        }

        private void Check()
        {
            bool running = false;
            try
            {
                Process[] found = Process.GetProcessesByName("jfw");
                running = found.Length > 0;
                foreach (Process p in found) p.Dispose();
            }
            catch (Exception)
            {
                running = false;
            }
            if (!running)
            {
                api = null;
                problem = "JAWS is not running";
                return;
            }
            if (api != null) return;
            try
            {
                Type t = Type.GetTypeFromProgID("FreedomSci.JawsApi");
                api = t != null ? Activator.CreateInstance(t) : null;
                problem = api == null ? "JAWS runs but its API is not registered" : null;
            }
            catch (Exception e)
            {
                api = null;
                problem = "JAWS runs but its API failed: " + e.Message;
            }
        }

        public void Speak(string text, bool interrupt)
        {
            try
            {
                dynamic j = api;
                j.SayString(text, interrupt);
            }
            catch (Exception)
            {
                Forget();
                throw;
            }
        }

        public void Stop()
        {
            try
            {
                dynamic j = api;
                j.StopSpeech();
            }
            catch (Exception)
            {
                Forget();
                throw;
            }
        }

        /// <summary>A call failed (JAWS restarted, say): its API is looked for again before the next line.</summary>
        private void Forget()
        {
            api = null;
            problem = "JAWS stopped answering";
            nextCheck = DateTime.MinValue;
        }
    }

    /// <summary>The Windows voices (SAPI 5) through System.Speech; tried again every few seconds while it cannot start.</summary>
    internal sealed class SapiVoice : IHostVoice
    {
        private SpeechSynthesizer synth;
        private DateTime nextTry;
        private string problem = "SAPI was not tried";

        public string Name => "sapi";

        public bool Ready(out string why)
        {
            if (synth == null && DateTime.UtcNow >= nextTry) Open();
            why = synth == null ? problem : null;
            return synth != null;
        }

        private void Open()
        {
            nextTry = DateTime.UtcNow.AddSeconds(10);
            SpeechSynthesizer s = null;
            try
            {
                s = new SpeechSynthesizer();
                bool anyVoice = false;
                foreach (InstalledVoice v in s.GetInstalledVoices())
                {
                    if (v.Enabled) anyVoice = true;
                }
                if (!anyVoice)
                {
                    problem = "no Windows (SAPI) voice is installed";
                    s.Dispose();
                    return;
                }
                s.SetOutputToDefaultAudioDevice();
                synth = s;
                problem = null;
            }
            catch (Exception e)
            {
                problem = "the Windows voice (SAPI) could not start: " + e.Message;
                try
                {
                    if (s != null) s.Dispose();
                }
                catch (Exception)
                {
                    // Nothing more to free.
                }
            }
        }

        public void Speak(string text, bool interrupt)
        {
            if (interrupt) synth.SpeakAsyncCancelAll();
            synth.SpeakAsync(text);
        }

        public void Stop()
        {
            synth.SpeakAsyncCancelAll();
        }
    }
}
