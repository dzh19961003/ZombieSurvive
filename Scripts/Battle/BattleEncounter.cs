using MyProject;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

internal sealed class BattleEncounter
{
    private const int BleedStatusId = 101;
    private const int StaggerStatusId = 102;
    private const int BrokenArmStatusId = 103;
    private const int BrokenBodyStatusId = 104;
    private const int BrokenHeadStatusId = 105;
    private const int TinnitusStatusId = 106;
    private const int TinnitusSlowPerStack = 20;
    private const int MaxTinnitusSlow = 80;
    private const double MinimumDamageWithBrokenArmsPercent = 10;
    private const double MinimumResistanceWithBrokenBodiesPercent = 20;
    private const double MinimumSpeedWithBrokenHeadsPercent = 20;
    internal const double RetaliationThreshold = 20;
    internal readonly record struct EnemyActionPreview(EnemyAction Definition, int TurnsRemaining);
    internal enum EnemyActionSlot { BasicAttack, ExtraAction }

    internal enum EnemyEffect { HeadWeightReduction = 501, DamagePerLivingArm = 502, Retaliation = 503 }

    internal readonly record struct EnemyBuff(BattleEffect Definition, int Value);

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

        public void RestoreHealth(double amount) => Hp = Math.Min(MaxHp, Hp + Math.Max(0, amount));
    }

    internal readonly record struct AttackResult(double MainDamageTaken, double PlayerProgress, double EnemyProgressLoss);

    private readonly PlayerManager player;
    private readonly BattleDebugLoadout debugLoadout;
    private readonly Dictionary<Effect, int> effects = new();
    private readonly Dictionary<EnemyEffect, EnemyBuff> enemyEffects = new();
    private readonly Dictionary<BattleStatus, int> playerStatuses = new();
    private readonly IReadOnlyDictionary<int, BattleStatus> battleStatuses;
    private readonly EnemyAction basicAttack;
    private readonly EnemyAction[] extraActions;
    private readonly double enemyStrength;
    private readonly double baseEnemySpeed;
    private readonly int enemyStatScalePercent;
    private readonly List<Limb> limbs = new();
    private readonly int[] weightBonuses = new int[3];
    private readonly int debugStrengthAdjustment;
    private readonly int debugAgilityAdjustment;
    private readonly int debugIntelligenceAdjustment;
    private double debugArmor;
    private double enemySpeedBonus;

    public BattleEncounter(PlayerManager player, Enemy enemy, BattleDebugLoadout debugLoadout = null,
        GameManager.Weather weather = GameManager.Weather.Sunny)
    {
        this.player = player;
        this.debugLoadout = debugLoadout;
        debugArmor = player?.Armor ?? 100;
        var config = ConfigManager.Instance;
        battleStatuses = config?.battleStatusDic;
        BleedStatus = battleStatuses?.GetValueOrDefault(BleedStatusId);
        StaggerStatus = battleStatuses?.GetValueOrDefault(StaggerStatusId);
        enemyStrength = enemy?.Strong ?? 0;
        baseEnemySpeed = enemy?.Speed ?? 0;
        enemyStatScalePercent = 100 + WeatherEffects.ZombieStatBonusPercent(weather);
        var actionTable = config?.enemyActionDic;
        int basicAttackId = enemy?.EnemyAttack ?? 0;
        basicAttack = actionTable?.GetValueOrDefault(basicAttackId is >= 1 and <= 99 ? basicAttackId : 1);
        extraActions = (enemy?.EnemyAction ?? [])
            .Select(id => actionTable?.GetValueOrDefault(id))
            .Where(action => action is { ID: >= 100, Time: > 0 })
            .ToArray();
        FinishEnemyTurn();
        if (enemy?.BattleEffectID is { } effectIds && enemy.BattleEffectNum is { } effectValues &&
            effectIds.Count == effectValues.Count)
        {
            for (int index = 0; index < effectIds.Count; index++)
            {
                int id = effectIds[index];
                int value = effectValues[index];
                var definition = config?.battleEffectDic?.GetValueOrDefault(id);
                if (definition != null && value > 0 && Enum.IsDefined(typeof(EnemyEffect), id))
                {
                    var effect = (EnemyEffect)id;
                    enemyEffects[effect] = new EnemyBuff(definition, EnemyEffectValue(effect) + value);
                }
            }
        }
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
    public BattleStatus BleedStatus { get; }
    public BattleStatus StaggerStatus { get; }
    public IReadOnlyDictionary<EnemyEffect, EnemyBuff> EnemyEffects => enemyEffects;
    public int StaggerStacks { get; private set; }
    public int TotalBleedStacks => limbs.Where(limb => limb.Alive).Sum(limb => limb.BleedStacks);
    private int LivingArms => limbs.Count(limb => limb.Part == BattlePart.Arm && limb.Alive);
    public double LivingArmDamageBonus => (double)LivingArms * EnemyEffectValue(EnemyEffect.DamagePerLivingArm);
    public int PlayerSpeedBonus { get; private set; }
    public double EnemySpeed => (baseEnemySpeed + enemySpeedBonus) *
        Math.Max(MinimumSpeedWithBrokenHeadsPercent, 100 - BrokenLimbPenalty(BattlePart.Head)) / 100;
    public double PlayerSpeed
    {
        get
        {
            var tinnitus = battleStatuses?.GetValueOrDefault(TinnitusStatusId);
            int stacks = tinnitus == null ? 0 : playerStatuses.GetValueOrDefault(tinnitus);
            double penalty = Math.Min(MaxTinnitusSlow, (double)stacks * TinnitusSlowPerStack);
            return (PlayerAgility + PlayerSpeedBonus) * (1 - penalty / 100);
        }
    }
    public EnemyActionPreview? NextEnemyAttack { get; private set; }
    public EnemyActionPreview? NextExtraAction { get; private set; }
    public IReadOnlyDictionary<BattleStatus, int> PlayerStatuses => playerStatuses;
    public IReadOnlyList<Talent> BattleTalents { get; } = Array.Empty<Talent>();
    private int PlayerStrength => (player?.Strength ?? 0) + debugStrengthAdjustment;
    public int PlayerAgility => (player?.Agility ?? 10) + debugAgilityAdjustment;
    private int PlayerIntelligence => (player?.Intelligence ?? 0) + debugIntelligenceAdjustment;
    public double BaseAttackDamage => debugLoadout == null
        ? player?.GetBattleAttackDamage() ?? 0
        : PlayerManager.CalculateBattleAttackDamage(GetEquipment(EquipmentSlot.Weapon), PlayerStrength, PlayerAgility, PlayerIntelligence);
    public double PlayerArmor => debugLoadout != null ? debugArmor : player?.Armor ?? 100;
    public bool EnemyDefeated => NoSurvivors(BattlePart.Head) || NoSurvivors(BattlePart.Body);
    public bool PlayerDefeated => player != null && player.Hp <= 0;

    public Limb AddLimb(BattlePart part, double maxHp, bool missing)
    {
        var limb = new Limb(part, maxHp * enemyStatScalePercent / 100, missing);
        limbs.Add(limb);
        return limb;
    }

    public BattleStatus GetBrokenLimbStatus(BattlePart part) => battleStatuses?.GetValueOrDefault(part switch
    {
        BattlePart.Arm => BrokenArmStatusId,
        BattlePart.Body => BrokenBodyStatusId,
        BattlePart.Head => BrokenHeadStatusId,
        _ => 0,
    });

    public int BrokenLimbCount(BattlePart part) => limbs.Count(limb => limb.Part == part && !limb.Alive && limb.MaxHp > 0);

    public double BrokenLimbPenaltyPerStack(BattlePart part)
    {
        int total = limbs.Count(limb => limb.Part == part && limb.MaxHp > 0);
        if (total == 0)
            return 0;

        double minimum = part switch
        {
            BattlePart.Arm => MinimumDamageWithBrokenArmsPercent,
            BattlePart.Body => MinimumResistanceWithBrokenBodiesPercent,
            BattlePart.Head => MinimumSpeedWithBrokenHeadsPercent,
            _ => 100,
        };
        return (100 - minimum) / total;
    }

    private double BrokenLimbPenalty(BattlePart part) => BrokenLimbCount(part) * BrokenLimbPenaltyPerStack(part);

    public int AttackWeight(BattlePart part, int baseWeight)
    {
        int reduction = part == BattlePart.Head ? EnemyEffectValue(EnemyEffect.HeadWeightReduction) : 0;
        return Math.Max(reduction > 0 ? 1 : 0, baseWeight + weightBonuses[(int)part] - reduction);
    }

    public double EnemyAttackDamage(double baseDamage, bool isBasicAttack = true)
    {
        double damage = baseDamage * enemyStatScalePercent / 100 * (1 + LivingArmDamageBonus / 100);
        return isBasicAttack
            ? damage * Math.Max(MinimumDamageWithBrokenArmsPercent, 100 - BrokenLimbPenalty(BattlePart.Arm)) / 100
            : damage;
    }

    public bool CanInterrupt(BattlePart part)
    {
        var breakPart = NextExtraAction?.Definition.Break?.Trim().ToLowerInvariant();
        return (part, breakPart) is (BattlePart.Head, "head") or (BattlePart.Body, "body") or (BattlePart.Arm, "arm");
    }

    public AttackResult Attack(Limb target)
    {
        if (CanInterrupt(target.Part))
            NextExtraAction = null;
        int previousBleed = target.BleedStacks;
        double mainDamage = MainDamage(target);
        double taken = ApplyPlayerDamage(target, mainDamage);
        if (EnemyDefeated || PlayerDefeated)
            return new AttackResult(taken, 0, 0);
        if (target.Part != BattlePart.Head)
            weightBonuses[(int)BattlePart.Head] += Value(Effect.HeadWeightOnNonHeadHit);

        ApplyPlayerDamage(target, (double)previousBleed * Value(Effect.ExtraDamagePerBleedStack));
        DealExtraDamage(BattlePart.Head, target,
            PlayerIntelligence * (Value(Effect.ExtraHeadDamageFromIntelligence) / 100.0));
        DealExtraDamage(BattlePart.Body, target, (double)previousBleed * Value(Effect.ExtraBodyDamagePerBleedStack));
        if (EnemyDefeated || PlayerDefeated)
            return new AttackResult(taken, 0, 0);

        if (target.Part == BattlePart.Arm && Value(Effect.OtherArmsDamagePercent) > 0)
        {
            double splash = mainDamage * (Value(Effect.OtherArmsDamagePercent) / 100.0);
            foreach (var arm in limbs.Where(limb => limb != target && limb.Part == BattlePart.Arm && limb.Alive))
                ApplyPlayerDamage(arm, splash);
        }

        if (StaggerStatus != null)
        {
            int stacks = Value(Effect.StaggerOnHit);
            if (target.Part != BattlePart.Head)
                stacks += Value(Effect.StaggerOnNonHeadHit);
            StaggerStacks = AddStacks(StaggerStacks, stacks, StaggerStatus.MaxStacks);
        }
        if (target.Alive)
            ApplyBleed(target);

        return target.Part == BattlePart.Arm
            ? new AttackResult(taken, Value(Effect.PlayerProgressGainOnArmHit) / 100.0, Value(Effect.EnemyProgressLossOnArmHit) / 100.0)
            : new AttackResult(taken, 0, 0);
    }

    public double ResolvePlayerStatus(BattleStatus status)
    {
        if (!playerStatuses.TryGetValue(status, out int stacks) ||
            (status.TickDamagePerStack <= 0 && status.DecayPerTick <= 0))
            return 0;

        double damage = (double)stacks * status.TickDamagePerStack;
        DamagePlayer(damage);
        int remaining = Math.Max(0, stacks - status.DecayPerTick);
        if (remaining == 0)
            playerStatuses.Remove(status);
        else
            playerStatuses[status] = remaining;
        return damage;
    }

    public void ApplyPlayerTurnStartEffects()
    {
        if (Value(Effect.TurnStartArmorIfBleeding) > 0 && limbs.Any(limb => limb.Alive && limb.BleedStacks > 0))
            GainArmor(Value(Effect.TurnStartArmorIfBleeding));
    }

    public IEnumerable<Limb> ResolveEnemyStatus(BattleStatus status)
    {
        if (status == null || status != BleedStatus)
            yield break;
        foreach (var limb in limbs.Where(limb => limb.Alive && limb.BleedStacks > 0))
        {
            double taken = DamageEnemyLimb(limb, (double)limb.BleedStacks * status.TickDamagePerStack);
            if (taken > 0)
                PlayerSpeedBonus += Value(Effect.SpeedOnBleedDamage);
            if (limb.Alive)
                limb.BleedStacks = Math.Max(0, limb.BleedStacks - status.DecayPerTick);
            if (taken > 0)
                yield return limb;
            if (EnemyDefeated || PlayerDefeated)
                break;
        }
    }

    public IEnumerable<(EnemyActionSlot Slot, EnemyAction Action)> EnemyActionSteps(IReadOnlyList<EnemyActionSlot> displayOrder)
    {
        // 本回合到期的行动先标为 0，其余倒计时等到期行动结算完再扣减。
        foreach (var slot in displayOrder)
            if (GetEnemyAction(slot) is { TurnsRemaining: 1 } due)
                SetEnemyAction(slot, due with { TurnsRemaining = 0 });

        foreach (var slot in displayOrder.OrderBy(slot => GetEnemyAction(slot)?.TurnsRemaining != 0))
        {
            if (GetEnemyAction(slot) is not { } preview)
                continue;

            if (preview.TurnsRemaining == 0)
            {
                yield return (slot, preview.Definition);
                SetEnemyAction(slot, null);
            }
            else
            {
                SetEnemyAction(slot, preview with { TurnsRemaining = preview.TurnsRemaining - 1 });
                yield return (slot, null);
            }
        }
    }

    private EnemyActionPreview? GetEnemyAction(EnemyActionSlot slot) =>
        slot == EnemyActionSlot.BasicAttack ? NextEnemyAttack : NextExtraAction;

    private void SetEnemyAction(EnemyActionSlot slot, EnemyActionPreview? preview)
    {
        if (slot == EnemyActionSlot.BasicAttack)
            NextEnemyAttack = preview;
        else
            NextExtraAction = preview;
    }

    public void FinishEnemyTurn()
    {
        if (basicAttack != null)
            NextEnemyAttack = new EnemyActionPreview(basicAttack, 1);
        if (NextExtraAction == null && extraActions.Length > 0)
        {
            var next = extraActions[Random.Shared.Next(extraActions.Length)];
            NextExtraAction = new EnemyActionPreview(next, next.Time);
        }
    }

    private double? ResolveEnemyAttribute(string expression)
    {
        string[] terms = expression.Split(['x', 'X', '×', '*'], StringSplitOptions.TrimEntries);
        double? stat = terms[0] switch { "强健" => enemyStrength, "速度" => EnemySpeed, _ => null };
        if (terms.Length == 1)
            return stat;
        if (terms.Length == 2 && double.TryParse(terms[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double multiplier)
            && double.IsFinite(multiplier) && double.IsFinite((stat ?? 0) * multiplier))
            return stat * multiplier;
        return null;
    }

    internal static bool IsDamagingEnemyAction(EnemyAction action) => action.ID < 100 || action.ID is 101 or 102;

    private double? ResolveEnemyActionValue(EnemyAction action, string expression)
    {
        double? value = ResolveEnemyAttribute(expression);
        return value is double damage && IsDamagingEnemyAction(action)
            ? EnemyAttackDamage(damage, action.ID < 100)
            : value;
    }

    internal string DescribeEnemyAction(EnemyAction action) =>
        BattleDescription.Format(action.Des, expression => ResolveEnemyActionValue(action, expression));

    internal bool ResolveEnemyAction(EnemyAction action)
    {
        if (action == null)
            return false;

        bool hitPlayer = false;
        if (IsDamagingEnemyAction(action))
        {
            double armorBefore = PlayerArmor;
            double healthBefore = player?.Hp ?? 0;
            double damage = BattleDescription.FirstValue(action.Des, expression => ResolveEnemyActionValue(action, expression)) ?? 0;
            DamagePlayer(damage);
            hitPlayer = PlayerArmor < armorBefore || (player?.Hp ?? 0) < healthBefore;
        }
        else if (action.ID == 103)
            enemySpeedBonus += 4;
        else if (action.ID == 104)
        {
            double healing = BattleDescription.FirstValue(action.Des, ResolveEnemyAttribute) ?? 0;
            foreach (var limb in limbs)
                limb.RestoreHealth(healing);
        }
        else if (action.ID == 105)
        {
            var injured = limbs.Where(limb => limb.Hp < limb.MaxHp).ToArray();
            if (injured.Length > 0)
            {
                var limb = injured[Random.Shared.Next(injured.Length)];
                limb.RestoreHealth(limb.MaxHp);
            }
        }

        if (!PlayerDefeated && action.StatusNum > 0 && battleStatuses?.GetValueOrDefault(action.StatusID) is { } status)
            playerStatuses[status] = AddStacks(playerStatuses.GetValueOrDefault(status), action.StatusNum, status.MaxStacks);
        return hitPlayer;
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

    private int EnemyEffectValue(EnemyEffect effect) => enemyEffects.GetValueOrDefault(effect).Value;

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
            BattlePart.Head => Value(Effect.HeadDamagePercent) + (double)StaggerStacks * (StaggerStatus?.DamageTakenPctPerStack ?? 0),
            BattlePart.Body => Value(Effect.BodyDamagePercent) +
                (target.Hp < target.MaxHp / 2 ? Value(Effect.LowHealthBodyDamagePercent) : 0),
            _ => 0,
        };
        double damage = BaseAttackDamage * (1 + percent / 100);
        return target.Part == BattlePart.Arm ? damage + Value(Effect.ArmDamage) : damage;
    }

    private void DealExtraDamage(BattlePart part, Limb hit, double damage)
    {
        if (damage <= 0 || EnemyDefeated || PlayerDefeated)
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
        double multiplier = 1 + BrokenLimbPenalty(BattlePart.Body) / 100;
        double taken = DamageEnemyLimb(limb, damage * multiplier);
        if (taken > 0 && limb.Part == BattlePart.Head && limb.Alive)
            DamageEnemyLimb(limb, Value(Effect.ExtraDamageOnHeadDamage) * multiplier);
        return taken;
    }

    private double DamageEnemyLimb(Limb limb, double damage)
    {
        double taken = limb.TakeDamage(damage);
        if (taken > RetaliationThreshold)
            DamagePlayer(EnemyEffectValue(EnemyEffect.Retaliation));
        return taken;
    }

    public void DamagePlayer(double damage)
    {
        if (player == null || damage <= 0)
            return;

        double armorBefore = Math.Max(0, PlayerArmor);
        double armorDamage = Math.Round(Math.Min(armorBefore, damage), 1);
        if (armorDamage > 0)
        {
            if (debugLoadout != null)
                debugArmor = Math.Max(0, debugArmor - armorDamage);
            else
                player.AddItem(10010, -armorDamage);
        }

        double absorbed = Math.Max(0, armorBefore - Math.Max(0, PlayerArmor));
        double healthDamage = Math.Round(damage - absorbed, 1);
        if (healthDamage > 0)
            player.AddItem(10001, -healthDamage);
    }

    private void ApplyBleed(Limb target)
    {
        if (BleedStatus == null)
            return;
        int stacks = Value(Effect.BleedOnHit) + Value(target.Part == BattlePart.Body ? Effect.BleedOnBodyHit : Effect.BleedOnNonBodyHit);
        int next = AddStacks(target.BleedStacks, stacks, BleedStatus.MaxStacks);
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
