using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 基地里动背包里的东西的那几页从哪读、被拒时找谁说、动了背包之后告诉谁：家旁边的货物箱与星空补给队的收购那两页。
/// 基地那片地在就绪时备好，那几页头一回打开时取。
/// </summary>
/// <param name="World">现在那一份世界：背包、钱包与货物箱都在它上面。每次打开现读：睡一觉之后世界状态换了一份。</param>
/// <param name="Items">在册的物品与两条轴的档位：名字、占地、价钱与格子上的稀有度框都从这里读。</param>
/// <param name="Icons">按物品标识与品质取图标。</param>
/// <param name="Palette">色板：稀有度框与品质点按档位声明的显示色染。</param>
/// <param name="Notify">被拒、做成了的那一下屏上出一行字（即时提示）。</param>
/// <param name="Changed">动了背包之后叫一声：屏幕上的随身栏画的是背包上那一排，要跟着重画。</param>
public sealed record GoodsPageSource(
    Func<WorldState> World, ItemCatalog Items, ItemIconResolver Icons, Palette Palette, Action<string> Notify, Action Changed);
