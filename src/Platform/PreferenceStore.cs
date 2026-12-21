using System.Text;
using Godot;
using Tinderhearth.Rules.Foundation.Save;

namespace Tinderhearth.Platform;

/// <summary>
/// 玩家级偏好那个文件（<see cref="PlayerPreferences"/>）：第一次用到时读一次，之后谁都读这一份；改一格就写一次，不经存档那条事务，
/// 也不占存档位。
/// </summary>
/// <remarks>
/// 规矩在设计仓 design/存档系统.md 的「玩家级偏好」一节：与存档位平级，放在存档目录里（<see cref="ModPaths.SaveRoot"/>），
/// 同一种明文格式；换存档位它一格不变。读不出来（写坏了、某一格类型不对）不拦着进游戏：报一条，这一次照默认的来，
/// 下一次改动时写一份好的盖上去。版本比这一版新的不读也不写，免得把更新的游戏写的那一份盖掉。
///
/// 第一次用到时才读，而不是启动时读：讨伐那一间屋能单独按 F6 跑，不经过启动那一步。
/// </remarks>
public static class PreferenceStore
{
    private static PlayerPreferences? _current;
    private static bool _tooNew;

    /// <summary>现在的那一份。第一次读时从文件读，没有那个文件就是从来没设过的那一份。</summary>
    public static PlayerPreferences Current => _current ??= Load();

    /// <summary>那个文件的本机绝对路径，报错与打日志都写它。</summary>
    public static string FilePath =>
        System.IO.Path.Combine(ModPaths.ResolveUserPath(ModPaths.SaveRoot), PlayerPreferences.FileName);

    /// <summary>改一格：换成新的那一份，写一次文件。写不进去只报一条，这一次照新的那一份来。</summary>
    public static void Update(PlayerPreferences next)
    {
        ArgumentNullException.ThrowIfNull(next);
        _current = next;
        if (_tooNew)
        {
            GD.PrintErr("[偏好] ", FilePath, " 是更新的游戏写的，这一版不盖它：这一次改的只到退出游戏为止");
            return;
        }

        try
        {
            SaveStore.WriteAtomically(FilePath, next.Write(), "偏好文件");
        }
        catch (IOException e)
        {
            GD.PrintErr("[偏好] 写不进 ", FilePath, "：", e.Message);
        }
    }

    private static PlayerPreferences Load()
    {
        var path = FilePath;
        if (!File.Exists(path))
        {
            return PlayerPreferences.Default;
        }

        try
        {
            return PlayerPreferences.Parse(File.ReadAllText(path, Encoding.UTF8));
        }
        catch (PreferencesTooNewException e)
        {
            _tooNew = true;
            GD.PrintErr("[偏好] ", e.Message, "（", path, "）：这一次照默认的来");
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            GD.PrintErr("[偏好] 读不出 ", path, "：", e.Message, " —— 这一次照默认的来，下一次改动时写一份好的盖上去");
        }

        return PlayerPreferences.Default;
    }
}
