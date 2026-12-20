using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Linq;
using System.Text;

namespace A3_Trainer.Controller
{
    /// <summary>
    /// Moves a human manager to another club at the next daily processing, the way the game does it when he accepts
    /// an offer to start right away (FUN_006695C8): he leaves his club (news, career, the club gets a computer
    /// coach), the new club's computer coaches go, he takes over (squad, fixtures, board, news) and gets the
    /// contract and season goal the new club offers. The contract runs for at least <see cref="MinimumYears"/>
    /// seasons: the game offers as few as one, which during the season ends at the coming season change, and there is
    /// no negotiation in between.
    /// </summary>
    /// <remarks>
    /// A stub is placed in the game process and both calls of the day's job offers (ManagerMoveCode.OfferCallSites)
    /// are redirected to it. With a request pending, it checks that no other human runs the club and that the
    /// manager has no move booked for the season start, makes the move with the game's functions in the game's
    /// order, leaves the outcome and jumps on to the original function. The redirects live in the running process only.
    ///
    /// Stub layout: +0x00 signature, +0x08 request flag, +0x0C outcome, +0x10 manager number, +0x14 country,
    /// +0x18 number in the country (dwords), +0x20 the offer (ManagerMoveCode.OfferSize bytes), then the code.
    /// </remarks>
    internal sealed class ManagerMove
    {
        /// <summary>Outcome of <see cref="Request"/>.</summary>
        internal enum RequestResult
        {
            /// <summary>The move will be made at the next daily processing.</summary>
            Requested,
            /// <summary>The manager already works for that club.</summary>
            SameClub,
            /// <summary>The redirects couldn't be set up (unexpected code at a call site, or no memory).</summary>
            HookFailed
        }

        /// <summary>What the stub did with the request, as left in the game process.</summary>
        internal enum Outcome
        {
            /// <summary>Nothing to report.</summary>
            None = 0,
            /// <summary>The manager moved.</summary>
            Done = 1,
            /// <summary>Another human manager runs the club.</summary>
            Taken = 2,
            /// <summary>The manager has a move booked for the season start.</summary>
            Booked = 3,
            /// <summary>He already works for the club.</summary>
            SameClub = 4,
            /// <summary>The game doesn't know the club.</summary>
            NoClub = 5
        }

        /// <summary>Absolute addresses of the call sites and game functions the stub uses.</summary>
        internal sealed class Targets
        {
            /// <summary>The CALL rel32 of the day's job offers that are redirected.</summary>
            internal uint[] OfferCallSites;
            /// <summary>The game functions the stub calls.</summary>
            internal uint Offers, FetchManager, StoreManager, ReleaseManager, BuildOffer, Resign, FetchClub, ReleaseClub,
                ClearCoaches, TakeOver, CopyContract, ClearRequest;
        }

        /// <summary>The game's own code (ManagerMoveCode, TransferCode).</summary>
        internal static readonly Targets Game = new Targets
        {
            OfferCallSites = ManagerMoveCode.OfferCallSites,
            Offers = ManagerMoveCode.Offers,
            FetchManager = ManagerMoveCode.FetchManager,
            StoreManager = ManagerMoveCode.StoreManager,
            ReleaseManager = ManagerMoveCode.ReleaseManager,
            BuildOffer = ManagerMoveCode.BuildOffer,
            Resign = ManagerMoveCode.Resign,
            FetchClub = TransferCode.FetchClub,
            ReleaseClub = TransferCode.ReleaseClub,
            ClearCoaches = ManagerMoveCode.ClearCoaches,
            TakeOver = ManagerMoveCode.TakeOver,
            CopyContract = ManagerMoveCode.CopyContract,
            ClearRequest = ManagerMoveCode.ClearRequest,
        };

        /// <summary>Marks the start of an installed stub, so a trainer started later finds it again.</summary>
        internal static readonly byte[] Signature = Encoding.ASCII.GetBytes("A3MGR001");
        internal const int FlagOffset = 0x08;
        internal const int OutcomeOffset = 0x0C;
        internal const int ManagerOffset = 0x10;
        internal const int CountryOffset = 0x14;
        internal const int NumberOffset = 0x18;
        internal const int OfferOffset = 0x20;
        internal const int CodeOffset = 0x110;
        internal const int StubSize = 0x400;

        /// <summary>Seasons left on the new contract at least; the season change counts them down, so it runs through the next season.</summary>
        internal const int MinimumYears = 2;

        private readonly IGameMemory memory;
        private readonly IGameCode code;
        private readonly Targets targets;

        /// <summary>Works on the attached game; <paramref name="targets"/> defaults to the game's code.</summary>
        internal ManagerMove(IGameMemory memory, IGameCode code, Targets targets = null)
        {
            this.memory = memory;
            this.code = code;
            this.targets = targets ?? Game;
        }

        /// <summary>
        /// Requests moving manager <paramref name="manager"/> (1-4), who works for <paramref name="from"/>, to
        /// <paramref name="to"/>. A new request replaces one that hasn't run yet.
        /// </summary>
        internal RequestResult Request(int manager, ClubKey from, ClubKey to)
        {
            if (from.Equals(to))
                return RequestResult.SameClub;
            uint? stub = this.EnsureInstalled();
            if (!stub.HasValue)
                return RequestResult.HookFailed;
            // Flag cleared first so the stub can't pick up a half-written request.
            this.memory.Write(stub.Value + FlagOffset, BitConverter.GetBytes(0u));
            this.memory.Write(stub.Value + OutcomeOffset, BitConverter.GetBytes(0u));
            uint[] fields = { (uint)manager, (uint)to.Country, (uint)to.Number };
            this.memory.Write(stub.Value + ManagerOffset, fields.SelectMany(BitConverter.GetBytes).ToArray());
            this.memory.Write(stub.Value + FlagOffset, BitConverter.GetBytes(1u));
            Logger.Debug($"ManagerMove: manager {manager} to {to.Country}/{to.Number} requested (stub 0x{stub.Value:X}).");
            return RequestResult.Requested;
        }

        /// <summary>The club the manager is to move to at the next daily processing, or null if no move waits.</summary>
        internal ClubKey? Pending(int manager)
        {
            uint? stub = this.FindInstalledStub();
            byte[] data = stub.HasValue ? this.memory.Read(stub.Value + FlagOffset, NumberOffset + 4 - FlagOffset) : null;
            if (data == null || data[0] == 0 || BitConverter.ToInt32(data, ManagerOffset - FlagOffset) != manager)
                return null;
            return new ClubKey(BitConverter.ToInt32(data, CountryOffset - FlagOffset), BitConverter.ToInt32(data, NumberOffset - FlagOffset));
        }

        /// <summary>Returns what the last request came to and clears it, so it is reported once.</summary>
        internal Outcome TakeOutcome()
        {
            uint? stub = this.FindInstalledStub();
            byte[] data = stub.HasValue ? this.memory.Read(stub.Value + FlagOffset, 8) : null;
            if (data == null || data[0] != 0)
                return Outcome.None;
            var outcome = (Outcome)BitConverter.ToUInt32(data, OutcomeOffset - FlagOffset);
            if (outcome != Outcome.None)
                this.memory.Write(stub.Value + OutcomeOffset, BitConverter.GetBytes(0u));
            return outcome;
        }

        /// <summary>Returns the installed stub, installing it (or finishing a partial install) first; null if a call site isn't as expected.</summary>
        internal uint? EnsureInstalled()
        {
            uint?[] callTargets = this.targets.OfferCallSites.Select(this.ReadCallTarget).ToArray();
            if (callTargets.Any(t => !t.HasValue))
                return null;

            // Every site must go to the original function or into one and the same stub of ours.
            uint? stub = null;
            foreach (uint target in callTargets.Select(t => t.Value).Where(t => t != this.targets.Offers))
            {
                uint? found = this.StubAt(target - CodeOffset);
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

            for (int i = 0; i < callTargets.Length; i++)
            {
                if (callTargets[i].Value == this.targets.Offers && !this.Redirect(this.targets.OfferCallSites[i], stub.Value + CodeOffset))
                    return null;
            }
            return stub;
        }

        private bool Redirect(uint callSite, uint target)
        {
            int rel = unchecked((int)(target - (callSite + 5)));
            bool written = this.code.WriteCode(callSite + 1, BitConverter.GetBytes(rel));
            if (written)
                Logger.Debug($"ManagerMove: redirected the call at 0x{callSite:X} to 0x{target:X}.");
            return written;
        }

        private uint? FindInstalledStub()
        {
            uint? target = this.ReadCallTarget(this.targets.OfferCallSites[0]);
            return target.HasValue && target.Value != this.targets.Offers ? this.StubAt(target.Value - CodeOffset) : null;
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

        /// <summary>Builds the complete stub (data + code) at <paramref name="stubBase"/> - see the class remarks.</summary>
        internal static byte[] BuildStub(uint stubBase, Targets t)
        {
            byte[] stub = new byte[StubSize];
            Array.Copy(Signature, stub, Signature.Length);
            uint flag = stubBase + FlagOffset, outcome = stubBase + OutcomeOffset, manager = stubBase + ManagerOffset;
            uint country = stubBase + CountryOffset, number = stubBase + NumberOffset, offer = stubBase + OfferOffset;
            X86 c = new X86();
            X86 SetOutcome(Outcome o) => c.Op(0xC7, 0x05).U32(outcome).U32((uint)o);
            // FUN_0063DD1C(country, number, 0xFFFF) -> esi
            void FetchClub() => c.Op(0x68).U32(0xFFFF).Op(0xFF, 0x35).U32(number).Op(0xFF, 0x35).U32(country).Call(t.FetchClub, 3).Op(0x89, 0xC6);

            c.Op(0x80, 0x3D).U32(flag).Op(0x00);                              // cmp byte [flag], 0
            c.Jcc(0x84, "done");                                              // je done
            c.Op(0x60);                                                       // pushad
            c.Op(0xC6, 0x05).U32(flag).Op(0x00);                              // mov byte [flag], 0

            // The club must exist and have no human manager.
            SetOutcome(Outcome.NoClub);
            FetchClub();
            c.Op(0x85, 0xF6).Jcc(0x84, "restore");                            // test esi, esi; je restore
            c.Op(0x0F, 0xB6, 0x9E).U32(ManagerMoveCode.ClubHuman);            // movzx ebx, byte [esi+human]
            c.Op(0x56).Call(t.ReleaseClub, 1);
            SetOutcome(Outcome.Taken);
            c.Op(0x85, 0xDB).Jcc(0x85, "restore");                            // test ebx, ebx; jne restore

            // edi = manager; no move booked for the season start, not his club already.
            c.Op(0xFF, 0x35).U32(manager).Call(t.FetchManager, 1).Op(0x89, 0xC7);
            c.Op(0x85, 0xFF).Jcc(0x84, "restore");                            // test edi, edi; je restore
            SetOutcome(Outcome.Booked);
            c.Op(0x80, 0xBF).U32(ManagerMoveCode.ManagerMovePending).Op(0x00); // cmp byte [edi+pending], 0
            c.Jcc(0x85, "releaseManager");
            SetOutcome(Outcome.SameClub);
            c.Op(0x66, 0x8B, 0x87).U32(ManagerMoveCode.ManagerCountry);       // mov ax, [edi+country]
            c.Op(0x66, 0x3B, 0x05).U32(country).Jcc(0x85, "move");            // cmp ax, [country]; jne move
            c.Op(0x66, 0x8B, 0x87).U32(ManagerMoveCode.ManagerClub);          // mov ax, [edi+club]
            c.Op(0x66, 0x3B, 0x05).U32(number).Jcc(0x84, "releaseManager");   // cmp ax, [number]; je releaseManager

            // The offer the club makes (FUN_007565F9 reads country, club and "right away" from it).
            c.Label("move");
            c.Op(0x89, 0xFB);                                                 // mov ebx, edi
            c.Op(0xBF).U32(offer).Op(0xB9).U32(ManagerMoveCode.OfferSize / 4); // mov edi, offer; mov ecx, dwords
            c.Op(0x31, 0xC0, 0xF3, 0xAB);                                     // xor eax, eax; rep stosd
            c.Op(0x89, 0xDF);                                                 // mov edi, ebx
            c.Op(0xA0).U32(country).Op(0xA2).U32(offer);                      // offer+0 = country (byte)
            c.Op(0x66, 0xA1).U32(number).Op(0x66, 0xA3).U32(offer + 2);       // offer+2 = number (word)
            c.Op(0x66, 0xC7, 0x05).U32(offer + ManagerMoveCode.OfferKind).U16(3);
            c.Op(0x68).U32(offer).Op(0x57).Call(t.BuildOffer, 2);             // FUN_007565F9(manager, &offer)

            // As FUN_006695C8: leave the old club, store the manager, clear the new club's coaches, take over.
            c.Op(0x57).Call(t.Resign, 1);
            c.Op(0x57).Call(t.StoreManager, 1);
            FetchClub();
            c.Op(0x6A, 0x01, 0x56).Call(t.ClearCoaches, 2);
            c.Op(0x56).Call(t.ReleaseClub, 1);
            c.Op(0xFF, 0x35).U32(number).Op(0xFF, 0x35).U32(country).Op(0x6A, 0x03).Op(0xFF, 0x35).U32(manager);
            c.Call(t.TakeOver, 4);

            // The offered contract, and the request flag cleared.
            c.Op(0xFF, 0x35).U32(manager).Call(t.FetchManager, 1).Op(0x89, 0xC7);
            c.Op(0x6A, 0x00).Op(0x68).U32(offer + ManagerMoveCode.OfferContract);
            c.Op(0x8D, 0x87).U32(ManagerMoveCode.ManagerContract).Op(0x50);  // lea eax, [edi+contract]; push eax
            c.Call(t.CopyContract, 3);
            uint years = ManagerMoveCode.ManagerContract + ContractOffset.Years;
            c.Op(0x66, 0x83, 0xBF).U32(years).Op(MinimumYears);               // cmp word [edi+years], MinimumYears
            c.Jcc(0x8D, "longEnough");                                        // jge longEnough
            c.Op(0x66, 0xC7, 0x87).U32(years).U16(MinimumYears);              // mov word [edi+years], MinimumYears
            c.Label("longEnough");
            c.Op(0x6A, 0x00, 0x89, 0xF9).CallCalleeCleans(t.ClearRequest);    // push 0; mov ecx, edi; call
            c.Op(0x57).Call(t.StoreManager, 1);

            // The season goal of the offer.
            FetchClub();
            c.Op(0x85, 0xF6).Jcc(0x84, "moved");
            c.Op(0xA0).U32(offer + ManagerMoveCode.OfferSeasonGoal);          // mov al, [offer+goal]
            c.Op(0x88, 0x86).U32(ManagerMoveCode.ClubSeasonGoal);             // mov [esi+goal], al
            c.Op(0x56).Call(t.ReleaseClub, 1);
            c.Label("moved");
            SetOutcome(Outcome.Done);
            c.Jmp("restore");

            c.Label("releaseManager").Op(0x57).Call(t.ReleaseManager, 1);
            c.Label("restore").Op(0x61);                                      // popad
            c.Label("done");
            c.Op(0xB8).U32(t.Offers).Op(0xFF, 0xE0);                          // mov eax, offers; jmp eax
            byte[] code = c.Build();

            if (CodeOffset + code.Length > StubSize)
                throw new InvalidOperationException("Manager stub doesn't fit.");
            Array.Copy(code, 0, stub, CodeOffset, code.Length);
            return stub;
        }
    }
}
