using Astra.Bridge;
using Xunit;

public class ReadPaceTests
{
    [Fact]
    public void A_cheap_read_keeps_the_base_pace()
    {
        int stalls = 0;
        Assert.Equal(ReadPace.Base, ReadPace.Next(ReadPace.Base, 1.0, ref stalls));
        Assert.Equal(0, stalls);
    }

    [Fact]
    public void A_slow_read_backs_off_up_to_the_longest_and_a_cheap_one_comes_back()
    {
        int stalls = 0;
        float every = ReadPace.Base;
        for (int i = 0; i < 6; i++) every = ReadPace.Next(every, 6.0, ref stalls);
        Assert.Equal(ReadPace.Longest, every);
        every = ReadPace.Next(every, 1.0, ref stalls);
        Assert.Equal(ReadPace.Longest / 2, every);
    }

    [Fact]
    public void Reads_that_hold_a_frame_in_a_row_stop_the_reading()
    {
        int stalls = 0;
        float every = ReadPace.Base;
        every = ReadPace.Next(every, 20, ref stalls);
        every = ReadPace.Next(every, 20, ref stalls);
        Assert.False(float.IsPositiveInfinity(every));
        every = ReadPace.Next(every, 3, ref stalls); // one that does not: the count starts over
        Assert.Equal(0, stalls);
        for (int i = 0; i < ReadPace.GiveUpAfter; i++) every = ReadPace.Next(every, 20, ref stalls);
        Assert.True(float.IsPositiveInfinity(every));
    }
}
