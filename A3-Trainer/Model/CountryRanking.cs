using System;

namespace A3_Trainer.Model
{
    /// <summary>A country's entry in the five-year ranking of the European cups (5-Jahreswertung).</summary>
    internal sealed class CountryRanking
    {
        /// <summary>Seasons the total counts.</summary>
        internal const int Seasons = 5;

        /// <summary>The country number.</summary>
        internal int Country { get; set; }
        /// <summary>The bytes of the entry as the game holds them; the trainer changes only the points in them.</summary>
        internal byte[] Data { get; set; } = new byte[Controller.A3Addresses.CountryRankingSize];

        /// <summary>The total the game ranks by.</summary>
        internal float Total
        {
            get => BitConverter.ToSingle(this.Data, TotalOffset);
            set => BitConverter.GetBytes(value).CopyTo(this.Data, TotalOffset);
        }

        /// <summary>Points of a finished season, 0 the oldest to 4 the last one.</summary>
        internal float Season(int season) => BitConverter.ToSingle(this.Data, SeasonOffset(season));

        /// <summary>Sets the points of a finished season (0 the oldest to 4 the last one).</summary>
        internal void SetSeason(int season, float points) => BitConverter.GetBytes(points).CopyTo(this.Data, SeasonOffset(season));

        /// <summary>Points of the running season so far.</summary>
        internal float Current
        {
            get => BitConverter.ToSingle(this.Data, CurrentOffset);
            set => BitConverter.GetBytes(value).CopyTo(this.Data, CurrentOffset);
        }

        /// <summary>Whether the points differ from <paramref name="other"/>'s.</summary>
        internal bool PointsDiffer(CountryRanking other)
        {
            for (int season = 0; season < Seasons; season++)
                if (this.Season(season) != other.Season(season))
                    return true;
            return this.Current != other.Current;
        }

        /// <summary>The sum of the five finished seasons, which the game makes the total at the season end.</summary>
        internal float SeasonSum()
        {
            float sum = 0;
            for (int season = 0; season < Seasons; season++)
                sum += this.Season(season);
            return sum;
        }

        /// <summary>
        /// Moves the total by what the five seasons changed against <paramref name="was"/>. Until a career's first season
        /// end the game's total also counts the season that drops out then, so it is moved rather than summed anew.
        /// </summary>
        internal void UpdateTotal(CountryRanking was) => this.Total = was.Total + this.SeasonSum() - was.SeasonSum();

        /// <summary>A copy to edit.</summary>
        internal CountryRanking Clone() => new CountryRanking { Country = this.Country, Data = (byte[])this.Data.Clone() };

        // {word country, word, float total, float the season that dropped out, floats of the five seasons, float running season}
        private const int TotalOffset = 4;
        private const int CurrentOffset = 0x20;
        private static int SeasonOffset(int season) => 0x0C + season * 4;
    }
}
