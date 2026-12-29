namespace A3_Trainer.Model
{
    /// <summary>A kind of building for the club grounds and what the game asks for it.</summary>
    internal sealed class BuildingType
    {
        /// <summary>The game's number of the building.</summary>
        internal int Id { get; set; }
        /// <summary>Name as the game shows it.</summary>
        internal string Name { get; set; } = "";
        /// <summary>Price in DM.</summary>
        internal int Price { get; set; }
        /// <summary>Construction time in weeks (0-255).</summary>
        internal int Weeks { get; set; }

        /// <summary>An independent copy to edit.</summary>
        internal BuildingType Clone() => (BuildingType)this.MemberwiseClone();
    }

    /// <summary>A building on a club's grounds.</summary>
    internal sealed class Building
    {
        /// <summary>Its entry in the club's list of objects.</summary>
        internal int Slot { get; set; }
        /// <summary>The kind of building.</summary>
        internal int Type { get; set; }
        /// <summary>Name as the game shows it.</summary>
        internal string Name { get; set; } = "";
        /// <summary>Weeks until it is finished; 0 = finished.</summary>
        internal int WeeksLeft { get; set; }
    }

    /// <summary>What stands on a club's grounds.</summary>
    internal sealed class ClubGrounds
    {
        /// <summary>The club.</summary>
        internal ClubKey Key { get; set; }
        /// <summary>Whether the game keeps a map of the grounds, which only a few clubs have; without one there are no buildings.</summary>
        internal bool HasMap { get; set; }
        /// <summary>Whether the club has a finished boarding school.</summary>
        internal bool BoardingSchool { get; set; }
        /// <summary>The buildings, finished or not (no paths, plants and other decoration).</summary>
        internal System.Collections.Generic.List<Building> Buildings { get; set; } = new System.Collections.Generic.List<Building>();
    }
}
