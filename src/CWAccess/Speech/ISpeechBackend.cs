using System;

namespace CWAccess.Speech
{
    /// <summary>
    /// A voice the mod can speak with: NVDA, or the SAPI/JAWS helper. Everything but SpokenName is called on the speech
    /// thread only, so a voice may wait for its screen reader without holding up the game.
    /// </summary>
    internal interface ISpeechBackend : IDisposable
    {
        /// <summary>English name for the log ("NVDA").</summary>
        string Name { get; }

        /// <summary>Its name as the player hears it after F12, in the mod's language.</summary>
        string SpokenName { get; }

        /// <summary>Whether it can speak now. May start the voice or ask it, so it can take a moment.</summary>
        bool IsAvailable();

        /// <summary>Says text, first cutting off what is being said when interrupt. False when the voice has gone.</summary>
        bool Speak(string text, bool interrupt);

        void Stop();

        /// <summary>Shows text on a braille display, when this voice has one and the Braille setting is on.</summary>
        bool Braille(string text);

        /// <summary>The player asked to look for voices again (F12, the Speech output setting): forget earlier failures.</summary>
        void Retry();
    }
}
