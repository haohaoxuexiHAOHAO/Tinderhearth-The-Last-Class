using Tinderhearth.Rules.Economy;
using Xunit;

namespace Tinderhearth.Rules.Tests.Economy;

/// <summary>睡下到醒来那一段：第二次推进被拒、输入关着，淡入播完那一刻交回；到点强制结束先说一句再暗下去。</summary>
public class SleepSequenceTests
{
    [Fact]
    public void 醒着时睡得下_睡下那一刻输入关上()
    {
        var sleep = new SleepSequence();

        Assert.False(sleep.InputClosed);
        Assert.True(sleep.TryBegin());
        Assert.Equal(SleepPhase.FadingOut, sleep.Phase);
        Assert.True(sleep.InputClosed);
    }

    [Fact]
    public void 睡下之后到弹窗弹出之前_第二次推进被拒()
    {
        var sleep = new SleepSequence();
        sleep.TryBegin();

        Assert.False(sleep.TryBegin());

        sleep.FadeOutFinished();
        Assert.False(sleep.TryBegin());
        Assert.True(sleep.InputClosed);
    }

    [Fact]
    public void 淡入播完那一刻醒来_输入交回_又睡得下()
    {
        var sleep = new SleepSequence();
        sleep.TryBegin();
        sleep.FadeOutFinished();

        sleep.FadeInFinished();

        Assert.Equal(SleepPhase.Awake, sleep.Phase);
        Assert.False(sleep.InputClosed);
        Assert.True(sleep.TryBegin());
    }

    [Fact]
    public void 次序错了当场抛()
    {
        var sleep = new SleepSequence();

        Assert.Throws<InvalidOperationException>(sleep.FadeOutFinished);
        Assert.Throws<InvalidOperationException>(sleep.FadeInFinished);

        sleep.TryBegin();
        Assert.Throws<InvalidOperationException>(sleep.FadeInFinished);
    }

    /// <summary>到点强制结束：说那一句时输入已经关了、睡不下；说完播淡出，之后与睡下去同一段，淡入播完交回。</summary>
    [Fact]
    public void 到点先说一句_说完再暗下去_之后与睡下去同一段()
    {
        var sleep = new SleepSequence();

        Assert.True(sleep.TryBeginSpeaking());
        var speaking = (sleep.Phase, sleep.InputClosed, sleep.TryBegin(), sleep.TryBeginSpeaking());
        sleep.SpeakingFinished();
        var fading = sleep.Phase;
        sleep.FadeOutFinished();
        sleep.FadeInFinished();

        Assert.Equal((SleepPhase.Speaking, true, false, false), speaking);
        Assert.Equal(SleepPhase.FadingOut, fading);
        Assert.False(sleep.InputClosed);
    }

    /// <summary>睡下去那一段里到不了说那一句；没在说就喊说完，是接线的缺陷，当场抛。</summary>
    [Fact]
    public void 说那一句次序错了当场抛()
    {
        var sleep = new SleepSequence();
        Assert.Throws<InvalidOperationException>(sleep.SpeakingFinished);

        sleep.TryBegin();

        Assert.False(sleep.TryBeginSpeaking());
        Assert.Throws<InvalidOperationException>(sleep.SpeakingFinished);
    }

    [Fact]
    public void 中途出了缺陷时回到醒着_输入不会永远关着()
    {
        var sleep = new SleepSequence();
        sleep.TryBegin();
        sleep.FadeOutFinished();

        sleep.Abort();

        Assert.False(sleep.InputClosed);
        Assert.True(sleep.TryBegin());
    }
}
