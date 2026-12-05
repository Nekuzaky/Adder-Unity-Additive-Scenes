using NUnit.Framework;
using UnityEngine;

namespace Nekuzaky.Stackr.Tests
{
    public sealed class TransitionStyleTests : Fixture
    {
        #region Main API

        [Test]
        public void NewTransition_IsAFadeLikeBefore()
        {
            var transition = Keep(ScriptableObject.CreateInstance<StackrTransition>());

            Assert.AreEqual(StackrTransition.Style.Fade, transition.m_style);
            Assert.AreEqual(StackrTransition.Style.Fade, Keep(StackrTransition.Fade()).m_style);
            Assert.IsNull(transition.m_image);
            Assert.IsNull(transition.m_content);
        }

        [Test]
        public void Wipe_FactorySetsTheStyleDirectionAndTimes()
        {
            var wipe = Keep(StackrTransition.Wipe(StackrTransition.WipeDirection.Up, wipeOut: 0.2f, wipeIn: 0.6f, color: Color.white, showLoadingScreen: false));

            Assert.AreEqual(StackrTransition.Style.Wipe, wipe.m_style);
            Assert.AreEqual(StackrTransition.WipeDirection.Up, wipe.m_direction);
            Assert.AreEqual(0.2f, wipe.m_fadeOutDuration);
            Assert.AreEqual(0.6f, wipe.m_fadeInDuration);
            Assert.AreEqual(Color.white, wipe.m_color);
            Assert.IsFalse(wipe.m_showLoadingScreen);
        }

        [Test]
        public void Circle_FactorySetsTheStyleAndTimes()
        {
            var circle = Keep(StackrTransition.Circle(close: 0.3f, open: 0.4f));

            Assert.AreEqual(StackrTransition.Style.Circle, circle.m_style);
            Assert.AreEqual(0.3f, circle.m_fadeOutDuration);
            Assert.AreEqual(0.4f, circle.m_fadeInDuration);
            Assert.AreEqual(Color.black, circle.m_color);
            Assert.IsTrue(circle.m_showLoadingScreen);
        }

        [TestCase(StackrTransition.WipeDirection.Right, -1f, 0f)]
        [TestCase(StackrTransition.WipeDirection.Left, 1f, 0f)]
        [TestCase(StackrTransition.WipeDirection.Up, 0f, 1f)]
        [TestCase(StackrTransition.WipeDirection.Down, 0f, -1f)]
        public void Wipe_ComesInFromTheOppositeEdgeAndLeavesTowardsTheDirection(StackrTransition.WipeDirection direction, float x, float y)
        {
            var entering = StackrTransition.WipeOffset(direction, cover: 0f, uncovering: false);
            var leaving = StackrTransition.WipeOffset(direction, cover: 0f, uncovering: true);

            Assert.AreEqual(new Vector2(x, y), entering, "Uncovered, the cover waits outside the edge it comes from.");
            Assert.AreEqual(new Vector2(-x, -y), leaving, "Uncovered again, it left by the opposite edge.");
            Assert.AreEqual(Vector2.zero, StackrTransition.WipeOffset(direction, 1f, false), "Covered, it fills the screen.");
            Assert.AreEqual(Vector2.zero, StackrTransition.WipeOffset(direction, 1f, true));
        }

        [Test]
        public void Wipe_MovesWithTheCover()
        {
            var half = StackrTransition.WipeOffset(StackrTransition.WipeDirection.Right, 0.25f, uncovering: false);
            Assert.AreEqual(-0.75f, half.x, 1e-5f);
            Assert.AreEqual(1f, StackrTransition.WipeOffset(StackrTransition.WipeDirection.Right, -2f, true).x, 1e-5f, "The cover is clamped.");
        }

        [Test]
        public void Circle_HoleShrinksWithTheCoverAndReachesTheCorners()
        {
            var outer = StackrTransition.CircleOuterRadius(1920f, 1080f);
            var corner = 0.5f * Mathf.Sqrt(1920f * 1920f + 1080f * 1080f);

            Assert.GreaterOrEqual(outer, corner, "Open, the hole leaves the whole screen visible.");
            Assert.AreEqual(outer, StackrTransition.CircleHoleRadius(0f, outer), 1e-3f);
            Assert.AreEqual(outer * 0.5f, StackrTransition.CircleHoleRadius(0.5f, outer), 1e-3f);
            Assert.AreEqual(0f, StackrTransition.CircleHoleRadius(1f, outer), 1e-3f, "Closed, the ring fills the circle.");
            Assert.AreEqual(0f, StackrTransition.CircleHoleRadius(3f, outer), 1e-3f);
        }

        [Test]
        public void AnyStyle_KeepsTheCoverTimeline()
        {
            foreach (var transition in new[] { StackrTransition.Wipe(wipeOut: 0.5f, wipeIn: 0.5f, showLoadingScreen: false), StackrTransition.Circle(0.5f, 0.5f, showLoadingScreen: false) })
            {
                Keep(transition);
                var operation = TransitionPlayer.Play(transition, () => Stackr.Load(Set("Level", "A")));

                Advance(0.25f);
                Assert.That(operation.Cover, Is.InRange(0.2f, 0.9f));
                Assert.IsFalse(operation.IsUncovering);

                Advance(0.3f);
                Assert.AreEqual(1f, operation.Cover);
                Settle();
                Advance(0.25f);
                Assert.IsTrue(operation.IsUncovering, "Uncovering while it fades back in.");
                Advance(0.6f);

                Assert.IsTrue(operation.IsDone, transition.name);
                Assert.AreEqual(0f, operation.Cover);
            }
        }

        #endregion


        #region Tools and Utilities

        private void Advance(float seconds)
        {
            TransitionPlayer.Tick(seconds, host: null);
            Director.Tick();
        }

        #endregion
    }
}
