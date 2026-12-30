using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace A3_Trainer.Controller
{
    /// <summary>How often, how strong and with what money the computer clubs buy players.</summary>
    /// <remarks>
    /// Once a week FUN_004279F8 handles each computer club: it loads the club's list of needs, works out the budget
    /// (FUN_0069FF5E) and stores the list (FUN_0069D125), then a chance (FUN_006A0DCC) decides whether the club looks for a
    /// player now, on the transfer list or at other clubs. The needs (up to three, FUN_006A03FB) are positions with too few
    /// or too weak players; the wanted strength is the squad's average plus one without its fraction, a player one
    /// stronger or weaker fits as well. The fee isn't checked against the club's money.
    ///
    /// The list has 0x28 bytes: dword budget at +0, word count at +0x12 and from +0x14 per need 6 bytes {position,
    /// strength, word priority, 2 bytes kind}.
    ///
    /// The trainer redirects six calls to a stub with one entry per function: storing the list (own strengths, budget
    /// limited to what the club can afford), the chance (scaled), the check of a bidder (FUN_00767B6A), the working out
    /// of an offer to a club with a human manager (FUN_0076D60E, the bidder's maximum) and the transfer between two computer
    /// clubs (FUN_0070CA69, which falls through if it is too expensive). A club can afford its wealth plus the debts that
    /// leave the licence safe, less the fees of agreed purchases, and nothing with an empty bank account.
    ///
    /// Stub layout: the signature, the settings as dwords from <see cref="ActivityOffset"/>, a table of jumps at
    /// <see cref="CodeOffset"/> with one entry of 8 bytes per redirected function, then the code.
    /// </remarks>
    internal sealed class TransferRules
    {
        /// <summary>Absolute addresses of the call sites, the game functions and the data the stub uses.</summary>
        internal sealed class Targets
        {
            /// <summary>The CALL rel32 instructions: storing the needs, the chance, the bidder's check (two), the offer, the transfer.</summary>
            internal uint StoreSite, ChanceSite, WishSite, BidderSite, OfferSite, TransferSite;
            /// <summary>The functions they call: the first two thiscall, the others cdecl.</summary>
            internal uint Store, Chance, Bidder, Offer, Transfer;
            /// <summary>The squad's average strength times 100 (thiscall), the random number below the argument.</summary>
            internal uint Average, Random;
            /// <summary>The bank balance (of the copy's finances) and the wealth (of the copy), both 64 bit; a player's price.</summary>
            internal uint Balance, Wealth, Price;
            /// <summary>Loading a club's working copy (country, number, 0xFFFF) and giving it back (copy, 0xFFFF).</summary>
            internal uint Load, Release;
            /// <summary>The agreed transfers: word count, from +4 per transfer 0x28 bytes; the money step of offers (dword).</summary>
            internal uint Agreed, OfferUnit;
        }

        /// <summary>The game's own code.</summary>
        internal static readonly Targets Game = new Targets
        {
            StoreSite = 0x00427D9C, ChanceSite = 0x00427DB8, WishSite = 0x00427737, BidderSite = 0x00768C05,
            OfferSite = 0x00769792, TransferSite = 0x0076D334,
            Store = 0x0069D125, Chance = 0x006A0DCC, Bidder = 0x00767B6A, Offer = 0x0076D60E, Transfer = 0x0070CA69,
            Average = 0x0069D16E, Random = 0x0078A810, Balance = 0x0061FD97, Wealth = 0x00621EAC, Price = 0x0070A45C,
            Load = 0x0063DD1C, Release = 0x0063A317, Agreed = LicenceCode.AgreedTransfers, OfferUnit = 0x00A3B294,
        };

        /// <summary>Marks the start of an installed stub, so a trainer started later finds it again.</summary>
        internal static readonly byte[] Signature = Encoding.ASCII.GetBytes("A3CPU001");
        internal const int ActivityOffset = 0x08;
        internal const int OwnStrengthOffset = 0x0C;
        internal const int FromOffset = 0x10;
        internal const int RangeOffset = 0x14;
        internal const int ByPowerOffset = 0x18;
        internal const int WithinMeansOffset = 0x1C;
        internal const int SafeOffset = 0x20;
        internal const int SettingsSize = SafeOffset + LicenceRules.Levels * 4 - ActivityOffset;
        internal const int CodeOffset = 0x40;
        internal const int StubSize = 0x400;
        private const int StoreEntry = CodeOffset, ChanceEntry = CodeOffset + 8, BidderEntry = CodeOffset + 16;
        private const int OfferEntry = CodeOffset + 24, TransferEntry = CodeOffset + 32;

        private readonly IGameMemory memory;
        private readonly Targets targets;
        private readonly RedirectedCalls calls;

        /// <summary>Works on the attached game; <paramref name="targets"/> defaults to the game's code.</summary>
        internal TransferRules(IGameMemory memory, IGameCode code, Targets targets = null)
        {
            this.memory = memory;
            Targets t = this.targets = targets ?? Game;
            RedirectedCall Redirect(uint site, uint original, int entry) => new RedirectedCall { Site = site, Original = original, Entry = entry };
            this.calls = new RedirectedCalls(memory, code, Signature, new List<RedirectedCall>
            {
                Redirect(t.StoreSite, t.Store, StoreEntry), Redirect(t.ChanceSite, t.Chance, ChanceEntry),
                Redirect(t.WishSite, t.Bidder, BidderEntry), Redirect(t.BidderSite, t.Bidder, BidderEntry),
                Redirect(t.OfferSite, t.Offer, OfferEntry), Redirect(t.TransferSite, t.Transfer, TransferEntry),
            });
        }

        /// <summary>The rules in use.</summary>
        internal ComputerTransfers Current()
        {
            uint? stub = this.calls.Installed();
            byte[] data = stub.HasValue ? this.memory.Read(stub.Value + ActivityOffset, SettingsSize) : null;
            if (data == null)
                return new ComputerTransfers();
            int Value(int offset) => BitConverter.ToInt32(data, offset - ActivityOffset);
            return new ComputerTransfers
            {
                Activity = Value(ActivityOffset),
                OwnStrength = Value(OwnStrengthOffset) != 0,
                From = Value(FromOffset),
                To = Value(FromOffset) + Value(RangeOffset),
                ByFinancialPower = Value(ByPowerOffset) != 0,
                WithinMeans = Value(WithinMeansOffset) != 0,
            };
        }

        /// <summary>
        /// Applies <paramref name="rules"/>; <paramref name="safeDebts"/> are the debts in DM per level (first, second,
        /// lower leagues) that leave the licence safe. Returns whether the game uses them now.
        /// </summary>
        internal bool Set(ComputerTransfers rules, IList<int> safeDebts)
        {
            if (!rules.IsValid || safeDebts.Count != LicenceRules.Levels || safeDebts.Any(d => d < 0 || d > LicenceLimit.Max))
                return false;
            if (rules.IsGame && !this.calls.Installed().HasValue)
                return true;
            uint? stub = this.calls.Install(at => BuildStub(at, this.targets));
            if (!stub.HasValue)
                return false;
            IEnumerable<int> values = new[]
            {
                rules.Activity, rules.OwnStrength ? 1 : 0, rules.From, rules.To - rules.From, rules.ByFinancialPower ? 1 : 0, rules.WithinMeans ? 1 : 0,
            }.Concat(safeDebts);
            this.memory.Write(stub.Value + ActivityOffset, values.SelectMany(BitConverter.GetBytes).ToArray());
            Logger.Debug($"TransferRules: rules set (stub 0x{stub.Value:X}).");
            return true;
        }

        /// <summary>Builds the complete stub (data + code) at <paramref name="stubBase"/> - see the class remarks.</summary>
        internal static byte[] BuildStub(uint stubBase, Targets t)
        {
            byte[] stub = new byte[StubSize];
            Array.Copy(Signature, stub, Signature.Length);
            stub[ActivityOffset] = 100;

            X86 c = new X86();
            foreach (string entry in new[] { "store", "chance", "bidder", "offer", "transfer" })
                c.Jmp(entry).Op(0x90, 0x90, 0x90);
            BuildStore(c, stubBase, t);
            BuildChance(c, stubBase, t);
            BuildBidder(c, stubBase, t);
            BuildOffer(c, stubBase, t);
            BuildTransfer(c, stubBase, t);
            BuildAffordable(c, stubBase, t);
            byte[] body = c.Build();
            Array.Copy(body, 0, stub, CodeOffset, body.Length);
            return stub;
        }

        // Is a setting off? cmp dword [setting], 0; je label
        private static X86 IfOff(X86 c, uint setting, string label) => c.Op(0x83, 0x3D).U32(setting).Op(0x00).Jcc(0x84, label);

        // cmp word [esi+human manager], 0 (manager and trainer); jne label
        private static X86 IfHuman(X86 c, string label) => c.Op(0x66, 0x83, 0xBE).U32(A3Addresses.ClubCopyHumanManager).Op(0x00).Jcc(0x85, label);

        // store(ecx = club, needs): own strengths and the budget, then the game's function
        private static void BuildStore(X86 c, uint stubBase, Targets t)
        {
            c.Label("store");
            c.Op(0x60);                                                       // pushad
            c.Op(0x89, 0xCE, 0x8B, 0x7C, 0x24, 0x24);                         // mov esi, ecx; mov edi, [esp+0x24]: the needs
            IfOff(c, stubBase + OwnStrengthOffset, "budget");
            c.CallCalleeCleans(t.Average);                                    // ax = average * 100
            c.Op(0x0F, 0xBF, 0xC0, 0x83, 0xC0, 50, 0x99, 0xB9).U32(100).Op(0xF7, 0xF9); // movsx eax, ax; add eax, 50; cdq; mov ecx, 100; idiv ecx
            c.Op(0x89, 0xC5, 0x0F, 0xBF, 0x5F, 0x12);                         // mov ebp, eax; movsx ebx, word [edi+0x12]: count
            c.Label("need");
            c.Op(0x4B).Jcc(0x88, "budget");                                   // dec ebx; js budget
            IfOff(c, stubBase + ByPowerOffset, "random");
            c.Op(0x0F, 0xBF, 0x86).U32(LicenceCode.ClubCopyFinancialPower);   // movsx eax, word [esi+power]: 0-6
            c.Op(0x0F, 0xAF, 0x05).U32(stubBase + RangeOffset);               // imul eax, [range]
            c.Op(0x83, 0xC0, 3, 0x31, 0xD2, 0xB9).U32(6).Op(0xF7, 0xF1).Jmp("wanted"); // add eax, 3; xor edx, edx; mov ecx, 6; div ecx
            c.Label("random");
            c.Op(0xA1).U32(stubBase + RangeOffset).Op(0x40, 0x50).Call(t.Random, 1); // eax = random(range + 1)
            c.Op(0x0F, 0xB7, 0xC0);                                           // movzx eax, ax
            c.Label("wanted");
            c.Op(0x03, 0x05).U32(stubBase + FromOffset).Op(0x01, 0xE8);       // add eax, [from]; add eax, ebp
            c.Op(0x83, 0xF8, 1).Jcc(0x8D, "positive").Op(0xB8).U32(1);        // cmp eax, 1; jge; mov eax, 1
            c.Label("positive");
            c.Op(0x8D, 0x0C, 0x5B, 0x88, 0x44, 0x4F, 0x15).Jmp("need");       // lea ecx, [ebx*3]; mov [edi+ecx*2+0x15], al
            c.Label("budget");
            IfOff(c, stubBase + WithinMeansOffset, "stored");
            c.Call("affordable");
            c.Op(0x3B, 0x07).Jcc(0x8D, "stored");                             // cmp eax, [edi]; jge stored
            c.Op(0x89, 0x07);                                                 // mov [edi], eax
            c.Label("stored");
            c.Op(0x61, 0xB8).U32(t.Store).Op(0xFF, 0xE0);                     // popad; mov eax, store; jmp eax
        }

        // chance(ecx = needs, club): the game's percent times the activity
        private static void BuildChance(X86 c, uint stubBase, Targets t)
        {
            c.Label("chance");
            c.Op(0xFF, 0x74, 0x24, 0x04).CallCalleeCleans(t.Chance);          // push [esp+4]; call chance
            c.Op(0x0F, 0xBF, 0xC0, 0x0F, 0xAF, 0x05).U32(stubBase + ActivityOffset); // movsx eax, ax; imul eax, [activity]
            c.Op(0x99, 0xB9).U32(100).Op(0xF7, 0xF9, 0xC2, 0x04, 0x00);       // cdq; mov ecx, 100; idiv ecx; ret 4
        }

        // bidder(player, club): may the club bid?
        private static void BuildBidder(X86 c, uint stubBase, Targets t)
        {
            c.Label("bidder");
            c.Op(0xFF, 0x74, 0x24, 0x08, 0xFF, 0x74, 0x24, 0x08).Call(t.Bidder, 2); // the game's answer
            c.Op(0x85, 0xC0).Jcc(0x84, "answered");                           // test eax, eax; je answered
            IfOff(c, stubBase + WithinMeansOffset, "answered");
            c.Op(0x56, 0x8B, 0x74, 0x24, 0x0C);                               // push esi; mov esi, [esp+0xC]: the club
            IfHuman(c, "allowed");
            c.Op(0x6A, 0x00, 0xFF, 0x74, 0x24, 0x0C).Call(t.Price, 2);        // push 0; push [esp+0xC]: the player; eax = price
            c.Op(0x85, 0xC0).Jcc(0x84, "allowed");                            // test eax, eax; je allowed
            c.Op(0x50).Call("affordable").Op(0x59);                           // push eax; call; pop ecx
            c.Op(0x39, 0xC8).Jcc(0x83, "allowed");                            // cmp eax, ecx; jae allowed
            c.Op(0x31, 0xC0, 0x5E, 0xC3);                                     // xor eax, eax; pop esi; ret
            c.Label("allowed");
            c.Op(0xB8).U32(1).Op(0x5E);                                       // mov eax, 1; pop esi
            c.Label("answered");
            c.Op(0xC3);                                                       // ret
        }

        // offer(negotiation): limits the computer bidder's maximum (+0x300) and its offer
        private static void BuildOffer(X86 c, uint stubBase, Targets t)
        {
            c.Label("offer");
            c.Op(0xFF, 0x74, 0x24, 0x04).Call(t.Offer, 1);
            IfOff(c, stubBase + WithinMeansOffset, "offered");
            c.Op(0x53, 0x56, 0x57, 0x8B, 0x7C, 0x24, 0x10);                   // push ebx; push esi; push edi; mov edi, [esp+0x10]
            c.Op(0x0F, 0xBF, 0x87).U32(0x2B4).Op(0x6B, 0xC0, 0x5C);           // movsx eax, word [edi+0x2B4]; imul eax, 0x5C: the bidder
            c.Op(0x8D, 0x5C, 0x07, 0x4E);                                     // lea ebx, [edi+eax+0x4E]: country, number at +2
            c.Op(0x68).U32(0xFFFF).Op(0x0F, 0xB7, 0x43, 0x02, 0x50);          // push 0xFFFF; movzx eax, word [ebx+2]; push eax
            c.Op(0x0F, 0xB6, 0x03, 0x50).Call(t.Load, 3).Op(0x89, 0xC6);      // movzx eax, byte [ebx]; push eax; esi = load(...)
            IfHuman(c, "release");
            c.Call("affordable").Op(0x31, 0xD2, 0xF7, 0x35).U32(t.OfferUnit); // xor edx, edx; div dword [unit]
            c.Op(0x3B, 0x87).U32(0x300).Jcc(0x8D, "bid");                     // cmp eax, [edi+0x300]; jge bid
            c.Op(0x89, 0x87).U32(0x300);                                      // mov [edi+0x300], eax
            c.Label("bid");
            c.Op(0x3B, 0x43, 0x2E).Jcc(0x8D, "release").Op(0x89, 0x43, 0x2E); // cmp eax, [ebx+0x2E]; jge; mov [ebx+0x2E], eax
            c.Label("release");
            c.Op(0x68).U32(0xFFFF).Op(0x56).Call(t.Release, 2);               // push 0xFFFF; push esi
            c.Op(0x5F, 0x5E, 0x5B);                                           // pop edi; pop esi; pop ebx
            c.Label("offered");
            c.Op(0xC3);                                                       // ret
        }

        // transfer(player, new club, old club, fee, contract, at once): not if it is too expensive
        private static void BuildTransfer(X86 c, uint stubBase, Targets t)
        {
            c.Label("transfer");
            c.Op(0x56, 0x8B, 0x74, 0x24, 0x0C);                               // push esi; mov esi, [esp+0xC]: the new club
            IfOff(c, stubBase + WithinMeansOffset, "go");
            IfHuman(c, "go");
            c.Op(0x83, 0x7C, 0x24, 0x14, 0x00).Jcc(0x8E, "go");               // cmp dword [esp+0x14], 0; jle go: no fee
            c.Call("affordable");
            c.Op(0x3B, 0x44, 0x24, 0x14).Jcc(0x8D, "go");                     // cmp eax, [esp+0x14]; jge go
            c.Op(0x31, 0xC0, 0x5E, 0xC3);                                     // xor eax, eax; pop esi; ret
            c.Label("go");
            c.Op(0x5E, 0xB8).U32(t.Transfer).Op(0xFF, 0xE0);                  // pop esi; mov eax, transfer; jmp eax
        }

        // eax = what the club in esi can afford, 0 to 0x7FFFFFFF; keeps ebx, esi, edi, ebp
        private static void BuildAffordable(X86 c, uint stubBase, Targets t)
        {
            c.Label("affordable");
            c.Op(0x53, 0x57, 0x8D, 0x86).U32(A3Addresses.ClubCopySeasonStartMoney); // push ebx; push edi; lea eax, [esi+finances]
            c.Op(0x50).Call(t.Balance, 1);                                    // edx:eax = balance
            c.Op(0x85, 0xD2).Jcc(0x88, "nothing").Op(0x09, 0xD0).Jcc(0x84, "nothing"); // test edx, edx; js; or eax, edx; je
            c.Op(0x56).Call(t.Wealth, 1).Op(0x89, 0xC3, 0x89, 0xD7);          // edi:ebx = wealth
            c.Op(0x0F, 0xB6, 0x86).U32(LicenceCode.ClubCopyLeague);           // movzx eax, byte [esi+league]
            c.Op(0x83, 0xF8, LicenceRules.Levels - 1).Jcc(0x86, "level").Op(0xB8).U32(LicenceRules.Levels - 1); // at most 2
            c.Label("level");
            c.Op(0x03, 0x1C, 0x85).U32(stubBase + SafeOffset).Op(0x83, 0xD7, 0x00); // add ebx, [safe+eax*4]; adc edi, 0
            c.Op(0x0F, 0xBF, 0x0D).U32(t.Agreed).Op(0xBA).U32(t.Agreed + 4);  // movsx ecx, word [agreed]; mov edx, first
            c.Label("agreed");
            c.Op(0x49).Jcc(0x88, "sum");                                      // dec ecx; js sum
            c.Op(0x66, 0x83, 0x3A, 0x00).Jcc(0x84, "next");                   // cmp word [edx], 0; je next
            c.Op(0x8A, 0x86).U32(A3Addresses.ClubCopyCountry).Op(0x3A, 0x42, 0x08).Jcc(0x85, "next"); // the buyer's country
            c.Op(0x0F, 0xB6, 0x86).U32(A3Addresses.ClubCopyNumber).Op(0x66, 0x3B, 0x42, 0x0A).Jcc(0x85, "next"); // and number
            c.Op(0x80, 0x7A, 0x25, 0x00).Jcc(0x85, "next");                   // cmp byte [edx+0x25], 0; jne next
            c.Op(0x2B, 0x5A, 0x0C, 0x83, 0xDF, 0x00);                         // sub ebx, [edx+0xC]; sbb edi, 0
            c.Label("next");
            c.Op(0x83, 0xC2, LicenceCode.AgreedSize).Jmp("agreed");           // add edx, size
            c.Label("sum");
            c.Op(0x89, 0xD8, 0x85, 0xFF).Jcc(0x88, "nothing").Jcc(0x85, "plenty"); // mov eax, ebx; test edi, edi; js; jne
            c.Op(0x85, 0xC0).Jcc(0x89, "sized");                              // test eax, eax; jns sized
            c.Label("plenty");
            c.Op(0xB8).U32(int.MaxValue).Jmp("sized");                        // mov eax, 0x7FFFFFFF
            c.Label("nothing");
            c.Op(0x31, 0xC0);                                                 // xor eax, eax
            c.Label("sized");
            c.Op(0x5F, 0x5B, 0xC3);                                           // pop edi; pop ebx; ret
        }
    }
}
