using AnstossTrainer.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace A3_Trainer.Controller
{
    /// <summary>One rule for matches between unequal teams: from a strength lead on, how strong both teams play.</summary>
    internal sealed class FavouriteRule
    {
        /// <summary>The lead of the favourite's overall strength from which the rule applies.</summary>
        internal int Lead { get; set; }
        /// <summary>In how many percent of these matches it applies.</summary>
        internal int Chance { get; set; }
        /// <summary>Percent of its strength the favourite plays with.</summary>
        internal int Favourite { get; set; }
        /// <summary>Percent of its strength the opponent plays with.</summary>
        internal int Opponent { get; set; }

        /// <summary>Whether every value is in the range the trainer offers.</summary>
        internal bool IsValid => this.Lead >= 1 && this.Lead <= FavouriteStrength.MaxLead && this.Chance >= 0 && this.Chance <= 100 &&
                                 InRange(this.Favourite) && InRange(this.Opponent);

        private static bool InRange(int percent) => percent >= FavouriteStrength.MinPercent && percent <= FavouriteStrength.MaxPercent;
    }

    /// <summary>
    /// Own rules for how strong the favourite and its opponent play, in place of the game's overconfidence malus.
    /// </summary>
    /// <remarks>
    /// Before each match FUN_006F6FC7(match, home, away) puts both teams' overall strengths into their working copies
    /// (+0xDF2) and the percentages they play with into the match record (home +0x78, away +0x26C): 100, or less by the
    /// malus described at <see cref="Overconfidence"/>. Right after that it calls FUN_006F791A, which has no effect.
    /// The trainer redirects that call (<see cref="Targets.CallSite"/>) to a stub that, switched on, sets both
    /// percentages anew: 100, or those of the rule with the highest lead reached. The game's later changes to the
    /// percentages (referee, rivalry and so on) still follow. The redirect lives in the running process only.
    ///
    /// Stub layout: +0x00 signature, +0x08 switch (dword), +0x0C the rules by falling lead (4 dwords each: lead, chance,
    /// favourite, opponent; an unused one has a lead no match reaches), code at <see cref="CodeOffset"/>. It reads the
    /// arguments of FUN_006F6FC7 through that function's frame (ebp).
    /// </remarks>
    internal sealed class FavouriteStrength
    {
        /// <summary>Absolute addresses of the call site and the game functions the stub uses.</summary>
        internal sealed class Targets
        {
            /// <summary>The CALL rel32 after the malus.</summary>
            internal uint CallSite;
            /// <summary>The function it calls, and the random number below the argument (both cdecl).</summary>
            internal uint Original, Random;
        }

        /// <summary>The game's own code.</summary>
        internal static readonly Targets Game = new Targets { CallSite = 0x006F7655, Original = 0x006F791A, Random = 0x0078A810 };

        internal const int MaxRules = 3;
        internal const int MaxLead = 999;
        internal const int MinPercent = 10;
        internal const int MaxPercent = 300;

        /// <summary>Marks the start of an installed stub, so a trainer started later finds it again.</summary>
        internal static readonly byte[] Signature = Encoding.ASCII.GetBytes("A3FAV001");
        internal const int SwitchOffset = 0x08;
        internal const int RulesOffset = 0x0C;
        internal const int RuleSize = 0x10;
        internal const int CodeOffset = 0x40;
        internal const int StubSize = 0x100;

        private readonly IGameMemory memory;
        private readonly IGameCode code;
        private readonly Targets targets;

        /// <summary>Works on the attached game; <paramref name="targets"/> defaults to the game's code.</summary>
        internal FavouriteStrength(IGameMemory memory, IGameCode code, Targets targets = null)
        {
            this.memory = memory;
            this.code = code;
            this.targets = targets ?? Game;
        }

        /// <summary>The rules in use by falling lead, or null while the game's own malus applies.</summary>
        internal List<FavouriteRule> Current()
        {
            uint? stub = this.StubAt(this.ReadCallTarget());
            byte[] data = stub.HasValue ? this.memory.Read(stub.Value + SwitchOffset, 4 + MaxRules * RuleSize) : null;
            if (data == null || BitConverter.ToInt32(data, 0) == 0)
                return null;
            int Value(int rule, int slot) => BitConverter.ToInt32(data, 4 + rule * RuleSize + slot * 4);
            return Enumerable.Range(0, MaxRules).Where(i => Value(i, 0) <= MaxLead)
                .Select(i => new FavouriteRule { Lead = Value(i, 0), Chance = Value(i, 1), Favourite = Value(i, 2), Opponent = Value(i, 3) }).ToList();
        }

        /// <summary>Whether <paramref name="rules"/> can be set: one to three, each in range, no lead twice.</summary>
        internal static bool AreValid(IList<FavouriteRule> rules) =>
            rules.Count >= 1 && rules.Count <= MaxRules && rules.All(r => r.IsValid) && rules.Select(r => r.Lead).Distinct().Count() == rules.Count;

        /// <summary>Applies <paramref name="rules"/> from the next match on, or the game's own malus for null; returns whether the game uses it now.</summary>
        internal bool Set(IList<FavouriteRule> rules)
        {
            if (rules == null)
            {
                uint? installed = this.StubAt(this.ReadCallTarget());
                if (installed.HasValue)
                    this.memory.Write(installed.Value + SwitchOffset, BitConverter.GetBytes(0));
                return true;
            }
            if (!AreValid(rules))
                return false;
            uint? stub = this.EnsureInstalled();
            if (!stub.HasValue)
                return false;
            // Switched off while the rules change, so a match in between sees no half-written ones.
            this.memory.Write(stub.Value + SwitchOffset, BitConverter.GetBytes(0));
            var values = rules.OrderByDescending(r => r.Lead).SelectMany(r => new[] { r.Lead, r.Chance, r.Favourite, r.Opponent }).ToList();
            while (values.Count < MaxRules * RuleSize / 4)
                values.Add(int.MaxValue);
            this.memory.Write(stub.Value + RulesOffset, values.SelectMany(BitConverter.GetBytes).ToArray());
            this.memory.Write(stub.Value + SwitchOffset, BitConverter.GetBytes(1));
            Logger.Debug($"FavouriteStrength: {rules.Count} rules set (stub 0x{stub.Value:X}).");
            return true;
        }

        private uint? EnsureInstalled()
        {
            uint? target = this.ReadCallTarget();
            if (!target.HasValue || target.Value != this.targets.Original)
                return this.StubAt(target);
            uint? stub = this.code.AllocateExecutable(StubSize);
            if (!stub.HasValue)
                return null;
            this.memory.Write(stub.Value, BuildStub(stub.Value, this.targets));
            int rel = unchecked((int)(stub.Value + CodeOffset - (this.targets.CallSite + 5)));
            return this.code.WriteCode(this.targets.CallSite + 1, BitConverter.GetBytes(rel)) ? stub : null;
        }

        private uint? ReadCallTarget()
        {
            byte[] call = this.memory.Read(this.targets.CallSite, 5);
            if (call == null || call[0] != 0xE8)
                return null;
            return unchecked((uint)(this.targets.CallSite + 5 + BitConverter.ToInt32(call, 1)));
        }

        // The stub a call target lies in, or null if it isn't ours.
        private uint? StubAt(uint? target)
        {
            if (!target.HasValue || target.Value == this.targets.Original)
                return null;
            uint stub = target.Value - CodeOffset;
            byte[] signature = this.memory.Read(stub, Signature.Length);
            return signature != null && signature.SequenceEqual(Signature) ? stub : (uint?)null;
        }

        /// <summary>Builds the complete stub (data + code) at <paramref name="stubBase"/> - see the class remarks.</summary>
        internal static byte[] BuildStub(uint stubBase, Targets t)
        {
            byte[] stub = new byte[StubSize];
            Array.Copy(Signature, stub, Signature.Length);
            uint rules = stubBase + RulesOffset;

            X86 c = new X86();
            c.Op(0x83, 0x3D).U32(stubBase + SwitchOffset).Op(0x00).Jcc(0x84, "game"); // cmp dword [on], 0; je game
            c.Op(0x53, 0x56, 0x57);                                           // push ebx; push esi; push edi
            c.Op(0x8B, 0x75, 0x08);                                           // mov esi, [ebp+8]: the match
            c.Op(0x8B, 0x45, 0x0C, 0x0F, 0xBF, 0x80).U32(0xDF2);              // mov eax, [ebp+0xC]; movsx eax, word [eax+0xDF2]: home
            c.Op(0x8B, 0x4D, 0x10, 0x0F, 0xBF, 0x89).U32(0xDF2);              // mov ecx, [ebp+0x10]; movsx ecx, word [ecx+0xDF2]: away
            c.Op(0x8D, 0x7E, 0x78, 0x8D, 0x9E).U32(0x26C);                    // lea edi, [esi+0x78]; lea ebx, [esi+0x26C]
            c.Op(0x66, 0xC7, 0x07, 100, 0, 0x66, 0xC7, 0x03, 100, 0);         // mov word [edi], 100; mov word [ebx], 100
            c.Op(0x29, 0xC8).Jcc(0x89, "home");                               // sub eax, ecx; jns home
            c.Op(0xF7, 0xD8, 0x87, 0xDF);                                     // neg eax; xchg ebx, edi: edi = the favourite's percentage
            c.Label("home");
            c.Op(0xBE).U32(rules);                                            // mov esi, rules
            c.Label("next");
            c.Op(0x3B, 0x06).Jcc(0x8D, "found");                              // cmp eax, [esi]; jge found
            c.Op(0x83, 0xC6, RuleSize, 0x81, 0xFE).U32(rules + MaxRules * RuleSize).Jcc(0x82, "next"); // add esi, size; cmp esi, end; jb next
            c.Jmp("done");
            c.Label("found");
            c.Op(0x6A, 100).Call(t.Random, 1);                                // eax = random(100)
            c.Op(0x3B, 0x46, 0x04).Jcc(0x83, "done");                         // cmp eax, [esi+4]; jae done
            c.Op(0x8B, 0x46, 0x08, 0x66, 0x89, 0x07);                         // mov eax, [esi+8]; mov [edi], ax
            c.Op(0x8B, 0x46, 0x0C, 0x66, 0x89, 0x03);                         // mov eax, [esi+0xC]; mov [ebx], ax
            c.Label("done");
            c.Op(0x5F, 0x5E, 0x5B);                                           // pop edi; pop esi; pop ebx
            c.Label("game");
            c.Op(0xB8).U32(t.Original).Op(0xFF, 0xE0);                        // mov eax, original; jmp eax
            byte[] body = c.Build();
            Array.Copy(body, 0, stub, CodeOffset, body.Length);
            return stub;
        }
    }
}
