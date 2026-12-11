using Tinderhearth.Rules.Combat;
using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Content;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.Tests.Economy;
using Tinderhearth.Rules.Tests.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Combat;

/// <summary>
/// 准备页写什么：页顶接的是哪一条、带几人，每人一格写精力、用的兵器或差多少，挑兵器那个小窗写给谁挑、能挑哪几种，
/// 最下面写几点回来与出不了发的原因。
/// </summary>
/// <remarks>用一份假文本表，每一句写成看得出填了什么的样子；工程里那一份另有一条核每一句都在、占位个数对得上。</remarks>
public class ExpeditionPrepPageTests
{
    private static readonly GameDate Day = new(1, Season.Spring, 3);
    private static readonly EnergyConfig Energy = new() { CapBase = 40, CapPerConstitution = 6 };
    private static readonly CharacterDefinition Jin = TestCharacters.Definition(CharacterDefinition.ProtagonistId, constitution: 5);
    private static readonly CharacterDefinition Student = TestCharacters.Definition("a", constitution: 5);
    private static readonly PostedCommission Free = new(TestCommissions.Free, Day, "plain");
    private static readonly string SwordName = SkillDefinition.WeaponNameKeyOf("sword");
    private static readonly string BowName = SkillDefinition.WeaponNameKeyOf("bow");

    private static readonly TextCatalog Fake = new(
        TestCommissions.Content.TextKeys
            .Concat([Jin.DisplayNameKey, Student.DisplayNameKey, SwordName, BowName])
            .ToDictionary(key => key, key => key)
            .Concat(new Dictionary<string, string>
            {
                [ExpeditionPrepPage.CommissionKey] = "{0}/{1}",
                [ExpeditionPrepPage.PartyKey] = "party {0}-{1} now {2}",
                [ExpeditionPrepPage.PartyExactKey] = "party ={0} now {1}",
                [ExpeditionPrepPage.ProtagonistKey] = "{0}(lead)",
                [ExpeditionPrepPage.EnergyKey] = "left {0} need {1}",
                [ExpeditionPrepPage.StudentShortKey] = "short {0}",
                [ExpeditionPrepPage.ProtagonistShortKey] = "lead short {0}",
                [ExpeditionPrepPage.BasicAttackKey] = "arm {0}",
                [ExpeditionPrepPage.BasicAttackPickKey] = "pick {0}",
                [ExpeditionPrepPage.BasicAttackKeepKey] = "keep",
                [ExpeditionPrepPage.BackAtKey] = "{0}h back {1}",
                [ExpeditionPrepPage.RefusedKey] = "no:{0}",
                [ExpeditionPrepPage.RefusalJoinKey] = "|",
                [ExpeditionPrepPage.ProtagonistShortRefusalKey] = "lead-{0}",
                [ExpeditionPrepPage.NoStudentKey] = "nostudent",
                [ExpeditionPrepPage.PartySizeKey] = "size {0}-{1} now {2}",
                [ExpeditionPrepPage.PartySizeExactKey] = "size ={0} now {1}",
                [ExpeditionPrepPage.DepartKey] = "go",
                [ExpeditionPrepPage.BackKey] = "back",
            })
            .ToDictionary(pair => pair.Key, pair => pair.Value));

    private static WorldState World() => new(
        Day,
        PlotGrid.Rectangle(new GridCell(0, 0), 1, 1, PlotState.Tilled),
        TestBags.Empty(),
        CommissionBoard.Restore([Free]),
        AdventureRating.Start,
        TestCommissions.Seed,
        TestEconomy.NewWallet(),
        TestEconomy.NewDebt());

    private static ExpeditionPrep Prep(WorldState world) =>
        new(Free, world, TestCommissions.Content, TestCommissions.Combat, Jin, [Student], Energy);

    [Fact]
    public void 页顶写接的是哪一条与带几人()
    {
        var prep = Prep(World());

        Assert.Equal("commission.difficulty.low.name/commission.free.objective", ExpeditionPrepPage.CommissionLine(prep, TestCommissions.Content, Fake));
        Assert.Equal("party 2-4 now 1", ExpeditionPrepPage.PartyLine(prep, Fake));
        prep.Toggle(prep.Members[1]);
        Assert.Equal("party 2-4 now 2", ExpeditionPrepPage.PartyLine(prep, Fake));
    }

    [Fact]
    public void 主角那一格写明是主角_每一格写还有几点与要花几点()
    {
        var prep = Prep(World());

        Assert.Equal($"{Jin.DisplayNameKey}(lead)", ExpeditionPrepPage.NameLine(prep.Members[0], Fake));
        Assert.Equal(Student.DisplayNameKey, ExpeditionPrepPage.NameLine(prep.Members[1], Fake));
        Assert.Equal("left 70 need 20", ExpeditionPrepPage.EnergyLine(prep.Members[1], Fake));
        Assert.Null(ExpeditionPrepPage.ShortLine(prep.Members[1], Fake));
    }

    [Fact]
    public void 不够的那一格写差多少_主角与学生各一句()
    {
        var world = World();
        world.SpendEnergy(Jin, 55, Energy);
        world.SpendEnergy(Student, 60, Energy);
        var prep = Prep(world);

        Assert.Equal("lead short 5", ExpeditionPrepPage.ShortLine(prep.Members[0], Fake));
        Assert.Equal("short 10", ExpeditionPrepPage.ShortLine(prep.Members[1], Fake));
    }

    /// <summary>够的那一格第三行写用的兵器，换了就跟着变；不够的那一格这一行写差多少，不写兵器。</summary>
    [Fact]
    public void 够的那一格写用的兵器_不够的那一格不写()
    {
        var world = World();
        world.SpendEnergy(Student, 60, Energy);
        var prep = Prep(world);

        Assert.Equal($"arm {SwordName}", ExpeditionPrepPage.BasicAttackLine(prep, prep.Members[0], Fake));
        Assert.Null(ExpeditionPrepPage.BasicAttackLine(prep, prep.Members[1], Fake));
        Assert.True(prep.ChooseBasicAttack(prep.Members[0], TestCommissions.Bow));
        Assert.Equal($"arm {BowName}", ExpeditionPrepPage.BasicAttackLine(prep, prep.Members[0], Fake));
    }

    /// <summary>挑的是兵器：按钮上写兵器的名字（剑、弓这一类），技能的名字留给讨伐里的技能栏。</summary>
    [Fact]
    public void 挑兵器那个小窗写给谁挑_一种兵器一个按钮写兵器的名字()
    {
        var prep = Prep(World());

        Assert.Equal($"pick {Student.DisplayNameKey}", ExpeditionPrepPage.PickTitle(prep.Members[1], Fake));
        Assert.Equal([SwordName, BowName], ExpeditionPrepPage.PickOptions(prep, Fake));
    }

    [Fact]
    public void 最下面写几点回来_出不了发的原因连成一句()
    {
        var world = World();
        world.SpendEnergy(Jin, 55, Energy);
        var prep = Prep(world);

        Assert.Equal("3h back 9:30", ExpeditionPrepPage.BackLine(prep, Fake));
        Assert.Equal("no:lead-5|nostudent", ExpeditionPrepPage.RefusalLine(prep, Fake));
    }

    [Fact]
    public void 出得去时没有原因那一句()
    {
        var prep = Prep(World());
        prep.Toggle(prep.Members[1]);

        Assert.Null(ExpeditionPrepPage.RefusalLine(prep, Fake));
    }

    [Theory]
    [InlineData(2, 4, "size 2-4 now 5")]
    [InlineData(3, 3, "size =3 now 5")]
    public void 人数那一句最少与最多一样时只写一个数(int min, int max, string expected)
    {
        Assert.Equal(expected, ExpeditionPrepPage.RefusalText(new DepartRefusal.PartySize(5, min, max), Fake));
    }

    /// <summary>工程里的文本表：这一页要的每一句都在，每一种原因都填得进去，填出来没有缺文本的占位。</summary>
    [Fact]
    public void 工程里的文本表有这一页的每一句_占位个数对得上()
    {
        var path = Path.Combine(RepoFiles.Root(), "data", "text", "zh-CN.json");
        var table = new TextCatalog(ContentJson.Parse<Dictionary<string, string>>(File.ReadAllText(path), path));
        var world = World();
        world.SpendEnergy(Jin, 55, Energy);
        world.SpendEnergy(Student, 60, Energy);
        var prep = Prep(world);
        var fresh = Prep(World());

        Assert.Empty(table.MissingKeys(ExpeditionPrepPage.TextKeys));
        string?[] lines =
        [
            ExpeditionPrepPage.BasicAttackLine(fresh, fresh.Members[0], table),
            ExpeditionPrepPage.PickTitle(fresh.Members[0], table),
            ExpeditionPrepPage.PartyLine(prep, table),
            ExpeditionPrepPage.EnergyLine(prep.Members[0], table),
            ExpeditionPrepPage.ShortLine(prep.Members[0], table),
            ExpeditionPrepPage.ShortLine(prep.Members[1], table),
            ExpeditionPrepPage.BackLine(prep, table),
            ExpeditionPrepPage.RefusalLine(prep, table),
            ExpeditionPrepPage.RefusalText(new DepartRefusal.PartySize(5, 2, 4), table),
            ExpeditionPrepPage.RefusalText(new DepartRefusal.PartySize(5, 3, 3), table),
            ExpeditionPrepPage.NameLine(prep.Members[0], table),
        ];
        Assert.All(lines, line => Assert.DoesNotContain("{", line!));
        Assert.All(lines, line => Assert.NotNull(line));
    }
}
