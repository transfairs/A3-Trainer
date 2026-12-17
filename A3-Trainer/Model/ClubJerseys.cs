using System;

namespace A3_Trainer.Model
{
    /// <summary>
    /// A club's two jersey sets as the game stores them, four bytes per set: pattern and shirt colour, shorts colour,
    /// ringed socks and socks colour, stripe colour. Colours index <see cref="Tables.JerseyColors"/>, patterns
    /// <see cref="Tables.ShirtPatterns"/>.
    /// </summary>
    internal sealed class ClubJerseys
    {
        /// <summary>Bytes per set.</summary>
        internal const int SetSize = 4;
        /// <summary>Bytes of both sets.</summary>
        internal const int Size = 2 * SetSize;
        private const int RingedSocksBit = 0x10;

        private byte[] bytes = new byte[Size];

        /// <summary>The club.</summary>
        internal ClubKey Key { get; set; }

        /// <summary>Both sets as stored, the first set first.</summary>
        internal byte[] Bytes
        {
            get => this.bytes;
            set
            {
                if (value == null || value.Length != Size)
                    throw new ArgumentException($"Jerseys have {Size} bytes.", nameof(value));
                this.bytes = value;
            }
        }

        /// <summary>Index into <see cref="Tables.ShirtPatterns"/> of a set (0 or 1).</summary>
        internal int Pattern(int set) => this.bytes[set * SetSize] >> 4;
        /// <summary>Main shirt colour of a set.</summary>
        internal int ShirtColor(int set) => this.bytes[set * SetSize] & 0x0F;
        /// <summary>Shorts colour of a set.</summary>
        internal int ShortsColor(int set) => this.bytes[set * SetSize + 1];
        /// <summary>Socks colour of a set.</summary>
        internal int SocksColor(int set) => this.bytes[set * SetSize + 2] & 0x0F;
        /// <summary>Whether the socks of a set are ringed in the shorts' colour.</summary>
        internal bool RingedSocks(int set) => (this.bytes[set * SetSize + 2] & RingedSocksBit) != 0;
        /// <summary>Colour of the pattern (stripes, shoulders, ring …) of a set.</summary>
        internal int StripeColor(int set) => this.bytes[set * SetSize + 3];

        /// <summary>Sets every value of a set; the other bits of the socks byte stay.</summary>
        internal void SetSet(int set, int pattern, int shirt, int stripes, int shorts, int socks, bool ringed)
        {
            int at = set * SetSize;
            this.bytes[at] = (byte)(pattern << 4 | shirt & 0x0F);
            this.bytes[at + 1] = (byte)shorts;
            this.bytes[at + 2] = (byte)(this.bytes[at + 2] & 0xE0 | (ringed ? RingedSocksBit : 0) | socks & 0x0F);
            this.bytes[at + 3] = (byte)stripes;
        }

        /// <summary>A copy to edit.</summary>
        internal ClubJerseys Clone() => new ClubJerseys { Key = this.Key, bytes = (byte[])this.bytes.Clone() };
    }
}
