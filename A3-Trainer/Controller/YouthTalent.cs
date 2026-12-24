using AnstossTrainer.Shared;
using System;
using System.Linq;
using System.Text;

namespace A3_Trainer.Controller
{
    /// <summary>
    /// How likely each talent (Tables.Talents) is for a new youth player: the game's own chances or a distribution of
    /// the user's.
    /// </summary>
    /// <remarks>
    /// The game rolls the talent of a generated player in FUN_0066B128(amount): a number 0-99 against limits that grow
    /// with the amount, which for youth players is the club's youth budget (club copy +0x1A8, see
    /// <see cref="GameDistribution(int, int, int, int)"/>). New youth players come from FUN_0066B82C and FUN_0066B9F0
    /// (13-year-olds for the C-Jugend, e.g. after a youth day) through the player generator FUN_0066B6C6, and in the
    /// first season from FUN_0066BB26, which rolls again with a fixed amount of 500,000. The trainer redirects those
    /// calls (<see cref="Targets.CreateCallSites"/>, <see cref="Targets.RollCallSites"/>) to a stub: with a
    /// distribution switched on it rolls the talent from it (with the game's random function), otherwise it hands
    /// on to the game's functions unchanged. Players the game generates for other purposes keep the game's chances.
    /// The redirects live in the running process only.
    ///
    /// Stub layout: +0x00 signature, +0x08 switch (dword, 0 = the game's chances), +0x0C the upper limits of talent
    /// 0-3 (dwords, cumulative percent; the rest is talent 4), code at <see cref="RollOffset"/> (replaces
    /// FUN_0066B128) and <see cref="CreateOffset"/> (wraps FUN_0066B6C6).
    /// </remarks>
    internal sealed class YouthTalent
    {
        /// <summary>Absolute addresses of the call sites and game functions the stub uses.</summary>
        internal sealed class Targets
        {
            /// <summary>The CALL rel32 of the youth generators to the player generator.</summary>
            internal uint[] CreateCallSites;
            /// <summary>The CALL rel32 that rolls a youth player's talent directly.</summary>
            internal uint[] RollCallSites;
            /// <summary>The game functions: player generator (cdecl, 5 arguments, returns the working copy), talent roll, random number below the argument.</summary>
            internal uint CreatePlayer, RollTalent, Random;
        }

        /// <summary>The game's own code.</summary>
        internal static readonly Targets Game = new Targets
        {
            CreateCallSites = new uint[] { 0x0066B899, 0x0066BA35 },
            RollCallSites = new uint[] { 0x0066BCC9 },
            CreatePlayer = 0x0066B6C6,
            RollTalent = 0x0066B128,
            Random = 0x0078A810,
        };

        /// <summary>The divisors of the game's roll (200,000, 150,000 and 100,000 DM), derived from the currency at startup.</summary>
        internal const uint Divisors200 = 0x00A3B36C, Divisors150 = 0x00A3B370, Divisors100 = 0x00A3B37C;

        /// <summary>The number of talents (Tables.Talents).</summary>
        internal const int Talents = 5;

        /// <summary>Marks the start of an installed stub, so a trainer started later finds it again.</summary>
        internal static readonly byte[] Signature = Encoding.ASCII.GetBytes("A3JUG001");
        internal const int SwitchOffset = 0x08;
        internal const int LimitsOffset = 0x0C;
        internal const int RollOffset = 0x40;
        internal const int CreateOffset = 0x80;
        internal const int StubSize = 0x100;

        // Working copy offset of the talent (CompactOffset.Talent).
        private const byte TalentOffset = 0x08;

        private readonly IGameMemory memory;
        private readonly IGameCode code;
        private readonly Targets targets;

        /// <summary>Works on the attached game; <paramref name="targets"/> defaults to the game's code.</summary>
        internal YouthTalent(IGameMemory memory, IGameCode code, Targets targets = null)
        {
            this.memory = memory;
            this.code = code;
            this.targets = targets ?? Game;
        }

        /// <summary>
        /// The chances in percent of the game's own roll for a youth budget of <paramref name="budget"/> DM, per talent;
        /// the divisors are the game's 200,000, 150,000 and 100,000 DM. Compares as FUN_0066B128 does.
        /// </summary>
        internal static int[] GameDistribution(int budget, int divisor200, int divisor150, int divisor100)
        {
            int a = budget / divisor200, b = budget / divisor150, c = budget / divisor100;
            int[] chances = new int[Talents];
            for (int roll = 0; roll < 100; roll++)
            {
                int talent = roll < a + 5 ? 0 : roll < a + 15 + b ? 1 : roll < b + 30 ? 4 : roll < b + 55 - c ? 3 : 2;
                chances[talent]++;
            }
            return chances;
        }

        /// <summary>The game's own chances for a youth budget of <paramref name="budget"/> DM, or null if the divisors can't be read.</summary>
        internal int[] GameDistribution(int budget)
        {
            int[] divisors = new[] { Divisors200, Divisors150, Divisors100 }.Select(this.ReadInt).ToArray();
            return divisors.All(d => d > 0) ? GameDistribution(budget, divisors[0], divisors[1], divisors[2]) : null;
        }

        /// <summary>The distribution in use (percent per talent), or null while the game rolls with its own chances.</summary>
        internal int[] Current()
        {
            uint? stub = this.FindInstalledStub();
            byte[] data = stub.HasValue ? this.memory.Read(stub.Value + SwitchOffset, 4 + (Talents - 1) * 4) : null;
            if (data == null || BitConverter.ToInt32(data, 0) == 0)
                return null;
            int[] chances = new int[Talents];
            int below = 0;
            for (int talent = 0; talent < Talents - 1; talent++)
            {
                int limit = BitConverter.ToInt32(data, 4 + talent * 4);
                chances[talent] = limit - below;
                below = limit;
            }
            chances[Talents - 1] = 100 - below;
            return chances;
        }

        /// <summary>Whether <paramref name="chances"/> is a distribution: one percentage per talent, each 0-100, 100 in all.</summary>
        internal static bool IsValid(int[] chances) =>
            chances != null && chances.Length == Talents && chances.All(c => c >= 0 && c <= 100) && chances.Sum() == 100;

        /// <summary>
        /// Rolls new youth players' talents from <paramref name="chances"/> (percent per talent), or with the game's own
        /// chances for null. Returns whether the game uses it now.
        /// </summary>
        internal bool Set(int[] chances)
        {
            if (chances == null)
            {
                uint? installed = this.FindInstalledStub();
                if (installed.HasValue)
                    this.memory.Write(installed.Value + SwitchOffset, BitConverter.GetBytes(0));
                return true;
            }
            if (!IsValid(chances))
                return false;
            uint? stub = this.EnsureInstalled();
            if (!stub.HasValue)
                return false;
            // Switched off while the limits change, so a roll in between sees no half-written table.
            this.memory.Write(stub.Value + SwitchOffset, BitConverter.GetBytes(0));
            byte[] limits = new byte[(Talents - 1) * 4];
            int sum = 0;
            for (int talent = 0; talent < Talents - 1; talent++)
            {
                sum += chances[talent];
                Array.Copy(BitConverter.GetBytes(sum), 0, limits, talent * 4, 4);
            }
            this.memory.Write(stub.Value + LimitsOffset, limits);
            this.memory.Write(stub.Value + SwitchOffset, BitConverter.GetBytes(1));
            Logger.Debug($"YouthTalent: distribution {string.Join("/", chances.Select(c => c.ToString()).ToArray())} set (stub 0x{stub.Value:X}).");
            return true;
        }

        /// <summary>Returns the installed stub, installing it (or finishing a partial install) first; null if a call site isn't as expected.</summary>
        internal uint? EnsureInstalled()
        {
            var sites = this.targets.CreateCallSites.Select(s => new Site(s, this.targets.CreatePlayer, CreateOffset))
                .Concat(this.targets.RollCallSites.Select(s => new Site(s, this.targets.RollTalent, RollOffset))).ToArray();
            uint?[] callTargets = sites.Select(s => this.ReadCallTarget(s.Address)).ToArray();
            if (callTargets.Any(t => !t.HasValue))
                return null;

            // Every site must go to its original function or into one and the same stub of ours.
            uint? stub = null;
            for (int i = 0; i < sites.Length; i++)
            {
                if (callTargets[i].Value == sites[i].Original)
                    continue;
                uint? found = this.StubAt(callTargets[i].Value - (uint)sites[i].Entry);
                if (!found.HasValue || (stub.HasValue && stub != found))
                    return null;
                stub = found;
            }

            if (!stub.HasValue)
            {
                stub = this.code.AllocateExecutable(StubSize);
                if (!stub.HasValue)
                    return null;
                this.memory.Write(stub.Value, BuildStub(stub.Value, this.targets));
            }

            for (int i = 0; i < sites.Length; i++)
            {
                if (callTargets[i].Value == sites[i].Original && !this.Redirect(sites[i].Address, stub.Value + (uint)sites[i].Entry))
                    return null;
            }
            return stub;
        }

        private struct Site
        {
            internal readonly uint Address, Original;
            internal readonly int Entry;

            internal Site(uint address, uint original, int entry)
            {
                this.Address = address;
                this.Original = original;
                this.Entry = entry;
            }
        }

        private bool Redirect(uint callSite, uint target)
        {
            int rel = unchecked((int)(target - (callSite + 5)));
            bool written = this.code.WriteCode(callSite + 1, BitConverter.GetBytes(rel));
            if (written)
                Logger.Debug($"YouthTalent: redirected the call at 0x{callSite:X} to 0x{target:X}.");
            return written;
        }

        private uint? FindInstalledStub()
        {
            uint? target = this.ReadCallTarget(this.targets.CreateCallSites[0]);
            return target.HasValue && target.Value != this.targets.CreatePlayer ? this.StubAt(target.Value - CreateOffset) : null;
        }

        private uint? ReadCallTarget(uint callSite)
        {
            byte[] call = this.memory.Read(callSite, 5);
            if (call == null || call[0] != 0xE8)
                return null;
            return unchecked((uint)(callSite + 5 + BitConverter.ToInt32(call, 1)));
        }

        private uint? StubAt(uint stub)
        {
            byte[] signature = this.memory.Read(stub, Signature.Length);
            return signature != null && signature.SequenceEqual(Signature) ? stub : (uint?)null;
        }

        private int ReadInt(uint address)
        {
            byte[] value = this.memory.Read(address, 4);
            return value == null ? 0 : BitConverter.ToInt32(value, 0);
        }

        /// <summary>Builds the complete stub (data + code) at <paramref name="stubBase"/> - see the class remarks.</summary>
        internal static byte[] BuildStub(uint stubBase, Targets t)
        {
            byte[] stub = new byte[StubSize];
            Array.Copy(Signature, stub, Signature.Length);
            uint on = stubBase + SwitchOffset, limits = stubBase + LimitsOffset, roll = stubBase + RollOffset;

            // Replaces FUN_0066B128(amount): the talent in eax.
            X86 r = new X86();
            r.Op(0x83, 0x3D).U32(on).Op(0x00).Jcc(0x85, "own");              // cmp dword [on], 0; jne own
            r.Op(0xB8).U32(t.RollTalent).Op(0xFF, 0xE0);                      // mov eax, game roll; jmp eax
            r.Label("own");
            r.Op(0x6A, 0x64).Call(t.Random, 1);                               // eax = random(100)
            r.Op(0x31, 0xC9);                                                 // xor ecx, ecx
            r.Label("next");
            r.Op(0x3B, 0x04, 0x8D).U32(limits).Jcc(0x82, "found");            // cmp eax, [limits + ecx*4]; jb found
            r.Op(0x41, 0x83, 0xF9, Talents - 1).Jcc(0x82, "next");            // inc ecx; cmp ecx, 4; jb next
            r.Label("found");
            r.Op(0x89, 0xC8, 0xC3);                                           // mov eax, ecx; ret
            Place(stub, RollOffset, CreateOffset, r.Build());

            // Wraps FUN_0066B6C6(5 arguments): the player as the game makes him, then the talent rolled again.
            X86 c = new X86();
            c.Op(0x83, 0x3D).U32(on).Op(0x00).Jcc(0x85, "own");              // cmp dword [on], 0; jne own
            c.Op(0xB8).U32(t.CreatePlayer).Op(0xFF, 0xE0);                    // mov eax, generator; jmp eax
            c.Label("own");
            for (int i = 0; i < 5; i++)
                c.Op(0xFF, 0x74, 0x24, 0x14);                                 // push dword [esp+0x14]: the 5 arguments again
            c.Call(t.CreatePlayer, 5);
            c.Op(0x85, 0xC0).Jcc(0x84, "done");                               // test eax, eax; je done
            c.Op(0x50, 0xB8).U32(roll).Op(0xFF, 0xD0);                        // push eax; mov eax, roll; call eax
            c.Op(0x59, 0x88, 0x41, TalentOffset, 0x89, 0xC8);                 // pop ecx; mov [ecx+talent], al; mov eax, ecx
            c.Label("done");
            c.Op(0xC3);                                                       // ret
            Place(stub, CreateOffset, StubSize, c.Build());
            return stub;
        }

        private static void Place(byte[] stub, int offset, int end, byte[] code)
        {
            if (offset + code.Length > end)
                throw new InvalidOperationException("Youth talent stub doesn't fit.");
            Array.Copy(code, 0, stub, offset, code.Length);
        }
    }
}
