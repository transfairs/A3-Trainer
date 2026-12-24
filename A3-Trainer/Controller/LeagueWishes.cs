using AnstossTrainer.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace A3_Trainer.Controller
{
    /// <summary>
    /// Steers two random choices of the next season end: which clubs rise from below into a league, and the final
    /// order of the countries whose leagues the game doesn't play (their champions and European cup places).
    /// </summary>
    /// <remarks>
    /// A stub is placed in the game process. Four calls of the candidates' shuffle (LeagueCode: Germany north and
    /// south, every other country, Spain as a side country) go to thunks that let the game shuffle and then move the
    /// wished clubs to the front of the order, so they rise first; the others keep their random order. Spain as main
    /// country draws its three risers instead (LeagueCode.Pick); its thunk lets the game draw and then puts the wished
    /// clubs into the first of the drawn places. The call of the final tables at the
    /// season end goes to a thunk that first writes points in the wished order (the best club's points plus 7, down
    /// by one per place), then clears all wishes, and jumps on. The redirects live in the running process only.
    ///
    /// Stub layout: +0x00 signature, +0x08 wish byte per club (club array number), +0x208 wished final order per
    /// country (8 club numbers in the country, 0xFF = none), +0x5C0 work fields, +0x600 code. A stub of the earlier
    /// layout (signature A3LIGA01, without the Spanish thunks) is replaced, its wishes taken over.
    /// </remarks>
    internal sealed class LeagueWishes
    {
        /// <summary>Absolute addresses of the call sites and game functions the stub uses.</summary>
        internal sealed class Targets
        {
            /// <summary>The shuffle and its four calls.</summary>
            internal uint Shuffle, GermanyNorthSite, GermanySouthSite, GenericSite, SpainSideSite;
            /// <summary>The draw of Spain as main country and its call.</summary>
            internal uint Pick, SpainMainSite;
            /// <summary>The final tables and their call at the season end.</summary>
            internal uint FinalTables, FinalTablesSite;
            /// <summary>Where the club index table and the simple tables are.</summary>
            internal uint ClubIndexTable, SimpleTables;
        }

        /// <summary>The game's own code.</summary>
        internal static readonly Targets Game = new Targets
        {
            Shuffle = LeagueCode.Shuffle,
            GermanyNorthSite = LeagueCode.GermanyNorthSite,
            GermanySouthSite = LeagueCode.GermanySouthSite,
            GenericSite = LeagueCode.GenericSite,
            SpainSideSite = LeagueCode.SpainSideSite,
            Pick = LeagueCode.Pick,
            SpainMainSite = LeagueCode.SpainMainSite,
            FinalTables = LeagueCode.FinalTables,
            FinalTablesSite = LeagueCode.FinalTablesSite,
            ClubIndexTable = A3Addresses.ClubIndexTable,
            SimpleTables = LeagueCode.SimpleTables,
        };

        /// <summary>Marks the start of an installed stub, so a trainer started later finds it again.</summary>
        internal static readonly byte[] Signature = Encoding.ASCII.GetBytes("A3LIGA02");
        /// <summary>The signature of the earlier layout, whose stub is replaced.</summary>
        internal static readonly byte[] OldSignature = Encoding.ASCII.GetBytes("A3LIGA01");
        private const int OldThunkCount = 4;
        internal const int WishOffset = 0x08;
        internal const int WishSlots = 0x200;
        internal const int OrderOffset = 0x208;
        internal const int WorkOffset = 0x5C0;
        internal const int CodeOffset = 0x600;
        internal const int StubSize = 0x1000;
        // Thunks in the code, in this order: Germany north, Germany south, every other country, final tables, Spain as
        // a side country, Spain as main country.
        private const int ThunkCount = 6;
        private const int FinalTablesThunk = 3;
        internal const int ThunkSize = 0x100;

        private readonly IGameMemory memory;
        private readonly IGameCode code;
        private readonly Targets targets;

        /// <summary>Works on the attached game; <paramref name="targets"/> defaults to the game's code.</summary>
        internal LeagueWishes(IGameMemory memory, IGameCode code, Targets targets = null)
        {
            this.memory = memory;
            this.code = code;
            this.targets = targets ?? Game;
        }

        private uint[] Sites => new[]
        {
            this.targets.GermanyNorthSite, this.targets.GermanySouthSite, this.targets.GenericSite, this.targets.FinalTablesSite,
            this.targets.SpainSideSite, this.targets.SpainMainSite,
        };
        private uint[] Originals => new[]
        {
            this.targets.Shuffle, this.targets.Shuffle, this.targets.Shuffle, this.targets.FinalTables, this.targets.Shuffle, this.targets.Pick,
        };

        private static int ThunkOffset(int thunk) => CodeOffset + thunk * ThunkSize;

        /// <summary>The clubs (club array numbers) wished to rise at the next season end.</summary>
        internal HashSet<int> PromotionWishes()
        {
            uint? stub = this.FindInstalledStub();
            byte[] wishes = stub.HasValue ? this.memory.Read(stub.Value + WishOffset, WishSlots) : null;
            return new HashSet<int>(Enumerable.Range(0, wishes?.Length ?? 0).Where(i => wishes[i] != 0));
        }

        /// <summary>Sets whether <paramref name="club"/> (club array number) is wished to rise; false if the stub can't be placed.</summary>
        internal bool SetPromotionWish(int club, bool wished)
        {
            if (club < 0 || club >= WishSlots)
                return false;
            uint? stub = wished ? this.EnsureInstalled() : this.FindInstalledStub();
            if (!stub.HasValue)
                return !wished;
            this.memory.Write(stub.Value + WishOffset + (uint)club, new[] { wished ? (byte)1 : (byte)0 });
            return true;
        }

        /// <summary>The wished final order of <paramref name="country"/> (club numbers in the country, best first), or null.</summary>
        internal int[] FinalOrder(int country)
        {
            uint? stub = this.FindInstalledStub();
            byte[] order = stub.HasValue && country >= 0 && country < LeagueCode.CountryCount
                ? this.memory.Read(stub.Value + OrderOffset + (uint)(country * LeagueCode.SimpleTableClubs), LeagueCode.SimpleTableClubs) : null;
            return order == null || order[0] == 0xFF ? null : order.Select(b => (int)b).ToArray();
        }

        /// <summary>Sets the final order of <paramref name="country"/> (8 club numbers, best first), or none; false if the stub can't be placed.</summary>
        internal bool SetFinalOrder(int country, int[] order)
        {
            if (country < 0 || country >= LeagueCode.CountryCount)
                return false;
            if (order != null && (order.Length != LeagueCode.SimpleTableClubs || order.Distinct().Count() != order.Length || order.Any(c => c < 0 || c >= LeagueCode.SimpleTableClubs)))
                return false;
            uint? stub = order != null ? this.EnsureInstalled() : this.FindInstalledStub();
            if (!stub.HasValue)
                return order == null;
            byte[] bytes = order?.Select(c => (byte)c).ToArray() ?? Enumerable.Repeat((byte)0xFF, LeagueCode.SimpleTableClubs).ToArray();
            this.memory.Write(stub.Value + OrderOffset + (uint)(country * LeagueCode.SimpleTableClubs), bytes);
            return true;
        }

        /// <summary>Returns the installed stub, installing it (or finishing a partial install) first; null if a call site isn't as expected.</summary>
        internal uint? EnsureInstalled()
        {
            uint[] sites = this.Sites, originals = this.Originals;
            uint?[] callTargets = sites.Select(this.ReadCallTarget).ToArray();
            if (callTargets.Any(t => !t.HasValue))
                return null;

            // Every site must go to the original function or to its thunk in one and the same stub of ours; the first
            // sites may still go to a stub of the earlier layout.
            uint? stub = null, old = null;
            bool[] redirect = new bool[sites.Length];
            for (int i = 0; i < sites.Length; i++)
            {
                if (callTargets[i].Value == originals[i])
                {
                    redirect[i] = true;
                    continue;
                }
                uint thunkStart = callTargets[i].Value - (uint)ThunkOffset(i);
                uint? found = this.StubAt(thunkStart, Signature);
                uint? earlier = i < OldThunkCount ? this.StubAt(thunkStart, OldSignature) : null;
                if (earlier.HasValue && (!old.HasValue || old == earlier))
                {
                    old = earlier;
                    redirect[i] = true;
                    continue;
                }
                if (!found.HasValue || (stub.HasValue && stub != found))
                    return null;
                stub = found;
            }

            if (!stub.HasValue)
            {
                stub = this.code.AllocateExecutable(StubSize);
                if (!stub.HasValue)
                    return null;
                byte[] built = BuildStub(stub.Value, this.targets);
                byte[] wishes = old.HasValue ? this.memory.Read(old.Value + WishOffset, OrderOffset + LeagueCode.CountryCount * LeagueCode.SimpleTableClubs - WishOffset) : null;
                if (wishes != null)
                    Array.Copy(wishes, 0, built, WishOffset, wishes.Length);
                this.memory.Write(stub.Value, built);
            }

            for (int i = 0; i < sites.Length; i++)
            {
                if (redirect[i] && !this.Redirect(sites[i], stub.Value + (uint)ThunkOffset(i)))
                    return null;
            }
            return stub;
        }

        private bool Redirect(uint callSite, uint target)
        {
            int rel = unchecked((int)(target - (callSite + 5)));
            bool written = this.code.WriteCode(callSite + 1, BitConverter.GetBytes(rel));
            if (written)
                Logger.Debug($"LeagueWishes: redirected the call at 0x{callSite:X} to 0x{target:X}.");
            return written;
        }

        private uint? FindInstalledStub()
        {
            uint? target = this.ReadCallTarget(this.targets.FinalTablesSite);
            return target.HasValue && target.Value != this.targets.FinalTables ? this.StubAt(target.Value - (uint)ThunkOffset(FinalTablesThunk), Signature) : null;
        }

        private uint? ReadCallTarget(uint callSite)
        {
            byte[] call = this.memory.Read(callSite, 5);
            if (call == null || call[0] != 0xE8)
                return null;
            return unchecked((uint)(callSite + 5 + BitConverter.ToInt32(call, 1)));
        }

        private uint? StubAt(uint stub, byte[] expected)
        {
            byte[] signature = this.memory.Read(stub, expected.Length);
            return signature != null && signature.SequenceEqual(expected) ? stub : (uint?)null;
        }

        /// <summary>Builds the complete stub (data + code) at <paramref name="stubBase"/> - see the class remarks.</summary>
        internal static byte[] BuildStub(uint stubBase, Targets t)
        {
            byte[] stub = new byte[StubSize];
            Array.Copy(Signature, stub, Signature.Length);
            for (int i = OrderOffset; i < OrderOffset + LeagueCode.CountryCount * LeagueCode.SimpleTableClubs; i++)
                stub[i] = 0xFF;

            uint wish = stubBase + WishOffset, orders = stubBase + OrderOffset;
            uint vList = stubBase + WorkOffset, vElem = vList + 4, vN = vList + 8, vPerm = vList + 12, vBase = vList + 16, vTotal = vList + 20;

            // The thunks, each at its fixed offset; then the shared routine behind them.
            byte[][] thunks =
            {
                PromotionThunk(t, LeagueCode.GermanyNorthList, 1, LeagueCode.Germany),
                PromotionThunk(t, LeagueCode.GermanySouthList, 1, LeagueCode.Germany),
                PromotionThunk(t, LeagueCode.GenericList, 2, null),
                FinalTables(t, wish, orders),
                PromotionThunk(t, LeagueCode.SpainSideList, 2, LeagueCode.Spain),
                PickThunk(t, LeagueCode.SpainMainList, LeagueCode.Spain),
            };
            for (int i = 0; i < thunks.Length; i++)
                Copy(thunks[i], i);

            byte[] common = WishesFirst(wish, vList, vElem, vN, vPerm, vBase, vTotal);
            int commonOffset = ThunkOffset(ThunkCount);
            if (commonOffset + common.Length > StubSize)
                throw new InvalidOperationException("League stub doesn't fit.");
            Array.Copy(common, 0, stub, commonOffset, common.Length);
            // The promotion thunks call the shared routine through a fixed address.
            for (int i = 0; i < thunks.Length; i++)
            {
                if (i != FinalTablesThunk)
                    Patch(stub, ThunkOffset(i), stubBase + (uint)commonOffset);
            }
            return stub;

            void Copy(byte[] thunk, int index)
            {
                if (thunk.Length > ThunkSize)
                    throw new InvalidOperationException("League thunk doesn't fit.");
                Array.Copy(thunk, 0, stub, ThunkOffset(index), thunk.Length);
            }

            // A promotion thunk: the game's shuffle, then the work fields and the call of the shared routine.
            byte[] PromotionThunk(Targets targets, int list, int element, int? country)
            {
                X86 c = new X86();
                c.Op(0xFF, 0x74, 0x24, 0x08).Op(0xFF, 0x74, 0x24, 0x08);      // push [esp+8] twice: count, &permutation
                c.Call(targets.Shuffle, 2);
                c.Op(0x60);                                                   // pushad
                c.Op(0x8D, 0x85).U32(unchecked((uint)list)).Op(0xA3).U32(vList); // lea eax, [ebp+list]; mov [vList], eax
                c.Op(0xC7, 0x05).U32(vElem).U32((uint)element);
                c.Op(0x0F, 0xBF, 0x44, 0x24, 0x24).Op(0xA3).U32(vN);          // movsx eax, word [esp+0x24]; count
                c.Op(0xA3).U32(vTotal);
                c.Op(0x8B, 0x44, 0x24, 0x28).Op(0xA3).U32(vPerm);             // mov eax, [esp+0x28]; permutation
                return Finish(c, targets, country);
            }

            // The draw's thunk: the game draws, then the work fields (places = what it drew, at most the candidates).
            byte[] PickThunk(Targets targets, int list, int country)
            {
                X86 c = new X86();
                c.Op(0xFF, 0x74, 0x24, 0x0C).Op(0xFF, 0x74, 0x24, 0x0C).Op(0xFF, 0x74, 0x24, 0x0C); // push the three arguments
                c.Call(targets.Pick, 3);
                c.Op(0x60);                                                   // pushad
                c.Op(0x8D, 0x85).U32(unchecked((uint)list)).Op(0xA3).U32(vList); // lea eax, [ebp+list]; mov [vList], eax
                c.Op(0xC7, 0x05).U32(vElem).U32(2);
                c.Op(0x0F, 0xBF, 0x44, 0x24, 0x24);                           // movsx eax, word [esp+0x24]: to pick
                c.Op(0x0F, 0xBF, 0x4C, 0x24, 0x28);                           // movsx ecx, word [esp+0x28]: candidates
                c.Op(0x39, 0xC8).Op(0x7E, 0x02).Op(0x89, 0xC8);               // cmp eax, ecx; jle +2; mov eax, ecx
                c.Op(0xA3).U32(vN).Op(0x89, 0x0D).U32(vTotal);
                c.Op(0x8B, 0x44, 0x24, 0x2C).Op(0xA3).U32(vPerm);             // mov eax, [esp+0x2C]; picks
                return Finish(c, targets, country);
            }

            byte[] Finish(X86 c, Targets targets, int? country)
            {
                if (country.HasValue)
                    c.Op(0xB8).U32((uint)country.Value);                      // mov eax, country
                else
                    c.Op(0x0F, 0xBF, 0x45, 0x08);                             // movsx eax, word [ebp+8]
                c.Op(0x0F, 0xB7, 0x04, 0x45).U32(targets.ClubIndexTable);     // movzx eax, word [table+eax*2]
                c.Op(0xA3).U32(vBase);
                c.Op(0xB8).U32(0xCAFEF00D).Op(0xFF, 0xD0);                    // mov eax, routine (patched); call eax
                c.Op(0x61, 0xC3);                                             // popad; ret
                return c.Build();
            }
        }

        // Replaces the placeholder routine address in a thunk.
        private static void Patch(byte[] stub, int offset, uint routine)
        {
            for (int i = offset; i < offset + ThunkSize - 4; i++)
            {
                if (BitConverter.ToUInt32(stub, i) == 0xCAFEF00D)
                {
                    Array.Copy(BitConverter.GetBytes(routine), 0, stub, i, 4);
                    return;
                }
            }
            throw new InvalidOperationException("League thunk without routine call.");
        }

        // Moves the wished candidates to the front of the order (vN places of vTotal candidates): for each candidate i
        // that is wished, the place holding i is swapped with the next front place; without one (a draw of fewer
        // places) i goes into the front place. Stops when the front places are used up.
        private static byte[] WishesFirst(uint wish, uint vList, uint vElem, uint vN, uint vPerm, uint vBase, uint vTotal)
        {
            X86 c = new X86();
            c.Op(0x31, 0xDB, 0x31, 0xF6);                                     // xor ebx, ebx (i); xor esi, esi (front)
            c.Label("next").Op(0x3B, 0x1D).U32(vTotal).Jcc(0x8D, "end");      // cmp ebx, [vTotal]; jge end
            c.Op(0x3B, 0x35).U32(vN).Jcc(0x8D, "end");                        // cmp esi, [vN]; jge end
            c.Op(0x8B, 0x15).U32(vList);                                      // mov edx, [vList]
            c.Op(0x83, 0x3D).U32(vElem).Op(0x01).Jcc(0x85, "word");           // cmp dword [vElem], 1; jne word
            c.Op(0x0F, 0xB6, 0x04, 0x1A).Jmp("club");                         // movzx eax, byte [edx+ebx]
            c.Label("word").Op(0x0F, 0xB7, 0x04, 0x5A);                       // movzx eax, word [edx+ebx*2]
            c.Label("club").Op(0x03, 0x05).U32(vBase);                        // add eax, [vBase]
            c.Op(0x3D).U32(WishSlots).Jcc(0x83, "skip");                      // cmp eax, slots; jae skip
            c.Op(0x80, 0xB8).U32(wish).Op(0x00).Jcc(0x84, "skip");            // cmp byte [eax+wish], 0; je skip
            c.Op(0x8B, 0x3D).U32(vPerm).Op(0x89, 0xF1);                       // mov edi, [vPerm]; mov ecx, esi
            c.Label("find").Op(0x3B, 0x0D).U32(vN).Jcc(0x8D, "put");          // cmp ecx, [vN]; jge put
            c.Op(0x66, 0x39, 0x1C, 0x4F).Jcc(0x84, "swap");                   // cmp [edi+ecx*2], bx; je swap
            c.Op(0x41).Jmp("find");                                           // inc ecx
            c.Label("put").Op(0x66, 0x89, 0x1C, 0x77).Op(0x46).Jmp("skip");   // mov [edi+esi*2], bx; inc esi
            c.Label("swap").Op(0x66, 0x8B, 0x04, 0x77);                       // mov ax, [edi+esi*2]
            c.Op(0x66, 0x8B, 0x14, 0x4F);                                     // mov dx, [edi+ecx*2]
            c.Op(0x66, 0x89, 0x14, 0x77).Op(0x66, 0x89, 0x04, 0x4F);          // swap
            c.Op(0x46);                                                       // inc esi
            c.Label("skip").Op(0x43).Jmp("next");                             // inc ebx
            c.Label("end").Op(0xC3);
            return c.Build();
        }

        // The season end's final tables: points in the wished order, wishes cleared, then the game's function.
        private static byte[] FinalTables(Targets t, uint wish, uint orders)
        {
            X86 c = new X86();
            c.Op(0x60);                                                       // pushad
            c.Op(0xBB).U32(1);                                                // mov ebx, 1 (country)
            c.Label("country").Op(0x89, 0xDE, 0xC1, 0xE6, 0x03);              // mov esi, ebx; shl esi, 3
            c.Op(0x81, 0xC6).U32(orders);                                     // add esi, orders
            c.Op(0x80, 0x3E, 0xFF).Jcc(0x84, "nextCountry");                  // cmp byte [esi], 0xFF; je nextCountry
            c.Op(0x6B, 0xFB, LeagueCode.SimpleTableSize).Op(0x81, 0xC7).U32(t.SimpleTables); // edi = table of the country
            c.Op(0x66, 0x83, 0x7F, LeagueCode.SimpleTableRounds, 0x00).Jcc(0x85, "played");
            c.Op(0x66, 0xC7, 0x47, LeagueCode.SimpleTableRounds, 0x01, 0x00); // without a round played the game wouldn't sort
            c.Label("played").Op(0x31, 0xC0, 0x31, 0xC9);                     // xor eax, eax (best); xor ecx, ecx
            c.Label("best").Op(0x0F, 0xB6, 0x54, 0x0F, LeagueCode.SimpleTablePoints); // movzx edx, byte [edi+ecx+points]
            c.Op(0x39, 0xC2).Jcc(0x86, "lower").Op(0x89, 0xD0);               // cmp edx, eax; jbe lower; mov eax, edx
            c.Label("lower").Op(0x41, 0x83, 0xF9, LeagueCode.SimpleTableClubs).Jcc(0x82, "best");
            c.Op(0x83, 0xC0, LeagueCode.SimpleTableClubs - 1, 0x31, 0xC9);    // add eax, 7; xor ecx, ecx
            c.Label("place").Op(0x0F, 0xB6, 0x14, 0x0E);                      // movzx edx, byte [esi+ecx]
            c.Op(0x83, 0xFA, LeagueCode.SimpleTableClubs).Jcc(0x83, "nextPlace");
            c.Op(0x88, 0x44, 0x17, LeagueCode.SimpleTablePoints);             // mov [edi+edx+points], al
            c.Label("nextPlace").Op(0x48, 0x41, 0x83, 0xF9, LeagueCode.SimpleTableClubs).Jcc(0x82, "place");
            c.Label("nextCountry").Op(0x43, 0x83, 0xFB, LeagueCode.CountryCount).Jcc(0x82, "country");
            // One season end only: all wishes cleared.
            c.Op(0xBF).U32(wish).Op(0xB9).U32(WishSlots / 4).Op(0x31, 0xC0, 0xF3, 0xAB);
            c.Op(0xBF).U32(orders).Op(0xB9).U32((uint)(LeagueCode.CountryCount * LeagueCode.SimpleTableClubs / 4));
            c.Op(0x83, 0xC8, 0xFF, 0xF3, 0xAB);                               // or eax, -1; rep stosd
            c.Op(0x61);                                                       // popad
            c.Op(0xB8).U32(t.FinalTables).Op(0xFF, 0xE0);                     // mov eax, final tables; jmp eax
            return c.Build();
        }
    }
}
