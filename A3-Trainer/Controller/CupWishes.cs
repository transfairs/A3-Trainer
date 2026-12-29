using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Linq;
using System.Text;

namespace A3_Trainer.Controller
{
    /// <summary>
    /// Chooses the finalists of this season's cups and the cup winners of the countries whose leagues the game doesn't play.
    /// </summary>
    /// <remarks>
    /// A stub is placed in the game process and four calls (CupCode) go to its thunks. Where the game has moved the
    /// winners of the semi-finals into a final, the thunk puts the wished clubs in their place, passing on the club flag
    /// for "still in the competition"; the rest (home team, dates, money) stays with the game. A wish for a domestic cup
    /// is kept after that, as England pairs its final a second time. At the season end the thunk behind the final tables
    /// replaces the drawn cup winners and clears all wishes. The redirects live in the running process only.
    ///
    /// Stub layout: +0x00 signature, +0x10 Champions League final (two teams as in a match, country 0 = none), +0x18 UEFA
    /// cup final, +0x20 domestic finals (two teams per country), +0x3C8 cup winner per country (0xFF = none), +0x500 code.
    /// </remarks>
    internal sealed class CupWishes
    {
        /// <summary>Absolute addresses of the call sites and game functions the stub uses.</summary>
        internal sealed class Targets
        {
            /// <summary>The final tables, their call before the European places, and the cup winners.</summary>
            internal uint FinalTables, FinalTablesSite, CupWinners;
            /// <summary>The draw of a domestic round, its call, the cups and their numbers by country.</summary>
            internal uint Draw, DrawSite, Cups, CountryIndex;
            /// <summary>The copy of a match winner and its call for the Champions League final.</summary>
            internal uint Winner, ChampionsLeagueSite;
            /// <summary>The draw of a UEFA cup round, its call and the final's match.</summary>
            internal uint UefaDraw, UefaSite, UefaFinal;
            /// <summary>The game's functions for club flags and for a club that moves up.</summary>
            internal uint SetFlags, NewRound;
        }

        /// <summary>The game's own code.</summary>
        internal static readonly Targets Game = new Targets
        {
            FinalTables = LeagueCode.FinalTables,
            FinalTablesSite = CupCode.FinalTablesSite,
            CupWinners = CupCode.CupWinners,
            Draw = CupCode.Draw,
            DrawSite = CupCode.DrawSite,
            Cups = CupCode.Cups,
            CountryIndex = CupCode.CountryIndex,
            Winner = CupCode.Winner,
            ChampionsLeagueSite = CupCode.ChampionsLeagueSite,
            UefaDraw = CupCode.UefaDraw,
            UefaSite = CupCode.UefaSite,
            UefaFinal = CupCode.UefaFinal,
            SetFlags = CupCode.SetFlags,
            NewRound = CupCode.NewRound,
        };

        /// <summary>Marks the start of an installed stub, so a trainer started later finds it again.</summary>
        internal static readonly byte[] Signature = Encoding.ASCII.GetBytes("A3POK001");
        internal const int FinalSize = 2 * CupCode.TeamSize;
        internal const int ChampionsLeagueOffset = 0x10;
        internal const int UefaOffset = 0x18;
        internal const int DomesticOffset = 0x20;
        internal const int WinnerOffset = DomesticOffset + LeagueCode.CountryCount * FinalSize;
        internal const int CodeOffset = 0x500;
        internal const int ThunkSize = 0x100;
        internal const int StubSize = 0x1000;

        private readonly IGameMemory memory;
        private readonly IGameCode code;
        private readonly Targets targets;

        /// <summary>Works on the attached game; <paramref name="targets"/> defaults to the game's code.</summary>
        internal CupWishes(IGameMemory memory, IGameCode code, Targets targets = null)
        {
            this.memory = memory;
            this.code = code;
            this.targets = targets ?? Game;
        }

        // The thunks in the code, in this order.
        private uint[] Sites => new[] { this.targets.FinalTablesSite, this.targets.DrawSite, this.targets.ChampionsLeagueSite, this.targets.UefaSite };
        private uint[] Originals => new[] { this.targets.FinalTables, this.targets.Draw, this.targets.Winner, this.targets.UefaDraw };

        private static uint ThunkOffset(int thunk) => (uint)(CodeOffset + thunk * ThunkSize);

        private static uint FinalOffset(CupFinal final) =>
            final.Kind == CupKind.ChampionsLeague ? ChampionsLeagueOffset
            : final.Kind == CupKind.Uefa ? UefaOffset : (uint)(DomesticOffset + final.Country * FinalSize);

        /// <summary>The two clubs wished for <paramref name="final"/>, or null.</summary>
        internal ClubKey[] FinalWish(CupFinal final)
        {
            uint? stub = this.FindInstalledStub();
            byte[] teams = stub.HasValue ? this.memory.Read(stub.Value + FinalOffset(final), FinalSize) : null;
            return teams == null || teams[0] == 0 ? null
                : new[] { 0, CupCode.TeamSize }.Select(at => new ClubKey(teams[at], BitConverter.ToUInt16(teams, at + 2))).ToArray();
        }

        /// <summary>Sets the teams (A3Game.CupTeam) of <paramref name="final"/>, both null = none; false if the stub can't be placed.</summary>
        internal bool SetFinalWish(CupFinal final, byte[] first, byte[] second)
        {
            if ((first == null) != (second == null) || (first != null && first.SequenceEqual(second)))
                return false;
            uint? stub = first != null ? this.EnsureInstalled() : this.FindInstalledStub();
            if (!stub.HasValue)
                return first == null;
            this.memory.Write(stub.Value + FinalOffset(final), first?.Concat(second).ToArray() ?? new byte[FinalSize]);
            return true;
        }

        /// <summary>The club number wished as cup winner of <paramref name="country"/>, or null.</summary>
        internal int? CupWinner(int country)
        {
            uint? stub = this.FindInstalledStub();
            byte[] winner = stub.HasValue ? this.memory.Read(stub.Value + (uint)(WinnerOffset + country), 1) : null;
            return winner == null || winner[0] == 0xFF ? (int?)null : winner[0];
        }

        /// <summary>Sets the cup winner of <paramref name="country"/> (club number, null = none); false if the stub can't be placed.</summary>
        internal bool SetCupWinner(int country, int? club)
        {
            if (country <= 0 || country >= LeagueCode.CountryCount || club < 0 || club >= LeagueCode.SimpleTableClubs)
                return false;
            uint? stub = club.HasValue ? this.EnsureInstalled() : this.FindInstalledStub();
            if (!stub.HasValue)
                return !club.HasValue;
            this.memory.Write(stub.Value + (uint)(WinnerOffset + country), new[] { (byte)(club ?? 0xFF) });
            return true;
        }

        /// <summary>Returns the installed stub, installing it (or finishing a partial install) first; null if a call site isn't as expected.</summary>
        internal uint? EnsureInstalled()
        {
            uint[] sites = this.Sites, originals = this.Originals;
            uint? stub = null;
            var redirect = new bool[sites.Length];
            // Every site must go to the original function or to its thunk in one and the same stub of ours.
            for (int i = 0; i < sites.Length; i++)
            {
                uint? target = this.ReadCallTarget(sites[i]);
                if (!target.HasValue)
                    return null;
                redirect[i] = target.Value == originals[i];
                if (redirect[i])
                    continue;
                uint? found = this.StubAt(target.Value - ThunkOffset(i));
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
                if (!redirect[i])
                    continue;
                uint thunk = stub.Value + ThunkOffset(i);
                if (!this.code.WriteCode(sites[i] + 1, BitConverter.GetBytes(unchecked((int)(thunk - (sites[i] + 5))))))
                    return null;
                Logger.Debug($"CupWishes: redirected the call at 0x{sites[i]:X} to 0x{thunk:X}.");
            }
            return stub;
        }

        private uint? FindInstalledStub()
        {
            uint? target = this.ReadCallTarget(this.targets.FinalTablesSite);
            return target.HasValue && target.Value != this.targets.FinalTables ? this.StubAt(target.Value - ThunkOffset(0)) : null;
        }

        private uint? ReadCallTarget(uint callSite)
        {
            byte[] call = this.memory.Read(callSite, 5);
            return call == null || call[0] != 0xE8 ? (uint?)null : unchecked((uint)(callSite + 5 + BitConverter.ToInt32(call, 1)));
        }

        private uint? StubAt(uint stub)
        {
            byte[] signature = this.memory.Read(stub, Signature.Length);
            return signature != null && signature.SequenceEqual(Signature) ? stub : (uint?)null;
        }

        /// <summary>Builds the complete stub (data + code) at <paramref name="stubBase"/> - see the class remarks.</summary>
        internal static byte[] BuildStub(uint stubBase, Targets t)
        {
            var stub = new byte[StubSize];
            Array.Copy(Signature, stub, Signature.Length);
            for (int country = 0; country < LeagueCode.CountryCount; country++)
                stub[WinnerOffset + country] = 0xFF;
            byte[][] thunks = { SeasonEnd(stubBase, t), DomesticFinal(stubBase, t), ChampionsLeagueFinal(stubBase, t), UefaFinal(stubBase, t) };
            for (int i = 0; i < thunks.Length; i++)
            {
                if (thunks[i].Length > ThunkSize)
                    throw new InvalidOperationException("Cup thunk doesn't fit.");
                Array.Copy(thunks[i], 0, stub, (int)ThunkOffset(i), thunks[i].Length);
            }
            return stub;
        }

        // (first season): the game's final tables; at a season end (0) then the wished cup winners, and all wishes cleared.
        private static byte[] SeasonEnd(uint stub, Targets t)
        {
            var c = new X86();
            c.Op(0xFF, 0x74, 0x24, 0x04).Call(t.FinalTables, 1);               // push [esp+4]
            c.Op(0x60);                                                       // pushad
            c.Op(0x83, 0x7C, 0x24, 0x24, 0x00).Jcc(0x85, "end");              // cmp dword [esp+0x24], 0; jne end
            c.Op(0xBB).U32(1);                                                // mov ebx, 1 (country)
            c.Label("country").Op(0x8A, 0x83).U32(stub + WinnerOffset);       // mov al, [ebx+winners]
            c.Op(0x3C, 0xFF).Jcc(0x84, "next");                               // cmp al, 0xFF; je next
            c.Op(0x6B, 0xFB, CupCode.CupWinnerSize);                          // imul edi, ebx, 0xC
            c.Op(0x88, 0x87).U32(t.CupWinners);                               // mov [edi+cup winners], al
            c.Label("next").Op(0x43, 0x83, 0xFB, LeagueCode.CountryCount).Jcc(0x82, "country");
            c.Op(0xFC, 0xBF).U32(stub + ChampionsLeagueOffset);               // cld; mov edi, finals
            c.Op(0xB9).U32((WinnerOffset - ChampionsLeagueOffset) / 4).Op(0x31, 0xC0, 0xF3, 0xAB); // rep stosd zeros
            c.Op(0xBF).U32(stub + WinnerOffset).Op(0xB9).U32(LeagueCode.CountryCount);
            c.Op(0xB0, 0xFF, 0xF3, 0xAA);                                     // mov al, 0xFF; rep stosb
            c.Label("end").Op(0x61, 0xC3);                                    // popad; ret
            return c.Build();
        }

        // (matches, teams, mode): with two teams this is a final; the cup it belongs to is found by the match's address.
        private static byte[] DomesticFinal(uint stub, Targets t)
        {
            var c = new X86();
            c.Op(0x60);                                                       // pushad
            c.Op(0x66, 0x83, 0x7C, 0x24, 0x28, 0x02).Jcc(0x85, "end");        // cmp word [esp+0x28], 2; jne end
            c.Op(0x8B, 0x7C, 0x24, 0x24);                                     // mov edi, [esp+0x24]
            c.Op(0xBB).U32(1);                                                // mov ebx, 1 (country)
            c.Label("country").Op(0x8D, 0x34, 0xDD).U32(stub + DomesticOffset); // lea esi, [ebx*8+finals]
            c.Op(0x80, 0x3E, 0x00).Jcc(0x84, "next");                         // cmp byte [esi], 0; je next
            c.Op(0x0F, 0xB6, 0x83).U32(t.CountryIndex);                       // movzx eax, byte [ebx+index]
            c.Op(0x69, 0xC0).U32(CupCode.CupSize).Op(0x05).U32(t.Cups);       // imul eax, eax, size; add eax, cups
            c.Op(0x39, 0xC7).Jcc(0x82, "next");                               // cmp edi, eax; jb next
            c.Op(0x05).U32(CupCode.CupSize).Op(0x39, 0xC7).Jcc(0x83, "next"); // add eax, size; cmp edi, eax; jae next
            Replace(c, t, CupCode.InCupFlag);
            c.Jmp("end");
            c.Label("next").Op(0x43, 0x83, 0xFB, LeagueCode.CountryCount).Jcc(0x82, "country");
            c.Label("end").Op(0x61).Op(0xB8).U32(t.Draw).Op(0xFF, 0xE0);      // popad; jmp draw
            return c.Build();
        }

        // (semi-final, &second team of the final): the game's copy, then both wished teams.
        private static byte[] ChampionsLeagueFinal(uint stub, Targets t)
        {
            var c = new X86();
            c.Op(0xFF, 0x74, 0x24, 0x08).Op(0xFF, 0x74, 0x24, 0x08).Call(t.Winner, 2); // push [esp+8] twice
            c.Op(0x80, 0x3D).U32(stub + ChampionsLeagueOffset).Op(0x00).Jcc(0x84, "end"); // cmp byte [wish], 0; je end
            c.Op(0x8B, 0x4C, 0x24, 0x08);                                     // mov ecx, [esp+8]
            c.Op(0xA1).U32(stub + ChampionsLeagueOffset).Op(0x89, 0x41, 0xFC); // mov eax, [wish]; mov [ecx-4], eax
            c.Op(0xA1).U32(stub + ChampionsLeagueOffset + 4).Op(0x89, 0x01);  // mov eax, [wish+4]; mov [ecx], eax
            c.Label("end").Op(0xC3);
            return c.Build();
        }

        // (matches, teams, mode): for the final's match the wished teams, prepared like clubs that moved up.
        private static byte[] UefaFinal(uint stub, Targets t)
        {
            var c = new X86();
            c.Op(0x60);                                                       // pushad
            c.Op(0x8B, 0x7C, 0x24, 0x24);                                     // mov edi, [esp+0x24]
            c.Op(0x81, 0xFF).U32(t.UefaFinal).Jcc(0x85, "end");               // cmp edi, final; jne end
            c.Op(0xBE).U32(stub + UefaOffset);                                // mov esi, wish
            c.Op(0x80, 0x3E, 0x00).Jcc(0x84, "end");                          // cmp byte [esi], 0; je end
            Replace(c, t, CupCode.InUefaFlag);
            c.Op(0x57).Call(t.NewRound, 1);                                   // push edi
            c.Op(0x8D, 0x47, 0x04, 0x50).Call(t.NewRound, 1);                 // lea eax, [edi+4]; push eax
            c.Label("end").Op(0x61).Op(0xB8).U32(t.UefaDraw).Op(0xFF, 0xE0);  // popad; jmp draw
            return c.Build();
        }

        // Puts the two teams at esi into the match at edi: the flag goes from the clubs there to the new ones.
        private static void Replace(X86 c, Targets t, int flag)
        {
            Flags(0, flag);
            c.Op(0x8B, 0x06, 0x89, 0x07, 0x8B, 0x46, 0x04, 0x89, 0x47, 0x04); // eax = [esi]; [edi] = eax; the same for +4
            Flags(flag, 0);

            void Flags(int set, int clear)
            {
                foreach (byte team in new byte[] { 0, CupCode.TeamSize })
                {
                    c.Op(0x68).U32((uint)clear).Op(0x68).U32((uint)set);      // push clear; push set
                    c.Op(0x0F, 0xB7, 0x47, (byte)(team + 2), 0x50);           // movzx eax, word [edi+team+2]; push eax
                    c.Op(0x0F, 0xB6, 0x47, team, 0x50);                       // movzx eax, byte [edi+team]; push eax
                    c.Call(t.SetFlags, 4);
                }
            }
        }
    }
}
