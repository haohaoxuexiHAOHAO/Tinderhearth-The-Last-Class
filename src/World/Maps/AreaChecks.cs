using Godot;

namespace Tinderhearth.World.Maps;

/// <summary>
/// 出口、门与交互点那几块范围（作者画的 Area2D）接得对不对：有没有能用的形状、记不记得住谁走进来、看不看得见那个人；
/// 以及按键提示画在哪那一点接没接上。
/// </summary>
/// <remarks>每一样配错都不报错，表现只是「走进去没反应」，所以载入时就核，一处一行，与别的问题一起报。</remarks>
internal static class AreaChecks
{
    /// <summary>按键提示画在哪那一点：接上了。没接上的话走到跟前不出提示，而那不报错。</summary>
    public static IEnumerable<string> PromptProblems(Marker2D? prompt, string where)
    {
        if (prompt is null)
        {
            yield return $"{where}没接上 —— 要一个 Marker2D，按键提示的底边正中落在它上面";
        }
    }

    /// <summary>要看人走没走进来的一块：接上了、下面有能用的形状，开着 Monitoring、掩码勾上人所在的层。</summary>
    public static IEnumerable<string> ReachProblems(Area2D? area, string where, CollisionObject2D? walker)
    {
        if (area is null)
        {
            yield return $"{where}没接上 —— 要一个 Area2D，下面挂画了形状的碰撞形状";
            yield break;
        }

        if (!HasShape(area))
        {
            yield return $"{where}下面没有能用的碰撞形状 —— 要一个画了形状的 CollisionShape2D 或 CollisionPolygon2D，而且没被禁用";
        }

        if (!area.Monitoring)
        {
            yield return $"{where}关着 Monitoring —— 关着它就不记谁走了进来";
        }

        if (walker is not null && (area.CollisionMask & walker.CollisionLayer) == 0)
        {
            yield return $"{where}的掩码勾的层与人（{walker.Name}）所在的层一层都对不上 —— 掩码要勾上人所在的层，否则人走进去它也看不见";
        }
    }

    /// <summary>这一块里有没有画了形状、没被禁用的碰撞形状。</summary>
    private static bool HasShape(Area2D area) => area.GetChildren().Any(child => child switch
    {
        CollisionShape2D shape => shape.Shape is not null && !shape.Disabled,
        CollisionPolygon2D polygon => polygon.Polygon.Length >= 3 && !polygon.Disabled,
        _ => false,
    });
}
