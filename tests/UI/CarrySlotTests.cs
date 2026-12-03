using System.Globalization;
using Tinderhearth.Rules.UI;
using Xunit;

namespace Tinderhearth.Rules.Tests.UI;

/// <summary>随身栏那一行：格数从哪来、选中位怎么动、内容换了之后选中位动不动。</summary>
/// <remarks>
/// 这几件事的失效都不报错：格数在动作名、绑定与排版里各抄一份，改了一处别处没跟，表现为最后一格按不动
/// 或者那一条宽得不对；空格选不中表现为按了没反应；换内容顺手重置选中位，表现为玩家排一次背包就得重新选一次种子。
///
/// 这里一个玩法数值都没有。随身栏只答「手上是哪一格」，那一格能不能拿去播种、能不能吃，
/// 是播种与进食各自那一侧的事。
/// </remarks>
public class CarrySlotTests
{
    private static CarrySlot Seed(string id, int count = 1) => new(id, count);

    private static CarrySlotBar Filled() => new(
        [.. Enumerable.Range(0, CarrySlotBar.SlotCount).Select(i => Seed($"seed_{i}", i + 1))]);

    // ── 格数：一条链到底，家在 CarrySlotBar.SlotCount，中间不许有抄出来的数 ──

    [Fact]
    public void 格数一条链到底_动作名绑定豁免与那一条都照格数()
    {
        // 动作名、键鼠上的数字键、手柄上的豁免与 HUD 那一条的格数都从 SlotCount 推。
        // 哪一处另抄了一个数，改格数时那一处就悄悄跟不上：多出来的格按不动，或者那一条宽得不对。
        var slots = CarrySlotBar.SlotCount;
        Assert.Equal(slots, InputActions.CarrySlots.Count);
        Assert.Equal(slots, InputActions.CarrySlots.Count(a => InputBindings.For(a, InputDeviceKind.KeyboardMouse).Count == 1));
        Assert.Equal(slots, InputActions.CarrySlots.Count(a => InputBindings.Exemptions.ContainsKey((a, InputDeviceKind.Gamepad))));
        Assert.Equal(slots, HudLayout.ActionBarCellCount);
        Assert.Equal(slots, CarrySlotBar.Empty().Slots.Count);
        Assert.Equal(
            (slots * UIMetrics.Cell) + ((slots - 1) * HudLayout.ActionBarCellGap),
            HudLayout.ContentSizeOf(HudBlock.ActionBar).Width);
    }

    [Fact]
    public void 每一格各有一个输入动作()
    {
        // 动作条数与格数对不上的表现是「最后一格按不动」，而那看起来像键位没绑。
        Assert.Equal(CarrySlotBar.SlotCount, InputActions.CarrySlots.Count);
        foreach (var action in InputActions.CarrySlots)
        {
            Assert.Contains(action, InputActions.All);
        }
    }

    [Fact]
    public void 随身栏那一块是一行格子正好一格高()
    {
        // 件数写在格子角上、不另占一行：这一块一高，就压掉画面上留给角色的地方。
        Assert.Equal(UIMetrics.Cell, HudLayout.ContentSizeOf(HudBlock.ActionBar).Height);
        Assert.Contains(HudBlock.ActionBar, HudLayout.Blocks);
    }

    [Theory]
    [InlineData(UIMetrics.BaseWidth, UIMetrics.BaseHeight)]
    [InlineData(649, UIMetrics.BaseHeight)]     // 实测过的那个宽窗口逻辑尺寸
    [InlineData(1280, UIMetrics.BaseHeight)]
    public void 随身栏进来之后基地没有哪一块压到角色可读区(int width, int height)
    {
        // 随身栏在基地那一套里，判据是跟随死区那块可读区。哪天改了尺寸算式或放置，这一条会先红。
        Assert.Empty(HudLayout.BlocksOverActorBand(width, height));
    }

    // ── 选中位 ──────────────────────────────────────────────────────

    [Fact]
    public void 空栏也恰好有一格选中()
    {
        // 「一格都没选中」这个状态不存在：有它的话按下动作键时无从取值，
        // 每个调用方都得各自处理一个本不该出现的情况。
        var bar = CarrySlotBar.Empty();

        Assert.Equal(0, bar.SelectedIndex);
        Assert.Equal(CarrySlot.Empty, bar.Selected);
        Assert.True(bar.Selected.IsEmpty);
    }

    [Fact]
    public void 每一格都选得中且序号一一对应()
    {
        var bar = Filled();
        for (var i = 0; i < CarrySlotBar.SlotCount; i++)
        {
            Assert.True(bar.Select(i));
            Assert.Equal(i, bar.SelectedIndex);
            Assert.Equal($"seed_{i}", bar.Selected.ItemId);
        }
    }

    [Fact]
    public void 空格子也选得中()
    {
        // 拒绝选中空格看着更聪明，代价是玩家按下去没反应而他不知道为什么 ——
        // 而「手上什么都不拿」本来就是一个他可能想要的状态。
        var bar = CarrySlotBar.Empty();

        Assert.True(bar.Select(CarrySlotBar.SlotCount - 1));
        Assert.Equal(CarrySlotBar.SlotCount - 1, bar.SelectedIndex);
        Assert.True(bar.Selected.IsEmpty);
    }

    [Fact]
    public void 越界选不中而且选中位不动()
    {
        // 越界不静默钳到两端：钳了的话「按了末格后面那一格」看起来就像「按了末格」，
        // 而那正是键位绑错时最需要看出来的差别。
        //
        // 上界用 SlotCount 算出来、不写字面量，否则改格数时这条会变成在测一个不相干的数。
        var bar = Filled();
        bar.Select(2);

        foreach (var index in (int[])[-1, CarrySlotBar.SlotCount, CarrySlotBar.SlotCount + 93])
        {
            Assert.False(bar.Select(index), $"{index} 不该选得中");
            Assert.Equal(2, bar.SelectedIndex);
        }
    }

    [Fact]
    public void 往后挪一圈回到原处且每一格都到得了()
    {
        // 手柄那一侧就靠这个遍历整行。到末尾绕回而不是钳住：钳住的话玩家在末尾继续按会
        // 「没反应」，而他分不清是到头了还是键坏了。
        var bar = Filled();
        var seen = new List<int>();

        for (var i = 0; i < CarrySlotBar.SlotCount; i++)
        {
            seen.Add(bar.SelectedIndex);
            bar.SelectNext();
        }

        Assert.Equal(Enumerable.Range(0, CarrySlotBar.SlotCount), seen);
        Assert.Equal(0, bar.SelectedIndex);     // 绕完一圈回到起点
    }

    [Fact]
    public void 往前挪一圈同样绕得回来()
    {
        var bar = Filled();
        bar.SelectPrevious();
        Assert.Equal(CarrySlotBar.SlotCount - 1, bar.SelectedIndex);   // 从第一格往前绕到末格

        for (var i = 1; i < CarrySlotBar.SlotCount; i++)
        {
            bar.SelectPrevious();
        }

        Assert.Equal(0, bar.SelectedIndex);
    }

    // ── 内容是投影，不是快照 ────────────────────────────────────────

    [Fact]
    public void 换一份内容选中位不动()
    {
        // 随身栏是背包内容的投影，不是另一份存储。背包里那一堆用完了、或者玩家排了一次序，
        // 变的是格子里装什么，不是「他手上是第几格」。以后换内容来源时这条行为也不许改。
        var bar = Filled();
        bar.Select(4);

        bar.Fill([.. Enumerable.Repeat(CarrySlot.Empty, CarrySlotBar.SlotCount)]);

        Assert.Equal(4, bar.SelectedIndex);
        Assert.True(bar.Selected.IsEmpty);
    }

    [Fact]
    public void 那一堆用完之后对应那一格当场变空()
    {
        var bar = Filled();
        bar.Select(0);
        Assert.False(bar.Selected.IsEmpty);

        var next = bar.Slots.ToList();
        next[0] = CarrySlot.Empty;
        bar.Fill(next);

        Assert.True(bar.Selected.IsEmpty);
    }

    [Fact]
    public void 格数对不上一律抛()
    {
        // 静默补齐的后果是「投影少给了一格」看起来像「那一格是空的」，
        // 而这两件事的补救办法完全不同。
        Assert.Throws<ArgumentException>(() => new CarrySlotBar([CarrySlot.Empty]));
        Assert.Throws<ArgumentException>(() => CarrySlotBar.Empty().Fill([CarrySlot.Empty]));
    }

    // ── 一格里显示什么 ──────────────────────────────────────────────

    [Fact]
    public void 件数为一时不显示数字()
    {
        // 画了的话一整条全是「1」，那一行字不携带任何信息，却占掉 16px 图标本来就不多的面积。
        Assert.False(Seed("bread").ShowsCount);
        Assert.True(Seed("bread", 2).ShowsCount);
        Assert.False(CarrySlot.Empty.ShowsCount);
    }

    [Theory]
    [InlineData("", 3)]            // 没标识
    [InlineData("bread", 0)]       // 有标识没件数 —— 刚用完，玩家看到的是空格
    [InlineData("bread", -1)]
    public void 这几种都算空格(string id, int count) =>
        Assert.True(new CarrySlot(id, count).IsEmpty);

    [Fact]
    public void 随身栏不提供任何增减件数的入口()
    {
        // 这是一条反证：它挡的是「随身栏偷偷变成第二个容器」那种实现。
        // 少一件是背包那一侧的事，给这里加一个 Take() 会立刻造出两份存储，
        // 而两份对不上时没有任何东西查得出来。
        var methods = typeof(CarrySlot).GetMethods()
            .Concat(typeof(CarrySlotBar).GetMethods())
            .Select(m => m.Name)
            .ToList();

        Assert.DoesNotContain("Take", methods);
        Assert.DoesNotContain("Consume", methods);
        Assert.DoesNotContain("Add", methods);
        Assert.DoesNotContain("Remove", methods);
    }

    // ── 存档那一个字段 ──────────────────────────────────────────────

    [Fact]
    public void 载入时越界一律退回第一格并且说得出它退过()
    {
        // 与 Select 的越界处理刻意不同：那一条的输入来自当场的按键，抛了或拒了都好办；
        // 这一条的输入来自一个玩家修不了的文件，旧版本存档的格数可能不一样。
        // 读到旧档里对不上的值一律补默认值而不是报错 —— 报错等于让玩家的档打不开。
        var bar = Filled();

        Assert.False(bar.Restore(CarrySlotBar.SlotCount));
        Assert.Equal(0, bar.SelectedIndex);

        Assert.False(bar.Restore(-1));
        Assert.Equal(0, bar.SelectedIndex);

        Assert.True(bar.Restore(3));
        Assert.Equal(3, bar.SelectedIndex);
    }

    // ── 键位 ────────────────────────────────────────────────────────

    [Fact]
    public void 键鼠上第N格是数字键N()
    {
        // 屏上第几格就按第几个数字键，玩家不用记对照（工作区根 desc/按键操作.md 的「在基地和城区里」）。
        for (var i = 0; i < InputActions.CarrySlots.Count; i++)
        {
            var keys = InputBindings.For(InputActions.CarrySlots[i],
                                        InputDeviceKind.KeyboardMouse);
            var number = (i + 1).ToString(CultureInfo.InvariantCulture);
            Assert.Single(keys);
            Assert.Equal("Digit" + number, keys[0].Symbol.ToString());
            Assert.Equal(number + " - Physical", keys[0].EngineText);
        }
    }

    [Fact]
    public void 手柄上靠十字键左右挪选中位而不是每格一个直选键()
    {
        // 手柄上凑不出那么多空位，所以改成挪位。左右两个键就够遍历整行，因为选中位是绕回的。
        Assert.Equal(InputSymbol.PadDpadLeft,
            InputBindings.For(InputActions.CarryPrev, InputDeviceKind.Gamepad)[0].Symbol);
        Assert.Equal(InputSymbol.PadDpadRight,
            InputBindings.For(InputActions.CarryNext, InputDeviceKind.Gamepad)[0].Symbol);

        foreach (var action in InputActions.CarrySlots)
        {
            Assert.Empty(InputBindings.For(action, InputDeviceKind.Gamepad));
        }
    }

    [Fact]
    public void 随身栏那几个动作两侧各缺一半而且都登记了理由()
    {
        // 「要么有绑定、要么有一条带理由的豁免」那条已有测试盯着全部动作；这一条额外核对
        // 两侧缺的理由是相反的：键鼠凑得出一排空数字键所以直选，手柄凑不出所以改成挪位。
        // 理由写反或者复制粘贴成同一句，是这类登记最容易出的错。
        //
        // 两边各挑一个词断言，而且挑的是不带数字的词：格数的家是 CarrySlotBar.SlotCount，
        // 断言一句带数字的散文等于又给它开一个家，改格数时这条会假失败。
        foreach (var action in InputActions.CarrySlots)
        {
            Assert.True(InputBindings.Exemptions.TryGetValue(
                (action, InputDeviceKind.Gamepad), out var padWhy));
            Assert.Contains("凑不出", padWhy);
        }

        foreach (var action in (string[])[InputActions.CarryPrev, InputActions.CarryNext])
        {
            Assert.True(InputBindings.Exemptions.TryGetValue(
                (action, InputDeviceKind.KeyboardMouse), out var keyWhy));
            Assert.Contains("数字键", keyWhy);
        }
    }
}
