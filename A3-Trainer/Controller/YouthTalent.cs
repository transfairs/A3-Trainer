using AnstossTrainer.Shared;
using System;
using System.Linq;
using System.Text;

namespace A3_Trainer.Controller
{
    /// <summary>
    /// The user's talent chances: for each of three levels of the youth budget, one distribution for clubs without and one
    /// for clubs with a boarding school.
    /// </summary>
    internal sealed class YouthChances
    {
        internal const int Levels = 3;

        /// <summary>The youth budget (DM) each level starts at, rising; the first is 0.</summary>
        internal int[] Budgets { get; set; }

        /// <summary>Percent per talent: level 1 without and with boarding school, level 2 without and with, level 3.</summary>
        internal int[][] Rows { get; set; }

        /// <summary>The same distribution for every club.</summary>
        internal static YouthChances Same(int[] chances) => new YouthChances
        {
            Budgets = new[] { 0, 2500000, 5000000 },
            Rows = Enumerable.Range(0, Levels * 2).Select(i => (int[])chances.Clone()).ToArray(),
        };

        /// <summary>Whether the levels rise from 0 and every row is one percentage per talent, 100 in all.</summary>
        internal bool IsValid => this.HasRisingBudgets && this.Rows.Length == Levels * 2 && this.Rows.All(IsDistribution);

        /// <summary>Whether the levels start at 0 and rise.</summary>
        internal bool HasRisingBudgets => this.Budgets.Length == Levels && this.Budgets[0] == 0 &&
                                          this.Budgets[1] > 0 && this.Budgets[2] > this.Budgets[1];

        /// <summary>Whether <paramref name="chances"/> has one percentage per talent, each 0-100, 100 in all.</summary>
        internal static bool IsDistribution(int[] chances) =>
            chances.Length == YouthTalent.Talents && chances.All(c => c >= 0 && c <= 100) && chances.Sum() == 100;
    }

    /// <summary>
    /// How likely each talent (Tables.Talents) is for a new youth player: the game's own chances or a distribution of
    /// the user's.
    /// </summary>
    /// <remarks>
    /// The game rolls the talent of a generated player in FUN_0066B128(amount): a number 0-99 against limits that grow
    /// with the amount, which for youth players is the club's youth budget (club copy +0x1A8, see
    /// <see cref="GameDistribution(int, int, int, int)"/>). New youth players come from FUN_0066B82C and FUN_0066B9F0
    /// (13-year-olds for the C-Jugend, e.g. after a youth day) and FUN_0066C0C2 (discovered talents of 13 to 17) through
    /// the player generator FUN_0066B6C6, and in the first season from FUN_0066BB26, which rolls again with a fixed
    /// amount of 500,000. For one kind of discovery FUN_006C35FC replaces the talent by the roll FUN_0066B1BF. The trainer
    /// redirects those calls (<see cref="Targets.CreateCallSites"/>, <see cref="Targets.RollCallSites"/>,
    /// <see cref="Targets.DiscoverCallSites"/>) to a stub: with own chances switched on it rolls the talent from them
    /// (with the game's random function), otherwise it hands on to the game's functions unchanged. Players the game
    /// generates for other purposes keep the game's chances. The redirects live in the running process only.
    ///
    /// At all call sites the calling function's first argument, [ebp+8], is the club's working copy: its youth budget
    /// (+0x1A8) picks the level, FUN_0069F177 tells whether the club has a boarding school.
    ///
    /// Stub layout: +0x00 signature, +0x08 switch (dword, 0 = the game's chances), +0x0C the youth budgets the levels
    /// start at (3 dwords), +0x18 per row of <see cref="YouthChances.Rows"/> the upper limits of talent 0-3 (dwords,
    /// cumulative percent; the rest is talent 4), code at <see cref="OwnRollOffset"/> (the roll),
    /// <see cref="RollOffset"/> (replaces FUN_0066B128), <see cref="DiscoverOffset"/> (replaces FUN_0066B1BF) and
    /// <see cref="CreateOffset"/> (wraps FUN_0066B6C6).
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
            /// <summary>The CALL rel32 that rolls a discovered talent once more.</summary>
            internal uint[] DiscoverCallSites;
            /// <summary>The game functions: player generator (cdecl, 5 arguments, returns the working copy), talent roll, roll of a discovered talent (no argument), random number below the argument, boarding school of the club copy in ecx.</summary>
            internal uint CreatePlayer, RollTalent, RollDiscovered, Random, HasSchool;
        }

        /// <summary>The game's own code.</summary>
        internal static readonly Targets Game = new Targets
        {
            CreateCallSites = new uint[] { 0x0066B899, 0x0066BA35, 0x0066C18D },
            RollCallSites = new uint[] { 0x0066BCC9 },
            DiscoverCallSites = new uint[] { 0x006C3689 },
            CreatePlayer = 0x0066B6C6,
            RollTalent = 0x0066B128,
            RollDiscovered = 0x0066B1BF,
            HasSchool = 0x0069F177,
            Random = 0x0078A810,
        };

        /// <summary>The divisors of the game's roll (200,000, 150,000 and 100,000 DM), derived from the currency at startup.</summary>
        internal const uint Divisors200 = 0x00A3B36C, Divisors150 = 0x00A3B370, Divisors100 = 0x00A3B37C;

        /// <summary>The number of talents (Tables.Talents).</summary>
        internal const int Talents = 5;

        /// <summary>Marks the start of an installed stub, so a trainer started later finds it again.</summary>
        internal static readonly byte[] Signature = Encoding.ASCII.GetBytes("A3JUG002");
        internal const int SwitchOffset = 0x08;
        internal const int BudgetsOffset = 0x0C;
        internal const int LimitsOffset = 0x18;
        internal const int OwnRollOffset = 0x80;
        internal const int RollOffset = 0x100;
        internal const int DiscoverOffset = 0x120;
        internal const int CreateOffset = 0x140;
        internal const int StubSize = 0x1A0;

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

        /// <summary>The own chances in use, or null while the game rolls with its own.</summary>
        internal YouthChances Current()
        {
            const int Rows = YouthChances.Levels * 2, Limits = Talents - 1;
            uint? stub = this.FindInstalledStub();
            byte[] data = stub.HasValue ? this.memory.Read(stub.Value + SwitchOffset, LimitsOffset - SwitchOffset + Rows * Limits * 4) : null;
            if (data == null || BitConverter.ToInt32(data, 0) == 0)
                return null;
            int Value(int offset) => BitConverter.ToInt32(data, offset - SwitchOffset);
            return new YouthChances
            {
                Budgets = Enumerable.Range(0, YouthChances.Levels).Select(level => Value(BudgetsOffset + level * 4)).ToArray(),
                Rows = Enumerable.Range(0, Rows).Select(row =>
                {
                    int[] limits = Enumerable.Range(0, Limits).Select(t => Value(LimitsOffset + (row * Limits + t) * 4)).ToArray();
                    return Enumerable.Range(0, Talents).Select(t => (t < Limits ? limits[t] : 100) - (t > 0 ? limits[t - 1] : 0)).ToArray();
                }).ToArray(),
            };
        }

        /// <summary>
        /// Rolls new youth players' talents from <paramref name="chances"/>, or with the game's own chances for null.
        /// Returns whether the game uses it now.
        /// </summary>
        internal bool Set(YouthChances chances)
        {
            if (chances == null)
            {
                uint? installed = this.FindInstalledStub();
                if (installed.HasValue)
                    this.memory.Write(installed.Value + SwitchOffset, BitConverter.GetBytes(0));
                return true;
            }
            if (!chances.IsValid)
                return false;
            uint? stub = this.EnsureInstalled();
            if (!stub.HasValue)
                return false;
            // Switched off while the values change, so a roll in between sees no half-written table.
            this.memory.Write(stub.Value + SwitchOffset, BitConverter.GetBytes(0));
            var values = chances.Budgets.ToList();
            foreach (int[] row in chances.Rows)
                for (int talent = 0, sum = 0; talent < Talents - 1; talent++)
                    values.Add(sum += row[talent]);
            this.memory.Write(stub.Value + BudgetsOffset, values.SelectMany(BitConverter.GetBytes).ToArray());
            this.memory.Write(stub.Value + SwitchOffset, BitConverter.GetBytes(1));
            Logger.Debug($"YouthTalent: own chances set (stub 0x{stub.Value:X}).");
            return true;
        }

        /// <summary>Returns the installed stub, installing it (or finishing a partial install) first; null if a call site isn't as expected.</summary>
        internal uint? EnsureInstalled()
        {
            var sites = this.targets.CreateCallSites.Select(s => new Site(s, this.targets.CreatePlayer, CreateOffset))
                .Concat(this.targets.RollCallSites.Select(s => new Site(s, this.targets.RollTalent, RollOffset)))
                .Concat(this.targets.DiscoverCallSites.Select(s => new Site(s, this.targets.RollDiscovered, DiscoverOffset))).ToArray();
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
            uint on = stubBase + SwitchOffset, budgets = stubBase + BudgetsOffset, limits = stubBase + LimitsOffset, own = stubBase + OwnRollOffset;
            const byte RowSize = (Talents - 1) * 4;

            // The own roll: the talent in eax. ebp is still the frame of the function that called the stub.
            X86 o = new X86();
            o.Op(0x56, 0x31, 0xF6);                                           // push esi; xor esi, esi: offset of the row
            o.Op(0x8B, 0x4D, 0x08, 0x8B, 0x81).U32((uint)(A3Addresses.ClubYouthBudget - A3Addresses.ClubCopyFinanceShift)); // mov ecx, [ebp+8]; mov eax, [ecx+budget]
            o.Op(0x3B, 0x05).U32(budgets + 4).Jcc(0x8C, "level");             // cmp eax, [budgets+4]; jl level
            o.Op(0x83, 0xC6, RowSize * 2);                                    // add esi, two rows
            o.Op(0x3B, 0x05).U32(budgets + 8).Jcc(0x8C, "level");             // cmp eax, [budgets+8]; jl level
            o.Op(0x83, 0xC6, RowSize * 2);                                    // add esi, two rows
            o.Label("level");
            o.CallCalleeCleans(t.HasSchool);                                  // eax = boarding school of the club in ecx
            o.Op(0x85, 0xC0).Jcc(0x84, "roll");                               // test eax, eax; je roll
            o.Op(0x83, 0xC6, RowSize);                                        // add esi, one row
            o.Label("roll");
            o.Op(0x6A, 0x64).Call(t.Random, 1);                               // eax = random(100)
            o.Op(0x31, 0xC9);                                                 // xor ecx, ecx
            o.Label("next");
            o.Op(0x3B, 0x84, 0x8E).U32(limits).Jcc(0x82, "found");            // cmp eax, [limits + esi + ecx*4]; jb found
            o.Op(0x41, 0x83, 0xF9, Talents - 1).Jcc(0x82, "next");            // inc ecx; cmp ecx, 4; jb next
            o.Label("found");
            o.Op(0x89, 0xC8, 0x5E, 0xC3);                                     // mov eax, ecx; pop esi; ret
            Place(stub, OwnRollOffset, RollOffset, o.Build());

            // Replace FUN_0066B128(amount) and FUN_0066B1BF(): the talent in eax.
            Place(stub, RollOffset, DiscoverOffset, Either(on, t.RollTalent, own));
            Place(stub, DiscoverOffset, CreateOffset, Either(on, t.RollDiscovered, own));

            // Wraps FUN_0066B6C6(5 arguments): the player as the game makes him, then the talent rolled again.
            X86 c = new X86();
            c.Op(0x83, 0x3D).U32(on).Op(0x00).Jcc(0x85, "own");              // cmp dword [on], 0; jne own
            c.Op(0xB8).U32(t.CreatePlayer).Op(0xFF, 0xE0);                    // mov eax, generator; jmp eax
            c.Label("own");
            for (int i = 0; i < 5; i++)
                c.Op(0xFF, 0x74, 0x24, 0x14);                                 // push dword [esp+0x14]: the 5 arguments again
            c.Call(t.CreatePlayer, 5);
            c.Op(0x85, 0xC0).Jcc(0x84, "done");                               // test eax, eax; je done
            c.Op(0x50, 0xB8).U32(own).Op(0xFF, 0xD0);                         // push eax; mov eax, own roll; call eax
            c.Op(0x59, 0x88, 0x41, TalentOffset, 0x89, 0xC8);                 // pop ecx; mov [ecx+talent], al; mov eax, ecx
            c.Label("done");
            c.Op(0xC3);                                                       // ret
            Place(stub, CreateOffset, StubSize, c.Build());
            return stub;
        }

        // Jumps to the game's function, or to the own roll while that is switched on.
        private static byte[] Either(uint on, uint game, uint own) => new X86()
            .Op(0x83, 0x3D).U32(on).Op(0x00).Jcc(0x85, "own")                 // cmp dword [on], 0; jne own
            .Op(0xB8).U32(game).Op(0xFF, 0xE0)                                // mov eax, game; jmp eax
            .Label("own").Op(0xB8).U32(own).Op(0xFF, 0xE0).Build();           // mov eax, own; jmp eax

        private static void Place(byte[] stub, int offset, int end, byte[] code)
        {
            if (offset + code.Length > end)
                throw new InvalidOperationException("Youth talent stub doesn't fit.");
            Array.Copy(code, 0, stub, offset, code.Length);
        }
    }
}
