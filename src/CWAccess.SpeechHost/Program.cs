using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace CWAccess.SpeechHost
{
    /// <summary>
    /// Speech for Chainsaw Warrior Access when NVDA is not running. The game's old Mono runtime cannot use
    /// System.Speech or COM, so the mod starts this helper and sends it lines on standard input (see HostProtocol);
    /// the helper says on its error output which voice it speaks with (see VoiceHost).
    /// Uses the JAWS API when JAWS is running, Windows SAPI otherwise. Exits with the game.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && int.TryParse(args[0], out int gamePid)) WatchGame(gamePid);
            TextWriter reports;
            try
            {
                reports = new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true };
            }
            catch (Exception)
            {
                reports = TextWriter.Null;
            }
            try
            {
                var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
                new VoiceHost(reports, new JawsVoice(), new SapiVoice()).Run(input);
                return 0;
            }
            catch (Exception e)
            {
                // The mod logs this, then starts a new helper (a few times at most).
                try
                {
                    reports.WriteLine(VoiceHost.OneLine("error " + e.Message));
                }
                catch (Exception)
                {
                    // Nobody is listening.
                }
                return 1;
            }
        }

        /// <summary>Ends this helper when the game closes, even if it could not say goodbye.</summary>
        private static void WatchGame(int pid)
        {
            var t = new Thread(() =>
            {
                try
                {
                    Process game = Process.GetProcessById(pid);
                    game.WaitForExit();
                }
                catch (Exception)
                {
                    // Already gone.
                }
                Environment.Exit(0);
            }) { IsBackground = true };
            t.Start();
        }
    }
}
