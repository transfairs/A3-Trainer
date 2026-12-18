using A3_Trainer.Controller;
using System.Collections.Generic;
using Xunit;

namespace A3_Trainer.Tests
{
    /// <summary>SpeedKeys: Ctrl + Plus/Minus/0 while the game is in front, once per press.</summary>
    public class SpeedKeysTests
    {
        private const int Game = 4711;

        internal static SpeedKeys Keys(HashSet<int> down, int front = Game) =>
            new SpeedKeys { IsDown = down.Contains, ForegroundProcess = () => front };

        [Fact]
        public void Step_GoesToTheNextOfferedSpeed_AndStopsAtTheEnds()
        {
            Assert.Equal(1500, SpeedKeys.Step(1000, 1));
            Assert.Equal(750, SpeedKeys.Step(1000, -1));
            Assert.Equal(4000, SpeedKeys.Step(4000, 1));
            Assert.Equal(100, SpeedKeys.Step(100, -1));
            Assert.Equal(1000, SpeedKeys.Step(800, 1));      // a speed not offered: the next one above
            Assert.Equal(750, SpeedKeys.Step(800, -1));
        }

        [Fact]
        public void Poll_ActsOncePerPress()
        {
            var down = new HashSet<int>();
            SpeedKeys keys = Keys(down);
            Assert.Null(keys.Poll(Game, 1000));

            down.UnionWith(new[] { 0x11, 0xBB });              // Ctrl + Plus
            Assert.Equal(1500, keys.Poll(Game, 1000));
            Assert.Null(keys.Poll(Game, 1500));                 // still held
            down.Remove(0xBB);
            Assert.Null(keys.Poll(Game, 1500));
            down.Add(0x6B);                                     // Ctrl + numpad Plus
            Assert.Equal(2000, keys.Poll(Game, 1500));

            down.Remove(0x6B);
            down.Add(0x6D);                                     // straight to Ctrl + numpad Minus
            Assert.Equal(1500, keys.Poll(Game, 2000));
            down.Remove(0x6D);
            down.Add(0xBD);
            Assert.Null(keys.Poll(Game, 1500));                 // another minus key held on: same press
            down.Remove(0xBD);
            down.Add(0x60);                                     // Ctrl + numpad 0
            Assert.Equal(1000, keys.Poll(Game, 1500));
            down.Remove(0x60);
            Assert.Null(keys.Poll(Game, 1000));
            down.Add(0x30);                                     // Ctrl + 0
            Assert.Equal(1000, keys.Poll(Game, 500));
        }

        [Fact]
        public void Poll_IgnoresKeys_WithoutCtrl_OrWithoutTheGameInFront()
        {
            Assert.Null(Keys(new HashSet<int> { 0xBB }).Poll(Game, 1000));
            Assert.Null(Keys(new HashSet<int> { 0x11, 0xBB }, front: 99).Poll(Game, 1000));
            Assert.Null(Keys(new HashSet<int> { 0x11, 0xBB }).Poll(0, 1000));
            Assert.Null(Keys(new HashSet<int> { 0x11, 0x41 }).Poll(Game, 1000));
        }

        [Fact]
        public void TheRealKeyboardAndWindow_CanBeAsked()
        {
            var keys = new SpeedKeys();
            keys.IsDown(0x11);
            keys.ForegroundProcess();
            Assert.Null(keys.Poll(0, 1000));
        }
    }
}
