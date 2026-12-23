using NUnit.Framework;
using Zeldexile.Combat;

namespace Zeldexile.Tests
{
    /// <summary>The swarms hunt nobody while other things are tested.</summary>
    [SetUpFixture]
    public sealed class QuietBats
    {
        [OneTimeSetUp]
        public void Hush() => AndiraSwarm.Quiet = true;
    }
}
