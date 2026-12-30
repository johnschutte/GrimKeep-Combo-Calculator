using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;

namespace GrimKeepComboCalculator;

/// <summary>
/// Builds a preview of the final turn result from the game's live values.
/// The game applies passive item effects only when the turn is committed, so
/// this reads the same item abilities, conditions, and modifications and adds
/// their projected contributions without changing any game state.
/// </summary>
public sealed class CombatPreview
{
    private const int MaxAttackLines = 8;
    private const int MaxDefenseLines = 6;
    private const int MaxHealingLines = 8;
    private const string ExcludedPrefix = "Not in total: ";

    private static readonly CommonEnums.CombatState[] ActionPhases =
    {
        CommonEnums.CombatState.PlayerItemActivation,
        CommonEnums.CombatState.PipCount,
        CommonEnums.CombatState.PlayerAttack
    };

    private static readonly CommonEnums.CombatState[] DefensePhases =
    {
        CommonEnums.CombatState.EnemyAttack,
        CommonEnums.CombatState.EnemyTurn
    };

    public int Damage { get; private set; }
    public int Defense { get; private set; }
    public int Mult { get; private set; }
    public int DicePoints { get; private set; }
    public int ComboPoints { get; private set; }
    public int HealthBefore { get; private set; }
    public int HealthAfter { get; private set; }
    public int GoldBefore { get; private set; }
    public int GoldAfter { get; private set; }
    public int PoisonOnEnemy { get; private set; }
    public int PoisonOnPlayer { get; private set; }
    public int Healing { get; private set; }
    public int[] AttackPipCounts { get; private set; }
    public string PoisonOnEnemyLine { get; private set; } = "Poison on Enemy: none";
    public string PoisonOnPlayerLine { get; private set; } = "Poison on Player: none";
    public List<string> AttackLines { get; } = new List<string>();
    public List<string> DefenseLines { get; } = new List<string>();
    public List<string> HealingLines { get; } = new List<string>();
    public List<StatusDisplayLine> StatusLines { get; } = new List<StatusDisplayLine>();

    public static CombatPreview CreateFallback(int damage, int dicePoints, int comboPoints, int mult, int defense)
    {
        CombatPreview preview = new CombatPreview();
        preview.Damage = Math.Max(0, damage);
        preview.DicePoints = dicePoints;
        preview.ComboPoints = comboPoints;
        preview.Mult = mult;
        preview.Defense = Math.Max(0, defense);
        return preview;
    }

    public static CombatPreview Build(CombatStateManager csm, CombatManager cm, DiceController dc, ItemManager im)
    {
        CombatPreview preview = new CombatPreview();
        if (csm == null || cm == null || dc == null || cm.playerHandler == null)
        {
            return preview;
        }

        PlayerHandler player = cm.playerHandler;
        int baseMult = dc.BaseMultiplier;
        int liveDice = dc.CurrentDicePoints;
        int baseCombo = dc.CurrentComboPoints;
        int baseDefense = player.CurrentDefenseValue;
        int baseHealth = player.currentHealth;
        int baseMaxHealth = player.RuntimeMaxHealth;
        int baseGold = player.currentGold;
        int baseDamage = dc.CurrentTotalDamage;

        // The game does not add combo dice pips to CurrentDicePoints until the
        // PipCount step of a committed attack. Add them here from the dice the
        // game marks as used by the active attack combos.
        int baseDice = liveDice;
        int[] attackPipCounts = null;
        Il2CppSystem.Collections.Generic.List<SelectedDice> diceList = null;
        try
        {
            System.Collections.Generic.HashSet<int> usedIndices = new System.Collections.Generic.HashSet<int>();
            if (dc.attackDicesIndices != null)
            {
                foreach (int usedIndex in dc.attackDicesIndices)
                {
                    usedIndices.Add(usedIndex);
                }
            }

            diceList = dc.GetSelectedDice();
            if (diceList != null)
            {
                attackPipCounts = new int[7];
                for (int i = 0; i < diceList.Count; i++)
                {
                    SelectedDice die = diceList[i];
                    if (die != null && usedIndices.Contains(die.Index))
                    {
                        baseDice += die.PipValue;
                        if (die.PipValue >= 0 && die.PipValue < attackPipCounts.Length)
                        {
                            attackPipCounts[die.PipValue]++;
                        }
                    }
                }
            }
        }
        catch
        {
            diceList = null;
            attackPipCounts = null;
        }

        preview.AttackPipCounts = attackPipCounts;
        preview.Mult = baseMult;
        preview.DicePoints = baseDice;
        preview.ComboPoints = baseCombo;
        preview.Damage = Math.Max(0, baseDamage);
        preview.Defense = Math.Max(0, baseDefense);
        preview.HealthBefore = baseHealth;
        preview.HealthAfter = baseHealth;
        preview.GoldBefore = baseGold;
        preview.GoldAfter = baseGold;

        ProjectedState state = new ProjectedState();
        state.Set(GameStat.Mult, baseMult);
        state.Set(GameStat.DicePoints, baseDice);
        state.Set(GameStat.ComboPoints, baseCombo);
        state.Set(GameStat.PlayerHealth, baseHealth);
        state.Set(GameStat.PlayerGold, baseGold);
        state.Set(GameStat.Defense, baseDefense);
        state.MaxHealth = baseMaxHealth;
        state.HealingLines = preview.HealingLines;
        // Character powers such as The Feral's "Mult +1 for each 6 in attacks"
        // count the dice in the active attack combos that show a 6.
        state.Set(GameStat.DiceWithPipValue6, attackPipCounts != null ? attackPipCounts[6] : 0);
        ProjectedState defenseState = null;

        StatusTotals statuses = new StatusTotals();
        try
        {
            ReadStatusEffects(cm, statuses);
        }
        catch
        {
            // Keep the rest of the preview if a status effect changes.
        }

        Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>> selectedDice = null;
        Il2CppSystem.Collections.Generic.IReadOnlyList<Combo> combos = null;
        try
        {
            if (csm.currentSelectedDice != null)
            {
                selectedDice = csm.currentSelectedDice.TryCast<Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>>>();
            }

            if (dc.sortedAttackCombos != null)
            {
                combos = dc.sortedAttackCombos.TryCast<Il2CppSystem.Collections.Generic.IReadOnlyList<Combo>>();
            }
        }
        catch
        {
            selectedDice = null;
            combos = null;
        }

        state.Statuses = statuses;

        if (im != null && selectedDice != null && combos != null)
        {
            // Special dice abilities are activated once per activation count. Items
            // such as Gambler's Grogg add to diceSpecialAbilityActivationCount.
            int diceActivations = 1;
            try
            {
                if (csm.diceSpecialAbilityActivationCount != null)
                {
                    diceActivations = Math.Max(1, csm.diceSpecialAbilityActivationCount.ModifiedValue);
                }
            }
            catch
            {
                diceActivations = 1;
            }

            // Dice abilities (for example, a Gold die's "+10 Gold when activated")
            // trigger at PipCount, before item activation.
            ProcessDiceAbilities(diceList, selectedDice, combos, im, state, preview, statuses, diceActivations);

            // Character powers (for example, The Feral's Mult +1 for each 6 in
            // attacks) activate like item abilities.
            ProcessCharacterAbilities(player, im, selectedDice, combos, state, preview, statuses);

            ProcessSlots(im.activeItemSlots, selectedDice, combos, im, state, preview, false, statuses);
            ProcessSlots(im.activeConsumableItemSlots, selectedDice, combos, im, state, preview, false, statuses);

            // Defense-phase item effects (for example, effects that trigger when
            // the enemy attacks) start from the state after the player's items.
            defenseState = state.Clone();
            ProcessSlots(im.activeItemSlots, selectedDice, combos, im, defenseState, preview, true, statuses);
            ProcessSlots(im.activeConsumableItemSlots, selectedDice, combos, im, defenseState, preview, true, statuses);
        }

        if (defenseState == null)
        {
            defenseState = state.Clone();
        }

        int finalMult = state.Get(GameStat.Mult, baseMult);
        int finalDice = state.Get(GameStat.DicePoints, baseDice);
        int finalCombo = state.Get(GameStat.ComboPoints, baseCombo);
        int finalDefense = Math.Max(0, defenseState.Get(GameStat.Defense, baseDefense));
        int finalHealth = Math.Max(0, state.Get(GameStat.PlayerHealth, baseHealth));
        int finalGold = Math.Max(0, state.Get(GameStat.PlayerGold, baseGold));

        preview.Healing = state.Healing;

        // Game rules: Deadly adds Mult before the attack multiplication; Strong
        // adds a percentage of the attack damage; Armored adds a percentage of
        // the final Defense. Enemy Armored is subtracted from attack damage.
        finalMult += statuses.DeadlyAdd;
        int defenseBeforeArmored = finalDefense;
        statuses.ArmoredDefenseAdded = (int)RoundPercent(defenseBeforeArmored, statuses.ArmoredPercent);
        finalDefense = ClampToInt(Math.Max(0L, (long)defenseBeforeArmored + statuses.ArmoredDefenseAdded));

        int formulaBase = (liveDice + baseCombo) * baseMult;
        int extraBase = baseDamage - formulaBase;
        long damage = (long)(finalDice + finalCombo) * finalMult + extraBase;
        if (damage < 0)
        {
            damage = 0;
        }

        if (statuses.StrongPercent > 0)
        {
            damage += RoundPercentLong(damage, statuses.StrongPercent);
        }

        if (statuses.EnemyDefense > 0)
        {
            damage -= statuses.EnemyDefense;
        }

        if (damage < 0)
        {
            damage = 0;
        }

        if (damage > int.MaxValue)
        {
            damage = int.MaxValue;
        }

        preview.Damage = (int)damage;
        preview.Mult = finalMult;
        preview.DicePoints = finalDice;
        preview.ComboPoints = finalCombo;
        preview.Defense = finalDefense;
        preview.HealthAfter = finalHealth;
        preview.GoldAfter = finalGold;

        if (preview.HealthAfter != baseHealth || preview.GoldAfter != baseGold)
        {
            List<string> parts = new List<string>();
            if (preview.HealthAfter != baseHealth)
            {
                parts.Add($"Health {baseHealth} → {preview.HealthAfter}");
            }

            if (preview.GoldAfter != baseGold)
            {
                parts.Add($"Gold {baseGold} → {preview.GoldAfter}");
            }

            AddLimited(preview.AttackLines, string.Join(" · ", parts), MaxAttackLines);
        }

        // Keep all "Not in total:" lines at the bottom of each list.
        MoveExcludedToBottom(preview.AttackLines);
        MoveExcludedToBottom(preview.DefenseLines);
        MoveExcludedToBottom(preview.HealingLines);

        try
        {
            BuildPoison(cm, preview, statuses);
        }
        catch
        {
            // Keep the rest of the preview if a status effect changes.
        }

        BuildStatusLines(preview, statuses);
        return preview;
    }

    public enum StatusLineKind
    {
        Deadly,
        Strong,
        Armored,
        Poison,
        Neutral
    }

    public sealed class StatusDisplayLine
    {
        public string Text { get; }
        public StatusLineKind Kind { get; }

        public StatusDisplayLine(string text, StatusLineKind kind)
        {
            Text = text;
            Kind = kind;
        }

        public override string ToString()
        {
            return Text;
        }
    }

    private sealed class StatusTotals
    {
        public int DeadlyAdd;
        public int DeadlyStacks;
        public int DeadlyPerStack = 1;
        public int StrongPercent;
        public int StrongStacks;
        public int StrongPercentPerStack = 10;
        public int ArmoredPercent;
        public int ArmoredStacks;
        public int ArmoredPercentPerStack = 10;
        public int ArmoredDefenseAdded;
        public int EnemyArmoredPercent;
        public int EnemyArmoredStacks;
        public int EnemyArmoredPerStack = 10;
        public int EnemyDefense;
        public int EnemyPoisonStacks;
        public int EnemyPoisonPercent = 2;
        public int EnemyPoisonAdded;
        public int PlayerPoisonStacks;
        public int PlayerPoisonPercent = 2;
        public int PlayerPoisonAdded;
        public readonly List<string> EnemyPoisonSources = new List<string>();
        public readonly List<string> PlayerPoisonSources = new List<string>();

        private readonly HashSet<StatusEffectType> _playerTypes = new HashSet<StatusEffectType>();
        private readonly HashSet<StatusEffectType> _enemyTypes = new HashSet<StatusEffectType>();
        private readonly Dictionary<StatusEffectType, int> _playerStacks = new Dictionary<StatusEffectType, int>();
        private readonly Dictionary<StatusEffectType, int> _enemyStacks = new Dictionary<StatusEffectType, int>();
        private readonly Dictionary<StatusEffectType, double> _playerMult = new Dictionary<StatusEffectType, double>();
        private readonly Dictionary<StatusEffectType, double> _enemyMult = new Dictionary<StatusEffectType, double>();

        public int PlayerActiveTypes
        {
            get { return _playerTypes.Count; }
        }

        public int EnemyActiveTypes
        {
            get { return _enemyTypes.Count; }
        }

        public int PlayerActiveStacks { get; private set; }
        public int EnemyActiveStacks { get; private set; }

        public int GetActiveTypes(bool enemy)
        {
            return enemy ? _enemyTypes.Count : _playerTypes.Count;
        }

        public int GetStacks(bool enemy, StatusEffectType type)
        {
            Dictionary<StatusEffectType, int> dict = enemy ? _enemyStacks : _playerStacks;
            return dict.TryGetValue(type, out int value) ? value : 0;
        }

        public bool HasStatus(bool enemy, StatusEffectType type)
        {
            return (enemy ? _enemyTypes : _playerTypes).Contains(type);
        }

        public double GetMultiplier(bool enemy, StatusEffectType type)
        {
            Dictionary<StatusEffectType, double> dict = enemy ? _enemyMult : _playerMult;
            return dict.TryGetValue(type, out double value) ? value : 1.0;
        }

        public void MultiplyLive(bool enemy, StatusEffectType type, double multiplier)
        {
            if (multiplier <= 0)
            {
                return;
            }

            Dictionary<StatusEffectType, double> dict = enemy ? _enemyMult : _playerMult;
            dict[type] = GetMultiplier(enemy, type) * multiplier;
        }

        public void RegisterLive(bool enemy, StatusEffectType type, int stacks)
        {
            if (stacks <= 0)
            {
                return;
            }

            (enemy ? _enemyTypes : _playerTypes).Add(type);
            Dictionary<StatusEffectType, int> dict = enemy ? _enemyStacks : _playerStacks;
            dict[type] = GetStacks(enemy, type) + stacks;
            if (enemy)
            {
                EnemyActiveStacks += stacks;
            }
            else
            {
                PlayerActiveStacks += stacks;
            }
        }

        public void Grant(bool enemy, StatusEffectType type, int stacks, string source)
        {
            if (stacks <= 0)
            {
                return;
            }

            // A status granted during the turn triggers with the rest of that
            // status, so it adds stacks to the same total (and counters).
            RegisterLive(enemy, type, stacks);
            double multiplier = GetMultiplier(enemy, type);
            if (enemy)
            {
                if (type == StatusEffectType.Armored)
                {
                    EnemyArmoredStacks += stacks;
                    EnemyArmoredPercent += RoundAmount(EnemyArmoredPerStack * (double)stacks * multiplier);
                }
                else if (type == StatusEffectType.Poison)
                {
                    EnemyPoisonStacks += stacks;
                    EnemyPoisonAdded += stacks;
                    if (!string.IsNullOrEmpty(source))
                    {
                        EnemyPoisonSources.Add(source + " +" + stacks);
                    }
                }
                return;
            }

            switch (type)
            {
                case StatusEffectType.Deadly:
                    DeadlyStacks += stacks;
                    DeadlyAdd += RoundAmount(DeadlyPerStack * (double)stacks * multiplier);
                    break;
                case StatusEffectType.Strong:
                    StrongStacks += stacks;
                    StrongPercent += RoundAmount(StrongPercentPerStack * (double)stacks * multiplier);
                    break;
                case StatusEffectType.Armored:
                    ArmoredStacks += stacks;
                    ArmoredPercent += RoundAmount(ArmoredPercentPerStack * (double)stacks * multiplier);
                    break;
                case StatusEffectType.Poison:
                    PlayerPoisonStacks += stacks;
                    PlayerPoisonAdded += stacks;
                    if (!string.IsNullOrEmpty(source))
                    {
                        PlayerPoisonSources.Add(source + " +" + stacks);
                    }
                    break;
            }
        }

        public bool BoostMultiplier(bool enemy, StatusEffectType type, Modification modification, int repeat)
        {
            if (!HasStatus(enemy, type))
            {
                return false;
            }

            int oldInt = Math.Max(1, (int)Math.Round(GetMultiplier(enemy, type), MidpointRounding.AwayFromZero));
            int newInt = Math.Max(1, ApplyScaled(oldInt, modification, Math.Max(1, repeat)));
            if (newInt == oldInt)
            {
                return false;
            }

            double oldMult = GetMultiplier(enemy, type);
            double newMult = newInt;
            (enemy ? _enemyMult : _playerMult)[type] = newMult;
            double delta = newMult - oldMult;
            int stacks = GetStacks(enemy, type);
            if (stacks <= 0)
            {
                return true;
            }

            if (enemy)
            {
                if (type == StatusEffectType.Armored)
                {
                    EnemyArmoredPercent += RoundAmount(EnemyArmoredPerStack * (double)stacks * delta);
                }
                return true;
            }

            switch (type)
            {
                case StatusEffectType.Deadly:
                    DeadlyAdd += RoundAmount(DeadlyPerStack * (double)stacks * delta);
                    break;
                case StatusEffectType.Strong:
                    StrongPercent += RoundAmount(StrongPercentPerStack * (double)stacks * delta);
                    break;
                case StatusEffectType.Armored:
                    ArmoredPercent += RoundAmount(ArmoredPercentPerStack * (double)stacks * delta);
                    break;
            }
            return true;
        }
    }

    private static void ReadStatusEffects(CombatManager cm, StatusTotals totals)
    {
        ReadStatusEffects(cm.playerStatusEffectsHandler, totals, false);
        ReadStatusEffects(cm.enemyStatusEffectsHandler, totals, true);
        try
        {
            if (cm.enemyHandler != null)
            {
                totals.EnemyDefense = Math.Max(0, cm.enemyHandler.CurrentDefenseValue);
            }
        }
        catch
        {
            totals.EnemyDefense = 0;
        }
    }

    private static void ReadStatusEffects(StatusEffectHandler handler, StatusTotals totals, bool enemy)
    {
        if (handler == null)
        {
            return;
        }

        Il2CppSystem.Collections.Generic.IReadOnlyList<StatusEffectInstance> active = null;
        try
        {
            active = handler.GetActiveStatusEffects();
        }
        catch
        {
            active = null;
        }

        Il2CppSystem.Collections.Generic.ICollection<StatusEffectInstance> activeList = active != null
            ? active.TryCast<Il2CppSystem.Collections.Generic.ICollection<StatusEffectInstance>>()
            : null;
        if (activeList == null)
        {
            return;
        }

        for (int i = 0; i < activeList.Count; i++)
        {
            StatusEffectInstance instance = active[i];
            if (instance == null || instance.definition == null)
            {
                continue;
            }

            int stacks = instance.instances;
            if (stacks <= 0)
            {
                continue;
            }

            float effectMultiplier = 1f;
            try
            {
                if (instance.effectMultiplier != null && instance.effectMultiplier.ModifiedValue > 0)
                {
                    effectMultiplier = instance.effectMultiplier.ModifiedValue;
                }
            }
            catch
            {
            }

            StatusEffect def = instance.definition;
            StatusEffectType type = def.effectType;
            totals.RegisterLive(enemy, type, stacks);
            totals.MultiplyLive(enemy, type, effectMultiplier);

            if (enemy)
            {
                if (type == StatusEffectType.Armored)
                {
                    ArmoredStatusEffect armored = def.TryCast<ArmoredStatusEffect>();
                    if (armored != null && armored.addedPercentage != 0)
                    {
                        totals.EnemyArmoredPerStack = armored.addedPercentage;
                        totals.EnemyArmoredStacks += stacks;
                        totals.EnemyArmoredPercent += RoundAmount(armored.addedPercentage * (double)stacks * effectMultiplier);
                    }
                }
                else if (type == StatusEffectType.Poison)
                {
                    PoisonStatusEffect poison = def.TryCast<PoisonStatusEffect>();
                    if (poison != null && poison.damagePercentage > 0)
                    {
                        totals.EnemyPoisonPercent = poison.damagePercentage;
                    }
                    totals.EnemyPoisonStacks += stacks;
                }

                continue;
            }

            switch (type)
            {
                case StatusEffectType.Deadly:
                {
                    DeadlyStatusEffect deadly = def.TryCast<DeadlyStatusEffect>();
                    if (deadly != null && deadly.addedMultPerInstance != 0)
                    {
                        totals.DeadlyPerStack = deadly.addedMultPerInstance;
                        totals.DeadlyStacks += stacks;
                        totals.DeadlyAdd += RoundAmount(deadly.addedMultPerInstance * (double)stacks * effectMultiplier);
                    }
                    break;
                }
                case StatusEffectType.Strong:
                {
                    StrongStatusEffect strong = def.TryCast<StrongStatusEffect>();
                    if (strong != null && strong.addedPercentage != 0)
                    {
                        totals.StrongPercentPerStack = strong.addedPercentage;
                        totals.StrongStacks += stacks;
                        totals.StrongPercent += RoundAmount(strong.addedPercentage * (double)stacks * effectMultiplier);
                    }
                    break;
                }
                case StatusEffectType.Armored:
                {
                    ArmoredStatusEffect armored = def.TryCast<ArmoredStatusEffect>();
                    if (armored != null && armored.addedPercentage != 0)
                    {
                        totals.ArmoredPercentPerStack = armored.addedPercentage;
                        totals.ArmoredStacks += stacks;
                        totals.ArmoredPercent += RoundAmount(armored.addedPercentage * (double)stacks * effectMultiplier);
                    }
                    break;
                }
                case StatusEffectType.Poison:
                {
                    PoisonStatusEffect poison = def.TryCast<PoisonStatusEffect>();
                    if (poison != null && poison.damagePercentage > 0)
                    {
                        totals.PlayerPoisonPercent = poison.damagePercentage;
                    }
                    totals.PlayerPoisonStacks += stacks;
                    break;
                }
            }
        }
    }

    private static void BuildStatusLines(CombatPreview preview, StatusTotals statuses)
    {
        preview.StatusLines.Clear();

        if (statuses.DeadlyAdd != 0)
        {
            preview.StatusLines.Add(new StatusDisplayLine(
                $"Deadly: {Signed(statuses.DeadlyAdd)} Mult ({StackText(statuses.DeadlyStacks)})",
                StatusLineKind.Deadly));
        }

        if (statuses.StrongPercent != 0)
        {
            preview.StatusLines.Add(new StatusDisplayLine(
                $"Strong: {Signed(statuses.StrongPercent)}% damage ({StackText(statuses.StrongStacks)})",
                StatusLineKind.Strong));
        }

        if (statuses.ArmoredPercent != 0)
        {
            preview.StatusLines.Add(new StatusDisplayLine(
                $"Armored: {Signed(statuses.ArmoredDefenseAdded)} Defense ({Signed(statuses.ArmoredPercent)}%, {StackText(statuses.ArmoredStacks)})",
                StatusLineKind.Armored));
        }

        if (statuses.EnemyArmoredStacks > 0)
        {
            preview.StatusLines.Add(new StatusDisplayLine(
                $"Armored (Enemy): -{statuses.EnemyDefense} Attack ({Signed(statuses.EnemyArmoredPercent)}%, {StackText(statuses.EnemyArmoredStacks)})",
                StatusLineKind.Armored));
        }
        else if (statuses.EnemyDefense > 0)
        {
            preview.StatusLines.Add(new StatusDisplayLine(
                $"Enemy Defense: -{statuses.EnemyDefense} Attack",
                StatusLineKind.Neutral));
        }

        preview.StatusLines.Add(new StatusDisplayLine(preview.PoisonOnEnemyLine, StatusLineKind.Poison));
        preview.StatusLines.Add(new StatusDisplayLine(preview.PoisonOnPlayerLine, StatusLineKind.Poison));
    }

    private static string StackText(int stacks)
    {
        return stacks + (stacks == 1 ? " stack" : " stacks");
    }

    private static string Signed(int value)
    {
        return (value >= 0 ? "+" : "") + value.ToString();
    }

    private static int RoundAmount(double value)
    {
        return (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }

    private static long RoundPercentLong(long current, int percent)
    {
        return (long)Math.Round(current * percent / 100.0, MidpointRounding.AwayFromZero);
    }

    private static void BuildPoison(CombatManager cm, CombatPreview preview, StatusTotals statuses)
    {
        PoisonResult enemy = ComputePoison(
            statuses.EnemyPoisonStacks,
            statuses.EnemyPoisonAdded,
            statuses.EnemyPoisonPercent,
            statuses.GetMultiplier(true, StatusEffectType.Poison),
            cm.enemyHandler != null ? cm.enemyHandler.RuntimeMaxHealth : 0,
            cm.enemyHandler != null ? cm.enemyHandler.TryCast<ICharacterHandler>() : null,
            statuses.EnemyPoisonSources);
        PoisonResult player = ComputePoison(
            statuses.PlayerPoisonStacks,
            statuses.PlayerPoisonAdded,
            statuses.PlayerPoisonPercent,
            statuses.GetMultiplier(false, StatusEffectType.Poison),
            cm.playerHandler != null ? cm.playerHandler.RuntimeMaxHealth : 0,
            cm.playerHandler != null ? cm.playerHandler.TryCast<ICharacterHandler>() : null,
            statuses.PlayerPoisonSources);

        preview.PoisonOnEnemy = enemy.Damage;
        preview.PoisonOnPlayer = player.Damage;
        preview.PoisonOnEnemyLine = "Poison on Enemy: " + enemy.Detail;
        preview.PoisonOnPlayerLine = "Poison on Player: " + player.Detail;
    }

    private sealed class PoisonResult
    {
        public int Damage;
        public int Stacks;
        public int Percent;
        public int MaxHealth;
        public int Raw;
        public int Calc;
        public float EffectMultiplier = 1f;
        public string Detail = "none";
    }

    private static PoisonResult ComputePoison(
        int totalStacks,
        int addedStacks,
        int percent,
        double effectMultiplier,
        int maxHealth,
        ICharacterHandler target,
        List<string> sources)
    {
        PoisonResult result = new PoisonResult();
        result.MaxHealth = Math.Max(0, maxHealth);
        int stacks = Math.Max(0, totalStacks);
        if (stacks <= 0 || percent <= 0 || result.MaxHealth <= 0)
        {
            return result;
        }

        // Game rule: damagePercentage percent of max Health per stack. Count every
        // stack applied this turn (dice, items, consumables), then turn it into the
        // poison damage the enemy takes on its turn.
        int raw = (int)(result.MaxHealth * (double)percent * stacks * effectMultiplier / 100.0);
        int calc = PoisonDamage(raw, target);
        result.Stacks = stacks;
        result.Percent = percent;
        result.Raw = raw;
        result.Calc = calc;
        result.EffectMultiplier = (float)effectMultiplier;
        result.Damage = calc;

        string stackWord = stacks == 1 ? "stack" : "stacks";
        if (target == null)
        {
            result.Detail = $"{calc} damage";
            return result;
        }

        if (addedStacks > 0)
        {
            int liveStacks = Math.Max(0, stacks - addedStacks);
            int liveRaw = (int)(result.MaxHealth * (double)percent * liveStacks * effectMultiplier / 100.0);
            int liveCalc = PoisonDamage(liveRaw, target);
            string sourceText = sources != null && sources.Count > 0
                ? "this turn: " + string.Join(", ", sources)
                : $"this turn: +{addedStacks} stacks";
            if (liveStacks > 0)
            {
                result.Detail = $"{calc} damage (was {liveCalc}; {percent}% × {liveStacks} → {stacks} {stackWord} of {result.MaxHealth} max Health; {sourceText})";
            }
            else
            {
                result.Detail = $"{calc} damage ({percent}% × {stacks} {stackWord} of {result.MaxHealth} max Health; {sourceText})";
            }
        }
        else
        {
            result.Detail = $"{calc} damage ({percent}% × {stacks} {stackWord} of {result.MaxHealth} max Health)";
        }

        return result;
    }

    private static int PoisonDamage(int raw, ICharacterHandler target)
    {
        int calc = raw;
        try
        {
            if (target != null)
            {
                calc = DamageCalculator.Calculate(raw, DamageType.Poison, target);
            }
        }
        catch
        {
            calc = raw;
        }

        return Math.Max(0, calc);
    }

    private static void ProcessSlots(
        Il2CppReferenceArray<ItemSlot> slots,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>> selectedDice,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Combo> combos,
        ItemManager im,
        ProjectedState state,
        CombatPreview preview,
        bool defenseOnly,
        StatusTotals statuses)
    {
        if (slots == null)
        {
            return;
        }

        for (int i = 0; i < slots.Length; i++)
        {
            ItemSlot slot = slots[i];
            Item item = slot != null ? slot.item : null;
            if (item == null || item.abilities == null)
            {
                continue;
            }

            string itemName = !string.IsNullOrWhiteSpace(item.itemName) ? item.itemName : "Item";
            ProcessAbilities(item.abilities, itemName, item, selectedDice, combos, im, state, preview, defenseOnly, statuses, 1);
        }
    }

    private static void ProcessDiceAbilities(
        Il2CppSystem.Collections.Generic.List<SelectedDice> diceList,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>> selectedDice,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Combo> combos,
        ItemManager im,
        ProjectedState state,
        CombatPreview preview,
        StatusTotals statuses,
        int activations)
    {
        if (diceList == null)
        {
            return;
        }

        for (int i = 0; i < diceList.Count; i++)
        {
            SelectedDice selected = diceList[i];
            if (selected == null || selected.DiceObject == null)
            {
                continue;
            }

            string dieName = "Die";
            Il2CppReferenceArray<Ability> abilities = null;
            try
            {
                DiceData data = selected.DiceObject.diceData;
                if (data != null)
                {
                    if (!string.IsNullOrWhiteSpace(data.diceName))
                    {
                        dieName = data.diceName.Trim();
                    }

                    try
                    {
                        string displayName = data.DiceNameDisplay;
                        if (!string.IsNullOrWhiteSpace(displayName))
                        {
                            dieName = displayName.Trim();
                        }
                    }
                    catch
                    {
                    }

                    abilities = data.specialAbilities;
                }
            }
            catch
            {
                abilities = null;
            }

            if (abilities == null || abilities.Length == 0)
            {
                continue;
            }

            ProcessAbilities(abilities, dieName, null, selectedDice, combos, im, state, preview, false, statuses, activations);
        }
    }

    private static void ProcessAbilities(
        Il2CppReferenceArray<Ability> abilities,
        string sourceName,
        Item item,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>> selectedDice,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Combo> combos,
        ItemManager im,
        ProjectedState state,
        CombatPreview preview,
        bool defenseOnly,
        StatusTotals statuses,
        int repeat)
    {
        if (abilities == null)
        {
            return;
        }

        for (int a = 0; a < abilities.Length; a++)
        {
            Ability ability = abilities[a];
            if (ability == null)
            {
                continue;
            }

            CommonEnums.CombatState phase = ResolvePhase(ability);
            // Consumables used manually at PlayerTurn (for example, Hemlock Dust)
            // apply to the live status only after the player uses them, so they
            // are listed as excluded until they are consumed.
            bool phaseMatches = defenseOnly ? Contains(DefensePhases, phase) : Contains(ActionPhases, phase);
            if (!phaseMatches)
            {
                // An effect in another player phase (for example, PlayerTurn) can
                // still trigger. List it as excluded instead of hiding it.
                if (!defenseOnly && (phase == CommonEnums.CombatState.PlayerTurn || phase == CommonEnums.CombatState.Initialize))
                {
                    FlagUnmodeledPhaseEffects(ability, phase, sourceName, selectedDice, combos, im, preview);
                }

                continue;
            }

            bool passes;
            try
            {
                passes = EvaluateConditions(ability, phase, selectedDice, combos, im, statuses);
            }
            catch
            {
                continue;
            }

            if (!passes || ability.effects == null)
            {
                continue;
            }

            for (int e = 0; e < ability.effects.Length; e++)
            {
                ItemEffect effect = ability.effects[e];
                if (effect == null)
                {
                    continue;
                }

                try
                {
                    if (defenseOnly)
                    {
                        ProcessDefenseEffect(effect, sourceName, item, state, preview);
                    }
                    else
                    {
                        ProcessActionEffect(effect, sourceName, state, preview, statuses, repeat);
                    }
                }
                catch
                {
                    // A game update can change an effect type. Keep the lines
                    // we have instead of losing the whole overlay.
                }
            }
        }
    }

    private static void ProcessCharacterAbilities(
        PlayerHandler player,
        ItemManager im,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>> selectedDice,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Combo> combos,
        ProjectedState state,
        CombatPreview preview,
        StatusTotals statuses)
    {
        Character character = null;
        try
        {
            character = player != null ? player.characterData : null;
        }
        catch
        {
            character = null;
        }

        string characterName = "";
        try
        {
            if (character != null)
            {
                characterName = character.CharacterNameDisplay;
            }
        }
        catch
        {
        }

        Il2CppSystem.Collections.Generic.List<Ability> hidden = null;
        try
        {
            hidden = im != null ? im.hiddenAbilities : null;
        }
        catch
        {
            hidden = null;
        }

        if (hidden != null && hidden.Count > 0)
        {
            for (int i = 0; i < hidden.Count; i++)
            {
                ProcessCharacterAbility(hidden[i], characterName, selectedDice, combos, im, state, preview, statuses);
            }

            return;
        }

        // Fall back to the character's own power list when the combat item
        // manager has not filled its hidden ability list yet.
        Il2CppReferenceArray<Ability> powers = null;
        try
        {
            powers = character != null ? character.specialAbilities : null;
        }
        catch
        {
            powers = null;
        }

        if (powers == null)
        {
            return;
        }

        for (int i = 0; i < powers.Length; i++)
        {
            ProcessCharacterAbility(powers[i], characterName, selectedDice, combos, im, state, preview, statuses);
        }
    }

    private static void ProcessCharacterAbility(
        Ability ability,
        string characterName,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>> selectedDice,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Combo> combos,
        ItemManager im,
        ProjectedState state,
        CombatPreview preview,
        StatusTotals statuses)
    {
        if (ability == null)
        {
            return;
        }

        CommonEnums.CombatState phase = ResolvePhase(ability);
        bool defenseOnly = Contains(DefensePhases, phase);
        if (!defenseOnly && !Contains(ActionPhases, phase))
        {
            // PlayerTurn and Initialize powers (for example, Giant's Bane and
            // Underdog's Determination) are already part of the live Defense
            // and status values, or apply after the fight, so they are not
            // added again here.
            return;
        }

        string sourceName = characterName;
        try
        {
            string displayName = ability.DisplayNameDisplay;
            if (!string.IsNullOrWhiteSpace(displayName))
            {
                sourceName = displayName.Trim();
            }
        }
        catch
        {
        }

        if (string.IsNullOrWhiteSpace(sourceName))
        {
            sourceName = "Character Power";
        }

        bool passes;
        try
        {
            passes = EvaluateConditions(ability, phase, selectedDice, combos, im, statuses);
        }
        catch
        {
            return;
        }

        if (!passes || ability.effects == null)
        {
            return;
        }

        for (int e = 0; e < ability.effects.Length; e++)
        {
            ItemEffect effect = ability.effects[e];
            if (effect == null)
            {
                continue;
            }

            try
            {
                if (defenseOnly)
                {
                    ProcessDefenseEffect(effect, sourceName, null, state, preview);
                }
                else
                {
                    ProcessActionEffect(effect, sourceName, state, preview, statuses, 1);
                }
            }
            catch
            {
                // A game update can change an effect type. Keep the lines
                // we have instead of losing the whole overlay.
            }
        }
    }

    private static void FlagUnmodeledPhaseEffects(
        Ability ability,
        CommonEnums.CombatState phase,
        string sourceName,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>> selectedDice,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Combo> combos,
        ItemManager im,
        CombatPreview preview)
    {
        try
        {
            var context = new Il2CppSystem.ValueTuple<CommonEnums.CombatState, Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>>, ItemManager, Il2CppSystem.Collections.Generic.IReadOnlyList<Combo>, CharacterTarget>(
                phase, selectedDice, im, combos, CharacterTarget.Player);
            if (!ability.ConditionsPass(context) || ability.effects == null)
            {
                return;
            }

            for (int e = 0; e < ability.effects.Length; e++)
            {
                ItemEffect effect = ability.effects[e];
                if (effect != null)
                {
                    // List healing that needs a manual trigger (for example, a
                    // healing consumable used during the turn) in the Healing section.
                    if (IsPlayerHealingEffect(effect))
                    {
                        AddExcludedEffectLine(effect, sourceName, preview.HealingLines, MaxHealingLines);
                    }
                    else
                    {
                        AddExcludedEffectLine(effect, sourceName, preview.AttackLines, MaxAttackLines);
                    }
                }
            }
        }
        catch
        {
            // Conditions can fail for phases that are not part of the preview.
        }
    }

    private static void ProcessActionEffect(ItemEffect effect, string itemName, ProjectedState state, CombatPreview preview, StatusTotals statuses, int repeat)
    {
        ChangeValuePerValueEffect cvv = effect.TryCast<ChangeValuePerValueEffect>();
        if (cvv != null)
        {
            if (IsChanceEffect(cvv))
            {
                AddExcludedEffectLine(effect, itemName, preview.AttackLines, MaxAttackLines);
                return;
            }

            int count = state.GetCounter(cvv.counterStat);
            if (count <= 0)
            {
                return;
            }

            AddStatModification(cvv.targetStat, cvv.modification, count, cvv.counterStat, itemName, state, preview, repeat);
            return;
        }

        ForEachEffect fe = effect.TryCast<ForEachEffect>();
        if (fe != null)
        {
            if (IsChanceEffect(fe))
            {
                AddExcludedEffectLine(effect, itemName, preview.AttackLines, MaxAttackLines);
                return;
            }

            int count = state.GetCounter(fe.counterStat);
            int step = fe.x1 > 0 ? fe.x1 : 1;
            count /= step;
            if (count <= 0)
            {
                return;
            }

            AddStatModification(fe.targetStat, fe.modification, count, fe.counterStat, itemName, state, preview, repeat);
            return;
        }

        // Cutlass and similar items: add Dice Points for each attack die with a
        // given face value (for example, +36 for each 3 in the attack).
        ModifyPipsInSelectionEffect pipsInSelection = effect.TryCast<ModifyPipsInSelectionEffect>();
        if (pipsInSelection != null)
        {
            int faceIndex = (int)pipsInSelection.specificFaceType;
            if (preview.AttackPipCounts != null && faceIndex >= 0 && faceIndex <= 5)
            {
                int pip = faceIndex + 1;
                int count = pip < preview.AttackPipCounts.Length ? preview.AttackPipCounts[pip] : 0;
                if (count > 0)
                {
                    AddStatModification(GameStat.DicePoints, pipsInSelection.modification, count, null, itemName, state, preview, repeat);
                }
                return;
            }

            AddExcludedEffectLine(effect, itemName, preview.AttackLines, MaxAttackLines);
            return;
        }

        // Whetstone and similar items: multiply or change Dice Points directly.
        ModifyPipInComboValueEffect pipInCombo = effect.TryCast<ModifyPipInComboValueEffect>();
        if (pipInCombo != null)
        {
            AddStatModification(GameStat.DicePoints, pipInCombo.modification, 1, null, itemName, state, preview, repeat);
            return;
        }

        ModifyBaseMultiplierEffect mbm = effect.TryCast<ModifyBaseMultiplierEffect>();
        if (mbm != null)
        {
            AddStatModification(GameStat.Mult, mbm.modification, 1, null, itemName, state, preview, repeat);
            return;
        }

        ChangeDefenseEffect cd = effect.TryCast<ChangeDefenseEffect>();
        if (cd != null)
        {
            AddStatModification(GameStat.Defense, cd.modification, 1, null, itemName, state, preview, repeat);
            return;
        }

        ChangeGoldEffect cg = effect.TryCast<ChangeGoldEffect>();
        if (cg != null)
        {
            AddStatModification(GameStat.PlayerGold, cg.modification, 1, null, itemName, state, preview, repeat);
            return;
        }

        HealthChangeEffect hc = effect.TryCast<HealthChangeEffect>();
        if (hc != null)
        {
            bool enemyTarget = hc.target == CharacterTarget.Enemy || hc.target == CharacterTarget.Opponent;
            if (enemyTarget)
            {
                AddTextLine(preview.AttackLines, $"Enemy Health {ModAmount(hc.modification, repeat)} · {itemName}", MaxAttackLines);
            }
            else
            {
                AddHealthChange(hc.modification, 1, null, itemName, state, preview, repeat);
            }
            return;
        }

        OverhealEffect overheal = effect.TryCast<OverhealEffect>();
        if (overheal != null)
        {
            bool enemyTarget = overheal.target == CharacterTarget.Enemy || overheal.target == CharacterTarget.Opponent;
            if (enemyTarget)
            {
                AddTextLine(preview.AttackLines, $"Enemy Health {ModAmount(overheal.modification, repeat)} · {itemName}", MaxAttackLines);
            }
            else if (overheal.target == CharacterTarget.Player || overheal.target == CharacterTarget.Owner)
            {
                // Overheal heals like HealthChangeEffect, but may go above max Health.
                AddHealthChange(overheal.modification, 1, null, itemName, state, preview, repeat, true);
            }
            else
            {
                AddExcludedEffectLine(effect, itemName, preview.AttackLines, MaxAttackLines);
            }
            return;
        }

        ModifyMaxHealthEffect mmh = effect.TryCast<ModifyMaxHealthEffect>();
        if (mmh != null)
        {
            bool enemyTarget = mmh.target == CharacterTarget.Enemy || mmh.target == CharacterTarget.Opponent;
            if (enemyTarget)
            {
                AddTextLine(preview.AttackLines, $"Enemy Max Health {ModAmount(mmh.modification, repeat)} · {itemName}", MaxAttackLines);
            }
            else
            {
                int oldMax = state.MaxHealth;
                int newMax = Math.Max(0, ApplyScaled(oldMax, mmh.modification, Math.Max(1, repeat)));
                state.MaxHealth = newMax;
                AddTextLine(preview.AttackLines, $"Max Health {ModAmount(mmh.modification, repeat)} · {itemName}", MaxAttackLines);
                if (mmh.healingBehavior == ModifyMaxHealthEffect.HealingBehavior.MaintainPercentage && oldMax > 0 && newMax != oldMax)
                {
                    int healthBefore = state.Get(GameStat.PlayerHealth, 0);
                    int healthAfter = Math.Max(0, (int)Math.Round(healthBefore * (double)newMax / oldMax, MidpointRounding.AwayFromZero));
                    int heal = healthAfter - healthBefore;
                    state.Set(GameStat.PlayerHealth, healthAfter);
                    if (heal > 0)
                    {
                        state.Healing += heal;
                        AddLimited(preview.HealingLines, $"Health +{heal} · {itemName} (max Health {oldMax} → {newMax})", MaxHealingLines);
                    }
                    else if (heal < 0)
                    {
                        AddTextLine(preview.AttackLines, $"Health {heal} · {itemName} (max Health {oldMax} → {newMax})", MaxAttackLines);
                    }
                }
            }
            return;
        }

        DamageEffect de = effect.TryCast<DamageEffect>();
        if (de != null)
        {
            bool enemyTarget = de.target == CharacterTarget.Enemy || de.target == CharacterTarget.Opponent;
            string label = enemyTarget ? "Enemy Health" : "Health";
            Modification mod = new Modification(ModificationType.Subtract, de.amount, de.isPercentage);
            if (!enemyTarget)
            {
                AddStatModification(GameStat.PlayerHealth, mod, 1, null, itemName, state, preview, repeat);
            }
            else
            {
                AddTextLine(preview.AttackLines, $"{label} {ModAmount(mod, repeat)} · {itemName}", MaxAttackLines);
            }
            return;
        }

        ModifyCurrentCombosEffect currentCombos = effect.TryCast<ModifyCurrentCombosEffect>();
        if (currentCombos != null)
        {
            if (currentCombos.targetParameter == ComboParameter.Damage)
            {
                // Each trigger adds the change to the current Combo Points.
                AddStatModification(GameStat.ComboPoints, currentCombos.modification, 1, null, itemName, state, preview, repeat);
            }
            else
            {
                AddExcludedEffectLine(effect, itemName, preview.AttackLines, MaxAttackLines);
            }
            return;
        }

        ApplyStatusEffect applyStatus = effect.TryCast<ApplyStatusEffect>();
        if (applyStatus != null)
        {
            bool playerTarget = applyStatus.target == CharacterTarget.Player || applyStatus.target == CharacterTarget.Owner;
            bool enemyTarget = applyStatus.target == CharacterTarget.Enemy || applyStatus.target == CharacterTarget.Opponent;
            StatusEffectType statusType = applyStatus.statusEffectType;
            bool modeledStatus = statusType == StatusEffectType.Poison
                || (playerTarget && (statusType == StatusEffectType.Deadly
                    || statusType == StatusEffectType.Strong
                    || statusType == StatusEffectType.Armored))
                || (enemyTarget && statusType == StatusEffectType.Armored);
            if ((playerTarget || enemyTarget) && modeledStatus)
            {
                // The game applies this status during item activation or when the
                // die activates, so it triggers on the same turn.
                int stacks = Math.Max(1, repeat);
                statuses.Grant(enemyTarget, statusType, stacks, itemName);
                string stackWord = stacks == 1 ? "stack" : "stacks";
                string line = enemyTarget
                    ? $"{StatusName(statusType)} on Enemy +{stacks} {stackWord} · {itemName}"
                    : $"{StatusName(statusType)} +{stacks} {stackWord} · {itemName}";
                if (playerTarget && statusType != StatusEffectType.Poison && statusType != StatusEffectType.Deadly && statusType != StatusEffectType.Strong)
                {
                    AddLimited(preview.DefenseLines, line, MaxDefenseLines);
                }
                else
                {
                    AddLimited(preview.AttackLines, line, MaxAttackLines);
                }
            }
            else
            {
                AddExcludedEffectLine(effect, itemName, preview.AttackLines, MaxAttackLines);
            }
            return;
        }

        StatusMultiplyerEffect multiplier = effect.TryCast<StatusMultiplyerEffect>();
        if (multiplier != null)
        {
            bool playerTarget = multiplier.target == CharacterTarget.Player || multiplier.target == CharacterTarget.Owner;
            bool enemyTarget = multiplier.target == CharacterTarget.Enemy || multiplier.target == CharacterTarget.Opponent;
            if ((playerTarget || enemyTarget) && statuses.BoostMultiplier(enemyTarget, multiplier.statusEffectType, multiplier.modification, repeat))
            {
                string line = $"{StatusName(multiplier.statusEffectType)} effect {ModUnit(multiplier.modification)} · {itemName}";
                AddLimited(preview.AttackLines, line, MaxAttackLines);
            }
            return;
        }

        ModifyDiceAbilityTriggerEffect diceTrigger = effect.TryCast<ModifyDiceAbilityTriggerEffect>();
        if (diceTrigger != null)
        {
            // Passive items that add a special-die activation are already part of
            // diceSpecialAbilityActivationCount.ModifiedValue (for example, Gambler's Grogg).
            string line = $"Special Dice activations {ModUnit(diceTrigger.modification)} · {itemName}";
            AddLimited(preview.AttackLines, line, MaxAttackLines);
            return;
        }

        AddExcludedEffectLine(effect, itemName, preview.AttackLines, MaxAttackLines);
    }

    private static void MoveExcludedToBottom(List<string> lines)
    {
        if (lines == null || lines.Count < 2)
        {
            return;
        }

        List<string> included = new List<string>();
        List<string> excluded = new List<string>();
        foreach (string line in lines)
        {
            if (line != null && line.StartsWith(ExcludedPrefix, StringComparison.Ordinal))
            {
                excluded.Add(line);
            }
            else
            {
                included.Add(line);
            }
        }

        if (excluded.Count == 0)
        {
            return;
        }

        lines.Clear();
        lines.AddRange(included);
        lines.AddRange(excluded);
    }

    private static string StatusName(StatusEffectType type)
    {
        switch (type)
        {
            case StatusEffectType.Deadly:
                return "Deadly";
            case StatusEffectType.Strong:
                return "Strong";
            case StatusEffectType.Armored:
                return "Armored";
            case StatusEffectType.Poison:
                return "Poison";
            case StatusEffectType.Stun:
                return "Stun";
            case StatusEffectType.Weaken:
                return "Weaken";
            case StatusEffectType.Clever:
                return "Clever";
            default:
                return type.ToString();
        }
    }

    private static bool EvaluateConditions(
        Ability ability,
        CommonEnums.CombatState phase,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>> selectedDice,
        Il2CppSystem.Collections.Generic.IReadOnlyList<Combo> combos,
        ItemManager im,
        StatusTotals statuses)
    {
        var context = new Il2CppSystem.ValueTuple<CommonEnums.CombatState, Il2CppSystem.Collections.Generic.IReadOnlyList<Il2CppSystem.ValueTuple<DiceFace, int>>, ItemManager, Il2CppSystem.Collections.Generic.IReadOnlyList<Combo>, CharacterTarget>(
            phase, selectedDice, im, combos, CharacterTarget.Player);
        Il2CppReferenceArray<ItemActivationCheck> conditions = ability.conditions;
        if (conditions == null || conditions.Length == 0)
        {
            return ability.ConditionsPass(context);
        }

        bool hasStatusCheck = false;
        for (int i = 0; i < conditions.Length; i++)
        {
            ItemActivationCheck condition = conditions[i];
            if (condition != null && condition.TryCast<StatusEffectCountCheck>() != null)
            {
                hasStatusCheck = true;
                break;
            }
        }

        if (!hasStatusCheck)
        {
            return ability.ConditionsPass(context);
        }

        // Statuses applied earlier in the turn (by dice or by items in earlier
        // slots) count for conditions such as Gemstudded Gorget's "the enemy has
        // at least 1 status effect".
        for (int i = 0; i < conditions.Length; i++)
        {
            ItemActivationCheck condition = conditions[i];
            if (condition == null)
            {
                continue;
            }

            StatusEffectCountCheck statusCheck = condition.TryCast<StatusEffectCountCheck>();
            if (statusCheck != null)
            {
                bool enemy = statusCheck.target == CharacterTarget.Enemy || statusCheck.target == CharacterTarget.Opponent;
                int count = statusCheck.effectType == StatusEffectType.None
                    ? statuses.GetActiveTypes(enemy)
                    : statuses.GetStacks(enemy, statusCheck.effectType);
                bool? result = EvaluateComparison(statusCheck.comparison, count);
                if (result.HasValue)
                {
                    if (!result.Value)
                    {
                        return false;
                    }
                }
                else if (!condition.CheckCondition(context))
                {
                    return false;
                }
            }
            else if (!condition.CheckCondition(context))
            {
                return false;
            }
        }

        return true;
    }

    private static bool? EvaluateComparison(Comparison comparison, int value)
    {
        int target = comparison.targetValue;
        switch (comparison.checkType)
        {
            case ComparisonType.Exactly:
                return value == target;
            case ComparisonType.LessThan:
                return value < target;
            case ComparisonType.GreaterThan:
                return value > target;
            case ComparisonType.LessOrEqual:
                return value <= target;
            case ComparisonType.GreaterOrEqual:
                return value >= target;
            case ComparisonType.DivisibleBy:
                return target != 0 && value % target == 0;
            case ComparisonType.IsOdd:
                return value % 2 != 0;
            case ComparisonType.IsEven:
                return value % 2 == 0;
            default:
                return null;
        }
    }

    private static void ProcessDefenseEffect(ItemEffect effect, string itemName, Item item, ProjectedState state, CombatPreview preview)
    {
        ChangeDefenseEffect cd = effect.TryCast<ChangeDefenseEffect>();
        if (cd != null)
        {
            AddDefenseStatModification(GameStat.Defense, cd.modification, 1, null, itemName, state, preview);
            return;
        }

        ChangeValuePerValueEffect cvv = effect.TryCast<ChangeValuePerValueEffect>();
        if (cvv != null && cvv.targetStat == GameStat.Defense && !IsChanceEffect(cvv))
        {
            int count = state.GetCounter(cvv.counterStat);
            if (count > 0)
            {
                AddDefenseStatModification(GameStat.Defense, cvv.modification, count, cvv.counterStat, itemName, state, preview);
            }
            return;
        }

        ForEachEffect fe = effect.TryCast<ForEachEffect>();
        if (fe != null && fe.targetStat == GameStat.Defense && !IsChanceEffect(fe))
        {
            int count = state.GetCounter(fe.counterStat);
            int step = fe.x1 > 0 ? fe.x1 : 1;
            count /= step;
            if (count > 0)
            {
                AddDefenseStatModification(GameStat.Defense, fe.modification, count, fe.counterStat, itemName, state, preview);
            }
            return;
        }

        // Defense-phase effects that are not Defense stat changes (statuses,
        // damage, Gold, and so on) are not part of the Defense total.
        AddExcludedEffectLine(effect, itemName, preview.DefenseLines, MaxDefenseLines);
    }

    private static bool IsChanceEffect(ItemEffect effect)
    {
        // Chance-gated effects can fail their roll, so they never belong in a
        // guaranteed numeric total.
        try
        {
            if (effect.TryCast<ChanceEffect>() != null)
            {
                return true;
            }
        }
        catch
        {
            // Fall through to the text check.
        }

        string text = SafeText(effect);
        return !string.IsNullOrEmpty(text) && text.IndexOf("chance", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static void AddStatModification(
        GameStat target,
        Modification modification,
        int count,
        GameStat? counter,
        string itemName,
        ProjectedState state,
        CombatPreview preview,
        int repeat = 1)
    {
        if (count <= 0)
        {
            return;
        }

        if (target == GameStat.PlayerHealth)
        {
            AddHealthChange(modification, count, counter, itemName, state, preview, repeat);
            return;
        }

        int times = Math.Max(1, repeat);
        ApplyModification(state, target, modification, count * times);
        string line;
        if (times > 1)
        {
            line = $"{StatLabel(target)} {ModAmount(modification, count * times)} · {itemName}";
            if (counter.HasValue)
            {
                line += $" ({ModUnit(modification)} × {count} {CounterLabel(counter.Value, count)} × {times} activations)";
            }
        }
        else
        {
            line = BuildModLine(StatLabel(target), modification, count, counter, itemName);
        }

        if (!IsIncludedInTotals(target))
        {
            line = ExcludedPrefix + line;
        }

        if (target == GameStat.Defense)
        {
            AddLimited(preview.DefenseLines, line, MaxDefenseLines);
        }
        else
        {
            AddLimited(preview.AttackLines, line, MaxAttackLines);
        }
    }

    private static void AddHealthChange(
        Modification modification,
        int count,
        GameStat? counter,
        string itemName,
        ProjectedState state,
        CombatPreview preview,
        int repeat,
        bool allowOverheal = false)
    {
        if (count <= 0)
        {
            return;
        }

        int times = Math.Max(1, repeat);
        int multiplier = count * times;
        int before = state.Get(GameStat.PlayerHealth, 0);
        long delta = 0;
        ModificationType type = modification.modificationType;
        bool percent = modification.isPercentage || type == ModificationType.Percentage;
        if (type == ModificationType.Add || type == ModificationType.Subtract || type == ModificationType.Percentage)
        {
            // Game rule: Health percentages use max Health, not current Health.
            // For example, "Health +3%" heals 3% of max Health.
            long step = percent ? RoundPercent(state.MaxHealth, modification.modifierValue) : modification.modifierValue;
            long total = step * multiplier;
            delta = type == ModificationType.Subtract ? -total : total;
        }
        else if (type == ModificationType.SetValue)
        {
            // For example, "Health = 100%" sets Health to max Health.
            long target = percent ? RoundPercent(state.MaxHealth, modification.modifierValue) : modification.modifierValue;
            delta = target - before;
        }
        else
        {
            delta = (long)ApplyScaled(before, modification, multiplier) - before;
        }

        int after = ClampToInt(Math.Max(0L, before + delta));
        if (delta > 0 && !allowOverheal)
        {
            // Game rule: normal healing stops at max Health. Only Overheal can
            // go above it. Health already above max (from an earlier Overheal)
            // is not raised further by a normal heal.
            int cap = Math.Max(before, state.MaxHealth);
            if (after > cap)
            {
                after = cap;
            }
        }

        int change = after - before;
        state.Set(GameStat.PlayerHealth, after);
        string line = BuildModLine("Health", modification, multiplier, counter, itemName);
        if (times > 1)
        {
            line = $"Health {ModAmount(modification, multiplier)} · {itemName}";
            if (counter.HasValue)
            {
                line += $" ({ModUnit(modification)} × {count} {CounterLabel(counter.Value, count)} × {times} activations)";
            }
        }

        bool healingEffect = delta > 0 || (delta == 0 && type == ModificationType.SetValue);
        if (healingEffect)
        {
            if (change > 0)
            {
                state.Healing += change;
            }

            AddLimited(preview.HealingLines, line, MaxHealingLines);
        }
        else if (change < 0)
        {
            AddLimited(preview.AttackLines, line, MaxAttackLines);
        }
    }

    private static bool IsPlayerHealingEffect(ItemEffect effect)
    {
        try
        {
            HealthChangeEffect hc = effect.TryCast<HealthChangeEffect>();
            if (hc != null)
            {
                if (hc.target == CharacterTarget.Enemy || hc.target == CharacterTarget.Opponent)
                {
                    return false;
                }

                Modification modification = hc.modification;
                switch (modification.modificationType)
                {
                    case ModificationType.Add:
                    case ModificationType.Percentage:
                    case ModificationType.SetValue:
                        return true;
                    case ModificationType.Multiply:
                        return modification.modifierValue > 1;
                    default:
                        return false;
                }
            }

            OverhealEffect overheal = effect.TryCast<OverhealEffect>();
            if (overheal != null)
            {
                return overheal.target == CharacterTarget.Player || overheal.target == CharacterTarget.Owner;
            }
        }
        catch
        {
        }

        return false;
    }

    private static bool IsIncludedInTotals(GameStat target)
    {
        return target == GameStat.Mult
            || target == GameStat.DicePoints
            || target == GameStat.ComboPoints
            || target == GameStat.Defense
            || target == GameStat.PlayerHealth
            || target == GameStat.PlayerGold;
    }

    private static void AddDefenseStatModification(
        GameStat target,
        Modification modification,
        int count,
        GameStat? counter,
        string itemName,
        ProjectedState state,
        CombatPreview preview)
    {
        ApplyModification(state, target, modification, count);
        AddLimited(preview.DefenseLines, BuildModLine(StatLabel(target), modification, count, counter, itemName), MaxDefenseLines);
    }

    private static string BuildModLine(string label, Modification modification, int count, GameStat? counter, string itemName)
    {
        string line = $"{label} {ModAmount(modification, count)} · {itemName}";
        if (counter.HasValue)
        {
            line += $" ({ModUnit(modification)} × {count} {CounterLabel(counter.Value, count)})";
        }

        return line;
    }

    private static void AddExcludedEffectLine(ItemEffect effect, string itemName, List<string> lines, int maxLines)
    {
        string text = SafeText(effect);
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        AddTextLine(lines, $"{ExcludedPrefix}{text} · {itemName}", maxLines);
    }

    private static string SafeText(ItemEffect effect)
    {
        try
        {
            string text = effect.UserFacingText;
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text.Trim();
            }
        }
        catch
        {
            // Fall through to the other text fields.
        }

        try
        {
            string text = effect.effectName;
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text.Trim();
            }

            return effect.TextRepresentation ?? "";
        }
        catch
        {
            return "";
        }
    }

    private static void ApplyModification(ProjectedState state, GameStat target, Modification modification, int count)
    {
        if (count <= 0)
        {
            return;
        }

        int before = state.GetForTarget(target);
        int after = ClampStatMinimum(target, ApplyScaled(before, modification, count));
        state.Set(target, after);
    }

    private static int ClampStatMinimum(GameStat target, int value)
    {
        // The game keeps Defense, Health, and Gold at 0 or more after each
        // item step. This makes item order matter: a penalty in an early slot
        // cannot make the stat negative, so later bonuses start from 0.
        if (value < 0 && (target == GameStat.Defense || target == GameStat.PlayerHealth || target == GameStat.PlayerGold))
        {
            return 0;
        }

        return value;
    }

    private static int ApplyScaled(int current, Modification modification, int count)
    {
        if (count <= 0)
        {
            return current;
        }

        long value = modification.modifierValue;
        long result = current;
        switch (modification.modificationType)
        {
            case ModificationType.Add:
            {
                long step = modification.isPercentage ? RoundPercent(current, value) : value;
                result = current + step * count;
                break;
            }
            case ModificationType.Subtract:
            {
                long step = modification.isPercentage ? RoundPercent(current, value) : value;
                result = current - step * count;
                break;
            }
            case ModificationType.Multiply:
            {
                int loops = Math.Min(count, 64);
                for (int i = 0; i < loops; i++)
                {
                    result = modification.isPercentage ? result + RoundPercent((int)result, value) : result * value;
                    result = ClampToInt(result);
                }
                break;
            }
            case ModificationType.Divide:
            {
                int loops = Math.Min(count, 64);
                for (int i = 0; i < loops; i++)
                {
                    result = result / Math.Max(1, value);
                }
                break;
            }
            case ModificationType.Percentage:
            {
                int loops = Math.Min(count, 64);
                for (int i = 0; i < loops; i++)
                {
                    result = result + RoundPercent((int)result, value);
                    result = ClampToInt(result);
                }
                break;
            }
            case ModificationType.SetValue:
            {
                result = modification.isPercentage ? RoundPercent(current, value) : value;
                break;
            }
            default:
                result = current;
                break;
        }

        return ClampToInt(result);
    }

    private static long RoundPercent(int current, long percent)
    {
        return (long)Math.Round(current * percent / 100.0, MidpointRounding.AwayFromZero);
    }

    private static int ClampToInt(long value)
    {
        if (value > int.MaxValue)
        {
            return int.MaxValue;
        }

        if (value < int.MinValue)
        {
            return int.MinValue;
        }

        return (int)value;
    }

    private static CommonEnums.CombatState ResolvePhase(Ability ability)
    {
        try
        {
            return ability.ResolvedPhase(CharacterTarget.Player);
        }
        catch
        {
            return ability.activationPhase;
        }
    }

    private static bool Contains(CommonEnums.CombatState[] values, CommonEnums.CombatState value)
    {
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] == value)
            {
                return true;
            }
        }

        return false;
    }

    private static void AddLimited(List<string> lines, string line, int maxLines)
    {
        if (string.IsNullOrWhiteSpace(line) || lines.Count >= maxLines)
        {
            return;
        }

        if (!lines.Contains(line))
        {
            lines.Add(line);
        }
    }

    private static void AddTextLine(List<string> lines, string line, int maxLines)
    {
        AddLimited(lines, line, maxLines);
    }

    private static string ModAmount(Modification modification, int count)
    {
        if (modification.modificationType == ModificationType.Add || modification.modificationType == ModificationType.Subtract)
        {
            return ModUnit(new Modification(modification.modificationType, modification.modifierValue * count, modification.isPercentage));
        }

        if (count > 1)
        {
            return $"{ModUnit(modification)} ×{count}";
        }

        return ModUnit(modification);
    }

    private static string ModUnit(Modification modification)
    {
        int value = modification.modifierValue;
        string suffix = modification.isPercentage ? "%" : "";
        switch (modification.modificationType)
        {
            case ModificationType.Add:
                return (value >= 0 ? "+" : "") + value.ToString() + suffix;
            case ModificationType.Subtract:
                return "-" + Math.Abs(value).ToString() + suffix;
            case ModificationType.Multiply:
                return "×" + value.ToString() + suffix;
            case ModificationType.Divide:
                return "÷" + value.ToString() + suffix;
            case ModificationType.SetValue:
                return "= " + value.ToString() + suffix;
            case ModificationType.Percentage:
                return (value >= 0 ? "+" : "") + value.ToString() + "%";
            default:
                return value.ToString() + suffix;
        }
    }

    private static string StatLabel(GameStat stat)
    {
        switch (stat)
        {
            case GameStat.Mult:
                return "Mult";
            case GameStat.DicePoints:
                return "Dice Points";
            case GameStat.ComboPoints:
                return "Combo Points";
            case GameStat.PlayerHealth:
                return "Health";
            case GameStat.PlayerGold:
                return "Gold";
            case GameStat.Defense:
                return "Defense";
            case GameStat.UnusedRerolls:
                return "Rerolls";
            case GameStat.MaxRerolls:
                return "Max Rerolls";
            case GameStat.ActiveDiceCount:
                return "Active Dice";
            case GameStat.HandDiceSize:
                return "Hand Size";
            case GameStat.SubmittedDice:
                return "Selected Dice";
            case GameStat.UnsubmittedDice:
                return "Unselected Dice";
            case GameStat.PlayerActiveStatusEffects:
                return "Active Statuses";
            case GameStat.EnemyActiveStatusEffects:
                return "Enemy Active Statuses";
            default:
                return stat.ToString();
        }
    }

    private static string CounterLabel(GameStat stat, int count)
    {
        switch (stat)
        {
            case GameStat.UnusedRerolls:
                return count == 1 ? "unused reroll" : "unused rerolls";
            case GameStat.SubmittedRelevantDice:
                return count == 1 ? "die in combos" : "dice in combos";
            case GameStat.SubmittedDice:
                return count == 1 ? "selected die" : "selected dice";
            case GameStat.UnsubmittedDice:
                return count == 1 ? "unselected die" : "unselected dice";
            case GameStat.DiceWithPipValue6:
                return count == 1 ? "die showing 6" : "dice showing 6";
            case GameStat.ActiveCombos:
                return count == 1 ? "active combo" : "active combos";
            case GameStat.PlayerGold:
                return count == 1 ? "Gold" : "Gold";
            case GameStat.PlayerHealth:
                return count == 1 ? "Health" : "Health";
            case GameStat.DicePoints:
                return "Dice Points";
            case GameStat.ComboPoints:
                return "Combo Points";
            case GameStat.HandDiceSize:
                return count == 1 ? "card in hand" : "cards in hand";
            case GameStat.PlayerActiveStatusEffects:
            case GameStat.EnemyActiveStatusEffects:
                return count == 1 ? "status effect" : "status effects";
            case GameStat.PlayerStatusEffectInstances:
            case GameStat.EnemyStatusEffectInstances:
                return count == 1 ? "status stack" : "status stacks";
            default:
                return stat.ToString();
        }
    }

    private sealed class ProjectedState
    {
        private readonly Dictionary<GameStat, int> _values = new Dictionary<GameStat, int>();
        public StatusTotals Statuses;
        public int MaxHealth;
        public int Healing;
        public List<string> HealingLines;

        public void Set(GameStat stat, int value)
        {
            _values[stat] = value;
        }

        public int Get(GameStat stat, int fallback)
        {
            if (_values.TryGetValue(stat, out int value))
            {
                return value;
            }

            try
            {
                value = GameStatUtils.GetValue(stat);
            }
            catch
            {
                value = fallback;
            }

            _values[stat] = value;
            return value;
        }

        public int GetForTarget(GameStat stat)
        {
            return Get(stat, 0);
        }

        public int GetCounter(GameStat stat)
        {
            if (_values.TryGetValue(stat, out int value))
            {
                return value;
            }

            if (Statuses != null)
            {
                switch (stat)
                {
                    case GameStat.PlayerActiveStatusEffects:
                        return Statuses.PlayerActiveTypes;
                    case GameStat.EnemyActiveStatusEffects:
                        return Statuses.EnemyActiveTypes;
                    case GameStat.PlayerStatusEffectInstances:
                        return Statuses.PlayerActiveStacks;
                    case GameStat.EnemyStatusEffectInstances:
                        return Statuses.EnemyActiveStacks;
                }
            }

            try
            {
                return GameStatUtils.GetValue(stat);
            }
            catch
            {
                return 0;
            }
        }

        public ProjectedState Clone()
        {
            ProjectedState copy = new ProjectedState();
            copy.Statuses = Statuses;
            copy.MaxHealth = MaxHealth;
            copy.Healing = Healing;
            copy.HealingLines = HealingLines;
            foreach (KeyValuePair<GameStat, int> pair in _values)
            {
                copy._values[pair.Key] = pair.Value;
            }

            return copy;
        }
    }
}
