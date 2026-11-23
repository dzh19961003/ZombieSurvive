using MyProject;
using System.Collections.Generic;

internal sealed record BattleDebugLoadout(
    IReadOnlyDictionary<EquipmentSlot, Equip> Equipment,
    IReadOnlyList<Talent> Talents);
