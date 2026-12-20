using System.Linq;

namespace A3_Trainer.Controller
{
    /// <summary>
    /// How often a clear favourite plays below its strength: the game's chance for its overconfidence malus.
    /// </summary>
    /// <remarks>
    /// Before each match (FUN_006F6FC7) the game checks both sides: a team more than 20 (or 40) strength points
    /// above its opponent gets a chance of <c>(200 - will to win) * 3 / 80</c> percent, rolled up to three times, to
    /// play at 98, 90 or (only above 40 points) 70 percent of its strength (match record +0x78 / +0x26C, used by
    /// the computed matches and the 3D match alike). The trainer changes the factor 3 of that formula at its four
    /// places in the code (<c>imul reg, reg, 3</c>): 2 and 1 make it two thirds or one third as likely, 0 switches
    /// it off. The change lives in the running process only and applies from the next match on.
    /// </remarks>
    internal sealed class Overconfidence
    {
        /// <summary>The immediate byte of the four <c>imul</c> instructions (home/away, above 40/20 points).</summary>
        internal static readonly uint[] FactorSites = { 0x006F7451, 0x006F74E8, 0x006F7564, 0x006F7602 };

        /// <summary>The game's own factor.</summary>
        internal const int Normal = 3;

        /// <summary>The factors offered, the game's own first.</summary>
        internal static readonly int[] Factors = { 3, 2, 1, 0 };

        private readonly IGameMemory memory;
        private readonly IGameCode code;

        /// <summary>Works on the attached game through <paramref name="memory"/>, writing its code with <paramref name="code"/>.</summary>
        internal Overconfidence(IGameMemory memory, IGameCode code)
        {
            this.memory = memory;
            this.code = code;
        }

        /// <summary>The menu text of a factor.</summary>
        internal static string Text(int factor) =>
            factor == 3 ? "Normal" : factor == 2 ? "Seltener" : factor == 1 ? "Viel seltener" : "Aus";

        /// <summary>The factor in the game's code, or null if the code isn't the one expected (other version).</summary>
        internal int? Current()
        {
            int? factor = null;
            foreach (uint site in FactorSites)
            {
                // imul ecx, ecx, imm8 (6B C9) or imul eax, eax, imm8 (6B C0)
                byte[] bytes = this.memory.Read(site - 2, 3);
                if (bytes == null || bytes[0] != 0x6B || (bytes[1] != 0xC9 && bytes[1] != 0xC0) || bytes[2] > Normal)
                    return null;
                if (factor.HasValue && factor.Value != bytes[2])
                    return null;
                factor = bytes[2];
            }
            return factor;
        }

        /// <summary>Sets the factor; returns whether the game uses it now.</summary>
        internal bool Set(int factor)
        {
            if (!Factors.Contains(factor))
                return false;
            int? current = this.Current();
            if (!current.HasValue)
                return false;
            if (current.Value == factor)
                return true;
            bool written = true;
            foreach (uint site in FactorSites)
                written &= this.code.WriteCode(site, new[] { (byte)factor });
            return written && this.Current() == factor;
        }
    }
}
