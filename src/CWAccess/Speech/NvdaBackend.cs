using System;
using System.IO;
using System.Runtime.InteropServices;

namespace CWAccess.Speech
{
    /// <summary>The calls into NV Access's controller client; tests answer in its place. Each returns 0 on success.</summary>
    internal interface INvdaClient
    {
        int TestIfRunning();

        int SpeakText(string text);

        int CancelSpeech();

        int BrailleMessage(string text);
    }

    /// <summary>
    /// Talks to NVDA through NV Access's official controller client (32-bit build, renamed
    /// nvdaControllerClient32.dll). Speech and braille both go through it.
    /// </summary>
    internal sealed class NvdaBackend : ISpeechBackend
    {
        private const string Dll = "nvdaControllerClient32.dll";

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string path);

        private readonly INvdaClient client;
        private string pluginDir;
        private bool loaded;

        public NvdaBackend()
        {
            client = new NativeClient();
        }

        /// <summary>Tests: NVDA answers through client, which needs no DLL.</summary>
        internal NvdaBackend(INvdaClient client)
        {
            this.client = client;
            loaded = true;
        }

        public string Name => "NVDA";

        public string SpokenName => Loc.Get("speech_backend_nvda");

        public bool Load(string dir)
        {
            pluginDir = dir;
            if (loaded) return true;
            try
            {
                string path = Path.Combine(dir, Dll);
                if (!File.Exists(path)) return false;
                if (LoadLibraryW(path) == IntPtr.Zero) return false;
                loaded = true;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool IsAvailable()
        {
            if (!loaded) return false;
            try
            {
                return client.TestIfRunning() == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool Speak(string text, bool interrupt)
        {
            try
            {
                if (interrupt) client.CancelSpeech();
                bool ok = client.SpeakText(text) == 0;
                // NVDA closed: the line is said again with another voice, and only then shown.
                if (ok) Braille(text);
                return ok;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool Braille(string text)
        {
            if (!loaded || !Settings.Braille.Value) return false;
            try
            {
                return client.BrailleMessage(text) == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void Stop()
        {
            try
            {
                client.CancelSpeech();
            }
            catch (Exception)
            {
                // NVDA closed: nothing to stop.
            }
        }

        /// <summary>F12: the controller client is loaded now if it could not be at the start.</summary>
        public void Retry()
        {
            if (!loaded && pluginDir != null) Load(pluginDir);
        }

        public void Dispose()
        {
        }

        /// <summary>The real client DLL, loaded by Load.</summary>
        private sealed class NativeClient : INvdaClient
        {
            [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
            private static extern int nvdaController_testIfRunning();

            [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)]
            private static extern int nvdaController_speakText(string text);

            [DllImport(Dll, CallingConvention = CallingConvention.StdCall)]
            private static extern int nvdaController_cancelSpeech();

            [DllImport(Dll, CallingConvention = CallingConvention.StdCall, CharSet = CharSet.Unicode)]
            private static extern int nvdaController_brailleMessage(string text);

            public int TestIfRunning()
            {
                return nvdaController_testIfRunning();
            }

            public int SpeakText(string text)
            {
                return nvdaController_speakText(text);
            }

            public int CancelSpeech()
            {
                return nvdaController_cancelSpeech();
            }

            public int BrailleMessage(string text)
            {
                return nvdaController_brailleMessage(text);
            }
        }
    }
}
