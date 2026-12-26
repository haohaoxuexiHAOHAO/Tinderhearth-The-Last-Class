using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Actors;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 讨伐时右键一个人，他的角色信息面板上写什么：自己人的技能全写，敌人的要见他放过才写、没见过的写未知；状态一样一行；
/// 面板上的数是此刻的，状态给的算进去；防御旁边写换算出的减免。
/// </summary>
/// <remarks>
/// 拼法用一份假文本表看，每一句写成看得出填了什么的样子；工程里那一份另有一条，核每一句都在、照工程数据拼出来读得通。
/// 一间 8 × 3 的屋：烬 (0,0)、学生 (0,2)、敌人甲 (1,1) 与敌人甲 (3,1)。面板每一项照 <see cref="Panel"/>：
/// 防御 60、K 也是 60，所以减免正好一半。
/// </remarks>
public class CharacterInfoBoxTests
{
    private static readonly TextCatalog Fake = new(new Dictionary<string, string>
    {
        ["character.jin.name"] = "Jin",
        ["character.diren1.name"] = "Foe",
        ["skill.basic_attack.name"] = "Basic",
        ["skill.defend.name"] = "Defend",
        ["skill.mark_target.name"] = "Mark",
        ["skill.condense_barrier.name"] = "Barrier",
        ["skill.emergency_treatment.name"] = "Heal",
        ["skill.command.name"] = "Command",
        ["status.commanded.name"] = "Led",
        ["status.commanded.effect"] = "you act for him",
        ["status.block.name"] = "Block",
        ["status.block.effect"] = "less {0}%",
        ["status.marked.name"] = "Marked",
        ["status.marked.total"] = "dodge -{0}%",
        ["status.burn.name"] = "Burn",
        ["status.burn.total"] = "hp -{0}",
        ["status.paralysis.name"] = "Zap",
        ["status.paralysis.total"] = "{1}% zap -{0}",
        ["status.barrier.name"] = "Shield",
        [CharacterInfoBox.BarrierKey] = "{0}: blocks {1}",
        ["attribute.strength.name"] = "STR",
        ["attribute.agility.name"] = "AGI",
        ["attribute.constitution.name"] = "CON",
        ["attribute.intellect.name"] = "INT",
        ["combat_wisdom.dull.name"] = "dull",
        ["combat_wisdom.unpredictable.name"] = "wild",
        [CharacterInfoBox.TitleKey] = "{0} Lv{1}",
        [CharacterInfoBox.VitalsKey] = "HP {0}/{1} MP {2}/{3}",
        [CharacterInfoBox.StatKey] = "{0}={1}",
        [CharacterInfoBox.StatJoinKey] = " | ",
        [CharacterInfoBox.PercentKey] = "{0}%",
        [CharacterInfoBox.DefenseKey] = "{0}({1}%)",
        [CharacterInfoBox.StackedKey] = "{0} x{1} t{2}: {3}",
        [CharacterInfoBox.HeldKey] = "{0}: {1}",
        [CharacterInfoBox.NoStatusKey] = "none",
        [CharacterInfoBox.UnknownSkillKey] = "???",
        [CharacterInfoBox.ItemKeys[PanelItem.HpRegen]] = "hpr",
        [CharacterInfoBox.ItemKeys[PanelItem.MpRegen]] = "mpr",
        [CharacterInfoBox.ItemKeys[PanelItem.PhysicalAttack]] = "patk",
        [CharacterInfoBox.ItemKeys[PanelItem.MagicAttack]] = "matk",
        [CharacterInfoBox.ItemKeys[PanelItem.PhysicalDefense]] = "pdef",
        [CharacterInfoBox.ItemKeys[PanelItem.MagicDefense]] = "mdef",
        [CharacterInfoBox.ItemKeys[PanelItem.HitRate]] = "hit",
        [CharacterInfoBox.ItemKeys[PanelItem.DodgeRate]] = "dodge",
        [CharacterInfoBox.ItemKeys[PanelItem.PhysicalCritChance]] = "pcrit",
        [CharacterInfoBox.ItemKeys[PanelItem.MagicCritChance]] = "mcrit",
        [CharacterInfoBox.ItemKeys[PanelItem.PhysicalCritMultiplier]] = "pmul",
        [CharacterInfoBox.ItemKeys[PanelItem.MagicCritMultiplier]] = "mmul",
        [CharacterInfoBox.ItemKeys[PanelItem.ToughnessMax]] = "tough",
        [CharacterInfoBox.ItemKeys[PanelItem.ActionPoints]] = "ap",
        [CharacterInfoBox.ItemKeys[PanelItem.CombatWisdom]] = "wis",
    });

    private static readonly CombatConfig Config = TestBattles.Config(panel: Panel());

    [Fact]
    public void 自己人的技能全写_敌人的没见过都写未知_一个技能一格()
    {
        var battle = Start();
        var (jin, foe) = (battle.Current, Foe(battle));

        var mine = CharacterInfoBox.For(jin, Config, Fake, new SkillSightings()).Skills;
        var theirs = CharacterInfoBox.For(foe, Config, Fake, new SkillSightings()).Skills;

        Assert.Equal(jin.Skills.Select(s => s.Id), mine.Select(s => s.SkillId));
        Assert.Equal(["Basic", "Defend", "Mark", "Barrier", "Heal", "Command"], mine.Select(s => s.Name));
        Assert.Equal(foe.Skills.Count, theirs.Count);
        Assert.All(theirs, s => Assert.Equal(new InfoSkill(null, "???"), s));
    }

    [Fact]
    public void 见过那一种敌人放过的就写出来_同一种的另一个也写()
    {
        var battle = Start();
        var seen = SkillSightings.Restore([("diren1", TestBattles.Defend.Id)]);
        var foes = battle.Combatants.Where(c => c.Side == CombatSide.Enemy).ToList();

        Assert.Equal(2, foes.Count);
        Assert.All(foes, foe => Assert.Equal(
            [null, TestBattles.Defend.Id, null],
            CharacterInfoBox.For(foe, Config, Fake, seen).Skills.Select(s => s.SkillId)));
    }

    [Fact]
    public void 名字与几级_HP_MP写此刻的数()
    {
        var battle = Start();
        var info = CharacterInfoBox.For(battle.Current, Config, Fake, new SkillSightings());

        Assert.Equal("Jin Lv1", info.Title);
        Assert.Equal("HP 100/100 MP 20/20", info.Vitals);
    }

    /// <summary>自己人写他练到的那一级，敌人写角色定义上那一级。</summary>
    [Fact]
    public void 几级照他练到的那一级_敌人照角色定义()
    {
        var growth = new PartyGrowth();
        growth.Gain(TestBattles.Character("jin"), 250, TestBattles.Growth);
        var battle = Start(growth: growth);

        Assert.Equal("Jin Lv3", CharacterInfoBox.For(battle.Current, Config, Fake, new SkillSightings()).Title);
        Assert.Equal("Foe Lv1", CharacterInfoBox.For(Foe(battle), Config, Fake, new SkillSightings()).Title);
    }

    [Fact]
    public void 没挂状态写没有状态()
    {
        var battle = Start();

        Assert.Equal(["none"], CharacterInfoBox.For(Foe(battle), Config, Fake, new SkillSightings()).Statuses);
    }

    [Fact]
    public void 标记写几层还剩几回合与一共降了多少_闪避率写降过之后的()
    {
        var battle = Start();
        var foe = Foe(battle);
        var mark = battle.Current.Skills.Single(s => s.Id == TestBattles.MarkTarget.Id);
        Assert.True(battle.UseSkill(mark, foe).Used);

        var info = CharacterInfoBox.For(foe, Config, Fake, new SkillSightings());

        Assert.Equal(["Marked x1 t3: dodge -10%"], info.Statuses);
        Assert.Contains("hit=80% | dodge=20%", info.Panel);
    }

    /// <summary>
    /// 敌人开打时挂着 3 层、每层 4 点的灼烧（4 + 3.6 + 3.24 = 10.84，一次扣 10 点）与 2 层、每层 5 点的麻痹（9.5，扣 9 点）：
    /// 掉血的写一次扣几点，向下取整，不是百分数；麻痹那一句另填被电到的几成（测试那一份配置是 0.3）。
    /// </summary>
    [Fact]
    public void 掉血的那几种写一次扣几点_麻痹另写几成()
    {
        var foeAt = new GridCell(1, 1);
        var battle = Start(holding: new Dictionary<GridCell, StatusApplication[]>
        {
            [foeAt] =
            [
                TestBattles.Holding(CombatStatusIds.Burn, layers: 3, perLayer: 4),
                TestBattles.Holding(CombatStatusIds.Paralysis, layers: 2, perLayer: 5),
            ],
        });

        var info = CharacterInfoBox.For(battle.Combatants.Single(c => c.Cell == foeAt), Config, Fake, new SkillSightings());

        Assert.Equal(["Burn x3 t10: hp -10", "Zap x2 t10: 30% zap -9"], info.Statuses);
    }

    [Fact]
    public void 格挡写它做什么_数照战斗配置()
    {
        var battle = Start();
        var jin = battle.Current;
        Assert.True(battle.UseSkill(jin.Skills.Single(s => s.Id == TestBattles.Defend.Id), jin).Used);

        Assert.Equal(["Block: less 50%"], CharacterInfoBox.For(jin, Config, Fake, new SkillSightings()).Statuses);
    }

    /// <summary>烬对学生用了指挥：学生那一页写受到指挥做什么，那一句不填数。</summary>
    [Fact]
    public void 受到指挥写它做什么()
    {
        var battle = Start();
        var student = battle.Combatants.Single(c => c.Character.Id == "xuesheng");
        TestBattles.CommandOn(battle, student);

        Assert.Equal(["Led: you act for him"], CharacterInfoBox.For(student, Config, Fake, new SkillSightings()).Statuses);
    }

    /// <summary>
    /// 挂着屏障的多一行写还能挡几点；它与格挡都是正面的，照挂上的先后排。防御改成不占回合，好在同一回合里再挂屏障；
    /// 屏障挡「10 + 体质 × 100%」，体质 5 是 15，掷 0.99 不暴击。
    /// </summary>
    [Fact]
    public void 挂着屏障写还能挡几点_同一类里先挂上的在前()
    {
        var battle = Start(TestBattles.Rolls(0.99), [TestBattles.Defend with { TakesTurn = false }]);
        var jin = battle.Current;
        Assert.True(battle.UseSkill(jin.Skills.Single(s => s.Id == TestBattles.Defend.Id), jin).Used);
        Assert.True(battle.UseSkill(jin.Skills.Single(s => s.Id == TestBattles.CondenseBarrier.Id), jin).Used);

        Assert.Equal(["Block: less 50%", "Shield: blocks 15"], CharacterInfoBox.For(jin, Config, Fake, new SkillSightings()).Statuses);
    }

    /// <summary>烬先防御挂上格挡，敌人再给他挂上标记：标记是负面的，排在格挡前头，跟技能栏上方那一行一个先后。</summary>
    [Fact]
    public void 负面的排在正面前头_不管哪个先挂上()
    {
        var battle = Start();
        var (jin, foe) = (battle.Current, Foe(battle));
        Assert.True(battle.UseSkill(jin.Skills.Single(s => s.Id == TestBattles.Defend.Id), jin).Used);
        while (battle.Current != foe)
        {
            battle.EndTurn();
        }

        Assert.True(battle.UseSkill(foe.Skills.Single(s => s.Id == TestBattles.MarkTarget.Id), jin).Used);

        Assert.Equal([CombatStatusIds.Block, CombatStatusIds.Marked], jin.AppliedInOrder);
        Assert.Equal(["Marked x1 t3: dodge -10%", "Block: less 50%"], CharacterInfoBox.For(jin, Config, Fake, new SkillSightings()).Statuses);
    }

    [Fact]
    public void 属性一行_面板上的数照desc的先后_防御旁边写减免()
    {
        var battle = Start();
        var info = CharacterInfoBox.For(Foe(battle), Config, Fake, new SkillSightings());

        Assert.Equal("STR=5 | AGI=5 | CON=5 | INT=5", info.Attributes);
        Assert.Equal(
            [
                "hpr=2 | mpr=3",
                "patk=100% | matk=100%",
                "pdef=60(50%)",
                "mdef=60(50%)",
                "hit=80% | dodge=30%",
                "pcrit=5% | mcrit=5%",
                "pmul=145% | mmul=145%",
                "tough=1 | ap=5",
                "wis=dull",
            ],
            info.Panel);
        Assert.Equal([info.Statuses, [info.Attributes], info.Panel], info.Paragraphs);
    }

    /// <summary>
    /// 工程里的文本表与角色：这一框要的每一句都在；拿讨伐那一间屋站着的每一种人拼一遍，没有缺文本的占位、没填的花括号，
    /// 也没有像素字体里没有的那个负号（U+2212）。
    /// </summary>
    [Fact]
    public void 工程里的文本表有这一框的每一句_照工程数据拼出来读得通()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var text = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var content = ShippedCombat.Content();
        Assert.Empty(text.MissingKeys(CharacterInfoBox.TextKeys));

        var ids = content.Characters.Keys.Order(StringComparer.Ordinal).ToList();
        var room = BattleRoom.Create(
            TestBattles.Floor(ids.Count, 2),
            [],
            ids.Select((id, x) => new StartingPosition(
                new GridCell(x, 0), id, id is "diren1" or "diren2" ? CombatSide.Enemy : CombatSide.Ally, Target: false)),
            content.Characters);
        var battle = Battle.Start(room, content, TestBattles.NoRolls, new PartyGrowth(), loot: null);
        var seen = SkillSightings.Restore([("diren1", content.Characters["diren1"].SkillIds[0])]);

        var lines = battle.Combatants
            .Select(c => CharacterInfoBox.For(c, content.Config, text, seen))
            .SelectMany(i => (string[])[i.Title, i.Vitals, i.Attributes, .. i.Statuses, .. i.Panel, .. i.Skills.Select(s => s.Name)])
            .ToList();

        Assert.All(lines, line => Assert.True(
            !line.Contains('{', StringComparison.Ordinal) && !line.Contains('◆', StringComparison.Ordinal) && !line.Contains('\u2212'),
            $"拼出来的这一行不对：{line}"));
        Assert.Contains("没有状态", lines);
        Assert.Contains("未知", lines);
    }

    /// <summary>HP 100、MP 20、防御 60、命中率 0.8、闪避率 0.3、暴击几率 0.05、暴击倍率 1.45、每回合回 2 点 HP 与 3 点 MP。</summary>
    private static CombatPanelConfig Panel() =>
        TestBattles.FlatPanel(
            hp: 100, defense: 60, hitRate: 0.8, dodgeRate: 0.3, critChance: 0.05, critMultiplier: 1.45, mp: 20, hpRegen: 2, mpRegen: 3);

    private static Battle Start(
        Func<double>? roll = null,
        IEnumerable<SkillDefinition>? skills = null,
        PartyGrowth? growth = null,
        IReadOnlyDictionary<GridCell, StatusApplication[]>? holding = null) =>
        TestBattles.Start(
            8,
            3,
            [
                (TestBattles.Character("jin"), CombatSide.Ally, new GridCell(0, 0)),
                (TestBattles.Character("xuesheng"), CombatSide.Ally, new GridCell(0, 2)),
                (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(1, 1)),
                (TestBattles.Character("diren1"), CombatSide.Enemy, new GridCell(3, 1)),
            ],
            roll,
            Config,
            skills,
            growth: growth,
            holding: holding);

    private static Combatant Foe(Battle battle) => battle.Combatants.First(c => c.Side == CombatSide.Enemy);
}
