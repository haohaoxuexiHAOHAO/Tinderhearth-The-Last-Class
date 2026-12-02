namespace Tinderhearth.Rules.Foundation.Actors;

/// <summary>
/// 角色本体的体型档：小、中、大。每一档多高在设计仓 production/像素绘制原则.md 的「像素基准」。
/// </summary>
/// <remarks>
/// 它放在角色这一层，因为它是角色自己的一项：场景里填在角色身上（战斗那一屏的站位），世界那一层的血条按它给宽。
///
/// 以后可能加一档巨型，所以读体型的地方不许假定只有这几档：按档分支时把已有的每一档都列出来，
/// 剩下的当场报错，不拿某一档兜底。
///
/// 场景文件里这一格存的是序号，不是名字。所以已有的取值不许挪位置，加档只往最后加。
///
/// 第一个取值是「没报」，默认值就是它：忘了填的角色拿去摆任何东西都当场报错，不悄悄按中那一档摆。
/// </remarks>
public enum BodyTier
{
    /// <summary>没报。拿它去摆任何东西都当场报错。</summary>
    Unset,

    /// <summary>小。</summary>
    Small,

    /// <summary>中。人形都在这一档。</summary>
    Medium,

    /// <summary>大。</summary>
    Large,
}
