using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>作物素材载入时那一次核对：缺哪几张、配给了谁、哪几种没有素材，连同共用的枯死那一张一次全报。</summary>
/// <remarks>素材本身在引擎层，这里交进去的是「每一格配没配」，所以不用引擎就测得到。</remarks>
public class CropArtCheckTests
{
    /// <summary>不会变异的那一样收成：照芜菁抄一份，只把变异了是哪一种写成不会变异。</summary>
    private const string Plain = "item_plain";

    /// <summary>测试用的物品表：芜菁会变异（<see cref="TestBags"/> 那一份），另有一样不会变异的收成。</summary>
    private static readonly ItemCatalog Items = ItemCatalog.Build(
        [.. TestBags.Items.Items.Values, TestBags.Items.Items[TestBags.Turnip] with { Id = Plain, MutatesIntoId = null }],
        TestBags.Items.Categories.Values,
        TestBags.Items.Rarities,
        TestBags.Items.Stars,
        name => name.Split(' ')[0]);

    /// <summary>共用的枯死那一张配好了。</summary>
    private static readonly WitheredArtEntry Withered = new(HasTexture: true, NotDrawnYet: false);

    /// <summary>一种作物；<paramref name="mutates"/> 为假时它收上来的那一样不会变异。</summary>
    private static CropDefinition Crop(string id, bool mutates = true) => new()
    {
        Id = id,
        StageDays = [1, 1, 1],
        RegrowFromStage = null,
        Seasons = [Season.Spring],
        SeedItemId = TestBags.TurnipSeed,
        YieldItemId = mutates ? TestBags.Turnip : Plain,
    };

    /// <summary>配齐的一份：阶段数照那条作物声明的来；会变异的有变异成熟那一张，不会变异的没有。</summary>
    private static CropArtEntry Full(CropDefinition crop) =>
        new(crop.Id, [.. Enumerable.Repeat(true, crop.StageCount)], crop.MutatedYieldItemId(Items) is not null, NotDrawnYet: false);

    /// <summary>勾了「暂无」、那几格都空着的一份。</summary>
    private static CropArtEntry NotDrawn(CropDefinition crop) => new(crop.Id, [], HasMutatedRipe: false, NotDrawnYet: true);

    /// <summary>共用的枯死那一张配好了时核这一组。</summary>
    private static IReadOnlyList<string> Problems(IEnumerable<CropDefinition> crops, IReadOnlyList<CropArtEntry?> arts) =>
        CropArtCheck.Problems(crops, Items, arts, Withered);

    [Fact]
    public void 勾了暂无的那一种不配图也没有问题()
    {
        var crops = new[] { Crop("crop_01"), Crop("crop_02") };

        Assert.Empty(Problems(crops, [NotDrawn(crops[0]), Full(crops[1])]));

        // 阶段那一组排了几项却都空着，照样算没配图：从复制出来的那份上清图时，只清了图、没删项。
        var emptySlots = NotDrawn(crops[0]) with { StagesFilled = [false, false, false, false] };
        Assert.Empty(Problems(crops, [emptySlots, NotDrawn(crops[1])]));
    }

    [Fact]
    public void 勾了暂无又配了图_一份报一行()
    {
        var crop = Crop("crop_01");
        var conflicts = new[]
        {
            NotDrawn(crop) with { StagesFilled = [true, false, false, false] },
            NotDrawn(crop) with { HasMutatedRipe = true },
        };

        foreach (var art in conflicts)
        {
            var problem = Assert.Single(Problems([crop], [art]));
            Assert.Contains("暂无", problem);
            Assert.Contains("crop_01", problem);
        }
    }

    [Fact]
    public void 暂无不顶替漏配_没有素材的那一种照旧报()
    {
        var crops = new[] { Crop("crop_01"), Crop("crop_02") };

        var problem = Assert.Single(Problems(crops, [NotDrawn(crops[0])]));

        Assert.Contains("crop_02", problem);
        Assert.Contains("没有素材", problem);
    }

    [Fact]
    public void 还是暂无的那几种按标识排_不重复_空着的那一项不算()
    {
        var crops = new[] { Crop("crop_02"), Crop("crop_01"), Crop("crop_03") };

        var listed = CropArtCheck.NotDrawnYet([NotDrawn(crops[0]), null, Full(crops[2]), NotDrawn(crops[1]), NotDrawn(crops[0])]);

        Assert.Equal(["crop_01", "crop_02"], listed);
        Assert.Empty(CropArtCheck.NotDrawnYet([Full(crops[2])]));
    }

    [Fact]
    public void 全部配齐时没有问题()
    {
        var crops = new[] { Crop("crop_01"), Crop("crop_02"), Crop("crop_43", mutates: false) };

        Assert.Empty(Problems(crops, [.. crops.Select(Full)]));
    }

    /// <summary>会不会变异看收上来的那一样：不会变异的不用配变异成熟那一张，配了反而报，因为那一张永远显示不出来。</summary>
    [Fact]
    public void 不会变异的作物不配变异成熟那一张_配了就报()
    {
        var crop = Crop("crop_43", mutates: false);

        Assert.Empty(Problems([crop], [Full(crop)]));

        var problem = Assert.Single(Problems([crop], [Full(crop) with { HasMutatedRipe = true }]));
        Assert.Contains("crop_43", problem);
        Assert.Contains("不会变异", problem);
    }

    [Fact]
    public void 共用的枯死那一张只配图或只勾暂无都对()
    {
        var crop = Crop("crop_01");

        Assert.Empty(CropArtCheck.Problems([crop], Items, [Full(crop)], new WitheredArtEntry(HasTexture: true, NotDrawnYet: false)));
        Assert.Empty(CropArtCheck.Problems([crop], Items, [Full(crop)], new WitheredArtEntry(HasTexture: false, NotDrawnYet: true)));
    }

    /// <summary>两样都有是图画好了忘了去掉暂无，两样都没有是漏配：各报一条，写的是检查器里那两格的名字。</summary>
    [Theory]
    [InlineData(true, "又配了 Withered Texture")]
    [InlineData(false, "Withered Texture 是空的")]
    public void 共用的枯死那一张两样都有或都没有就报(bool both, string expected)
    {
        var crop = Crop("crop_01");

        var problem = Assert.Single(CropArtCheck.Problems([crop], Items, [Full(crop)], new WitheredArtEntry(both, both)));

        Assert.Contains(expected, problem);
    }

    /// <summary>枯死那一张漏配、几种作物各错一处、再加一种没有素材，一次全报出来，不停在第一处。</summary>
    [Fact]
    public void 几处不对一次全报()
    {
        var a = Crop("crop_01");
        var b = Crop("crop_02", mutates: false);
        var c = Crop("crop_03");
        var arts = new CropArtEntry?[]
        {
            Full(a) with { HasMutatedRipe = false },
            Full(b) with { HasMutatedRipe = true },
        };

        var problems = CropArtCheck.Problems([a, b, c], Items, arts, new WitheredArtEntry(HasTexture: false, NotDrawnYet: false));

        Assert.Equal(4, problems.Count);
        Assert.Contains("Withered Texture", problems[0]);
        Assert.Contains("crop_01", problems[1]);
        Assert.Contains("缺变异成熟", problems[1]);
        Assert.Contains("crop_02", problems[2]);
        Assert.Contains("不会变异", problems[2]);
        Assert.Contains("crop_03", problems[3]);
        Assert.Contains("没有素材", problems[3]);
    }

    /// <summary>一份素材里几格同时空着，每一格各报一条。</summary>
    [Fact]
    public void 同一份里缺的几格各报一条()
    {
        var crop = Crop("crop_01");
        var art = new CropArtEntry(crop.Id, [true, false, true, false], HasMutatedRipe: false, NotDrawnYet: false);

        var problems = Problems([crop], [art]);

        Assert.Equal(3, problems.Count);
        Assert.Contains("第 1 阶段", problems[0]);
        Assert.Contains("第 3 阶段", problems[1]);
        Assert.Contains("变异成熟", problems[2]);
    }

    [Fact]
    public void 生长阶段的张数与声明的阶段数对不上就报()
    {
        var crop = Crop("crop_01");
        var art = Full(crop) with { StagesFilled = [true, true, true] };

        var problem = Assert.Single(Problems([crop], [art]));

        Assert.Contains($"要有 {crop.StageCount} 张，实际 3 张", problem);
    }

    /// <summary>复制一份忘了改标识：两份配给同一种，单独报一条，说出是哪两项。</summary>
    /// <remarks>不报的话后一份顶掉前一份，表现只是另一种作物「有定义但没有素材」。</remarks>
    [Fact]
    public void 两份配给同一种作物时点名是哪两项()
    {
        var a = Crop("crop_01");
        var b = Crop("crop_02");

        var problems = Problems([a, b], [Full(a), Full(a)]);

        Assert.Equal(2, problems.Count);
        Assert.Contains("第 0 项与第 1 项", problems[0]);
        Assert.Contains("crop_01", problems[0]);
        Assert.Contains("crop_02", problems[1]);
        Assert.Contains("没有素材", problems[1]);
    }

    [Fact]
    public void 配给不存在的作物与空着的那一项都报()
    {
        var crop = Crop("crop_01");
        var arts = new CropArtEntry?[] { Full(crop), null, Full(crop) with { CropId = "crop_99" } };

        var problems = Problems([crop], arts);

        Assert.Equal(2, problems.Count);
        Assert.Contains("第 1 项", problems[0]);
        Assert.Contains("crop_99", problems[1]);
        Assert.Contains("没有对应的作物定义", problems[1]);
    }

    /// <summary>没有素材的那几种按标识排，同一份内容每次报得都一样。</summary>
    [Fact]
    public void 没有素材的那几种按标识排()
    {
        var crops = new[] { Crop("crop_03"), Crop("crop_01"), Crop("crop_02") };

        var problem = Assert.Single(Problems(crops, []));

        Assert.Contains("crop_01、crop_02、crop_03", problem);
    }
}
