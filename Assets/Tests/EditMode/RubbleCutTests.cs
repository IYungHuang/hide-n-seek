using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class RubbleCutTests
    {
        private const float Width = 2.3f, Height = 4f, Thickness = 0.24f;

        [Test]
        public void EveryCellIsWithinTheMaxSize()
        {
            Assert.LessOrEqual(Thickness, RubbleRules.MaxPieceSize);
            for (ulong seed = 1; seed <= 50; seed++)
            {
                foreach (RubblePiece cell in RubbleCut.Cells(Width, Height, new SeededRandom(seed)))
                {
                    Assert.LessOrEqual(cell.Diameter, RubbleRules.MaxPieceSize, "seed " + seed);
                }
            }
        }

        [Test]
        public void TheCellsTileTheFace()
        {
            IReadOnlyList<RubblePiece> cells = RubbleCut.Cells(Width, Height, new SeededRandom(7));
            float sum = 0f;
            foreach (RubblePiece cell in cells)
            {
                sum += cell.Area;
                Assert.Greater(cell.Area, 0f, "counter-clockwise");
            }

            Assert.AreEqual(Width * Height, sum, Width * Height * 0.005f);
            for (int i = 0; i < cells.Count; i++)
            {
                for (int j = 0; j < cells.Count; j++)
                {
                    if (i != j)
                    {
                        Assert.IsFalse(cells[j].Contains(cells[i].Centroid.X, cells[i].Centroid.Y), $"cell {i}'s centre is inside cell {j}");
                    }
                }
            }
        }

        [Test]
        public void TheSameSeedCutsTheSameWay()
        {
            IReadOnlyList<RubblePiece> a = RubbleCut.Cells(Width, Height, new SeededRandom(5));
            IReadOnlyList<RubblePiece> b = RubbleCut.Cells(Width, Height, new SeededRandom(5));
            IReadOnlyList<RubblePiece> c = RubbleCut.Cells(Width, Height, new SeededRandom(6));
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Outline.Count, b[i].Outline.Count);
                for (int k = 0; k < a[i].Outline.Count; k++)
                {
                    Assert.AreEqual(a[i].Outline[k], b[i].Outline[k]);
                }
            }

            bool different = a.Count != c.Count || a[0].Centroid != c[0].Centroid;
            Assert.IsTrue(different, "another seed cuts another way");
        }

        [Test]
        public void ChooseTakesTenToFifteen()
        {
            for (ulong seed = 1; seed <= 50; seed++)
            {
                IReadOnlyList<RubblePiece> cells = RubbleCut.Cells(Width, Height, new SeededRandom(seed));
                IReadOnlyList<RubblePiece> chosen = RubbleCut.Choose(cells, new SeededRandom(seed + 1000));
                Assert.GreaterOrEqual(chosen.Count, 10, "seed " + seed);
                Assert.LessOrEqual(chosen.Count, 15, "seed " + seed);
                HashSet<(float, float)> seen = new HashSet<(float, float)>();
                foreach (RubblePiece piece in chosen)
                {
                    Assert.IsTrue(seen.Add(piece.Centroid), "no piece twice");
                }
            }
        }

        [Test]
        public void APieceWeighsItsConcrete()
        {
            RubblePiece square = new RubblePiece(new List<(float, float)> { (0f, 0f), (0.3f, 0f), (0.3f, 0.3f), (0f, 0.3f) });
            Assert.AreEqual(51.84f, RubbleRules.Mass(square, Thickness), 0.01f);
        }
    }
}
