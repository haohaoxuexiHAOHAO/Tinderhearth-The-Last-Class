namespace Tinderhearth.Rules.UI;

/// <summary>资源条回复时显示的长度朝数值走多快，界面像素每秒。</summary>
/// <remarks>
/// 由作者在检查器里调，规则层不持有它的值，填多少实机试。不大于零就抛：速度为零时条永远到不了数值，而那不报错。
/// </remarks>
public sealed record GaugeChaseSettings
{
    /// <summary>核那个量，不大于零直接抛。</summary>
    /// <param name="pixelsPerSecond">回复时填充朝数值追多快，界面像素每秒。</param>
    public GaugeChaseSettings(double pixelsPerSecond)
    {
        PixelsPerSecond = double.IsFinite(pixelsPerSecond) && pixelsPerSecond > 0
            ? pixelsPerSecond
            : throw new ArgumentOutOfRangeException(
                nameof(pixelsPerSecond), pixelsPerSecond, $"资源条追的速度要大于零，实际是 {pixelsPerSecond}");
    }

    /// <summary>回复时填充朝数值追多快，界面像素每秒。</summary>
    public double PixelsPerSecond { get; }
}

/// <summary>
/// 一根资源条的填充显示多长：回复时按整像素逐帧追上数值；扣减时当场落到新的长度，不留一截。
/// </summary>
/// <remarks>
/// 长度是界面像素、整数，从放填充那一片的一头量起；时间是秒。扣减当场落下去，这一下掉了多少直接看得出；
/// 追的途中又挨一下，落到新的长度，比它高的那一段不再追。
/// </remarks>
public sealed class GaugeChase
{
    private readonly GaugeChaseSettings _settings;

    // 不到一像素的那点攒着，攒够一像素才走，所以慢的时候也是整像素地走。
    private double _carry;

    /// <summary>从一个长度开始，不在动。</summary>
    /// <param name="settings">追多快。</param>
    /// <param name="length">开始时的长度，界面像素。</param>
    public GaugeChase(GaugeChaseSettings settings, int length)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        Target = Fill = RequireLength(length);
    }

    /// <summary>数值对应的长度，界面像素。</summary>
    public int Target { get; private set; }

    /// <summary>填充现在画多长，界面像素。</summary>
    public int Fill { get; private set; }

    /// <summary>填充停在数值上，不用再走。</summary>
    public bool Settled => Fill == Target;

    /// <summary>数值变了，换成它对应的长度：比现在画的短就当场落下去，比它长就从现在的位置追。</summary>
    public void Retarget(int length)
    {
        RequireLength(length);
        if (length < Fill)
        {
            Fill = length;
            _carry = 0;
        }

        Target = length;
    }

    /// <summary>过了这么多秒：填充往上追，整像素、不越过数值。</summary>
    public void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, $"过去的时间不能是负数，实际是 {seconds}");
        }

        if (Fill >= Target)
        {
            return;
        }

        _carry += _settings.PixelsPerSecond * seconds;
        var steps = (int)Math.Min(Math.Floor(_carry), Target - Fill);
        _carry -= steps;
        Fill += steps;
        if (Fill == Target)
        {
            _carry = 0;
        }
    }

    private static int RequireLength(int length) =>
        length >= 0
            ? length
            : throw new ArgumentOutOfRangeException(nameof(length), length, $"资源条的长度不能是负数，实际是 {length}");
}
