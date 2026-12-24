using A3_Trainer.Model;
using AnstossTrainer.Shared;
using System;
using System.Linq;

namespace A3_Trainer.Controller
{
    /// <summary>Where a new player went, see <see cref="A3Game.CreatePlayer"/>.</summary>
    internal sealed class NewPlayer
    {
        /// <summary>The new player's number.</summary>
        internal int Index { get; set; }
        /// <summary>The club whose squad list holds him now: the target, or another club of its country if the target is loaded.</summary>
        internal ClubKey PlacedIn { get; set; }
        /// <summary>Whether he still has to move to the target (it is loaded, so the game would drop him from its list).</summary>
        internal bool NeedsTransfer { get; set; }
    }

    /// <remarks>
    /// New players. The game never creates players during a career: they all come from the database when a game
    /// starts (FUN_0068B266 / FUN_0068E4E6 fill the next record), and the save game keeps every one of the
    /// <see cref="A3Addresses.PlayerSlots"/> records. A new player is therefore a copy of an existing one in a free
    /// record (<see cref="RecordOffset.Used"/> = 0) with the personal data reset, added to a club's squad list
    /// (record +0x112 count, +0x1F2 player numbers), from which the game builds the squad when it loads the club
    /// (FUN_00635F76). A loaded club (own club, next opponent) writes its working copy's squad back over that list
    /// (FUN_00636061), so for one of those the player goes into another club and moves with the game's transfer.
    /// </remarks>
    internal sealed partial class A3Game
    {
        /// <summary>The most players the trainer puts into a squad list, as the game's own limit for a transfer.</summary>
        internal const int MaxSquad = TransferCode.SquadCapacity;

        /// <summary>The first free player record after the last used one (or any free one), or null if all are used.</summary>
        internal int? FreePlayerSlot()
        {
            byte[] all = this.memory.Read(A3Addresses.PlayerArray, A3Addresses.PlayerSlots * A3Addresses.PlayerSize);
            if (all == null)
                return null;
            int last = 0;
            for (int index = 1; index < A3Addresses.PlayerSlots; index++)
            {
                if (PlayerCodec.IsUsed(all, index * A3Addresses.PlayerSize))
                    last = index;
            }
            for (int pass = 0; pass < 2; pass++)
            {
                for (int index = pass == 0 ? last + 1 : 1; index < A3Addresses.PlayerSlots; index++)
                {
                    if (!PlayerCodec.IsUsed(all, index * A3Addresses.PlayerSize))
                        return index;
                }
            }
            return null;
        }

        /// <summary>The player numbers in a club's squad list (record), or null if the club is unknown.</summary>
        internal int[] SquadList(ClubKey club)
        {
            uint? record = this.ClubAddress(club);
            if (!record.HasValue)
                return null;
            int count = Math.Min(Math.Max(this.ReadInt16(record.Value + A3Addresses.SquadCount), 0), A3Addresses.MaxNationalSquad);
            byte[] numbers = this.memory.Read(record.Value + A3Addresses.SquadPlayers, count * 2) ?? new byte[0];
            return Enumerable.Range(0, numbers.Length / 2).Select(i => (int)BitConverter.ToUInt16(numbers, i * 2)).ToArray();
        }

        /// <summary>
        /// Creates a player for <paramref name="club"/> after the model of <paramref name="template"/>: same position,
        /// skills, strength, appearance, nationality and contract, but with the given name, <paramref name="age"/> years
        /// old, without statistics, injury, family, artist name or national team status. Returns null if there is no
        /// free record or no squad list with room.
        /// </summary>
        internal NewPlayer CreatePlayer(Player template, ClubKey club, string firstName, string lastName, int age)
        {
            if (club.IsNational || !this.ClubAddress(club).HasValue)
                return null;
            int? slot = this.FreePlayerSlot();
            if (!slot.HasValue)
                return null;

            // A loaded club rewrites its list from the working copy, so the player goes to another one first.
            bool loaded = this.ClubCopy(club) != 0;
            ClubKey? placed = loaded ? this.DonorClub(club) : club;
            if (!placed.HasValue || this.SquadList(placed.Value).Length >= MaxSquad)
                return null;

            byte[] record = this.memory.Read(A3Addresses.PlayerArray + (uint)(template.Index * A3Addresses.PlayerSize), A3Addresses.PlayerSize);
            if (record == null)
                return null;
            int firstIndex = this.NameIndex(firstName.Trim());
            int lastIndex = this.NameIndex(lastName.Trim());
            GameDate? today = this.Today();
            ResetPerson(record, slot.Value, placed.Value, firstIndex, lastIndex, (today.HasValue ? today.Value.Year : this.BaseYear()) - age);

            uint address = A3Addresses.PlayerArray + (uint)(slot.Value * A3Addresses.PlayerSize);
            this.memory.Write(address, record);
            this.AddToSquadList(placed.Value, slot.Value);
            Logger.Debug($"Neuer Spieler {slot.Value} nach Vorbild {template.Index} in {placed.Value} (Ziel {club})");
            return new NewPlayer { Index = slot.Value, PlacedIn = placed.Value, NeedsTransfer = loaded };
        }

        /// <summary>
        /// Turns the template's record into a new person: number, names, birth year, club; everything that belongs
        /// to the template's life (statistics, injury, family, fame, transfer list, national team) cleared.
        /// </summary>
        internal static void ResetPerson(byte[] record, int index, ClubKey club, int firstName, int lastName, int birthYear)
        {
            void Word(int offset, int value) => Array.Copy(BitConverter.GetBytes((ushort)value), 0, record, offset, 2);
            void Clear(int offset, int length) => Array.Clear(record, offset, length);

            Word(RecordOffset.Index, index);
            Word(RecordOffset.FirstName, firstName);
            Word(RecordOffset.LastName, lastName);
            Word(RecordOffset.ArtistName, 0);
            Word(RecordOffset.BirthYear, birthYear);
            record[RecordOffset.ClubCountry] = (byte)club.Country;
            record[RecordOffset.ClubNumber] = (byte)club.Number;
            record[RecordOffset.YouthTeam] = 0;
            record[RecordOffset.ShirtNumber] = 0;

            uint more = BitConverter.ToUInt32(record, RecordOffset.MoreFlags) & ~MoreFlag.HasArtistName;
            Array.Copy(BitConverter.GetBytes(more), 0, record, RecordOffset.MoreFlags, 4);
            uint crowd = BitConverter.ToUInt32(record, RecordOffset.Flags) & ~(CrowdFlag.Hated | CrowdFlag.Darling);
            Array.Copy(BitConverter.GetBytes(crowd), 0, record, RecordOffset.Flags, 4);
            record[RecordOffset.FootAndReputation] &= unchecked((byte)~(StatusFlag.NationalPlayer | StatusFlag.CaptainRetired));
            record[RecordOffset.NationalTeam] &= unchecked((byte)~(StatusFlag.NationalTeamRetired | StatusFlag.OnTransferList));

            foreach (SeasonStat stat in SeasonStat.All)
                record[stat.Record] &= unchecked((byte)~stat.Mask);
            record[RecordOffset.LeagueBanReason] = 0;
            Word(RecordOffset.LeagueBanUntil, 0);
            Word(RecordOffset.Condition, 10000);
            Word(RecordOffset.Freshness, 10000);
            record[RecordOffset.FormBase] = 10;
            Clear(RecordOffset.InjuryStart, 8);   // injury start, from, to, groggy
            record[RecordOffset.InjuryType] = 0;
            record[RecordOffset.InjuryFlag] = 0;

            Word(RecordOffset.ChildCount, 0);
            Clear(RecordOffset.ChildBirthDates, A3Addresses.MaxChildren * 4);
            Clear(RecordOffset.ChildNames, A3Addresses.MaxChildren);
            record[RecordOffset.Relationship] = 0;
            record[RecordOffset.PartnerName] = 0;
        }

        // The club of the same country with the shortest squad list that the game hasn't loaded.
        private ClubKey? DonorClub(ClubKey target) =>
            this.ReadClubs()
                .Where(c => c.Country == target.Country && !c.Equals(target) && this.ClubCopy(c) == 0)
                .Select(c => new { Club = c, Count = this.SquadList(c)?.Length ?? MaxSquad })
                .Where(c => c.Count < MaxSquad)
                .OrderBy(c => c.Count)
                .Select(c => (ClubKey?)c.Club)
                .FirstOrDefault();

        private void AddToSquadList(ClubKey club, int player)
        {
            uint record = this.ClubAddress(club).Value;
            int count = this.SquadList(club).Length;
            // Number first, count last: until then the game doesn't see the new entry.
            this.memory.Write(record + A3Addresses.SquadPlayers + (uint)(count * 2), BitConverter.GetBytes((ushort)player));
            this.memory.Write(record + A3Addresses.SquadCount, BitConverter.GetBytes((short)(count + 1)));
        }
    }
}
