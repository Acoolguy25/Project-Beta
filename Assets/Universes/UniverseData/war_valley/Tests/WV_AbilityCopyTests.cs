using NUnit.Framework;
using Universes.UniverseData.war_valley.Shared;

namespace Universes.UniverseData.war_valley.Tests {
    /// <summary>The shop lines quote rank 1's numbers; these keep the copy honest when the table is tuned.</summary>
    public class WV_AbilityCopyTests {
        [Test]
        public void AirStrike_QuotesBombCountAndRadius() {
            WV_AbilityDefinition ability = WV_Abilities.Get(WV_AbilityId.AirStrike);
            StringAssert.Contains($"{WV_Abilities.AirStrikeBombs} bombs", ability.Description);
            StringAssert.Contains($"{ability.RadiusAt(1):0} m", ability.Description);
        }

        [Test]
        public void FieldRepair_QuotesShareRestoredAndRadius() {
            WV_AbilityDefinition ability = WV_Abilities.Get(WV_AbilityId.FieldRepair);
            StringAssert.Contains($"{ability.PowerAt(1) * 100f:0}%", ability.Description);
            StringAssert.Contains($"{ability.RadiusAt(1):0} m", ability.Description);
        }

        [Test]
        public void RallyCry_QuotesShareHealed() {
            WV_AbilityDefinition ability = WV_Abilities.Get(WV_AbilityId.RallyCry);
            StringAssert.Contains($"{ability.PowerAt(1) * 100f:0}%", ability.Description);
        }

        [Test]
        public void SupplyDrop_QuotesFundsPaid() {
            WV_AbilityDefinition ability = WV_Abilities.Get(WV_AbilityId.SupplyDrop);
            StringAssert.Contains($"{ability.PowerAt(1):0} funds", ability.Description);
        }
    }
}
