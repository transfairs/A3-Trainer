using A3_Trainer.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace A3_Trainer.Controller
{
    /// <summary>Where the game keeps the kinds of buildings and the grounds of the clubs.</summary>
    internal static class BuildingAddress
    {
        // --- Kinds of buildings (FUN_007BBA37): made once when the game starts; Ready is 1 from then on.
        internal const uint Ready = 0x00A2DAE4;          // dword
        internal const uint Types = 0x01C8C368;          // pointer per building number
        internal const uint TypeCount = 0x01CB8758;      // dword
        internal const int TypeSlots = 101;
        internal const int TypeName = 0x05;
        internal const int TypeNameSize = 0x40;
        internal const int TypeAssetValue = 0x54;        // int, DM: what a finished one counts for in the club's value
        internal const int TypePrice = 0x68;             // int, DM; demolition costs a twentieth
        internal const int TypeWeeks = 0x4E8;            // byte

        // --- Grounds: maps for up to ten clubs, found by club (FUN_0057E590 moves them around).
        internal const uint Maps = 0x008EF358;           // per map: byte country (0 = free), word club number at +2
        internal const int MapCount = 10;
        internal const uint MapData = 0x008EF3A0;
        internal const int MapSize = 0x1FD88;
        internal const int Objects = 10000;              // at the start of a map: Objects entries of ObjectSize bytes
        internal const int ObjectSize = 8;
        internal const int ObjectBought = 5;             // byte, 0 = only planned
        internal const int ObjectUsed = 6;               // byte
        internal const int ObjectWeeks = 7;              // byte, counted down every week by FUN_007BD91B; 0 = finished

        // --- Club record: dword, one bit per finished building with an effect. For clubs with a map FUN_007BD91B
        // sets it anew from the map every week.
        internal const int ClubFlags = 0x95C;
        internal const int BoardingSchoolFlag = 0x02;    // FUN_0069F177
    }

    /// <remarks>Prices of buildings and the grounds of the clubs.</remarks>
    internal sealed partial class A3Game
    {
        // Paths, plants, building-site props and stadium parts: nothing that is ordered as a building.
        private static bool IsBuilding(int id) =>
            id >= 0 && id <= 68 && !new[] { 2, 3, 5, 6, 22, 32, 33, 39, 51, 56, 58, 66, 67 }.Contains(id);

        /// <summary>The kinds of buildings with their prices and construction times, or an empty list before the game has made them.</summary>
        internal List<BuildingType> ReadBuildingTypes()
        {
            var types = new List<BuildingType>();
            for (int id = 0; id < this.BuildingTypeCount(); id++)
            {
                uint type = IsBuilding(id) ? this.BuildingTypeAddress(id) : 0;
                byte[] price = type != 0 ? this.memory.Read(type + BuildingAddress.TypePrice, 4) : null;
                if (price != null)
                    types.Add(new BuildingType
                    {
                        Id = id,
                        Name = this.ReadString(type + BuildingAddress.TypeName, BuildingAddress.TypeNameSize),
                        Price = BitConverter.ToInt32(price, 0),
                        Weeks = this.ReadByte(type + BuildingAddress.TypeWeeks),
                    });
            }
            return types;
        }

        /// <summary>Sets price and construction time of the given kinds; the asset value follows the price as in the game's own table.</summary>
        internal void WriteBuildingTypes(IEnumerable<BuildingType> types)
        {
            int count = this.BuildingTypeCount();
            foreach (BuildingType type in types.Where(t => t.Id < count))
            {
                uint address = this.BuildingTypeAddress(type.Id);
                if (address == 0)
                    continue;
                this.memory.Write(address + BuildingAddress.TypePrice, BitConverter.GetBytes(type.Price));
                this.memory.Write(address + BuildingAddress.TypeAssetValue, BitConverter.GetBytes(type.Price));
                this.memory.Write(address + BuildingAddress.TypeWeeks, new[] { (byte)type.Weeks });
            }
        }

        private int BuildingTypeCount() =>
            this.ReadUInt32(BuildingAddress.Ready) == 1 ? (int)Math.Min(this.ReadUInt32(BuildingAddress.TypeCount), BuildingAddress.TypeSlots) : 0;

        private uint BuildingTypeAddress(int id) => this.ReadUInt32(BuildingAddress.Types + (uint)(id * 4));

        /// <summary>The buildings on the club's grounds, or null if the key names no club.</summary>
        internal ClubGrounds ReadGrounds(ClubKey key)
        {
            uint? club = this.ClubAddress(key);
            if (!club.HasValue)
                return null;
            uint? map = this.GroundsMap(key);
            var grounds = new ClubGrounds
            {
                Key = key,
                HasMap = map.HasValue,
                BoardingSchool = (this.ReadUInt32(club.Value + BuildingAddress.ClubFlags) & BuildingAddress.BoardingSchoolFlag) != 0,
            };
            byte[] objects = map.HasValue ? this.memory.Read(map.Value, BuildingAddress.Objects * BuildingAddress.ObjectSize) : null;
            if (objects == null)
                return grounds;
            for (int slot = 0; slot < BuildingAddress.Objects; slot++)
            {
                int at = slot * BuildingAddress.ObjectSize;
                int type = BitConverter.ToInt16(objects, at);
                if (objects[at + BuildingAddress.ObjectUsed] == 0 || objects[at + BuildingAddress.ObjectBought] == 0 || !IsBuilding(type))
                    continue;
                uint address = this.BuildingTypeAddress(type);
                grounds.Buildings.Add(new Building
                {
                    Slot = slot,
                    Type = type,
                    Name = address != 0 ? this.ReadString(address + BuildingAddress.TypeName, BuildingAddress.TypeNameSize) : "",
                    WeeksLeft = objects[at + BuildingAddress.ObjectWeeks],
                });
            }
            return grounds;
        }

        /// <summary>
        /// Leaves <paramref name="building"/> one week to go, so that the game itself finishes it, with its message, when
        /// it counts the next week. Returns false if it isn't under construction any more or the game has moved the map.
        /// </summary>
        internal bool FinishBuilding(ClubKey key, Building building)
        {
            uint? map = this.GroundsMap(key);
            if (!map.HasValue)
                return false;
            uint at = map.Value + (uint)(building.Slot * BuildingAddress.ObjectSize);
            byte[] now = this.memory.Read(at, BuildingAddress.ObjectSize);
            if (now == null || BitConverter.ToInt16(now, 0) != building.Type || now[BuildingAddress.ObjectUsed] == 0 || now[BuildingAddress.ObjectWeeks] == 0)
                return false;
            this.memory.Write(at + BuildingAddress.ObjectWeeks, new byte[] { 1 });
            return true;
        }

        /// <summary>
        /// Gives a club without a map a boarding school or takes it away. Returns false for a club with a map, whose
        /// buildings decide about it.
        /// </summary>
        internal bool SetBoardingSchool(ClubKey key, bool on)
        {
            uint? club = this.ClubAddress(key);
            if (!club.HasValue || this.GroundsMap(key).HasValue)
                return false;
            uint flags = this.ReadUInt32(club.Value + BuildingAddress.ClubFlags);
            flags = on ? flags | BuildingAddress.BoardingSchoolFlag : flags & ~(uint)BuildingAddress.BoardingSchoolFlag;
            this.memory.Write(club.Value + BuildingAddress.ClubFlags, BitConverter.GetBytes(flags));
            return true;
        }

        private uint? GroundsMap(ClubKey key)
        {
            byte[] maps = this.memory.Read(BuildingAddress.Maps, BuildingAddress.MapCount * 4);
            if (maps == null || key.Country == 0)
                return null;
            for (int i = 0; i < BuildingAddress.MapCount; i++)
                if (maps[i * 4] == key.Country && BitConverter.ToUInt16(maps, i * 4 + 2) == key.Number)
                    return BuildingAddress.MapData + (uint)(i * BuildingAddress.MapSize);
            return null;
        }
    }
}
