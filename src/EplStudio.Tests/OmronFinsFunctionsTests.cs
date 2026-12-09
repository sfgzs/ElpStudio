using EplStudio.Runtime.Communication;
using Xunit;

namespace EplStudio.Tests;

public sealed class OmronFinsFunctionsTests
{
    [Fact]
    public void ParseAddressSupportsCioDmAndBitOffsets()
    {
        OmronFinsFunctions.FinsAddress cio = OmronFinsFunctions.ParseAddress("CIO100.3");
        Assert.Equal(0xB0, cio.MemoryAreaCode);
        Assert.Equal(100, cio.Address);
        Assert.Equal(3, cio.BitOffset);

        OmronFinsFunctions.FinsAddress dm = OmronFinsFunctions.ParseAddress("DM200");
        Assert.Equal(0x82, dm.MemoryAreaCode);
        Assert.Equal(200, dm.Address);
        Assert.Equal(0, dm.BitOffset);
    }

    [Fact]
    public void BuildReadRejectsInvalidAddressAndWordCount()
    {
        Assert.Throws<ArgumentException>(() => OmronFinsFunctions.ParseAddress("DB100"));
        Assert.Throws<ArgumentException>(() => OmronFinsFunctions.BuildUdpReadMemoryWordsRequest("CIO100.3", 1, 10, 1));
        Assert.Throws<ArgumentException>(() => OmronFinsFunctions.BuildUdpWriteMemoryWordsRequest("DM100.3", new byte[] { 0x00, 0x01 }, 10, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => OmronFinsFunctions.BuildUdpReadMemoryWordsRequest("DM100", 0, 10, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => OmronFinsFunctions.BuildUdpReadMemoryWordsRequest("DM100", 200, 10, 1));
    }

    [Fact]
    public void ParseAddressSupportsAllDocumentedAliases()
    {
        Assert.Equal(0x82, OmronFinsFunctions.ParseAddress("D0").MemoryAreaCode);
        Assert.Equal(0xB0, OmronFinsFunctions.ParseAddress("C0").MemoryAreaCode);
        Assert.Equal(0xB1, OmronFinsFunctions.ParseAddress("W0").MemoryAreaCode);
        Assert.Equal(0xB2, OmronFinsFunctions.ParseAddress("H0").MemoryAreaCode);
        Assert.Equal(0xB3, OmronFinsFunctions.ParseAddress("A0").MemoryAreaCode);
        Assert.Equal(0x98, OmronFinsFunctions.ParseAddress("E0").MemoryAreaCode);

        Assert.Equal(0x82, OmronFinsFunctions.ParseAddress("DM200").MemoryAreaCode);
        Assert.Equal(0xB0, OmronFinsFunctions.ParseAddress("CIO200").MemoryAreaCode);
        Assert.Equal(0xB1, OmronFinsFunctions.ParseAddress("WR200").MemoryAreaCode);
        Assert.Equal(0xB2, OmronFinsFunctions.ParseAddress("HR200").MemoryAreaCode);
        Assert.Equal(0xB3, OmronFinsFunctions.ParseAddress("AR200").MemoryAreaCode);
        Assert.Equal(0x98, OmronFinsFunctions.ParseAddress("EM200").MemoryAreaCode);

        OmronFinsFunctions.FinsAddress lower = OmronFinsFunctions.ParseAddress("  d100 ");
        Assert.Equal(0x82, lower.MemoryAreaCode);
        Assert.Equal(100, lower.Address);

        OmronFinsFunctions.FinsAddress bank0 = OmronFinsFunctions.ParseAddress("EM0._100");
        Assert.Equal(0xA0, bank0.MemoryAreaCode);
        Assert.Equal(100, bank0.Address);
        OmronFinsFunctions.FinsAddress bank16 = OmronFinsFunctions.ParseAddress("E16._100.3");
        Assert.Equal(0x66, bank16.MemoryAreaCode);
        Assert.Equal(3, bank16.BitOffset);
        Assert.Throws<ArgumentException>(() => OmronFinsFunctions.ParseAddress("EM19._100"));
    }

    [Fact]
    public void ParseTimerCounterRegisterAndConditionFlagAddresses()
    {
        OmronFinsFunctions.FinsAddress timer = OmronFinsFunctions.ParseAddress("TIM0");
        Assert.Equal(0x89, timer.MemoryAreaCode);
        Assert.Equal(0, timer.Address);
        Assert.Equal(OmronFinsFunctions.FinsAddressKind.TimerCounter, timer.Kind);
        Assert.True(timer.IsReadOnly);

        OmronFinsFunctions.FinsAddress shortTimer = OmronFinsFunctions.ParseAddress("T4095");
        Assert.Equal(0x0FFF, shortTimer.Address);
        Assert.True(shortTimer.IsReadOnly);

        OmronFinsFunctions.FinsAddress counter = OmronFinsFunctions.ParseAddress("CNT0");
        Assert.Equal(0x89, counter.MemoryAreaCode);
        Assert.Equal(0x8000, counter.Address);
        Assert.True(counter.IsReadOnly);

        OmronFinsFunctions.FinsAddress index = OmronFinsFunctions.ParseAddress("IR0");
        Assert.Equal(0xDC, index.MemoryAreaCode);
        Assert.Equal(OmronFinsFunctions.FinsAddressKind.IndexRegister, index.Kind);
        Assert.True(index.IsReadOnly);

        OmronFinsFunctions.FinsAddress dataRegister = OmronFinsFunctions.ParseAddress("DR15");
        Assert.Equal(0xBC, dataRegister.MemoryAreaCode);
        Assert.Equal(15, dataRegister.Address);
        Assert.True(dataRegister.IsReadOnly);

        OmronFinsFunctions.FinsAddress conditionFlag = OmronFinsFunctions.ParseAddress("CF1.2");
        Assert.Equal(OmronFinsFunctions.FinsAddressKind.ConditionFlag, conditionFlag.Kind);
        Assert.Equal(1, conditionFlag.Address);
        Assert.Equal(2, conditionFlag.BitOffset);
        Assert.True(conditionFlag.IsReadOnly);

        Assert.Throws<ArgumentException>(() => OmronFinsFunctions.ParseAddress("TIM4096"));
        Assert.Throws<ArgumentException>(() => OmronFinsFunctions.ParseAddress("CNT0.1"));
        Assert.Throws<ArgumentException>(() => OmronFinsFunctions.ParseAddress("IR16"));
        Assert.Throws<ArgumentException>(() => OmronFinsFunctions.ParseAddress("CF1.32"));
    }

    [Fact]
    public void ReadOnlyAreasRejectWriteRequests()
    {
        byte[] data = [0x00, 0x01];
        Assert.Throws<InvalidOperationException>(() =>
            OmronFinsFunctions.BuildUdpWriteMemoryWordsRequest("TIM0", data, 10, 1));
        Assert.Throws<InvalidOperationException>(() =>
            OmronFinsFunctions.BuildUdpWriteMemoryWordsRequest("CNT0", data, 10, 1));
        Assert.Throws<InvalidOperationException>(() =>
            OmronFinsFunctions.BuildUdpWriteMemoryWordsRequest("IR0", data, 10, 1));
        Assert.Throws<InvalidOperationException>(() =>
            OmronFinsFunctions.BuildUdpWriteMemoryWordsRequest("DR0", data, 10, 1));
        Assert.Throws<InvalidOperationException>(() =>
            OmronFinsFunctions.BuildUdpWriteMemoryWordsRequest("CF1.2", data, 10, 1));
        Assert.Throws<InvalidOperationException>(() =>
            OmronFinsFunctions.BuildUdpReadMemoryWordsRequest("IR0", 1, 10, 1));
        Assert.Throws<InvalidOperationException>(() =>
            OmronFinsFunctions.BuildUdpReadMemoryWordsRequest("CF1.2", 1, 10, 1));
    }

    [Fact]
    public void BuildTimerFlagAndIndexRegisterRequestsUseDedicatedAreaCodes()
    {
        byte[] timerFlag = OmronFinsFunctions.BuildUdpReadTimerCounterFlagRequest("TIM0", 10, 1);
        Assert.Equal(0x0101, (timerFlag[10] << 8) | timerFlag[11]);
        Assert.Equal(0x09, timerFlag[12]);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x00 }, timerFlag[13..16]);
        Assert.Equal(new byte[] { 0x00, 0x01 }, timerFlag[16..18]);

        byte[] counterFlag = OmronFinsFunctions.BuildUdpReadTimerCounterFlagRequest("CNT0", 10, 1);
        Assert.Equal(new byte[] { 0x80, 0x00, 0x00 }, counterFlag[13..16]);

        byte[] index = OmronFinsFunctions.BuildUdpReadIndexRegisterRequest("IR3", 10, 1);
        Assert.Equal(0xDC, index[12]);
        Assert.Equal(new byte[] { 0x00, 0x03, 0x00 }, index[13..16]);
    }

    [Fact]
    public void BuildReadWriteAndParseResponse()
    {
        byte[] read = OmronFinsFunctions.BuildUdpReadMemoryWordsRequest("DM100", 2, 10, 1);
        Assert.Equal(0x80, read[0]);
        Assert.Equal(0x82, read[12]);

        byte[] write = OmronFinsFunctions.BuildUdpWriteMemoryWordsRequest("DM100", new byte[] { 0x12, 0x34, 0xAB, 0xCD }, 10, 1);
        Assert.Equal(0x82, write[12]);
        Assert.Equal(new byte[] { 0x00, 0x02 }, write[16..18]);
        Assert.Equal(new byte[] { 0x12, 0x34, 0xAB, 0xCD }, write[18..]);

        var response = new byte[18];
        response[0] = 0xC1;
        response[10] = 0x01;
        response[11] = 0x01;
        response[12] = 0x00;
        response[13] = 0x00;
        response[14] = 0x12;
        response[15] = 0x34;
        response[16] = 0xAB;
        response[17] = 0xCD;
        ushort[] words = OmronFinsFunctions.ParseUdpReadMemoryWordsResponse(response);
        Assert.Equal(new ushort[] { 0x1234, 0xABCD }, words);
    }
}
