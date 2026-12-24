using A3_Trainer.Model;
using System;
using System.Collections.Generic;

namespace A3_Trainer.Controller
{
    /// <remarks>The league TV money per league (A3Addresses.TvMoneyFactors).</remarks>
    internal sealed partial class A3Game
    {
        /// <summary>The DM per factor point of the TV money table.</summary>
        internal int TvMoneyUnit()
        {
            byte[] unit = this.memory.Read(A3Addresses.TvMoneyUnit, 4);
            return unit == null ? 0 : BitConverter.ToInt32(unit, 0);
        }

        /// <summary>The TV money of every league in the game's table, or an empty list if it can't be read.</summary>
        internal List<TvLeague> ReadTvMoney()
        {
            byte[] table = this.memory.Read(A3Addresses.TvMoneyFactors, A3Addresses.TvMoneySlots * 4);
            if (table == null)
                return new List<TvLeague>();
            List<TvLeague> leagues = TvLeague.All();
            foreach (TvLeague league in leagues)
                league.Factor = BitConverter.ToInt32(table, league.Slot * 4);
            return leagues;
        }

        /// <summary>Writes the factors of <paramref name="leagues"/> into the game's table (from the next season on).</summary>
        internal void WriteTvMoney(IEnumerable<TvLeague> leagues)
        {
            foreach (TvLeague league in leagues)
                this.memory.Write(A3Addresses.TvMoneyFactors + (uint)(league.Slot * 4), BitConverter.GetBytes(league.Factor));
        }

        /// <summary>
        /// Writes the changed factors and, with <paramref name="runningSeason"/>, gives the clubs of the played leagues
        /// their league's amount for the running season as well (plan and booking, so the bank balance follows).
        /// </summary>
        internal void SaveTvMoney(List<TvLeague> original, List<TvLeague> edited, bool runningSeason)
        {
            var changed = new List<TvLeague>();
            for (int i = 0; i < edited.Count && i < original.Count; i++)
                if (edited[i].Factor != original[i].Factor)
                    changed.Add(edited[i]);
            this.WriteTvMoney(changed);
            if (!runningSeason)
                return;

            int unit = this.TvMoneyUnit();
            foreach (int country in this.PlayedCountries())
            {
                if (country <= 0 || country >= LeagueCode.CountryCount)
                    continue;
                int first = this.ReadUInt16(A3Addresses.ClubIndexTable + (uint)(country * 2));
                int clubs = Math.Min(this.ReadUInt16(LeagueCode.ClubCounts + (uint)(country * 2)), 255);
                for (int number = 0; number < clubs; number++)
                {
                    int level = this.ReadByte(A3Addresses.ClubArray + (uint)((first + number) * A3Addresses.ClubSize) + ManagerMoveCode.ClubLeague);
                    TvLeague league = edited.Find(l => l.Country == country && l.Level == level);
                    if (league == null)
                        continue;
                    byte[] money = BitConverter.GetBytes(league.Factor * unit);
                    foreach (uint block in this.FinanceBlocks(new ClubKey(country, number)))
                    {
                        this.memory.Write(block + A3Addresses.ClubTvMoneyPlan, money);
                        this.memory.Write(block + A3Addresses.ClubTvMoney, money);
                    }
                }
            }
        }
    }
}
