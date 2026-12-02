using NUnit.Framework;

namespace Floret.Tests
{
    public class TuningParserTests
    {
        [Test]
        public void Parse_ReadsNumbers_IncludingNegativeAndExponent()
        {
            var v = TuningParser.Parse("{ \"fillGain\": 0.9, \"rampBrightness\": -0.06, \"tiny\": 1e-2, \"whole\": 3 }");
            Assert.AreEqual(4, v.Count);
            Assert.AreEqual(0.9f, v["fillGain"], 1e-6f);
            Assert.AreEqual(-0.06f, v["rampBrightness"], 1e-6f);
            Assert.AreEqual(0.01f, v["tiny"], 1e-6f);
            Assert.AreEqual(3f, v["whole"], 1e-6f);
        }

        [Test]
        public void Parse_IgnoresStringsAndGarbage_AndEmptyInput()
        {
            Assert.AreEqual(0, TuningParser.Parse("").Count);
            Assert.AreEqual(0, TuningParser.Parse(null).Count);
            var v = TuningParser.Parse("{\"name\": \"matrix\", \"ok\": 1.5, broken}");
            Assert.AreEqual(1, v.Count);
            Assert.AreEqual(1.5f, v["ok"], 1e-6f);
        }
    }
}
