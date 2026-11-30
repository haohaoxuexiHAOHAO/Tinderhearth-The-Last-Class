using Tinderhearth.Rules.Foundation.Content;

namespace Tinderhearth.Rules.Combat;

/// <summary>委托要读的那几样：全部委托模板与委托那一份配置，读进来时已经互相核过一遍。</summary>
/// <remarks>
/// 启动时那一次核对与基地读的是同一处（<see cref="Load"/>），理由同 <see cref="CombatContent"/>。对不上的一次全报，一行一处：
/// 模板指的难度不在册、支持几人不在 desc 那个范围里、配置里几项互相对不上，以及一份无门槛的模板都没有 —— 委托板每天要保底
/// 一条无门槛的（工作区根 desc/战斗规则.md 的「接委托」），没有它，那条保底就补不出来。
///
/// 无门槛照 desc 的判据算：难度是最低那一档，不要材料与装备。现在没有一类委托要材料与装备，所以只看难度；认的是「最低那一档」，
/// 不认名字（设计仓 design/任务系统.md 的「任务实例的字段：模板里写的，与上板那天定的」一节）。
/// </remarks>
public sealed class CommissionContent
{
    private CommissionContent(IReadOnlyDictionary<string, CommissionTemplate> templates, CommissionConfig config)
    {
        Templates = templates;
        Config = config;
    }

    /// <summary>全部委托模板，按标识取。</summary>
    public IReadOnlyDictionary<string, CommissionTemplate> Templates { get; }

    /// <summary>委托那一份配置。</summary>
    public CommissionConfig Config { get; }

    /// <summary>模板与配置里的文字要在文本表里有的那几条。</summary>
    public IReadOnlyList<string> TextKeys =>
    [
        .. Templates.Values.OrderBy(t => t.Id, StringComparer.Ordinal).Select(t => t.ObjectiveKey),
        .. Config.TextKeys,
    ];

    /// <summary>这一份是不是无门槛的那一类：难度是最低那一档。</summary>
    public bool IsNoThreshold(CommissionTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        return template.DifficultyId == Config.LowestDifficulty.Id;
    }

    /// <summary>这一份的那一档难度。载入时核过它在册。</summary>
    public CommissionDifficulty DifficultyOf(CommissionTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        return Config.DifficultyOf(template.DifficultyId)
            ?? throw new InvalidOperationException($"委托模板「{template.Id}」的难度「{template.DifficultyId}」不在册 —— 模板要经 {nameof(Load)} 读");
    }

    /// <summary>接这一份要付多少押金：按难度查表，无门槛的那一类不收（工作区根 desc/战斗规则.md 的「冒险评级与押金」）。</summary>
    public int DepositOf(CommissionTemplate template) => IsNoThreshold(template) ? 0 : DifficultyOf(template).DepositCopper;

    /// <summary>这一份用掉几小时与几点精力：按「类型 × 难度」查表。</summary>
    public ExpeditionCost CostOf(CommissionTemplate template) => DifficultyOf(template).CostOf(template.Type);

    /// <summary>从内容目录里读全部委托模板与委托那一份配置，再互相核一遍。</summary>
    public static CommissionContent Load(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var templates = catalog.ResolveById(
            CommissionTemplate.ContentDirectory, e => CommissionTemplate.Parse(e.Text, e.RelativePath), t => t.Id);
        return Build(templates, CommissionConfig.Load(catalog));
    }

    /// <summary>从已经各自读出来的模板与配置建一份，对不上的一次全报。</summary>
    /// <remarks>测试从这里进，不经内容目录；内容都从 <see cref="Load"/> 走，最后也落到这里。</remarks>
    public static CommissionContent Build(IReadOnlyDictionary<string, CommissionTemplate> templates, CommissionConfig config)
    {
        ArgumentNullException.ThrowIfNull(templates);
        ArgumentNullException.ThrowIfNull(config);

        var problems = new List<string>();
        foreach (var template in templates.Values.OrderBy(t => t.Id, StringComparer.Ordinal))
        {
            if (template.PartyProblem() is { } party)
            {
                problems.Add(party);
            }

            if (config.DifficultyOf(template.DifficultyId) is null)
            {
                problems.Add($"委托模板「{template.Id}」的难度「{template.DifficultyId}」不在 {CommissionConfig.ContentPath} 里");
            }
        }

        if (templates.Values.All(t => t.DifficultyId != config.LowestDifficulty.Id))
        {
            problems.Add(
                $"内容目录 {CommissionTemplate.ContentDirectory}/ 下没有一份无门槛的委托模板（难度是最低那一档「{config.LowestDifficulty.Id}」的）"
                    + " —— 委托板每天要保底一条无门槛的");
        }

        problems.AddRange(config.Problems());
        return problems.Count == 0
            ? new CommissionContent(templates, config)
            : throw new InvalidDataException($"委托要读的内容有 {problems.Count} 处对不上：\n{string.Join("\n", problems)}");
    }
}
