using A3_Trainer.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace A3_Trainer.Controller
{
    /// <remarks>The cups: this season's finals and the clubs that can play them (CupCode).</remarks>
    internal sealed partial class A3Game
    {
        /// <summary>The finals of the European cups and of every country whose leagues the game plays, main country first.</summary>
        internal List<CupFinal> CupFinals()
        {
            byte[] day = this.memory.Read(CupCode.SeasonDay, 2);
            if (day == null)
                return new List<CupFinal>();
            bool european = BitConverter.ToInt16(day, 0) >= CupCode.FinalsDay;
            var finals = new List<CupFinal>
            {
                new CupFinal { Kind = CupKind.ChampionsLeague, Teams = european ? this.MatchTeams(CupCode.ChampionsLeagueFinal) : null },
                new CupFinal { Kind = CupKind.Uefa, Teams = european ? this.MatchTeams(CupCode.UefaFinal) : null },
            };
            foreach (int country in this.PlayedCountries().Where(c => c > 0 && c < LeagueCode.CountryCount).Distinct())
            {
                int index = this.ReadByte(CupCode.CountryIndex + (uint)country);
                uint cup = CupCode.Cups + (uint)(index * CupCode.CupSize);
                if (index >= CupCode.CupCount || this.ReadUInt16(cup + CupCode.CupCountry) != country)
                    continue;
                uint match = this.ReadUInt32(CupCode.FinalMatch + (uint)(this.ReadUInt16(cup + CupCode.CupFormat) * CupCode.FormatSize));
                bool drawn = this.ReadUInt16(cup + CupCode.CupRound) == CupCode.FinalRound;
                finals.Add(new CupFinal
                {
                    Kind = CupKind.Domestic,
                    Country = country,
                    Teams = drawn ? this.MatchTeams(cup + CupCode.CupMatches + match * CupCode.MatchSize) : null,
                });
            }
            return finals;
        }

        private ClubKey[] MatchTeams(uint match)
        {
            byte[] teams = this.memory.Read(match, 2 * CupCode.TeamSize);
            return teams == null || teams[0] == 0 || teams[CupCode.TeamSize] == 0 ? null
                : new[] { 0, CupCode.TeamSize }.Select(at => new ClubKey(teams[at], BitConverter.ToUInt16(teams, at + 2))).ToArray();
        }

        /// <summary>The countries whose clubs can reach a European final: those with played leagues or with European places.</summary>
        internal List<int> EuropeanCountries() =>
            this.PlayedCountries().Where(c => c > 0 && c < LeagueCode.CountryCount).Concat(this.SimpleTables().Select(t => t.Country)).Distinct().ToList();

        /// <summary>
        /// The clubs of <paramref name="country"/> for a final: of a country with a simple table all of them, otherwise
        /// those in the played leagues, for a European final without amateur teams.
        /// </summary>
        internal List<ClubKey> CupClubs(int country, bool european)
        {
            if (this.ReadByte(ManagerMoveCode.CountryKinds + (uint)country) != 1)
                return Enumerable.Range(0, LeagueCode.SimpleTableClubs)
                    .Select(n => new ClubKey(country, n)).Where(key => this.ClubAddress(key).HasValue).ToList();
            int count = Math.Min(this.ReadUInt16(LeagueCode.ClubCounts + (uint)(country * 2)), 255);
            return Enumerable.Range(0, count).Select(n => new ClubKey(country, n)).Where(key =>
            {
                uint? record = this.ClubAddress(key);
                return record.HasValue && this.ReadByte(record.Value + ManagerMoveCode.ClubLeague) < 10 &&
                    !(european && this.ReadByte(record.Value + ManagerMoveCode.ClubParent) != 0xFF);
            }).ToList();
        }

        /// <summary>The club as the game notes it in a match, or null if there is no such club.</summary>
        internal byte[] CupTeam(ClubKey key)
        {
            uint? record = this.ClubAddress(key);
            if (!record.HasValue)
                return null;
            var league = (byte)this.ReadByte(record.Value + ManagerMoveCode.ClubLeague);
            return new[] { (byte)key.Country, league, (byte)key.Number, (byte)(key.Number >> 8) };
        }
    }
}
