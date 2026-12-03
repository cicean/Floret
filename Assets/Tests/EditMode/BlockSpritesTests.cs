using NUnit.Framework;

namespace Floret.Tests
{
    public class BlockSpritesTests
    {
        [Test]
        public void ClassesMapToTheirKinds()
        {
            Assert.AreEqual(BlockSprites.Kind.Person, BlockSprites.KindOf(0));
            Assert.AreEqual(BlockSprites.Kind.Laptop, BlockSprites.KindOf(63));
            Assert.AreEqual(BlockSprites.Kind.Screen, BlockSprites.KindOf(62));
            Assert.AreEqual(BlockSprites.Kind.Bowl, BlockSprites.KindOf(45));
            Assert.AreEqual(BlockSprites.Kind.Generic, BlockSprites.KindOf(25));
        }

        [Test]
        public void EveryClassHasSolidBlocksInTheMiddleAndPaletteIndicesAreValid()
        {
            for (var coco = 0; coco < 80; coco++)
            {
                var solid = 0;
                for (var i = 0; i < 12; i++)
                    for (var j = 0; j < 12; j++)
                    {
                        var c = BlockSprites.Sample(coco, (i + 0.5f) / 12f, (j + 0.5f) / 12f);
                        if (!c.Solid) continue;
                        solid++;
                        Assert.That(c.Block, Is.InRange(0, BlockSprites.PaletteSize - 1), "class " + coco);
                        Assert.That(c.Depth, Is.InRange(1, 5), "class " + coco);
                    }
                Assert.Greater(solid, 20, "class " + coco + " is nearly empty");
            }
        }

        [Test]
        public void LaptopHasAScreenAboveABase()
        {
            Assert.AreEqual(BlockSprites.Black, BlockSprites.Sample(63, 0.02f, 0.7f).Block);
            Assert.IsTrue(BlockSprites.Sample(63, 0.5f, 0.7f).Solid);
            Assert.IsTrue(BlockSprites.Sample(63, 0.5f, 0.15f).Solid);
        }
    }
}
