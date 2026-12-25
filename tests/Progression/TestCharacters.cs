using Tinderhearth.Rules.Progression;

namespace Tinderhearth.Rules.Tests.Progression;

/// <summary>测试用的角色定义文本：讨伐要的那几格都填上，只换标识、显示名与特质。</summary>
/// <remarks>
/// 角色定义每一格都是必填的，只想测标识或覆盖语义的用例照样要写全，所以写全的那一份收在这里，各处不各抄一份。
/// 标识传 <c>null</c> 就不写那个键，测「没写标识」用。
/// </remarks>
internal static class TestCharacters
{
    /// <summary>一份写全了的角色定义，只换标识与体质；别的属性都是 1、什么都不掉，只关心精力的用例拿它。</summary>
    public static CharacterDefinition Definition(string id, int constitution) => new()
    {
        Id = id,
        DisplayNameKey = $"character.{id}.name",
        TraitIds = [],
        Attributes = new CharacterAttributes { Strength = 1, Agility = 1, Constitution = constitution, Intellect = 1 },
        ActionPoints = 5,
        SkillIds = ["basic_attack"],
        CombatWisdom = CombatWisdom.Dull,
        Level = 1,
        BaseExperience = 10,
        Drops = [],
    };

    /// <summary>一份写全了的角色定义，什么都不掉。</summary>
    public static string Json(string? id, string displayNameKey, string traitIdsJson = "[]")
    {
        var idPart = id is null ? "" : $"\"id\": \"{id}\", ";
        return "{ " + idPart
            + $"\"displayNameKey\": \"{displayNameKey}\", \"traitIds\": {traitIdsJson}, "
            + "\"attributes\": { \"strength\": 5, \"agility\": 5, \"constitution\": 5, \"intellect\": 5 }, "
            + "\"actionPoints\": 5, \"skillIds\": [\"basic_attack\"], "
            + "\"combatWisdom\": \"Dull\", \"level\": 1, \"baseExperience\": 10, \"drops\": [] }";
    }
}
