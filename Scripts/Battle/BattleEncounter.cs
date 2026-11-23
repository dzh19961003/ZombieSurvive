using MyProject;
using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class BattleEncounter
{
    private const int BleedStatusId = 101;
    private const int StaggerStatusId = 102;

    private enum Effect
    {
        HeadDamagePercent = 101,
        OpeningHeadWeight = 102,
        OpeningHeadCharges = 103,
        HeadWeightOnNonHeadHit = 104,
        StaggerOnHit = 105,
        HeadCooldownReduction = 106,
        StaggerOnNonHeadHit = 107,
        ExtraHeadDamageFromIntelligence = 108,
        HeadWeightIfIntelligenceHighest = 109,
        ExtraDamageOnHeadDamage = 111,
        BleedOnNonBodyHit = 112,
        BleedOnBodyHit = 113,
        ArmorOnBleedApplied = 114,
        BodyWeightIfAgilityHighest = 115,
        SpeedOnBleedDamage = 116,
        TurnStartArmorIfBleeding = 117,
        BleedOnHit = 118,
        ExtraDamagePerBleedStack = 119,
        ExtraBodyDamagePerBleedStack = 120,
        BodyDamagePercent = 121,
        BodyWeightIfStrengthHighest = 122,
        OpeningBodyWeight = 124,
        LowHealthBodyDamagePercent = 125,
        ArmDamage = 126,
        EnemyProgressLossOnArmHit = 127,
        OpeningArmWeight = 128,
        PlayerProgressGainOnArmHit = 129,
        OtherArmsDamagePercent = 130,
    }

    internal sealed class Limb(BattlePart part, double maxHp, bool missing)
    {
        public BattlePart Part { get; } = part;
        public double MaxHp { get; } = maxHp;
        public double Hp { get; private set; } = missing ? 0 : maxHp;
        public int BleedStacks { get; set; }
        public bool Alive => Hp > 0;

        public double TakeDamage(double damage)
        {
            double taken = Math.Clamp(damage, 0, Hp);
            Hp -= taken;
            if (!Alive)
                BleedStacks = 0;
            return taken;
        }
    }

    internal readonly record struct AttackResult(double MainDamageTaken, double PlayerProgress, double EnemyProgressLoss);

    private readonly PlayerManager player;
    private readonly BattleDebugLoadout debugLoadout;
    private readonly Dictionary<Effect, int> effects = new();
    private readonly BattleStatus bleed;
    private readonly BattleStatus stagger;
    private readonly List<Limb> limbs = new();
    private readonly int[] weightBonuses = new int[3];
    private readonly int debugStrengthAdjustment;
    private readonly int debugAgilityAdjustment;
    private readonly int debugIntelligenceAdjustment;
    private double debugArmor;

    public BattleEncounter(PlayerManager player, BattleDebugLoadout debugLoadout = null)
    {
        this.player = player;
        this.debugLoadout = debugLoadout;
        debugArmor = player?.Armor ?? 100;
        var config = ConfigManager.Instance;
        bleed = config?.battleStatusDic?.GetValueOrDefault(BleedStatusId);
        stagger = config?.battleStatusDic?.GetValueOrDefault(StaggerStatusId);
        if (player == null)
            return;

        foreach (var slot in Enum.GetValues<EquipmentSlot>())
        {
            var equipment = GetEquipment(slot);
            if (equipment?.BattleType == null || equipment.BattleNum == null ||
                equipment.BattleType.Count != equipment.BattleNum.Count || equipment.BattleType.Count > 2)
                continue;
            for (int index = 0; index < equipment.BattleType.Count; index++)
                AddEffect(equipment.BattleType[index], equipment.BattleNum[index]);
        }

        var ownedTalents = player.GetTalentID()
            .Select(id => config?.talentDic?.GetValueOrDefault(id))
            .Where(talent => talent != null)
            .ToArray();
        if (debugLoadout != null)
        {
            var ownedBattleTalents = ownedTalents.Where(talent => talent.BattleEffect > 0).ToArray();
            debugStrengthAdjustment = TalentStatDifference(10003);
            debugAgilityAdjustment = TalentStatDifference(10004);
            debugIntelligenceAdjustment = TalentStatDifference(10005);

            int TalentStatDifference(int stat) =>
                debugLoadout.Talents.Sum(talent => PlayerManager.GetTalentStatAddition(talent, stat)) -
                ownedBattleTalents.Sum(talent => PlayerManager.GetTalentStatAddition(talent, stat));
        }
        BattleTalents = (debugLoadout?.Talents ?? ownedTalents).Where(talent => talent.BattleEffect > 0).ToArray();
        foreach (var talent in BattleTalents)
            AddEffect(talent.BattleEffect, talent.BattleEffectNum);

        int strength = PlayerStrength;
        int agility = PlayerAgility;
        int intelligence = PlayerIntelligence;
        weightBonuses[(int)BattlePart.Head] = Value(Effect.OpeningHeadWeight);
        weightBonuses[(int)BattlePart.Body] = Value(Effect.OpeningBodyWeight);
        weightBonuses[(int)BattlePart.Arm] = Value(Effect.OpeningArmWeight);
        if (intelligence > strength && intelligence > agility)
            weightBonuses[(int)BattlePart.Head] += Value(Effect.HeadWeightIfIntelligenceHighest);
        if (strength > intelligence && strength > agility)
            weightBonuses[(int)BattlePart.Body] += Value(Effect.BodyWeightIfStrengthHighest);
        if (agility > intelligence && agility > strength)
            weightBonuses[(int)BattlePart.Body] += Value(Effect.BodyWeightIfAgilityHighest);
    }

    public int OpeningHeadCharges => Value(Effect.OpeningHeadCharges);
    public int HeadCooldownReduction => Value(Effect.HeadCooldownReduction);
    public int StaggerStacks { get; private set; }
    public int PlayerSpeedBonus { get; private set; }
    public IReadOnlyList<Talent> BattleTalents { get; } = Array.Empty<Talent>();
    private int PlayerStrength => (player?.Strength ?? 0) + debugStrengthAdjustment;
    public int PlayerAgility => (player?.Agility ?? 10) + debugAgilityAdjustment;
    private int PlayerIntelligence => (player?.Intelligence ?? 0) + debugIntelligenceAdjustment;
    public double BaseAttackDamage => debugLoadout == null
        ? player?.GetBattleAttackDamage() ?? 0
        : PlayerManager.CalculateBattleAttackDamage(GetEquipment(EquipmentSlot.Weapon), PlayerStrength, PlayerAgility, PlayerIntelligence);
    public double PlayerArmor => debugLoadout != null ? debugArmor : player?.Armor ?? 100;
    public bool EnemyDefeated => NoSurvivors(BattlePart.Head) || NoSurvivors(BattlePart.Body);

    public Limb AddLimb(BattlePart part, double maxHp, bool missing)
    {
        var limb = new Limb(part, maxHp, missing);
        limbs.Add(limb);
        return limb;
    }

    public int WeightBonus(BattlePart part) => weightBonuses[(int)part];

    public AttackResult Attack(Limb target)
    {
        int previousBleed = target.BleedStacks;
        double mainDamage = MainDamage(target);
        double taken = ApplyPlayerDamage(target, mainDamage);
        if (EnemyDefeated)
            return new AttackResult(taken, 0, 0);
        if (target.Part != BattlePart.Head)
            weightBonuses[(int)BattlePart.Head] += Value(Effect.HeadWeightOnNonHeadHit);

        ApplyPlayerDamage(target, (double)previousBleed * Value(Effect.ExtraDamagePerBleedStack));
        DealExtraDamage(BattlePart.Head, target,
            PlayerIntelligence * (Value(Effect.ExtraHeadDamageFromIntelligence) / 100.0));
        DealExtraDamage(BattlePart.Body, target, (double)previousBleed * Value(Effect.ExtraBodyDamagePerBleedStack));
        if (EnemyDefeated)
            return new AttackResult(taken, 0, 0);

        if (target.Part == BattlePart.Arm && Value(Effect.OtherArmsDamagePercent) > 0)
        {
            double splash = mainDamage * (Value(Effect.OtherArmsDamagePercent) / 100.0);
            foreach (var arm in limbs.Where(limb => limb != target && limb.Part == BattlePart.Arm && limb.Alive))
                ApplyPlayerDamage(arm, splash);
        }

        if (stagger != null)
        {
            int stacks = Value(Effect.StaggerOnHit);
            if (target.Part != BattlePart.Head)
                stacks += Value(Effect.StaggerOnNonHeadHit);
            StaggerStacks = AddStacks(StaggerStacks, stacks, stagger.MaxStacks);
        }
        if (target.Alive)
            ApplyBleed(target);

        return target.Part == BattlePart.Arm
            ? new AttackResult(taken, Value(Effect.PlayerProgressGainOnArmHit) / 100.0, Value(Effect.EnemyProgressLossOnArmHit) / 100.0)
            : new AttackResult(taken, 0, 0);
    }

    public void PlayerTurnStarted()
    {
        if (Value(Effect.TurnStartArmorIfBleeding) > 0 && limbs.Any(limb => limb.Alive && limb.BleedStacks > 0))
            GainArmor(Value(Effect.TurnStartArmorIfBleeding));
    }

    public bool EnemyTurnStarted()
    {
        bool processed = false;
        if (bleed == null)
            return processed;
        foreach (var limb in limbs.Where(limb => limb.Alive && limb.BleedStacks > 0))
        {
            double taken = limb.TakeDamage((double)limb.BleedStacks * bleed.TickDamagePerStack);
            if (taken > 0)
                PlayerSpeedBonus += Value(Effect.SpeedOnBleedDamage);
            if (limb.Alive)
                limb.BleedStacks = Math.Max(0, limb.BleedStacks - bleed.DecayPerTick);
            processed = true;
            if (EnemyDefeated)
                break;
        }
        return processed;
    }

    private void AddEffect(int id, int amount)
    {
        if (amount > 0 && Enum.IsDefined(typeof(Effect), id))
        {
            Effect effect = (Effect)id;
            effects[effect] = Value(effect) + amount;
        }
    }

    private int Value(Effect effect) => effects.GetValueOrDefault(effect);

    public Equip GetEquipment(EquipmentSlot slot)
    {
        if (debugLoadout != null)
            return debugLoadout.Equipment.GetValueOrDefault(slot);
        return player != null && PlayerManager.TryGetEquipment(player.GetEquippedItem(slot), out var equipment) ? equipment : null;
    }

    private bool NoSurvivors(BattlePart part) =>
        limbs.Any(limb => limb.Part == part) && !limbs.Any(limb => limb.Part == part && limb.Alive);

    private double MainDamage(Limb target)
    {
        double percent = target.Part switch
        {
            BattlePart.Head => Value(Effect.HeadDamagePercent) + (double)StaggerStacks * (stagger?.DamageTakenPctPerStack ?? 0),
            BattlePart.Body => Value(Effect.BodyDamagePercent) +
                (target.Hp < target.MaxHp / 2 ? Value(Effect.LowHealthBodyDamagePercent) : 0),
            _ => 0,
        };
        double damage = BaseAttackDamage * (1 + percent / 100);
        return target.Part == BattlePart.Arm ? damage + Value(Effect.ArmDamage) : damage;
    }

    private void DealExtraDamage(BattlePart part, Limb hit, double damage)
    {
        if (damage <= 0 || EnemyDefeated)
            return;
        if (hit.Part == part && hit.Alive)
        {
            ApplyPlayerDamage(hit, damage);
            return;
        }
        var targets = limbs.Where(limb => limb.Part == part && limb.Alive).ToArray();
        if (targets.Length > 0)
            ApplyPlayerDamage(targets[Random.Shared.Next(targets.Length)], damage);
    }

    private double ApplyPlayerDamage(Limb limb, double damage)
    {
        double taken = limb.TakeDamage(damage);
        if (taken > 0 && limb.Part == BattlePart.Head && limb.Alive)
            limb.TakeDamage(Value(Effect.ExtraDamageOnHeadDamage));
        return taken;
    }

    private void ApplyBleed(Limb target)
    {
        if (bleed == null)
            return;
        int stacks = Value(Effect.BleedOnHit) + Value(target.Part == BattlePart.Body ? Effect.BleedOnBodyHit : Effect.BleedOnNonBodyHit);
        int next = AddStacks(target.BleedStacks, stacks, bleed.MaxStacks);
        if (next > target.BleedStacks)
        {
            target.BleedStacks = next;
            GainArmor(Value(Effect.ArmorOnBleedApplied));
        }
    }

    private static int AddStacks(int current, int stacks, int max) =>
        max > 0 ? Math.Min(current + stacks, max) : current + stacks;

    private void GainArmor(int amount)
    {
        if (player == null || amount <= 0)
            return;
        double gained = Math.Min(amount, player.MaxArmor - PlayerArmor);
        if (gained <= 0)
            return;
        if (debugLoadout != null)
            debugArmor += gained;
        else
            player.AddItem(10010, gained);
    }
}
