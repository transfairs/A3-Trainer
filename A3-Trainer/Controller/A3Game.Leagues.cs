using A3_Trainer.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace A3_Trainer.Controller
{
    /// <summary>A club that can rise from below at the season end.</summary>
    internal sealed class PromotionCandidate
    {
        /// <summary>The club.</summary>
        internal ClubKey Club { get; set; }
        /// <summary>Its number in the club array (what LeagueWishes keys the wishes by).</summary>
        internal int ArrayNumber { get; set; }
        /// <summary>"Nord", "Süd" or empty.</summary>
        internal string Region { get; set; } = "";
    }

    /// <summary>The simple table of a country whose leagues the game doesn't play.</summary>
    internal sealed class SimpleTable
    {
        /// <summary>The country.</summary>
        internal int Country { get; set; }
        /// <summary>Rounds played this season.</summary>
        internal int Rounds { get; set; }
        /// <summary>Points of the clubs 0-7 of the country.</summary>
        internal int[] Points { get; set; } = new int[0];
    }

    /// <remarks>The leagues' season end: candidates for promotion and the simple tables (LeagueCode).</remarks>
    internal sealed partial class A3Game
    {
        // Countries with their own handling of promotion that LeagueWishes doesn't steer: as main country (England,
        // France, Italy), or by table (0x18, 0x3B).
        private static readonly int[] OwnPromotionAsMain = { 0x10, 0x14, 0x1C };
        private static readonly int[] OwnPromotion = { 0x18, 0x3B };

        /// <summary>The countries whose leagues the game plays (main country first) where the trainer can choose who rises.</summary>
        internal List<int> PromotionCountries()
        {
            List<int> countries = this.PlayedCountries();
            int main = countries[0];
            return countries.Where(c => c > 0 && c < LeagueCode.CountryCount && !OwnPromotion.Contains(c) && !(c == main && OwnPromotionAsMain.Contains(c)))
                .Distinct().ToList();
        }

        /// <summary>The main country and the side countries, the countries whose leagues the game plays.</summary>
        internal List<int> PlayedCountries()
        {
            int sides = Math.Min(Math.Max(this.ReadUInt16(LeagueCode.SideCountryCount), 0), 8);
            var countries = new List<int> { this.ReadUInt16(LeagueCode.MainCountry) };
            countries.AddRange(Enumerable.Range(0, sides).Select(i => this.ReadUInt16(LeagueCode.SideCountries + (uint)(i * 2))));
            return countries;
        }

        /// <summary>
        /// The clubs of <paramref name="country"/> the game picks from at random to rise: Germany as main country
        /// the clubs below the Regionalligen (amateur teams only if their club plays in the top two leagues) by region,
        /// a country with one league and Spain as main country the clubs in none, otherwise the second league's clubs.
        /// </summary>
        internal List<PromotionCandidate> PromotionCandidates(int country)
        {
            int baseNumber = this.ReadUInt16(A3Addresses.ClubIndexTable + (uint)(country * 2));
            var result = new List<PromotionCandidate>();
            bool main = this.ReadUInt16(LeagueCode.MainCountry) == country;
            bool germany = country == LeagueCode.Germany && main;
            if (germany || (country == LeagueCode.Spain && main) || this.ReadUInt16(LeagueCode.LeagueCounts + (uint)(country * 2)) == 1)
            {
                int clubs = Math.Min(this.ReadUInt16(LeagueCode.ClubCounts + (uint)(country * 2)), 255);
                for (int number = 0; number < clubs; number++)
                {
                    uint record = A3Addresses.ClubArray + (uint)((baseNumber + number) * A3Addresses.ClubSize);
                    if (this.ReadByte(record + ManagerMoveCode.ClubLeague) < 10)
                        continue;
                    int parent = this.ReadByte(record + ManagerMoveCode.ClubParent);
                    if (germany && parent != 0xFF &&
                        this.ReadByte(A3Addresses.ClubArray + (uint)((baseNumber + parent) * A3Addresses.ClubSize) + ManagerMoveCode.ClubLeague) >= 2)
                        continue;
                    bool south = (this.ReadByte(record + LeagueCode.ClubRegion) & 2) != 0;
                    result.Add(new PromotionCandidate { Club = new ClubKey(country, number), ArrayNumber = baseNumber + number, Region = germany ? (south ? "Süd" : "Nord") : "" });
                }
                return result;
            }
            uint league = LeagueCode.Leagues + (uint)((this.ReadUInt16(LeagueCode.FirstLeague + (uint)(country * 2)) + 1) * LeagueCode.LeagueSize);
            int count = Math.Min(Math.Max(this.ReadUInt16(league), 0), 24);
            for (int i = 0; i < count; i++)
            {
                int number = this.ReadUInt16(league + LeagueCode.LeagueClubs + (uint)(i * 2));
                result.Add(new PromotionCandidate { Club = new ClubKey(country, number), ArrayNumber = baseNumber + number });
            }
            return result;
        }

        /// <summary>The countries with a simple table and European cup places.</summary>
        internal List<SimpleTable> SimpleTables()
        {
            byte[] kinds = this.memory.Read(ManagerMoveCode.CountryKinds, LeagueCode.CountryCount);
            byte[] places = this.memory.Read(LeagueCode.EuropeanPlaces, LeagueCode.CountryCount);
            var tables = new List<SimpleTable>();
            for (int country = 1; kinds != null && places != null && country < LeagueCode.CountryCount; country++)
            {
                if (kinds[country] != 2 || places[country] == 0)
                    continue;
                byte[] entry = this.memory.Read(LeagueCode.SimpleTables + (uint)(country * LeagueCode.SimpleTableSize), LeagueCode.SimpleTableSize);
                if (entry == null || BitConverter.ToUInt16(entry, 0) != country)
                    continue;
                tables.Add(new SimpleTable
                {
                    Country = country,
                    Rounds = BitConverter.ToInt16(entry, LeagueCode.SimpleTableRounds),
                    Points = entry.Skip(LeagueCode.SimpleTablePoints).Take(LeagueCode.SimpleTableClubs).Select(b => (int)b).ToArray(),
                });
            }
            return tables;
        }
    }
}
