namespace ByzantineNaval
{
    // N-15 (author, 2026-10-05: "I'd like for the ships to be invulnerable to arrows. It's pointless
    // to have enemy archers shoot at them I think."). An ordinary arrow deals no damage to a registered
    // ship (every ship kind, including the fishing boat). Crossbow and ballista bolts, siege rocks,
    // fire and melee keep their native damage, so ships stay destructible. Archers may still pick a
    // ship as a target: target selection is native and not changed here.
    //
    // The decision is pure; ShipController applies it in the SE OnUnitTakeProjectileDamageEx Pre
    // callback, whose Damage the Extender writes back into the native damage register (SE v2.14.6
    // BulkUnitDetours.cs:96-110). Every other installed projectile writer only scales a positive
    // value and returns 0 unchanged (ExactProjectileRules.Scale, ProjectileDamageRatio.Scale,
    // AuraRule.Scale), so 0 holds in any subscription order.
    internal static class ShipArrowGuard
    {
        // SE ProjectileType.ArcherArrow (SHCDESE.Interop.Enums.ProjectileType, v2.14.1..v2.14.6).
        internal const int ArcherArrow = 0x1;

        internal static bool Blocks(bool registeredShip, int projectileType, int damage) =>
            registeredShip && damage > 0 && projectileType == ArcherArrow;
    }
}
