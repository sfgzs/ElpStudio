using EplStudio.Language.Ast;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime;
using Xunit;

namespace EplStudio.Tests;

public sealed class ModbusFunctionsTests
{
    [Fact]
    public void ModbusCrc16MatchesStandardRtuRequestVectorAndWireByteOrder()
    {
        byte[] request = Convert.FromHexString("01030000000A");

        Assert.Equal(0xCDC5, ModbusFunctions.ComputeCrc16(request));
        Assert.Equal("01030000000AC5CD", Convert.ToHexString(ModbusFunctions.AppendCrc16(request)));
        Assert.Equal("01030000000A", Convert.ToHexString(request));
        Assert.True(ModbusFunctions.ValidateCrc16(ModbusFunctions.AppendCrc16(request)));
    }

    [Fact]
    public void ReadHoldingRegistersRequestUsesReadOnlyFunctionAndValidatedBounds()
    {
        byte[] request = ModbusFunctions.BuildReadHoldingRegistersRequest(1, 0, 10);

        Assert.Equal("01030000000AC5CD", Convert.ToHexString(request));
        Assert.True(ModbusFunctions.ValidateCrc16(request));
        byte[] minimumRangeRequest = ModbusFunctions.BuildReadHoldingRegistersRequest(2, 0, 1);
        Assert.Equal("0203000000018439", Convert.ToHexString(minimumRangeRequest));
        byte[] maximumRangeRequest = ModbusFunctions.BuildReadHoldingRegistersRequest(247, 65535 - 124, 125);
        Assert.Equal(new byte[] { 247, 0x03, 0xFF, 0x83, 0x00, 0x7D }, maximumRangeRequest[..6]);
        Assert.True(ModbusFunctions.ValidateCrc16(maximumRangeRequest));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadHoldingRegistersRequest(0, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadHoldingRegistersRequest(248, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadHoldingRegistersRequest(1, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadHoldingRegistersRequest(1, 65536, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadHoldingRegistersRequest(1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadHoldingRegistersRequest(1, 0, 126));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadHoldingRegistersRequest(1, 65535, 2));
    }

    [Fact]
    public void ReadHoldingRegistersResponseValidatesFrameAndReturnsBigEndianValues()
    {
        byte[] response = ModbusFunctions.AppendCrc16(Convert.FromHexString("010304000A0102"));

        Assert.Equal(new ushort[] { 10, 258 }, ModbusFunctions.ParseReadHoldingRegistersResponse(response, 1, 2));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadHoldingRegistersResponse(response[..^1].Concat(new byte[] { 0 }).ToArray(), 1, 2));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadHoldingRegistersResponse(
            ModbusFunctions.AppendCrc16(Convert.FromHexString("020304000A0102")), 1, 2));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadHoldingRegistersResponse(
            ModbusFunctions.AppendCrc16(Convert.FromHexString("018302")), 1, 2));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadHoldingRegistersResponse(
            ModbusFunctions.AppendCrc16(Convert.FromHexString("010404000A0102")), 1, 2));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadHoldingRegistersResponse(
            ModbusFunctions.AppendCrc16(Convert.FromHexString("010302000A")), 1, 2));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadHoldingRegistersResponse(
            ModbusFunctions.AppendCrc16(Convert.FromHexString("010304000A010200")), 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.ParseReadHoldingRegistersResponse(response, 0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.ParseReadHoldingRegistersResponse(response, 1, 0));
        Assert.Throws<ArgumentNullException>(() => ModbusFunctions.ParseReadHoldingRegistersResponse(null!, 1, 2));
    }

    [Fact]
    public void ReadCoilsRequestAndResponseUseFunctionCodeOneAndLsbFirstOrdering()
    {
        byte[] request = ModbusFunctions.BuildReadCoilsRequest(1, 0, 10);
        byte[] response = ModbusFunctions.AppendCrc16(Convert.FromHexString("0101024D01"));

        Assert.Equal("01010000000ABC0D", Convert.ToHexString(request));
        Assert.Equal(new[] { true, false, true, true, false, false, true, false, true, false },
            ModbusFunctions.ParseReadCoilsResponse(response, 1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadCoilsRequest(1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadCoilsRequest(1, 0, 2001));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadCoilsRequest(1, 65535, 2));
        byte[] maximumQuantityRequest = ModbusFunctions.BuildReadCoilsRequest(247, 63536, 2000);
        Assert.True(ModbusFunctions.ValidateCrc16(maximumQuantityRequest));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.ParseReadCoilsResponse(response, 1, 2001));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadCoilsResponse(
            ModbusFunctions.AppendCrc16(Convert.FromHexString("0102014D")), 1, 10));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadCoilsResponse(
            ModbusFunctions.AppendCrc16(Convert.FromHexString("018101")), 1, 10));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadCoilsResponse(
            ModbusFunctions.AppendCrc16(Convert.FromHexString("0201024D01")), 1, 10));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadCoilsResponse(
            ModbusFunctions.AppendCrc16(Convert.FromHexString("0102034D01")), 1, 10));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadCoilsResponse(
            response[..^1].Concat(new byte[] { 0 }).ToArray(), 1, 10));
    }

    [Fact]
    public void ReadInputRegistersRequestAndResponseUseFunctionCodeFour()
    {
        byte[] request = ModbusFunctions.BuildReadInputRegistersRequest(7, 0x1234, 2);
        byte[] response = ModbusFunctions.AppendCrc16(Convert.FromHexString("0704041234ABCD"));

        Assert.Equal(new byte[] { 7, 0x04, 0x12, 0x34, 0, 2 }, request[..6]);
        Assert.True(ModbusFunctions.ValidateCrc16(request));
        Assert.Equal(new ushort[] { 0x1234, 0xABCD }, ModbusFunctions.ParseReadInputRegistersResponse(response, 7, 2));
        Assert.Throws<InvalidDataException>(() => ModbusFunctions.ParseReadInputRegistersResponse(
            ModbusFunctions.AppendCrc16(Convert.FromHexString("0703041234ABCD")), 7, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModbusFunctions.BuildReadInputRegistersRequest(1, 0, 126));
    }

    [Fact]
    public void ModbusCrc16ValidationRejectsCorruptAndTooShortFrames()
    {
        byte[] corrupted = Convert.FromHexString("01030000000AC5CC");

        Assert.False(ModbusFunctions.ValidateCrc16(corrupted));
        Assert.False(ModbusFunctions.ValidateCrc16(new byte[] { 0x01, 0x03, 0x00 }));
        Assert.Throws<ArgumentNullException>(() => ModbusFunctions.ComputeCrc16(null!));
        Assert.Throws<ArgumentNullException>(() => ModbusFunctions.AppendCrc16(null!));
        Assert.Throws<ArgumentNullException>(() => ModbusFunctions.ValidateCrc16(null!));
    }

    [Fact]
    public void EightBitChecksumUsesTwosComplementAndRejectsInvalidFrames()
    {
        byte[] request = Convert.FromHexString("01030000000A");

        Assert.Equal(0xF2, ModbusFunctions.ComputeChecksum8(request));
        Assert.Equal("01030000000AF2", Convert.ToHexString(ModbusFunctions.AppendChecksum8(request)));
        Assert.Equal("01030000000A", Convert.ToHexString(request));
        Assert.True(ModbusFunctions.ValidateChecksum8(ModbusFunctions.AppendChecksum8(request)));
        Assert.False(ModbusFunctions.ValidateChecksum8(Array.Empty<byte>()));
        Assert.False(ModbusFunctions.ValidateChecksum8(Convert.FromHexString("01030000000AF3")));
        Assert.Throws<ArgumentNullException>(() => ModbusFunctions.ComputeChecksum8(null!));
        Assert.Throws<ArgumentNullException>(() => ModbusFunctions.AppendChecksum8(null!));
        Assert.Throws<ArgumentNullException>(() => ModbusFunctions.ValidateChecksum8(null!));
    }

    [Fact]
    public void EplModbusCrcCommandsTranspileToRuntimeFunctions()
    {
        const string source = "字节集 请求 = 十六进制解码(\"01030000000A\"); 无符号短整数 校验码 = ModbusCRC16(请求); 字节集 帧 = Modbus附加CRC16(请求); 逻辑 有效 = Modbus校验CRC16(帧);";
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("ModbusFunctions.ComputeCrc16(请求)", generated);
        Assert.Contains("ModbusFunctions.AppendCrc16(请求)", generated);
        Assert.Contains("ModbusFunctions.ValidateCrc16(帧)", generated);

        const string requestSource = "字节集 读请求 = Modbus读保持寄存器请求(1, 0, 10);";
        ProgramNode requestProgram = new Parser(new Lexer(requestSource).Tokenize()).ParseProgram();
        string requestGenerated = new CSharpTranspiler().Transpile(requestProgram).CSharp;
        Assert.Contains("ModbusFunctions.BuildReadHoldingRegistersRequest(Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(0, CultureInfo.InvariantCulture), Convert.ToInt32(10, CultureInfo.InvariantCulture))", requestGenerated);

        const string responseSource = "字节集 响应 = 十六进制解码(\"010304000A0102\"); 无符号短整数[] 值 = Modbus解析读寄存器响应(响应, 1, 2);";
        ProgramNode responseProgram = new Parser(new Lexer(responseSource).Tokenize()).ParseProgram();
        string responseGenerated = new CSharpTranspiler().Transpile(responseProgram).CSharp;
        Assert.Contains("ModbusFunctions.ParseReadHoldingRegistersResponse(响应, Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(2, CultureInfo.InvariantCulture))", responseGenerated);

        const string coilSource = "字节集 线圈请求 = Modbus读线圈请求(1, 0, 10); 字节集 线圈响应 = 十六进制解码(\"0101024D01\"); 逻辑[] 线圈值 = Modbus解析读线圈响应(线圈响应, 1, 10);";
        ProgramNode coilProgram = new Parser(new Lexer(coilSource).Tokenize()).ParseProgram();
        string coilGenerated = new CSharpTranspiler().Transpile(coilProgram).CSharp;
        Assert.Contains("ModbusFunctions.BuildReadCoilsRequest(Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(0, CultureInfo.InvariantCulture), Convert.ToInt32(10, CultureInfo.InvariantCulture))", coilGenerated);
        Assert.Contains("ModbusFunctions.ParseReadCoilsResponse(线圈响应, Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(10, CultureInfo.InvariantCulture))", coilGenerated);

        const string inputSource = "字节集 读输入请求 = Modbus读输入寄存器请求(7, 0x1234, 2); 字节集 输入响应 = 十六进制解码(\"0704041234ABCD\"); 无符号短整数[] 输入值 = Modbus解析读输入寄存器响应(输入响应, 7, 2);";
        ProgramNode inputProgram = new Parser(new Lexer(inputSource).Tokenize()).ParseProgram();
        string inputGenerated = new CSharpTranspiler().Transpile(inputProgram).CSharp;
        Assert.Contains("ModbusFunctions.BuildReadInputRegistersRequest(Convert.ToInt32(7, CultureInfo.InvariantCulture), Convert.ToInt32(0x1234, CultureInfo.InvariantCulture), Convert.ToInt32(2, CultureInfo.InvariantCulture))", inputGenerated);
        Assert.Contains("ModbusFunctions.ParseReadInputRegistersResponse(输入响应, Convert.ToInt32(7, CultureInfo.InvariantCulture), Convert.ToInt32(2, CultureInfo.InvariantCulture))", inputGenerated);

        const string checksumSource = "字节集 数据 = 十六进制解码(\"0103\"); 字节 校验值 = 和校验8(数据); 字节集 完整帧 = 附加和校验8(数据); 逻辑 有效 = 校验和校验8(完整帧);";
        ProgramNode checksumProgram = new Parser(new Lexer(checksumSource).Tokenize()).ParseProgram();
        string checksumGenerated = new CSharpTranspiler().Transpile(checksumProgram).CSharp;
        Assert.Contains("ModbusFunctions.ComputeChecksum8(数据)", checksumGenerated);
        Assert.Contains("ModbusFunctions.AppendChecksum8(数据)", checksumGenerated);
        Assert.Contains("ModbusFunctions.ValidateChecksum8(完整帧)", checksumGenerated);
    }

    [Fact]
    public void ModbusCrcTutorialSampleLoadsAndTranspilesOfflineOnly()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "ModbusCrcWorkbench");
        ProgramNode program = new Parser(new Lexer(File.ReadAllText(Path.Combine(sampleDirectory, "main.e"))).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("ModbusFunctions.BuildReadCoilsRequest(Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(0, CultureInfo.InvariantCulture), Convert.ToInt32(10, CultureInfo.InvariantCulture))", generated);
        Assert.Contains("ModbusFunctions.ParseReadCoilsResponse(线圈响应, Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(10, CultureInfo.InvariantCulture))", generated);
        Assert.Contains("ModbusFunctions.BuildReadHoldingRegistersRequest(Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(0, CultureInfo.InvariantCulture), Convert.ToInt32(10, CultureInfo.InvariantCulture))", generated);
        Assert.Contains("ModbusFunctions.ParseReadHoldingRegistersResponse(响应, Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(2, CultureInfo.InvariantCulture))", generated);
        Assert.Contains("ModbusFunctions.BuildReadInputRegistersRequest(Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(0, CultureInfo.InvariantCulture), Convert.ToInt32(2, CultureInfo.InvariantCulture))", generated);
        Assert.Contains("ModbusFunctions.ParseReadInputRegistersResponse(输入响应, Convert.ToInt32(1, CultureInfo.InvariantCulture), Convert.ToInt32(2, CultureInfo.InvariantCulture))", generated);
        Assert.Contains("ModbusFunctions.ValidateCrc16(请求)", generated);
        Assert.Contains("ModbusFunctions.AppendChecksum8(CryptoFunctions.HexDecode", generated);
        Assert.Contains("ModbusFunctions.ValidateChecksum8(和校验报文)", generated);
        Assert.DoesNotContain("SerialPort", generated);
        Assert.DoesNotContain("TcpClient", generated);
    }
}
