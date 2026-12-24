namespace A3_Trainer.Model
{
    /// <summary>
    /// Values to set for every player of a squad at once; a null field leaves the players' own values alone.
    /// </summary>
    internal sealed class TeamValues
    {
        /// <summary>Strength (1 to Tables.MaxStrength).</summary>
        internal int? Strength { get; set; }
        /// <summary>Talent, 0 (riesig) to 4 (keins).</summary>
        internal int? Talent { get; set; }
        /// <summary>The record's form value, 0 to Tables.MaxFormBase.</summary>
        internal int? FormBase { get; set; }
        /// <summary>Age in years on the game's current date; the birth year follows from it, day and month stay.</summary>
        internal int? Age { get; set; }
        /// <summary>Year the contract runs to (30.6.).</summary>
        internal int? ContractEndYear { get; set; }
        /// <summary>Condition in hundredths.</summary>
        internal int? Condition { get; set; }
        /// <summary>Freshness in hundredths.</summary>
        internal int? Freshness { get; set; }
        /// <summary>Years in the current club on the game's current date; the day the player joined follows from it.</summary>
        internal int? YearsAtClub { get; set; }

        /// <summary>Whether a field needs the game's current date.</summary>
        internal bool NeedsToday => this.Age.HasValue || this.YearsAtClub.HasValue;

        /// <summary>Whether no field is set.</summary>
        internal bool IsEmpty =>
            !this.Strength.HasValue && !this.Talent.HasValue && !this.FormBase.HasValue && !this.Age.HasValue &&
            !this.ContractEndYear.HasValue && !this.Condition.HasValue && !this.Freshness.HasValue && !this.YearsAtClub.HasValue;

        /// <summary>
        /// Writes the set fields into <paramref name="player"/>; the age needs <paramref name="today"/> and a valid
        /// birth date, otherwise the birth date stays; the years in the club need it and a club in the record.
        /// </summary>
        internal void ApplyTo(Player player, GameDate? today)
        {
            if (this.Strength.HasValue)
                player.Strength = this.Strength.Value;
            if (this.Talent.HasValue)
                player.Talent = this.Talent.Value;
            if (this.FormBase.HasValue)
                player.FormBase = this.FormBase.Value;
            if (this.ContractEndYear.HasValue)
                player.ContractEndYear = this.ContractEndYear.Value;
            if (this.Condition.HasValue)
                player.Condition = this.Condition.Value;
            if (this.Freshness.HasValue)
                player.Freshness = this.Freshness.Value;
            if (this.Age.HasValue && today.HasValue && player.BirthDate.IsValid)
                player.BirthDate = BirthDateForAge(player.BirthDate, this.Age.Value, today.Value);
            if (this.YearsAtClub.HasValue && today.HasValue && player.Stations > 0)
                player.JoinedClub = YearsBefore(today.Value, this.YearsAtClub.Value);
        }

        /// <summary><paramref name="today"/> <paramref name="years"/> years back; a 29 February becomes the 28th.</summary>
        internal static GameDate YearsBefore(GameDate today, int years)
        {
            var date = new GameDate(today.Year - years, today.Month, today.Day);
            return date.Exists ? date : new GameDate(date.Year, date.Month, date.Day - 1);
        }

        /// <summary>
        /// <paramref name="birth"/> moved to the year that makes the player <paramref name="age"/> on
        /// <paramref name="today"/>; a 29 February that doesn't exist in that year becomes the 28th.
        /// </summary>
        internal static GameDate BirthDateForAge(GameDate birth, int age, GameDate today)
        {
            bool hadBirthday = today.Month > birth.Month || (today.Month == birth.Month && today.Day >= birth.Day);
            int year = today.Year - age - (hadBirthday ? 0 : 1);
            var moved = new GameDate(year, birth.Month, birth.Day);
            return moved.Exists ? moved : new GameDate(year, birth.Month, birth.Day - 1);
        }
    }
}
