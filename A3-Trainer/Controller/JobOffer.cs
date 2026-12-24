using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Linq;
using System.Text;

namespace A3_Trainer.Controller
{
    /// <summary>
    /// Makes a chosen club offer a human manager a job at the next change of week, as one of the game's own weekly
    /// offers (FUN_007553A0): the manager sees it in the game's offer dialog with the contract the club offers and
    /// accepts or declines it there; the game makes the move, right away or with the new season.
    /// </summary>
    /// <remarks>
    /// The game rebuilds the lists of interested clubs (JobOfferCode.NowList/SeasonList) right before the offers, so a
    /// club written into them from outside wouldn't last. A stub is placed in the game process and the call of the
    /// offers (JobOfferCode.OfferCallSite) is redirected to it: with a request pending, it checks the club and the
    /// manager as the game would, puts the club first in his list (moving the others down, the third one out) and
    /// jumps on to the offers. For an offer starting with the new season his list for right away is emptied, as the
    /// game takes that one first. The redirect lives in the running process only.
    ///
    /// Stub layout: +0x00 signature, +0x08 request flag, +0x0C outcome, +0x10 manager number, +0x14 country,
    /// +0x18 number in the country, +0x1C start (0 = right away, 1 = new season) (dwords), then the code.
    /// </remarks>
    internal sealed class JobOffer
    {
        /// <summary>Outcome of <see cref="Request"/>.</summary>
        internal enum RequestResult
        {
            /// <summary>The offer will be made at the next change of week.</summary>
            Requested,
            /// <summary>The manager already works for that club.</summary>
            SameClub,
            /// <summary>The redirect couldn't be set up (unexpected code at the call site, or no memory).</summary>
            HookFailed
        }

        /// <summary>What the stub did with the request, as left in the game process.</summary>
        internal enum Outcome
        {
            /// <summary>Nothing to report.</summary>
            None = 0,
            /// <summary>The club was added; the game makes the offer.</summary>
            Offered = 1,
            /// <summary>Another human manager runs the club.</summary>
            Taken = 2,
            /// <summary>The manager has a move booked for the season start.</summary>
            Booked = 3,
            /// <summary>He already works for the club.</summary>
            SameClub = 4,
            /// <summary>The game doesn't know the club.</summary>
            NoClub = 5,
            /// <summary>The manager has no club; the game's weekly offers are for employed managers.</summary>
            NoJob = 6,
            /// <summary>The game has fixed another offer for him within the week.</summary>
            Appointment = 7
        }

        /// <summary>Absolute addresses of the call site, game functions and data the stub uses.</summary>
        internal sealed class Targets
        {
            /// <summary>The CALL rel32 of the week's offers that is redirected.</summary>
            internal uint OfferCallSite;
            /// <summary>The game functions the stub calls.</summary>
            internal uint Offers, FetchClub, ReleaseClub, FetchManager, ReleaseManager, HasAppointment;
            /// <summary>The game data the stub reads and writes.</summary>
            internal uint NowList, SeasonList, Appointments;
        }

        /// <summary>The game's own code (JobOfferCode, ManagerMoveCode, TransferCode).</summary>
        internal static readonly Targets Game = new Targets
        {
            OfferCallSite = JobOfferCode.OfferCallSite,
            Offers = JobOfferCode.Offers,
            FetchClub = TransferCode.FetchClub,
            ReleaseClub = TransferCode.ReleaseClub,
            FetchManager = ManagerMoveCode.FetchManager,
            ReleaseManager = ManagerMoveCode.ReleaseManager,
            HasAppointment = JobOfferCode.HasAppointment,
            NowList = JobOfferCode.NowList,
            SeasonList = JobOfferCode.SeasonList,
            Appointments = JobOfferCode.Appointments,
        };

        /// <summary>Marks the start of an installed stub, so a trainer started later finds it again.</summary>
        internal static readonly byte[] Signature = Encoding.ASCII.GetBytes("A3JOB001");
        internal const int FlagOffset = 0x08;
        internal const int OutcomeOffset = 0x0C;
        internal const int ManagerOffset = 0x10;
        internal const int CountryOffset = 0x14;
        internal const int NumberOffset = 0x18;
        internal const int StartOffset = 0x1C;
        internal const int CodeOffset = 0x40;
        internal const int StubSize = 0x300;

        private readonly IGameMemory memory;
        private readonly IGameCode code;
        private readonly Targets targets;

        /// <summary>Works on the attached game; <paramref name="targets"/> defaults to the game's code.</summary>
        internal JobOffer(IGameMemory memory, IGameCode code, Targets targets = null)
        {
            this.memory = memory;
            this.code = code;
            this.targets = targets ?? Game;
        }

        /// <summary>
        /// Requests an offer from <paramref name="to"/> to manager <paramref name="manager"/> (1-4), who works for
        /// <paramref name="from"/>, starting right away or with the new season. A new request replaces one that hasn't
        /// been made yet.
        /// </summary>
        internal RequestResult Request(int manager, ClubKey from, ClubKey to, bool newSeason)
        {
            if (from.Equals(to))
                return RequestResult.SameClub;
            uint? stub = this.EnsureInstalled();
            if (!stub.HasValue)
                return RequestResult.HookFailed;
            // Flag cleared first so the stub can't pick up a half-written request.
            this.memory.Write(stub.Value + FlagOffset, BitConverter.GetBytes(0u));
            this.memory.Write(stub.Value + OutcomeOffset, BitConverter.GetBytes(0u));
            uint[] fields = { (uint)manager, (uint)to.Country, (uint)to.Number, newSeason ? 1u : 0u };
            this.memory.Write(stub.Value + ManagerOffset, fields.SelectMany(BitConverter.GetBytes).ToArray());
            this.memory.Write(stub.Value + FlagOffset, BitConverter.GetBytes(1u));
            Logger.Debug($"JobOffer: offer from {to.Country}/{to.Number} to manager {manager} requested (stub 0x{stub.Value:X}).");
            return RequestResult.Requested;
        }

        /// <summary>The club whose offer manager <paramref name="manager"/> gets at the next change of week, or null.</summary>
        internal ClubKey? Pending(int manager)
        {
            byte[] data = this.PendingRequest(manager);
            return data == null ? (ClubKey?)null
                : new ClubKey(BitConverter.ToInt32(data, CountryOffset - FlagOffset), BitConverter.ToInt32(data, NumberOffset - FlagOffset));
        }

        /// <summary>Whether the pending offer for <paramref name="manager"/> starts with the new season.</summary>
        internal bool PendingForNewSeason(int manager)
        {
            byte[] data = this.PendingRequest(manager);
            return data != null && BitConverter.ToInt32(data, StartOffset - FlagOffset) != 0;
        }

        // The request fields from the flag on, if one waits for this manager.
        private byte[] PendingRequest(int manager)
        {
            uint? stub = this.FindInstalledStub();
            byte[] data = stub.HasValue ? this.memory.Read(stub.Value + FlagOffset, StartOffset + 4 - FlagOffset) : null;
            return data == null || data[0] == 0 || BitConverter.ToInt32(data, ManagerOffset - FlagOffset) != manager ? null : data;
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

        /// <summary>Returns the installed stub, installing it first; null if the call site isn't as expected.</summary>
        internal uint? EnsureInstalled()
        {
            uint? target = this.ReadCallTarget(this.targets.OfferCallSite);
            if (!target.HasValue)
                return null;
            if (target.Value != this.targets.Offers)
                return this.StubAt(target.Value - CodeOffset);

            uint? stub = this.code.AllocateExecutable(StubSize);
            if (!stub.HasValue)
                return null;
            this.memory.Write(stub.Value, BuildStub(stub.Value, this.targets));
            int rel = unchecked((int)(stub.Value + CodeOffset - (this.targets.OfferCallSite + 5)));
            if (!this.code.WriteCode(this.targets.OfferCallSite + 1, BitConverter.GetBytes(rel)))
                return null;
            Logger.Debug($"JobOffer: redirected the call at 0x{this.targets.OfferCallSite:X} to 0x{stub.Value + CodeOffset:X}.");
            return stub;
        }

        private uint? FindInstalledStub()
        {
            uint? target = this.ReadCallTarget(this.targets.OfferCallSite);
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
            uint country = stubBase + CountryOffset, number = stubBase + NumberOffset, start = stubBase + StartOffset;
            X86 c = new X86();
            X86 SetOutcome(Outcome o) => c.Op(0xC7, 0x05).U32(outcome).U32((uint)o);

            c.Op(0x80, 0x3D).U32(flag).Op(0x00);                              // cmp byte [flag], 0
            c.Jcc(0x84, "done");                                              // je done
            c.Op(0x60);                                                       // pushad
            c.Op(0xC6, 0x05).U32(flag).Op(0x00);                              // mov byte [flag], 0

            // The club must exist and have no human manager.
            SetOutcome(Outcome.NoClub);
            c.Op(0x68).U32(0xFFFF).Op(0xFF, 0x35).U32(number).Op(0xFF, 0x35).U32(country).Call(t.FetchClub, 3).Op(0x89, 0xC6);
            c.Op(0x85, 0xF6).Jcc(0x84, "restore");                            // test esi, esi; je restore
            c.Op(0x0F, 0xB6, 0x9E).U32(ManagerMoveCode.ClubHuman);            // movzx ebx, byte [esi+human]
            c.Op(0x56).Call(t.ReleaseClub, 1);
            SetOutcome(Outcome.Taken);
            c.Op(0x85, 0xDB).Jcc(0x85, "restore");                            // test ebx, ebx; jne restore

            // edi = manager: with a club, no move booked, not this club already, no offer fixed for the week.
            c.Op(0xFF, 0x35).U32(manager).Call(t.FetchManager, 1).Op(0x89, 0xC7);
            c.Op(0x85, 0xFF).Jcc(0x84, "restore");                            // test edi, edi; je restore
            SetOutcome(Outcome.NoJob);
            c.Op(0x66, 0x83, 0xBF).U32(ManagerMoveCode.ManagerCountry).Op(0x00); // cmp word [edi+country], 0
            c.Jcc(0x84, "releaseManager");
            SetOutcome(Outcome.Booked);
            c.Op(0x80, 0xBF).U32(ManagerMoveCode.ManagerMovePending).Op(0x00); // cmp byte [edi+pending], 0
            c.Jcc(0x85, "releaseManager");
            SetOutcome(Outcome.SameClub);
            c.Op(0x66, 0x8B, 0x87).U32(ManagerMoveCode.ManagerCountry);       // mov ax, [edi+country]
            c.Op(0x66, 0x3B, 0x05).U32(country).Jcc(0x85, "other");           // cmp ax, [country]; jne other
            c.Op(0x66, 0x8B, 0x87).U32(ManagerMoveCode.ManagerClub);          // mov ax, [edi+club]
            c.Op(0x66, 0x3B, 0x05).U32(number).Jcc(0x84, "releaseManager");   // cmp ax, [number]; je releaseManager
            c.Label("other");
            SetOutcome(Outcome.Appointment);
            c.Op(0xFF, 0x35).U32(manager).Op(0xB9).U32(t.Appointments);       // push [manager]; mov ecx, appointments
            c.CallCalleeCleans(t.HasAppointment);
            c.Op(0x85, 0xC0).Jcc(0x85, "releaseManager");                     // test eax, eax; jne releaseManager
            c.Op(0x57).Call(t.ReleaseManager, 1);

            // ebx = list, ebp = the manager's count, edx = his entries, ecx = count.
            c.Op(0xA1).U32(manager).Op(0x48);                                 // mov eax, [manager]; dec eax
            c.Op(0xBB).U32(t.NowList);                                        // mov ebx, now list
            c.Op(0x83, 0x3D).U32(start).Op(0x00).Jcc(0x84, "list");           // cmp dword [start], 0; je list
            c.Op(0x66, 0xC7, 0x04, 0x43).U16(0);                              // mov word [ebx+eax*2], 0: no offer right away
            c.Op(0xBB).U32(t.SeasonList);                                     // mov ebx, season list
            c.Label("list");
            c.Op(0x8D, 0x2C, 0x43);                                           // lea ebp, [ebx+eax*2]
            c.Op(0x8D, 0x14, 0xC0);                                           // lea edx, [eax+eax*8]
            c.Op(0x8D, 0x54, 0x53, JobOfferCode.ListEntries);                 // lea edx, [ebx+edx*2+8]
            c.Op(0x0F, 0xBF, 0x4D, 0x00);                                     // movsx ecx, word [ebp]

            // esi = where the club goes: its place if listed, else after the others, else last.
            c.Op(0x31, 0xF6);                                                 // xor esi, esi
            c.Label("find");
            c.Op(0x39, 0xCE).Jcc(0x8D, "notFound");                           // cmp esi, ecx; jge notFound
            c.Op(0x8D, 0x3C, 0x76);                                           // lea edi, [esi+esi*2]
            c.Op(0x8A, 0x04, 0x7A).Op(0x3A, 0x05).U32(country);               // mov al, [edx+edi*2]; cmp al, [country]
            c.Jcc(0x85, "next");
            c.Op(0x66, 0x8B, 0x44, 0x7A, 0x02).Op(0x66, 0x3B, 0x05).U32(number); // mov ax, [edx+edi*2+2]; cmp ax, [number]
            c.Jcc(0x84, "place");
            c.Label("next");
            c.Op(0x46).Jmp("find");                                           // inc esi; jmp find
            c.Label("notFound");
            c.Op(0x89, 0xCE);                                                 // mov esi, ecx
            c.Op(0x83, 0xFE, JobOfferCode.MaxEntries - 1).Jcc(0x8E, "place"); // cmp esi, 2; jle place
            c.Op(0xBE).U32(JobOfferCode.MaxEntries - 1);                      // mov esi, 2
            c.Label("place");
            c.Op(0x8D, 0x46, 0x01, 0x39, 0xC8).Jcc(0x8E, "keep");             // lea eax, [esi+1]; cmp eax, ecx; jle keep
            c.Op(0x66, 0x89, 0x45, 0x00);                                     // mov [ebp], ax
            c.Label("keep");

            // Entries 0 .. esi-1 move down one.
            c.Label("shift");
            c.Op(0x85, 0xF6).Jcc(0x84, "write");                              // test esi, esi; je write
            c.Op(0x4E, 0x8D, 0x3C, 0x76);                                     // dec esi; lea edi, [esi+esi*2]
            c.Op(0x8B, 0x04, 0x7A, 0x89, 0x44, 0x7A, 0x06);                   // mov eax, [edx+edi*2]; mov [edx+edi*2+6], eax
            c.Op(0x66, 0x8B, 0x44, 0x7A, 0x04, 0x66, 0x89, 0x44, 0x7A, 0x0A); // mov ax, [edx+edi*2+4]; mov [edx+edi*2+10], ax
            c.Jmp("shift");
            c.Label("write");
            c.Op(0xA0).U32(country).Op(0x88, 0x02, 0xC6, 0x42, 0x01, 0x00);  // mov al, [country]; mov [edx], al; mov byte [edx+1], 0
            c.Op(0x66, 0xA1).U32(number).Op(0x66, 0x89, 0x42, 0x02);          // mov ax, [number]; mov [edx+2], ax
            c.Op(0x66, 0xC7, 0x42, 0x04).U16(3);                              // mov word [edx+4], 3
            SetOutcome(Outcome.Offered);
            c.Jmp("restore");

            c.Label("releaseManager").Op(0x57).Call(t.ReleaseManager, 1);
            c.Label("restore").Op(0x61);                                      // popad
            c.Label("done");
            c.Op(0xB8).U32(t.Offers).Op(0xFF, 0xE0);                          // mov eax, offers; jmp eax
            byte[] code = c.Build();

            if (CodeOffset + code.Length > StubSize)
                throw new InvalidOperationException("Job offer stub doesn't fit.");
            Array.Copy(code, 0, stub, CodeOffset, code.Length);
            return stub;
        }
    }
}
