using System.Collections.Generic;

namespace A3_Trainer.Model
{
    /// <summary>The league TV money of one league: what each of its clubs gets per season, as a factor of the game's money unit.</summary>
    internal sealed class TvLeague
    {
        /// <summary>The game's country number.</summary>
        internal int Country { get; set; }

        /// <summary>The league level, 0 for the top league.</summary>
        internal int Level { get; set; }

        /// <summary>The league's slot in the game's table.</summary>
        internal int Slot { get; set; }

        /// <summary>The league's name.</summary>
        internal string Name { get; set; } = "";

        /// <summary>The factor; times the money unit it gives the DM per club and season.</summary>
        internal int Factor { get; set; }

        /// <summary>A copy to edit.</summary>
        internal TvLeague Clone() => (TvLeague)this.MemberwiseClone();

        // The countries of the game's table in its order, each with its leagues from the top. The table's last slot
        // belongs to no country.
        private static readonly KeyValuePair<int, string[]>[] Countries =
        {
            new KeyValuePair<int, string[]>(14, new[] { "1. Bundesliga", "2. Bundesliga", "Regionalliga Nord", "Regionalliga Nordost", "Regionalliga Süd", "Regionalliga West/Südwest" }),
            new KeyValuePair<int, string[]>(16, new[] { "Premier League", "Division One", "Division Two", "Division Three" }),
            new KeyValuePair<int, string[]>(20, new[] { "Division 1", "Division 2" }),
            new KeyValuePair<int, string[]>(28, new[] { "Serie A", "Serie B" }),
            new KeyValuePair<int, string[]>(63, new[] { "Primera División", "Segunda División" }),
            new KeyValuePair<int, string[]>(51, new[] { "1. Liga" }),
            new KeyValuePair<int, string[]>(24, new[] { "1. Liga" }),
            new KeyValuePair<int, string[]>(47, new[] { "1. Liga" }),
            new KeyValuePair<int, string[]>(57, new[] { "1. Liga" }),
            new KeyValuePair<int, string[]>(59, new[] { "1. Liga" }),
            new KeyValuePair<int, string[]>(67, new[] { "1. Liga" }),
        };

        /// <summary>Every league of the game's table, in its order, without factors.</summary>
        internal static List<TvLeague> All()
        {
            var leagues = new List<TvLeague>();
            foreach (KeyValuePair<int, string[]> country in Countries)
                for (int level = 0; level < country.Value.Length; level++)
                    leagues.Add(new TvLeague { Country = country.Key, Level = level, Slot = leagues.Count, Name = country.Value[level] });
            return leagues;
        }
    }
}
