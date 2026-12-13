using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Foundation.Text;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 基地与城区抬头显示那两块：左下精力那一块（<see cref="BaseHud"/>）与右上角季节、时刻与钱那一块（<see cref="DayPanelHud"/>）。
/// </summary>
/// <remarks>
/// 由代码搭，挂在那张图界面根的抬头显示那一层上，随那张图一起摘下、释放；面板开着时那一层整层藏起来，归界面根管。
/// 写什么由那张图每帧塞进来（<see cref="Refresh"/>），两块各自比过、没变就不动：钱在几页里花、在出征里进出，那几处都不回头叫这里。
///
/// 精力管满格是主角没熬夜时的上限：熬了夜那一天上限低一截，管子也就短一截。
/// </remarks>
internal sealed class DayHud
{
    private readonly BaseHud _vigor;
    private readonly DayPanelHud _panel;
    private readonly TextCatalog _text;
    private (int Left, int Full) _shownVigor;
    private (GameDate Date, int Step, int Copper) _shownDay;

    /// <summary>照这一刻的世界搭好两块，挂到界面根的抬头显示那一层上。界面根要已经搭好它那几层。</summary>
    /// <param name="ui">那张图的界面根。</param>
    /// <param name="art">素材资源：框、精力管与字体从它取。</param>
    /// <param name="motion">精力管里的气泡浮多快。</param>
    /// <param name="text">文本表。</param>
    /// <param name="world">现在算数的那一份世界。</param>
    /// <param name="protagonist">主角的角色定义：精力读他的。</param>
    /// <param name="energy">精力那一份配置。</param>
    public DayHud(
        UIRoot ui, UIArt art, GaugeMotionSettings motion, TextCatalog text, WorldState world, CharacterDefinition protagonist,
        EnergyConfig energy)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(art);
        ArgumentNullException.ThrowIfNull(motion);
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _shownVigor = VigorOf(world, protagonist, energy);
        _shownDay = DayOf(world);
        _vigor = new BaseHud(ModelOf(_shownVigor), art, motion) { Name = "BaseHud" };
        _panel = new DayPanelHud(DayPanelLines.Of(world, text), art) { Name = "DayPanel" };
        var layer = ui.LayerOf(UILayer.Hud);
        layer.AddChild(_vigor);
        layer.AddChild(_panel);
    }

    /// <summary>照现在那一份世界重写：精力变了重画那支管，日期、时刻（十分钟一格）或钱变了重写右上角那四行。</summary>
    public void Refresh(WorldState world, CharacterDefinition protagonist, EnergyConfig energy)
    {
        var vigor = VigorOf(world, protagonist, energy);
        if (vigor != _shownVigor)
        {
            _vigor.Model = ModelOf(vigor);
            _shownVigor = vigor;
        }

        var day = DayOf(world);
        if (day != _shownDay)
        {
            _panel.Lines = DayPanelLines.Of(world, _text);
            _shownDay = day;
        }
    }

    /// <summary>主角还剩几点精力，与精力管满格是几点：他没熬夜时的上限。</summary>
    private static (int Left, int Full) VigorOf(WorldState world, CharacterDefinition protagonist, EnergyConfig energy)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(protagonist);
        ArgumentNullException.ThrowIfNull(energy);
        return (world.EnergyLeftOf(protagonist, energy), energy.CapOf(protagonist.Attributes, upLateLastNight: false));
    }

    /// <summary>右上角那四行看的几样：哪一天、时刻落在第几个十分钟、钱包里几个铜。</summary>
    private static (GameDate Date, int Step, int Copper) DayOf(WorldState world) =>
        (world.Date, world.Time.Minutes / ClockDisplay.StepMinutes, world.Wallet.Copper);

    private BaseHudViewModel ModelOf((int Left, int Full) vigor) =>
        new([new HudGauge(HudGaugeKind.DailyVigor, _text[DayPanelLines.VigorLabelKey], vigor.Left, vigor.Full)]);
}
