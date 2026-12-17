using AnstossTrainer.Shared;
using System;
using System.Text;

namespace A3_Trainer.Controller
{
    /// <summary>
    /// Makes the game run slower or faster: the game's clock (timeGetTime, which anstoss3.exe and the match
    /// engine activesim.dll take all their timing from) runs at a chosen rate.
    /// </summary>
    /// <remarks>
    /// A stub is placed in the game process and the timeGetTime slots of both import tables point to it. It
    /// calls the real timeGetTime and returns <c>base game time + (real time - base real time) * rate / 1000</c>.
    /// When the rate changes, or the real time since the last base point grows large, it takes the current
    /// times as the new base point, so the game's clock never jumps and the multiplication can't overflow.
    /// Video (VTO.dll) and sound (SSFX.dll) keep the real clock, so they stay in sync with what they play.
    /// The stub stays in place until the game exits; switching back to normal speed only sets the rate to 1000.
    /// That way the game's clock keeps running on from where it is instead of jumping to the real time.
    ///
    /// Stub layout: +0x00 signature, +0x08 requested rate (per mille, written by the trainer), +0x0C rate in use,
    /// +0x10 base real time, +0x14 base game time, +0x18 the real timeGetTime, +0x20 code.
    /// </remarks>
    internal sealed class GameSpeed
    {
        /// <summary>The speeds offered, in per mille of the normal speed.</summary>
        internal static readonly int[] Rates = { 100, 250, 500, 750, 1000, 1500, 2000, 3000, 4000 };

        /// <summary>The normal speed.</summary>
        internal const int Normal = 1000;

        /// <summary>Marks the start of an installed stub, so a trainer started later finds it again.</summary>
        internal static readonly byte[] Signature = Encoding.ASCII.GetBytes("A3SPEED1");
        internal const int RequestedOffset = 0x08;
        internal const int RateOffset = 0x0C;
        internal const int BaseRealOffset = 0x10;
        internal const int BaseGameOffset = 0x14;
        internal const int OriginalOffset = 0x18;
        internal const int CodeOffset = 0x20;
        internal const int StubSize = 0x80;
        // Real milliseconds (about 4.6 hours) after which the stub takes a new base point.
        internal const uint Rebase = 0x01000000;

        private readonly IGameMemory memory;
        private readonly IGameCode code;

        /// <summary>Works on the attached game through <paramref name="memory"/>, placing the stub with <paramref name="code"/>.</summary>
        internal GameSpeed(IGameMemory memory, IGameCode code)
        {
            this.memory = memory;
            this.code = code;
        }

        /// <summary>The menu text of a speed, e.g. "0,5-fach", "normal".</summary>
        internal static string Text(int rate) =>
            rate == Normal ? "Normal" : (rate / 1000.0).ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("de-DE")) + "-fach";

        /// <summary>
        /// Sets the game's speed in per mille. Installs the stub on the first speed other than normal; normal speed
        /// without a stub leaves the game untouched. Returns whether the game runs at that speed now.
        /// </summary>
        internal bool SetRate(int rate)
        {
            if (rate <= 0)
                throw new ArgumentOutOfRangeException(nameof(rate));
            uint? stub = rate == Normal ? this.FindInstalledStub() : this.EnsureInstalled();
            if (!stub.HasValue)
                return rate == Normal;
            this.memory.Write(stub.Value + RequestedOffset, BitConverter.GetBytes((uint)rate));
            Logger.Debug($"GameSpeed: rate {rate} (stub 0x{stub.Value:X}).");
            return true;
        }

        /// <summary>The speed the game runs at (per mille), normal if no stub is installed.</summary>
        internal int CurrentRate()
        {
            uint? stub = this.FindInstalledStub();
            byte[] rate = stub.HasValue ? this.memory.Read(stub.Value + RequestedOffset, 4) : null;
            return rate == null ? Normal : (int)BitConverter.ToUInt32(rate, 0);
        }

        /// <summary>Returns the installed stub, installing it (or hooking a slot still missing) first; null if that fails.</summary>
        internal uint? EnsureInstalled()
        {
            byte[] slot = this.memory.Read(SpeedCode.TimeSlot, 4);
            if (slot == null)
                return null;
            uint current = BitConverter.ToUInt32(slot, 0);
            uint? stub = this.StubAt(current - CodeOffset);
            uint original = stub.HasValue ? BitConverter.ToUInt32(this.memory.Read(stub.Value + OriginalOffset, 4), 0) : current;
            if (!stub.HasValue)
            {
                stub = this.code.AllocateExecutable(StubSize);
                if (!stub.HasValue)
                    return null;
                this.memory.Write(stub.Value, BuildStub(stub.Value, original));
                if (!this.Hook(SpeedCode.TimeSlot, stub.Value))
                    return null;
            }

            // The match engine's slot, if it holds the same timeGetTime (or already our stub).
            uint? engineSlot = this.EngineSlot();
            if (engineSlot.HasValue)
            {
                byte[] engine = this.memory.Read(engineSlot.Value, 4);
                if (engine != null && BitConverter.ToUInt32(engine, 0) == original)
                    this.Hook(engineSlot.Value, stub.Value);
            }
            return stub;
        }

        private bool Hook(uint slot, uint stub)
        {
            bool written = this.code.WriteCode(slot, BitConverter.GetBytes(stub + CodeOffset));
            if (written)
                Logger.Debug($"GameSpeed: timeGetTime at 0x{slot:X} now goes to 0x{stub + CodeOffset:X}.");
            return written;
        }

        private uint? FindInstalledStub()
        {
            byte[] slot = this.memory.Read(SpeedCode.TimeSlot, 4);
            return slot == null ? null : this.StubAt(BitConverter.ToUInt32(slot, 0) - CodeOffset);
        }

        // Accepts a slot only if it leads into our own stub (signature check), never into some other tool's hook.
        private uint? StubAt(uint stub)
        {
            byte[] signature = this.memory.Read(stub, Signature.Length);
            if (signature == null)
                return null;
            for (int i = 0; i < Signature.Length; i++)
            {
                if (signature[i] != Signature[i])
                    return null;
            }
            return stub;
        }

        /// <summary>
        /// The timeGetTime slot of activesim.dll, or null if it can't be found. The DLL is relocated, so its base is
        /// looked up from one of its functions anstoss3.exe imports: the image start below it whose header matches.
        /// </summary>
        internal uint? EngineSlot()
        {
            byte[] import = this.memory.Read(SpeedCode.EngineImport, 4);
            if (import == null)
                return null;
            uint function = BitConverter.ToUInt32(import, 0);
            for (uint image = function & 0xFFFF0000; image + SpeedCode.EngineImageSize > function && image >= 0x10000; image -= 0x10000)
            {
                byte[] dos = this.memory.Read(image, 0x40);
                if (dos == null || dos[0] != (byte)'M' || dos[1] != (byte)'Z')
                    continue;
                byte[] header = this.memory.Read(image + BitConverter.ToUInt32(dos, 0x3C), 0x54);
                if (header != null && BitConverter.ToUInt32(header, 0) == 0x00004550
                    && BitConverter.ToUInt32(header, 8) == SpeedCode.EngineTimeStamp
                    && BitConverter.ToUInt32(header, 0x50) == SpeedCode.EngineImageSize)
                    return image + SpeedCode.EngineTimeSlot;
            }
            return null;
        }

        /// <summary>Builds the complete stub (data + code) at <paramref name="stubBase"/> - see the class remarks.</summary>
        internal static byte[] BuildStub(uint stubBase, uint original)
        {
            byte[] stub = new byte[StubSize];
            Array.Copy(Signature, stub, Signature.Length);
            Put(stub, RequestedOffset, Normal);
            Put(stub, RateOffset, Normal);
            Put(stub, OriginalOffset, original);

            uint requested = stubBase + RequestedOffset, rate = stubBase + RateOffset;
            uint baseReal = stubBase + BaseRealOffset, baseGame = stubBase + BaseGameOffset;
            var c = new ByteList();
            c.Op(0xFF, 0x15).U32(stubBase + OriginalOffset);  // call [original]
            c.Op(0x53);                                       // push ebx
            c.Op(0x89, 0xC3);                                 // mov ebx, eax          (real time)
            c.Op(0x2B, 0x05).U32(baseReal);                   // sub eax, [baseReal]
            c.Op(0x89, 0xC1);                                 // mov ecx, eax          (real time passed)
            c.Op(0xF7, 0x25).U32(rate);                       // mul dword [rate]
            c.Op(0x51);                                       // push ecx
            c.Op(0xB9).U32(1000);                             // mov ecx, 1000
            c.Op(0xF7, 0xF1);                                 // div ecx
            c.Op(0x59);                                       // pop ecx
            c.Op(0x03, 0x05).U32(baseGame);                   // add eax, [baseGame]   (game time)
            c.Op(0x8B, 0x15).U32(requested);                  // mov edx, [requested]
            c.Op(0x3B, 0x15).U32(rate);                       // cmp edx, [rate]
            c.Op(0x75, 0x08);                                 // jne rebase
            c.Op(0x81, 0xF9).U32(Rebase);                     // cmp ecx, Rebase
            c.Op(0x72, 0x11);                                 // jb done
            c.Op(0xA3).U32(baseGame);                         // rebase: mov [baseGame], eax
            c.Op(0x89, 0x1D).U32(baseReal);                   // mov [baseReal], ebx
            c.Op(0x89, 0x15).U32(rate);                       // mov [rate], edx
            c.Op(0x5B);                                       // done: pop ebx
            c.Op(0xC3);                                       // ret
            byte[] code = c.ToArray();
            Array.Copy(code, 0, stub, CodeOffset, code.Length);
            return stub;
        }

        private static void Put(byte[] target, int offset, uint value) => Array.Copy(BitConverter.GetBytes(value), 0, target, offset, 4);

        private static void Put(byte[] target, int offset, int value) => Put(target, offset, (uint)value);

        private sealed class ByteList
        {
            private readonly System.Collections.Generic.List<byte> bytes = new System.Collections.Generic.List<byte>();

            public ByteList Op(params byte[] op) { this.bytes.AddRange(op); return this; }
            public ByteList U32(uint value) { this.bytes.AddRange(BitConverter.GetBytes(value)); return this; }
            public byte[] ToArray() => this.bytes.ToArray();
        }
    }
}
