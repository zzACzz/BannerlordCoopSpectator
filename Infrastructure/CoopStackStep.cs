using System;

namespace CoopSpectator.Infrastructure
{
    // How many troops one click moves, by the rule of the game's party screen
    // (PartyCharacterVM.ExecuteTransferSingle): one, five while Shift is held, the whole
    // stack while Ctrl is held. Ctrl wins over Shift.
    internal static class CoopStackStep
    {
        internal const int Five = 5;

        // The count for a click that may move up to maximum troops; 0 when it may move none.
        internal static int Count(bool five, bool entire, int maximum) =>
            maximum < 1 ? 0 : entire ? maximum : five ? Math.Min(Five, maximum) : 1;

        // A counter's value after one click of its minus (direction below 0) or plus button.
        internal static int Step(int value, int direction, bool five, bool entire, int lowest, int highest)
        {
            if (direction == 0 || lowest > highest) return value;
            if (entire) return direction < 0 ? lowest : highest;
            long moved = (long)value + (direction < 0 ? -1 : 1) * (five ? Five : 1);
            return (int)Math.Max(lowest, Math.Min(highest, moved));
        }
    }
}
