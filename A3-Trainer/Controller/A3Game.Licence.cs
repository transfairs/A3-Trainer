using A3_Trainer.Model;
using System;
using System.Collections.Generic;

namespace A3_Trainer.Controller
{
    /// <summary>What the licence of the German clubs depends on (FUN_006941C5).</summary>
    internal static class LicenceCode
    {
        /// <summary>Germany, the only country whose clubs need a licence.</summary>
        internal const byte Country = 14;
        /// <summary>The club copy's league level (byte) and financial power (word).</summary>
        internal const int ClubCopyLeague = 0x105, ClubCopyFinancialPower = 0x11E0;
        /// <summary>Leagues with licences: the two Bundesligen and the four Regionalligen.</summary>
        internal const int Leagues = 6;

        /// <summary>The season of the career, 1 for the first (word).</summary>
        internal const uint Season = 0x00B5CBC8;
        /// <summary>The game's limits in DM (ints): safe and without licence for the first, second and lower leagues.</summary>
        internal static readonly uint[] Safe = { 0x00A3B2CC, 0x00A3B2E4, 0x00A3B330 };
        internal static readonly uint[] None = { 0x00A3B2BC, 0x00A3B2CC, 0x00A3B2F4 };
        /// <summary>Debts from which agreed transfers count as well (FUN_006946AC), per level.</summary>
        internal static readonly uint[] Trouble = { 0x00A3B2CC, 0x00A3B2E4, 0x00A3B308 };
        /// <summary>The money step of the chance, and the first season's exception for clubs starting in debt.</summary>
        internal const uint Step = 0x00A3B37C, FirstSeasonDebts = 0x00A3B2D0;

        /// <summary>
        /// The agreed transfers: word count, from +4 per transfer {word player, 2 bytes, seller {byte country, byte, word
        /// number}, buyer likewise, dword fee, ..., byte loan at +0x25}.
        /// </summary>
        internal const uint AgreedTransfers = 0x01BE0B40;
        internal const int AgreedSize = 0x28;
        internal const int AgreedMax = 100;

        /// <summary>Two costs of the season as levels (signed bytes in the finances) with the tables of their prices (shorts).</summary>
        internal const int FirstCost = 0x3D1, SecondCost = 0x3D2;
        internal const uint FirstPrices = 0x0089E450, SecondPrices = 0x0089E458;

        /// <summary>The season's bookings in the finances (offsets of ints) that make up the wealth (FUN_00621F50), in and out.</summary>
        internal static readonly int[] Income = { 0xC0, 0x20, 0x24, 0x28, 0x2C, 0x30, 0x34, 0x38, 0x3C, 0x40, 0xE4, 0xE8, 0xEC, 0xFC, 0x48, 0xD0, 0x7C, 0x88, 0xB4, 0x44, 0xBC, 0x104, 0x88 };
        internal static readonly int[] Expenses = { 0xF8, 0xE0, 0x70, 0x74, 0x78, 0x80, 0x84, 0xA0, 0x8C, 0x90, 0x94, 0x98, 0x9C, 0xA8, 0xB0, 0xB8, 0x100, 0xA4 };
        /// <summary>Expenses kept as 64-bit numbers.</summary>
        internal static readonly int[] LongExpenses = { 0xC8, 0xD8 };
        internal const int FinancesSize = 0x3E8;
    }

    /// <remarks>The licences of the German clubs.</remarks>
    internal sealed partial class A3Game
    {
        /// <summary>The game's own debt limits for the first, second and lower leagues.</summary>
        internal LicenceLimit[] GameLicenceLimits()
        {
            var limits = new LicenceLimit[LicenceRules.Levels];
            for (int level = 0; level < limits.Length; level++)
                limits[level] = new LicenceLimit { Safe = (int)this.ReadUInt32(LicenceCode.Safe[level]), None = (int)this.ReadUInt32(LicenceCode.None[level]) };
            return limits;
        }

        /// <summary>
        /// How every German club of the licensed leagues stands for its licence, with <paramref name="own"/> limits or
        /// the game's for null, by league and name.
        /// </summary>
        internal List<LicenceOutlook> ReadLicenceOutlook(LicenceLimit[] own)
        {
            var result = new List<LicenceOutlook>();
            int unit = (int)this.ReadUInt32(LicenceCode.Step);
            if (unit <= 0)
                return result;
            LicenceLimit[] limits = own ?? this.GameLicenceLimits();
            int[] indices = this.ReadInvestmentIndices();
            byte[] agreed = this.memory.Read(LicenceCode.AgreedTransfers, 4 + LicenceCode.AgreedMax * LicenceCode.AgreedSize);
            bool firstSeason = this.ReadUInt16(LicenceCode.Season) == 1;
            long firstSeasonDebts = this.ReadUInt32(LicenceCode.FirstSeasonDebts);
            foreach (ClubKey key in this.ReadClubs())
            {
                if (key.Country != LicenceCode.Country)
                    continue;
                uint record = this.ClubAddress(key).Value;
                int level = this.ReadByte(record + ManagerMoveCode.ClubLeague);
                if (level >= LicenceCode.Leagues)
                    continue;
                int group = Math.Min(level, LicenceRules.Levels - 1);
                long wealth = this.Wealth(key, indices, out long start);
                if (wealth <= -(long)this.ReadUInt32(LicenceCode.Trouble[group]))
                    wealth += AgreedFees(agreed, key);
                var club = new LicenceOutlook.Circumstances
                {
                    FanCrowd = this.ReadByte(record + A3Addresses.ClubFanCrowd),
                    FinancialPower = this.ReadByte(record + A3Addresses.ClubFinancialPower),
                    Computer = this.ReadByte(record + A3Addresses.ClubHumanTrainer) == 0,
                    FirstSeason = firstSeason,
                    StartWealth = start,
                    FirstSeasonDebts = firstSeasonDebts,
                };
                result.Add(new LicenceOutlook
                {
                    Key = key,
                    Name = this.ClubName(key),
                    Level = level,
                    Wealth = wealth,
                    Chance = own != null ? limits[group].Chance(wealth) : LicenceOutlook.GameChance(level, wealth, limits[group], unit, club),
                    Margin = wealth + limits[group].Safe,
                });
            }
            result.Sort((a, b) => a.Level != b.Level ? a.Level.CompareTo(b.Level) : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
            return result;
        }

        /// <summary>The club's money less its loans plus its investments in DM, as FUN_00621EAC works it out, and what it was at the start of the season.</summary>
        internal long Wealth(ClubKey key, int[] investmentIndices, out long start)
        {
            start = 0;
            List<uint> blocks = this.FinanceBlocks(key);
            byte[] finances = blocks.Count > 0 ? this.memory.Read(blocks[0] + A3Addresses.ClubSeasonStartMoney, LicenceCode.FinancesSize) : null;
            if (finances == null)
                return 0;
            start = BitConverter.ToInt64(finances, 0);
            long wealth = start;
            foreach (int offset in LicenceCode.Income)
                wealth += BitConverter.ToInt32(finances, offset);
            foreach (int offset in LicenceCode.Expenses)
                wealth -= BitConverter.ToInt32(finances, offset);
            foreach (int offset in LicenceCode.LongExpenses)
                wealth -= BitConverter.ToInt64(finances, offset);
            wealth -= this.Price(LicenceCode.FirstPrices, finances[LicenceCode.FirstCost]) * this.TvMoneyUnit();
            wealth -= this.Price(LicenceCode.SecondPrices, finances[LicenceCode.SecondCost]) * this.ReadUInt32(LicenceCode.Step);
            foreach (long loan in this.RunningLoans(blocks[0]))
                wealth -= loan;
            foreach (Investment investment in this.ReadInvestments(key))
                wealth += investment.ValueAt(investmentIndices[investment.Partner]);
            return wealth;
        }

        private long Price(uint table, byte level) => (short)this.ReadUInt16(unchecked((uint)(table + (sbyte)level * 2)));

        // The fees of the club's agreed sales and purchases; the game adds both.
        private static long AgreedFees(byte[] agreed, ClubKey club)
        {
            long sum = 0;
            int count = agreed == null ? 0 : Math.Min((int)BitConverter.ToInt16(agreed, 0), LicenceCode.AgreedMax);
            for (int i = 0; i < count; i++)
            {
                int at = 4 + i * LicenceCode.AgreedSize;
                bool Is(int side) => agreed[at + side] == club.Country && BitConverter.ToInt16(agreed, at + side + 2) == club.Number;
                if (BitConverter.ToInt16(agreed, at) != 0 && (Is(4) || (Is(8) && agreed[at + 0x25] == 0)))
                    sum += BitConverter.ToUInt32(agreed, at + 0xC);
            }
            return sum;
        }
    }
}
