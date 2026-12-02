using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using DBV.Core.Dungeon.Share;
using DBV.Unity;
using NUnit.Framework;
using UnityEngine;

namespace DBV.Unity.EditTests
{
    /// <summary>docs/specs/_archive/m6-3-ui-art.md §5 조건 4~5: UiText 표 완전성, 언어 전환, 글꼴 조회.</summary>
    public class UiTextTests
    {
        private UiLanguage _saved;

        [SetUp]
        public void SetUp()
        {
            _saved = UiText.Current;
            UiText.Current = UiLanguage.En;
        }

        [TearDown]
        public void TearDown()
        {
            UiText.Current = _saved;
        }

        private static HashSet<string> Keys(UiLanguage language)
        {
            return new HashSet<string>(UiText.TableFor(language).Keys);
        }

        private static int PlaceholderCount(string text)
        {
            var seen = new HashSet<string>();
            foreach (Match m in Regex.Matches(text, @"\{(\d+)\}"))
            {
                seen.Add(m.Groups[1].Value);
            }

            return seen.Count;
        }

        [Test]
        public void Tables_HaveTheSameKeys()
        {
            var en = Keys(UiLanguage.En);
            var ko = Keys(UiLanguage.Ko);
            var onlyEn = new HashSet<string>(en);
            onlyEn.ExceptWith(ko);
            var onlyKo = new HashSet<string>(ko);
            onlyKo.ExceptWith(en);
            Assert.IsEmpty(onlyEn, "missing in Ko: " + string.Join(", ", onlyEn));
            Assert.IsEmpty(onlyKo, "missing in En: " + string.Join(", ", onlyKo));
        }

        [Test]
        public void Tables_NoEmptyValues()
        {
            foreach (UiLanguage language in Enum.GetValues(typeof(UiLanguage)))
            {
                foreach (KeyValuePair<string, string> pair in UiText.TableFor(language))
                {
                    Assert.IsFalse(string.IsNullOrEmpty(pair.Value), language + " " + pair.Key);
                }
            }
        }

        [Test]
        public void Tables_PlaceholdersMatchBetweenLanguages()
        {
            foreach (KeyValuePair<string, string> pair in UiText.TableFor(UiLanguage.En))
            {
                string ko;
                Assert.IsTrue(UiText.TableFor(UiLanguage.Ko).TryGetValue(pair.Key, out ko), pair.Key);
                Assert.AreEqual(PlaceholderCount(pair.Value), PlaceholderCount(ko), "placeholder count differs: " + pair.Key);
            }
        }

        [Test]
        public void Default_IsEnglish()
        {
            Assert.AreEqual(UiLanguage.En, UiText.Current);
            Assert.AreEqual("Build Dungeon", UiText.Get("village.build"));
        }

        [Test]
        public void Switch_ChangesTheText()
        {
            UiText.Current = UiLanguage.Ko;
            Assert.AreEqual("던전 만들기", UiText.Get("village.build"));
            Assert.AreEqual("English", UiText.Get("lang.switch"));
            UiText.Current = UiLanguage.En;
            Assert.AreEqual("한국어", UiText.Get("lang.switch"));
        }

        [Test]
        public void UnknownKey_ReturnsTheKey()
        {
            Assert.AreEqual("no.such.key", UiText.Get("no.such.key"));
        }

        [Test]
        public void Format_FillsPlaceholders_InBothLanguages()
        {
            Assert.AreEqual("Cleared! (12 moves)", UiText.Format("explore.cleared", 12));
            UiText.Current = UiLanguage.Ko;
            Assert.AreEqual("클리어! (12번 이동)", UiText.Format("explore.cleared", 12));
            Assert.AreEqual("가져옴: 이름 (#abc)", UiText.Format("share.imported", "이름", "abc"));
        }

        [Test]
        public void Format_UsesInvariantCulture()
        {
            Assert.AreEqual("Code copied (1234 chars)", UiText.Format("share.code_copied", 1234));
        }

        [Test]
        public void Messages_EveryErrorHasATextInBothLanguages()
        {
            foreach (UiLanguage language in Enum.GetValues(typeof(UiLanguage)))
            {
                UiText.Current = language;
                foreach (ShareError error in Enum.GetValues(typeof(ShareError)))
                {
                    string text = ShareMessages.Describe(error);
                    if (error == ShareError.None)
                    {
                        Assert.AreEqual(string.Empty, text);
                    }
                    else
                    {
                        Assert.IsFalse(string.IsNullOrEmpty(text), language + " " + error);
                        Assert.IsFalse(text.StartsWith("share.error."), "key leaked: " + language + " " + error);
                    }
                }
            }
        }

        [Test]
        public void Fonts_BothLanguagesLoad()
        {
            Font en = UiFonts.Get(UiLanguage.En);
            Font ko = UiFonts.Get(UiLanguage.Ko);
            Assert.IsNotNull(en);
            Assert.IsNotNull(ko);
            StringAssert.Contains("Barlow", en.name);
            StringAssert.Contains("Noto", ko.name);
        }

        [Test]
        public void Fonts_FollowTheCurrentLanguage()
        {
            Assert.AreSame(UiFonts.Get(UiLanguage.En), UiFonts.Get());
            UiText.Current = UiLanguage.Ko;
            Assert.AreSame(UiFonts.Get(UiLanguage.Ko), UiFonts.Get());
        }
    }
}
