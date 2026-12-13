using NUnit.Framework;
using Maskyr.Localization;
namespace Maskyr.Tests {
 public class LocaleTests {
  [TestCase("it","Fidati di nessuno.")] [TestCase("en","Trust no one.")] [TestCase("fr","Trust no one.")]
  public void MottoUsesLocaleAndFallback(string locale,string expected) {
   Assert.AreEqual(expected, LocalText.Get("motto",locale));
  }
  [Test] public void UnknownKeyIsVisible() { Assert.AreEqual("[missing]",LocalText.Get("missing","it")); }
 }
}
