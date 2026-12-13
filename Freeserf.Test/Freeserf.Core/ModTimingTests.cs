using Freeserf.Audio;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Freeserf.Test.Freeserf.Core
{
    [TestClass]
    public class ModTimingTests
    {
        const int HeaderSize = 1084;

        // A module with one pattern (order list is all zero) and no samples.
        static byte[] CreateModule()
        {
            var module = new byte[HeaderSize + 1024];
            module[950] = 1; // song length
            module[1080] = (byte)'M';
            module[1081] = (byte)'!';
            module[1082] = (byte)'K';
            module[1083] = (byte)'!';
            return module;
        }

        static int CellOffset(int row, int channel) => HeaderSize + row * 16 + channel * 4;

        static void SetEffect(byte[] module, int row, int channel, int effect, int parameter)
        {
            int offset = CellOffset(row, channel);
            module[offset + 2] = (byte)((module[offset + 2] & 0xF0) | effect);
            module[offset + 3] = (byte)parameter;
        }

        static (int Effect, int Parameter) GetEffect(byte[] module, int row, int channel)
        {
            int offset = CellOffset(row, channel);
            return (module[offset + 2] & 0x0F, module[offset + 3]);
        }

        [TestMethod]
        public void HighSpeedBecomesMaxSpeedWithMatchingBpm()
        {
            var module = CreateModule();
            SetEffect(module, 61, 1, 0xF, 0x2B);

            var result = ModTiming.ConvertVBlankSpeeds(module);

            Assert.AreEqual((0xF, 0x1F), GetEffect(result, 61, 1));
            // 43 ticks at 125 BPM last as long as 31 ticks at 90 BPM
            Assert.AreEqual((0xF, 90), GetEffect(result, 61, 0));
        }

        [TestMethod]
        public void NormalSpeedRestoresTheBpm()
        {
            var module = CreateModule();
            SetEffect(module, 0, 0, 0xF, 0x09);

            var result = ModTiming.ConvertVBlankSpeeds(module);

            Assert.AreEqual((0xF, 0x09), GetEffect(result, 0, 0));
            Assert.AreEqual((0xF, 125), GetEffect(result, 0, 1));
        }

        [TestMethod]
        public void OtherEffectsAndSampleNumbersAreKept()
        {
            var module = CreateModule();
            SetEffect(module, 0, 0, 0xD, 0x00);
            SetEffect(module, 0, 1, 0xF, 0x35);
            module[CellOffset(0, 2) + 2] = 0x30; // sample number bits, no effect

            var result = ModTiming.ConvertVBlankSpeeds(module);

            Assert.AreEqual((0xD, 0x00), GetEffect(result, 0, 0));
            Assert.AreEqual((0xF, 73), GetEffect(result, 0, 2));
            Assert.AreEqual(0x3F, result[CellOffset(0, 2) + 2]);
        }

        [TestMethod]
        public void RowWithoutFreeSlotOnlyLimitsTheSpeed()
        {
            var module = CreateModule();
            SetEffect(module, 0, 0, 0xF, 0x2A);
            SetEffect(module, 0, 1, 0x4, 0x11);
            SetEffect(module, 0, 2, 0x4, 0x11);
            SetEffect(module, 0, 3, 0x4, 0x11);

            var result = ModTiming.ConvertVBlankSpeeds(module);

            Assert.AreEqual((0xF, 0x1F), GetEffect(result, 0, 0));
            Assert.AreEqual((0x4, 0x11), GetEffect(result, 0, 1));
        }

        [TestMethod]
        public void OriginalDataIsNotChanged()
        {
            var module = CreateModule();
            SetEffect(module, 0, 0, 0xF, 0x2B);

            ModTiming.ConvertVBlankSpeeds(module);

            Assert.AreEqual((0xF, 0x2B), GetEffect(module, 0, 0));
        }
    }
}
