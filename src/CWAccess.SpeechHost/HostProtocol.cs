namespace CWAccess.SpeechHost
{
    /// <summary>What a line from the mod asks for.</summary>
    internal enum HostCommandKind
    {
        /// <summary>Not a command: the line is skipped.</summary>
        Ignore,
        Speak,
        Stop,

        /// <summary>Report which voice speaks now.</summary>
        Status,
        Quit,
    }

    /// <summary>One command from the mod.</summary>
    internal struct HostCommand
    {
        public HostCommandKind Kind;

        /// <summary>Speak: cut off what is being said first ("S"), or say it afterwards ("Q").</summary>
        public bool Interrupt;

        public string Text;
    }

    /// <summary>
    /// The mod's lines on standard input, one command each: "S text" speak now (interrupting), "Q text" speak after the
    /// current speech, "X" stop, "?" report which voice speaks, "QUIT" exit. The end of the input ends the helper too.
    /// The text is everything after the first space, exactly as sent; anything else is skipped.
    /// </summary>
    internal static class HostProtocol
    {
        public static HostCommand Parse(string line)
        {
            if (line == null || line == "QUIT") return new HostCommand { Kind = HostCommandKind.Quit };
            if (line == "X") return new HostCommand { Kind = HostCommandKind.Stop };
            if (line == "?") return new HostCommand { Kind = HostCommandKind.Status };
            if (line.Length >= 2 && line[1] == ' ' && (line[0] == 'S' || line[0] == 'Q'))
            {
                return new HostCommand { Kind = HostCommandKind.Speak, Interrupt = line[0] == 'S', Text = line.Substring(2) };
            }
            return new HostCommand { Kind = HostCommandKind.Ignore };
        }
    }
}
