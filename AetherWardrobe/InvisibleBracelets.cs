namespace AetherWardrobe;

// These six Eternal Bonding wristlets share the invisible model of item 9294.
// This is a shopping recommendation, not a claim about the actual equipped item.
internal static class InvisibleBracelets
{
    internal const uint EmperorBracelet = 9294;

    internal static uint ShoppingItemId(string slot, uint reportedId)
        => slot == "Bracelets" && reportedId is (8693 or 8694 or 8695 or 9545 or 9546 or 9547)
            ? EmperorBracelet
            : reportedId;
}
