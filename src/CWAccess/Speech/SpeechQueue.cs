using System.Collections.Generic;

namespace CWAccess.Speech
{
    /// <summary>One thing for the speech thread to do: cancel what is being said, then say Text (if any).</summary>
    internal struct SpeechCommand
    {
        public bool Cancel;
        public string Text;

        public override string ToString()
        {
            return (Cancel ? "cancel " : string.Empty) + (Text ?? string.Empty);
        }
    }

    /// <summary>
    /// The lines waiting for the speech thread. The game thread only adds to it, so a slow or busy screen reader can
    /// never hold up the game. Interrupting speech (or stopping it) throws away what was still waiting, exactly as the
    /// screen reader would have cut it off; a flood of queued lines keeps only the newest ones.
    /// Not thread-safe by itself: the caller locks.
    /// </summary>
    internal sealed class SpeechQueue
    {
        /// <summary>Most queued lines kept waiting; older ones are dropped first.</summary>
        public const int Limit = 40;

        private readonly LinkedList<SpeechCommand> items = new LinkedList<SpeechCommand>();

        public int Count => items.Count;

        /// <summary>Text to say: with interrupt it replaces everything still waiting.</summary>
        public void Add(string text, bool interrupt)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (interrupt) items.Clear();
            items.AddLast(new SpeechCommand { Cancel = interrupt, Text = text });
            while (items.Count > Limit)
            {
                // Keep a leading cancel: it belongs to the newest interrupt and must still silence older speech.
                SpeechCommand first = items.First.Value;
                items.RemoveFirst();
                if (first.Cancel && items.Count > 0)
                {
                    SpeechCommand next = items.First.Value;
                    next.Cancel = true;
                    items.First.Value = next;
                }
            }
        }

        /// <summary>Silence: nothing that is waiting will be said either.</summary>
        public void Stop()
        {
            items.Clear();
            items.AddLast(new SpeechCommand { Cancel = true });
        }

        public bool TryTake(out SpeechCommand command)
        {
            if (items.Count == 0)
            {
                command = default(SpeechCommand);
                return false;
            }
            command = items.First.Value;
            items.RemoveFirst();
            return true;
        }

        public void Clear()
        {
            items.Clear();
        }
    }
}
