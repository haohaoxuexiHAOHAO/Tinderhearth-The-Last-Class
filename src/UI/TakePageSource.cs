using Tinderhearth.Rules.Economy;
using Tinderhearth.Rules.Progression;
using Tinderhearth.Rules.UI;

namespace Tinderhearth.UI;

/// <summary>
/// 「拿」那一类页从哪读、拿过去找谁、被拒时找谁说：家旁边的货物箱，与战斗区域里留在原地的包裹（<see cref="CargoBoxPanel"/>）。
/// 两处同一个摆法、同一个拿法，不一样的是东西在哪、拿进谁的背包、拿一次算不算一回合、写哪几句。
/// </summary>
/// <param name="Title">页顶最左边写什么。</param>
/// <param name="BoxLabel">东西那一块网格上面的名字。</param>
/// <param name="BagLabel">背包那一块网格上面的名字，每次重画现读：包裹那一页写是谁的背包。</param>
/// <param name="Idle">手上没东西、也没指着哪一堆时页顶写的那一句，每次重画现读：箱里空着时货物箱写另一句。</param>
/// <param name="Stacks">那一处现在的每一堆，照先后，每次重画现读。</param>
/// <param name="Bag">拿进谁的背包，每次重画现读。</param>
/// <param name="Take">把第几堆（从 0 数）拿到背包里指着的那一处：拿过去了（整堆或一部分）是 <c>null</c>，拿不过去是屏上那一行，什么都不动。</param>
/// <param name="Items">在册的物品与两条轴的档位：名字、占地与格子上的稀有度框都从这里读。</param>
/// <param name="Icons">按物品标识取图标。</param>
/// <param name="Palette">色板：稀有度框与品质点按档位声明的显示色染。</param>
/// <param name="Notify">拿不过去的那一下屏上出一行字（即时提示）。</param>
/// <param name="Changed">拿过去了之后叫一声：屏幕上画着背包的那几样要跟着重画。</param>
public sealed record TakePageSource(
    string Title,
    string BoxLabel,
    Func<string> BagLabel,
    Func<string> Idle,
    Func<IReadOnlyList<CargoStack>> Stacks,
    Func<Bag> Bag,
    Func<int, BagPlace, string?> Take,
    ItemCatalog Items,
    ItemIconResolver Icons,
    Palette Palette,
    Action<string> Notify,
    Action Changed);
