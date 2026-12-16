using NUnit.Framework;
using UnityEngine;
using WaterWar.Client.Hud;

namespace WaterWar.Tests.EditMode
{
    public class StoneAlertFeedTests
    {
        [Test]
        public void Entry_ExpiresAfterVisibleDuration()
        {
            var feed = new StoneAlertFeed();
            feed.Add("Mavi", Color.blue, 10f);
            feed.Prune(13.9f);
            Assert.AreEqual(1, feed.Count);
            feed.Prune(14f);
            Assert.AreEqual(0, feed.Count);
        }

        [Test]
        public void Alpha_FullThenFadesInLastHalfSecond()
        {
            var feed = new StoneAlertFeed();
            feed.Add("Mavi", Color.blue, 0f);
            var entry = feed.Entries[0];
            Assert.AreEqual(1f, feed.Alpha(entry, 0f), 1e-5f);
            Assert.AreEqual(1f, feed.Alpha(entry, 3.5f), 1e-5f);
            Assert.AreEqual(0.5f, feed.Alpha(entry, 3.75f), 1e-5f);
            Assert.AreEqual(0f, feed.Alpha(entry, 4f), 1e-5f);
            Assert.AreEqual(0f, feed.Alpha(entry, 9f), 1e-5f);
        }

        [Test]
        public void Add_WhenFull_DropsOldestAndKeepsNewestFirst()
        {
            var feed = new StoneAlertFeed();
            for (int i = 0; i < 7; i++)
                feed.Add("T" + i, Color.white, i);
            Assert.AreEqual(5, feed.Count);
            Assert.AreEqual("T6", feed.Entries[0].TeamName);
            Assert.AreEqual("T2", feed.Entries[4].TeamName);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("<>")]
        public void SanitizeName_EmptyBecomesPlaceholder(string input)
        {
            Assert.AreEqual("?", StoneAlertFeed.SanitizeName(input));
        }

        [Test]
        public void SanitizeName_StripsAngleBracketsAndControlChars()
        {
            Assert.AreEqual("a b", StoneAlertFeed.SanitizeName("a\nb"));
            Assert.AreEqual("bX/b", StoneAlertFeed.SanitizeName("<b>X</b>"));
            StringAssert.DoesNotContain("<", StoneAlertFeed.SanitizeName("<size=999>X</size>"));
            StringAssert.DoesNotContain(">", StoneAlertFeed.SanitizeName("<size=999>X</size>"));
        }

        [Test]
        public void SanitizeName_TrimsLongNames()
        {
            string result = StoneAlertFeed.SanitizeName(new string('A', 100));
            Assert.AreEqual(StoneAlertFeed.MaxNameLength, result.Length);
        }

        [Test]
        public void FormatLine_ColorsTeamNameWithHex()
        {
            string line = StoneAlertFeed.FormatLine(StoneAlertFeed.DefaultFormat, "Pembe", new Color(1f, 0f, 0.5f));
            Assert.AreEqual("<color=#FF0080>Pembe</color> takımının taşı yok edildi", line);
        }

        [Test]
        public void FormatLine_CannotInjectTagsThroughName()
        {
            string line = StoneAlertFeed.FormatLine("{0}", "<size=999>X", Color.white);
            Assert.AreEqual("<color=#FFFFFF>size=999X</color>", line);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("{0} {1}")]
        [TestCase("{")]
        public void FormatLine_BadFormatFallsBackToDefault(string format)
        {
            string line = StoneAlertFeed.FormatLine(format, "Mavi", Color.white);
            Assert.AreEqual("<color=#FFFFFF>Mavi</color> takımının taşı yok edildi", line);
        }

        [Test]
        public void NonFiniteTimes_AreHandledSafely()
        {
            var feed = new StoneAlertFeed();
            Assert.IsFalse(feed.Add("A", Color.white, float.NaN));
            Assert.IsFalse(feed.Add("A", Color.white, float.PositiveInfinity));
            Assert.AreEqual(0, feed.Count);

            feed.Add("B", Color.white, 1f);
            feed.Prune(float.NaN);
            feed.Prune(float.PositiveInfinity);
            Assert.AreEqual(1, feed.Count);
            Assert.AreEqual(1f, feed.Alpha(feed.Entries[0], float.NaN));
        }
    }
}
