using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace A3_Trainer.Controller
{
    /// <summary>Own debt limits for the licences of the German clubs, in place of the game's.</summary>
    /// <remarks>
    /// FUN_006941C5(club copy) returns the chance of the licence in percent, 100 for clubs outside Germany. It compares the
    /// club's wealth FUN_00623024 (money less loans plus investments, for clubs in debt plus the fees of agreed
    /// transfers) with limits per league level that are shared with much else in the game. Three calls use it: the
    /// decision itself (FUN_00693D7B, at most four refusals a season), the licence page and the board's mood. The trainer
    /// redirects them to a stub that, switched on, works out the chance with the own limits. The redirects live in the
    /// running process only.
    ///
    /// Stub layout: +0x00 signature, +0x08 switch (dword), +0x0C safe limits and +0x18 limits without licence (three
    /// dwords each: first, second and lower leagues, DM of debts), code at <see cref="CodeOffset"/>.
    /// </remarks>
    internal sealed class LicenceRules
    {
        /// <summary>Absolute addresses of the call sites and the game functions the stub uses.</summary>
        internal sealed class Targets
        {
            /// <summary>The CALL rel32 instructions.</summary>
            internal uint[] CallSites;
            /// <summary>The function they call, and the club's wealth (both cdecl with the club copy).</summary>
            internal uint Original, Wealth;
        }

        /// <summary>The game's own code.</summary>
        internal static readonly Targets Game = new Targets
        {
            CallSites = new uint[] { 0x00693DAF, 0x004A3AFB, 0x00770565 },
            Original = 0x006941C5,
            Wealth = 0x00623024,
        };

        /// <summary>First, second and all lower leagues.</summary>
        internal const int Levels = 3;

        /// <summary>Marks the start of an installed stub, so a trainer started later finds it again.</summary>
        internal static readonly byte[] Signature = Encoding.ASCII.GetBytes("A3LIC001");
        internal const int SwitchOffset = 0x08;
        internal const int SafeOffset = 0x0C;
        internal const int NoneOffset = SafeOffset + Levels * 4;
        internal const int CodeOffset = 0x40;
        internal const int StubSize = 0x100;

        private readonly IGameMemory memory;
        private readonly Targets targets;
        private readonly RedirectedCalls calls;

        /// <summary>Works on the attached game; <paramref name="targets"/> defaults to the game's code.</summary>
        internal LicenceRules(IGameMemory memory, IGameCode code, Targets targets = null)
        {
            this.memory = memory;
            this.targets = targets ?? Game;
            this.calls = new RedirectedCalls(memory, code, Signature, this.targets.CallSites
                .Select(site => new RedirectedCall { Site = site, Original = this.targets.Original, Entry = CodeOffset }).ToList());
        }

        /// <summary>The own limits in use per level, or null while the game's apply.</summary>
        internal LicenceLimit[] Current()
        {
            uint? stub = this.calls.Installed();
            byte[] data = stub.HasValue ? this.memory.Read(stub.Value + SwitchOffset, 4 + Levels * 8) : null;
            if (data == null || BitConverter.ToInt32(data, 0) == 0)
                return null;
            return Enumerable.Range(0, Levels).Select(level => new LicenceLimit
            {
                Safe = BitConverter.ToInt32(data, SafeOffset - SwitchOffset + level * 4),
                None = BitConverter.ToInt32(data, NoneOffset - SwitchOffset + level * 4),
            }).ToArray();
        }

        /// <summary>Whether <paramref name="limits"/> can be set: one valid pair per level.</summary>
        internal static bool AreValid(IList<LicenceLimit> limits) => limits.Count == Levels && limits.All(l => l.IsValid);

        /// <summary>Applies <paramref name="limits"/>, or the game's own for null; returns whether the game uses them now.</summary>
        internal bool Set(IList<LicenceLimit> limits)
        {
            if (limits == null)
            {
                uint? installed = this.calls.Installed();
                if (installed.HasValue)
                    this.memory.Write(installed.Value + SwitchOffset, BitConverter.GetBytes(0));
                return true;
            }
            uint? stub = AreValid(limits) ? this.calls.Install(at => BuildStub(at, this.targets)) : null;
            if (!stub.HasValue)
                return false;
            IEnumerable<int> values = new[] { 1 }.Concat(limits.Select(l => l.Safe)).Concat(limits.Select(l => l.None));
            this.memory.Write(stub.Value + SwitchOffset, values.SelectMany(BitConverter.GetBytes).ToArray());
            Logger.Debug($"LicenceRules: limits set (stub 0x{stub.Value:X}).");
            return true;
        }

        /// <summary>Builds the complete stub (data + code) at <paramref name="stubBase"/> - see the class remarks.</summary>
        internal static byte[] BuildStub(uint stubBase, Targets t)
        {
            byte[] stub = new byte[StubSize];
            Array.Copy(Signature, stub, Signature.Length);
            uint safe = stubBase + SafeOffset, none = stubBase + NoneOffset;

            X86 c = new X86();
            c.Op(0x83, 0x3D).U32(stubBase + SwitchOffset).Op(0x00).Jcc(0x84, "game"); // cmp dword [on], 0; je game
            c.Op(0x8B, 0x44, 0x24, 0x04);                                     // mov eax, [esp+4]: the club
            c.Op(0x80, 0xB8).U32(A3Addresses.ClubCopyCountry).Op(LicenceCode.Country).Jcc(0x85, "game"); // cmp byte [eax+country], Germany; jne game
            c.Op(0x53);                                                       // push ebx
            c.Op(0x0F, 0xB6, 0x98).U32(LicenceCode.ClubCopyLeague);           // movzx ebx, byte [eax+league]
            c.Op(0x83, 0xFB, Levels - 1).Jcc(0x86, "level");                  // cmp ebx, 2; jbe level
            c.Op(0xBB).U32(Levels - 1);                                       // mov ebx, 2
            c.Label("level");
            c.Op(0x50).Call(t.Wealth, 1);                                     // edx:eax = wealth(club)
            c.Op(0xF7, 0xD8, 0x83, 0xD2, 0x00, 0xF7, 0xDA);                   // neg eax; adc edx, 0; neg edx: the debts
            c.Jcc(0x88, "full").Jcc(0x85, "refused");                         // js full; jnz refused
            c.Op(0x3B, 0x04, 0x9D).U32(safe).Jcc(0x86, "full");               // cmp eax, [safe+ebx*4]; jbe full
            c.Op(0x8B, 0x0C, 0x9D).U32(none);                                 // mov ecx, [none+ebx*4]
            c.Op(0x39, 0xC8).Jcc(0x83, "refused");                            // cmp eax, ecx; jae refused
            c.Op(0x29, 0xC1, 0xB8).U32(100).Op(0xF7, 0xE1);                   // sub ecx, eax; mov eax, 100; mul ecx
            c.Op(0x8B, 0x0C, 0x9D).U32(none).Op(0x2B, 0x0C, 0x9D).U32(safe);  // mov ecx, [none+ebx*4]; sub ecx, [safe+ebx*4]
            c.Op(0xF7, 0xF1).Jmp("done");                                     // div ecx
            c.Label("full");
            c.Op(0xB8).U32(100).Jmp("done");                                  // mov eax, 100
            c.Label("refused");
            c.Op(0x31, 0xC0);                                                 // xor eax, eax
            c.Label("done");
            c.Op(0x5B, 0xC3);                                                 // pop ebx; ret
            c.Label("game");
            c.Op(0xB8).U32(t.Original).Op(0xFF, 0xE0);                        // mov eax, original; jmp eax
            byte[] body = c.Build();
            Array.Copy(body, 0, stub, CodeOffset, body.Length);
            return stub;
        }
    }
}
