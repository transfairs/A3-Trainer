using A3_Trainer.Controller;
using AnstossTrainer.Shared;
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>
    /// GameSpeed: hooking the timeGetTime slots of anstoss3.exe and activesim.dll, refusing foreign hooks - and
    /// running the generated x86 stub in this process (x86 like the game) against a stand-in clock.
    /// </summary>
    public class GameSpeedTests
    {
        private const uint RealTimeGetTime = 0x75001234;
        private const uint EngineBase = 0x10230000;

        // The exe's slot with the real timeGetTime and an activesim.dll image whose slot holds the same.
        internal static FakeGameMemory WithClock(bool engine = true)
        {
            var m = new FakeGameMemory();
            m.PutUInt32(SpeedCode.TimeSlot, RealTimeGetTime);
            if (!engine)
                return m;
            m.PutUInt32(SpeedCode.EngineImport, EngineBase + 0x4567);
            byte[] dos = new byte[0x40];
            dos[0] = (byte)'M';
            dos[1] = (byte)'Z';
            dos[0x3C] = 0xE8;
            m.Put(EngineBase, dos);
            byte[] header = new byte[0x54];
            BitConverter.GetBytes(0x00004550u).CopyTo(header, 0);
            BitConverter.GetBytes(SpeedCode.EngineTimeStamp).CopyTo(header, 8);
            BitConverter.GetBytes(SpeedCode.EngineImageSize).CopyTo(header, 0x50);
            m.Put(EngineBase + 0xE8, header);
            m.PutUInt32(EngineBase + SpeedCode.EngineTimeSlot, RealTimeGetTime);
            return m;
        }

        [Fact]
        public void SetRate_HooksBothSlots_AndReusesTheStub()
        {
            FakeGameMemory m = WithClock();
            var speed = new GameSpeed(m, new TransferInjectorTests.FakeCode(m));

            Assert.Equal(GameSpeed.Normal, speed.CurrentRate());
            Assert.True(speed.SetRate(500));
            uint code = m.ReadUInt32(SpeedCode.TimeSlot);
            uint stub = code - GameSpeed.CodeOffset;
            Assert.Equal(GameSpeed.Signature, m.Read(stub, GameSpeed.Signature.Length));
            Assert.Equal(code, m.ReadUInt32(EngineBase + SpeedCode.EngineTimeSlot));
            Assert.Equal(RealTimeGetTime, m.ReadUInt32(stub + GameSpeed.OriginalOffset));
            Assert.Equal(500, speed.CurrentRate());

            // A trainer started later finds the stub and keeps it; normal speed only sets the rate.
            var later = new GameSpeed(m, new TransferInjectorTests.FakeCode(m));
            Assert.Equal(500, later.CurrentRate());
            Assert.True(later.SetRate(GameSpeed.Normal));
            Assert.Equal(code, m.ReadUInt32(SpeedCode.TimeSlot));
            Assert.Equal((uint)GameSpeed.Normal, m.ReadUInt32(stub + GameSpeed.RequestedOffset));
            Assert.True(later.SetRate(2000));
            Assert.Equal(code, m.ReadUInt32(SpeedCode.TimeSlot));
        }

        [Fact]
        public void SetRate_Normal_LeavesAnUntouchedGameAlone()
        {
            FakeGameMemory m = WithClock();
            Assert.True(new GameSpeed(m, new TransferInjectorTests.FakeCode(m)).SetRate(GameSpeed.Normal));
            Assert.Equal(RealTimeGetTime, m.ReadUInt32(SpeedCode.TimeSlot));
            Assert.Empty(m.Writes);
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSpeed(m, null).SetRate(0));
        }

        [Fact]
        public void SetRate_Fails_WithoutMemoryForTheStub_OrWhenTheSlotCantBeWritten_OrRead()
        {
            FakeGameMemory m = WithClock();
            Assert.False(new GameSpeed(m, new TransferInjectorTests.FakeCode(m) { Refuse = true }).SetRate(500));
            Assert.False(new GameSpeed(m, new TransferInjectorTests.FakeCode(m) { RefuseWrites = true }).SetRate(500));
            Assert.Equal(RealTimeGetTime, m.ReadUInt32(SpeedCode.TimeSlot));

            var empty = new FakeGameMemory();
            var speed = new GameSpeed(empty, new TransferInjectorTests.FakeCode(empty));
            Assert.False(speed.SetRate(500));
            Assert.Equal(GameSpeed.Normal, speed.CurrentRate());
        }

        [Fact]
        public void TheEngineSlot_IsOnlyHooked_WhenItHoldsTheSameClock()
        {
            FakeGameMemory m = WithClock();
            m.PutUInt32(EngineBase + SpeedCode.EngineTimeSlot, 0x66001111);
            Assert.True(new GameSpeed(m, new TransferInjectorTests.FakeCode(m)).SetRate(500));
            Assert.Equal(0x66001111u, m.ReadUInt32(EngineBase + SpeedCode.EngineTimeSlot));

            // Without activesim.dll only the exe's slot is hooked.
            FakeGameMemory exeOnly = WithClock(engine: false);
            Assert.True(new GameSpeed(exeOnly, new TransferInjectorTests.FakeCode(exeOnly)).SetRate(500));
            Assert.NotEqual(RealTimeGetTime, exeOnly.ReadUInt32(SpeedCode.TimeSlot));
        }

        [Fact]
        public void EngineSlot_NeedsTheRightImageHeader()
        {
            FakeGameMemory m = WithClock();
            var speed = new GameSpeed(m, null);
            Assert.Equal(EngineBase + SpeedCode.EngineTimeSlot, speed.EngineSlot());

            m.PutUInt32(EngineBase + 0xE8 + 8, 1234);                 // another build of the DLL
            Assert.Null(speed.EngineSlot());
            m.Put(EngineBase, (byte)'X');                             // no image start at all
            Assert.Null(speed.EngineSlot());
            m.PutUInt32(SpeedCode.EngineImport, 0x00004567);          // below the lowest possible image
            Assert.Null(speed.EngineSlot());
            Assert.Null(new GameSpeed(new FakeGameMemory(), null).EngineSlot());
        }

        [Fact]
        public void Text_NamesTheSpeeds()
        {
            Assert.Equal("Normal", GameSpeed.Text(1000));
            Assert.Equal("0,1-fach", GameSpeed.Text(100));
            Assert.Equal("0,25-fach", GameSpeed.Text(250));
            Assert.Equal("1,5-fach", GameSpeed.Text(1500));
            Assert.Equal("4-fach", GameSpeed.Text(4000));
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate uint TimeGetTime();

        // The stub in this process, with a stand-in timeGetTime returning the dword at Clock.
        private sealed class Clock
        {
            internal readonly uint Stub, Now;
            private readonly LiveGameMemory memory;

            internal Clock()
            {
                var process = new ProcessMemory();
                Assert.True(process.OpenProcess(Process.GetCurrentProcess().Id));
                this.memory = new LiveGameMemory(process);
                uint block = this.memory.AllocateExecutable(0x200).Value;
                this.Stub = block;
                this.Now = block + 0x100;
                uint original = block + 0x110;
                this.memory.Write(original, new byte[] { 0xA1 }.Concat(BitConverter.GetBytes(this.Now)).Concat(new byte[] { 0xC3 }).ToArray());
                this.memory.Write(block, GameSpeed.BuildStub(block, original));
            }

            internal uint At(uint real)
            {
                this.memory.Write(this.Now, BitConverter.GetBytes(real));
                return Marshal.GetDelegateForFunctionPointer<TimeGetTime>(new IntPtr(this.Stub + GameSpeed.CodeOffset))();
            }

            internal void Request(int rate) => this.memory.Write(this.Stub + GameSpeed.RequestedOffset, BitConverter.GetBytes(rate));

            internal uint Field(int offset) => BitConverter.ToUInt32(this.memory.Read(this.Stub + (uint)offset, 4), 0);
        }

        [Fact]
        public void Stub_ScalesTheTimeSinceTheLastChange_WithoutJumps()
        {
            var clock = new Clock();
            Assert.Equal(5000u, clock.At(5000));                      // normal: the real time

            clock.Request(500);
            Assert.Equal(6000u, clock.At(6000));                      // the change takes a base point
            Assert.Equal(500, (int)clock.Field(GameSpeed.RateOffset));
            Assert.Equal(6500u, clock.At(7000));
            Assert.Equal(7000u, clock.At(8000));

            clock.Request(2000);
            Assert.Equal(7500u, clock.At(9000));
            Assert.Equal(9500u, clock.At(10000));

            clock.Request(GameSpeed.Normal);
            Assert.Equal(10000u, clock.At(10250));
            Assert.Equal(11000u, clock.At(11250));                    // back to normal, offset kept
        }

        [Fact]
        public void Stub_TakesANewBasePoint_AfterALongTime_AndSurvivesTheWrap()
        {
            var clock = new Clock();
            clock.Request(4000);
            Assert.Equal(0xFFFFFF00u, clock.At(0xFFFFFF00));           // first call: base point
            Assert.Equal(0x700u, clock.At(0x100));                      // 0x200 real ms over the wrap, four times as fast
            Assert.Equal(0xFFFFFF00u, clock.Field(GameSpeed.BaseRealOffset));

            uint later = unchecked(0xFFFFFF00u + GameSpeed.Rebase);
            uint expected = unchecked(0xFFFFFF00u + GameSpeed.Rebase * 4);
            Assert.Equal(expected, clock.At(later));                    // 4.6 hours at 4x still fits
            Assert.Equal(later, clock.Field(GameSpeed.BaseRealOffset));
            Assert.Equal(expected, clock.Field(GameSpeed.BaseGameOffset));
            Assert.Equal(expected + 4, clock.At(later + 1));
        }
    
        [Fact]
        public void AForeignHookInTheSlot_IsNotTakenForTheStub()
        {
            FakeGameMemory m = WithClock(engine: false);
            const uint foreign = 0x50000000;
            m.PutUInt32(SpeedCode.TimeSlot, foreign + GameSpeed.CodeOffset);
            m.Put(foreign, System.Text.Encoding.ASCII.GetBytes("A3SPEEDX"));
            Assert.Equal(GameSpeed.Normal, new GameSpeed(m, new TransferInjectorTests.FakeCode(m)).CurrentRate());
        }
}
}
