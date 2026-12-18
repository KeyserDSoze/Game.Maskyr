using Maskyr.Rules;
using NUnit.Framework;

namespace Maskyr.Tests
{
    public sealed class RulesSmokeTests
    {
        [Test] public void DeathmatchEndsAndReturnsWinner()
        {
            var match = new MatchSession(new DeathmatchRules(), new[] { 1, 2, 3, 4 }, 5000, 7);
            Assert.AreEqual(StrikeResult.Hit, match.Strike(1, match.TargetOf(1), true, true));
            match.AdvanceTo(5000);
            CollectionAssert.AreEqual(new[] { 1 }, match.Winners());
        }

        [Test] public void StarterAbilityHasTimedState()
        {
            var runtime = AbilityRuntime.CreateAlpha();
            runtime.Equip(1, new[] { "smoke" }, new[] { "smoke" }, 2);
            Assert.AreEqual(ActivationResult.Applied, runtime.Activate(1, "smoke", 0));
            Assert.IsTrue(runtime.IsActive(1, "smoke", 2999));
            Assert.IsFalse(runtime.IsActive(1, "smoke", 3000));
        }
    }
}
