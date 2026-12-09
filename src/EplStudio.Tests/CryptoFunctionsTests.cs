using System.Security.Cryptography;
using System.Text.Json;
using EplStudio.App;
using EplStudio.Language.Ast;
using EplStudio.Language.Compiler;
using EplStudio.Language.Lexer;
using EplStudio.Language.Parser;
using EplStudio.Language.Transpiler;
using EplStudio.Runtime;
using Xunit;

namespace EplStudio.Tests;

public sealed class CryptoFunctionsTests
{
    [Fact]
    public void TextEncodingsAndSha256MatchStandardVectors()
    {
        Assert.Equal("SGVsbG8g5LiW55WM", CryptoFunctions.Base64Encode("Hello 世界"));
        Assert.Equal("Hello 世界", CryptoFunctions.Base64Decode("SGVsbG8g5LiW55WM"));
        Assert.Equal("0001AFFF", CryptoFunctions.HexEncode(new byte[] { 0, 1, 0xAF, 0xFF }));
        Assert.Equal(new byte[] { 0, 1, 0xAF, 0xFF }, CryptoFunctions.HexDecode("0001aFfF"));
        Assert.Equal("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD",
            CryptoFunctions.Sha256Hex("abc"));
    }

    [Fact]
    public void AesGcmRoundTripsAndUsesFreshAuthenticatedEnvelope()
    {
        string key = CryptoFunctions.GenerateAes256KeyBase64();
        Assert.Equal(32, Convert.FromBase64String(key).Length);

        string first = CryptoFunctions.AesGcmEncryptToBase64("机密配置 π", key);
        string second = CryptoFunctions.AesGcmEncryptToBase64("机密配置 π", key);

        Assert.NotEqual(first, second);
        Assert.Equal("机密配置 π", CryptoFunctions.AesGcmDecryptFromBase64(first, key));
    }

    [Fact]
    public void AesGcmRejectsWrongKeysTamperingAndUnsupportedEnvelopeVersions()
    {
        string key = CryptoFunctions.GenerateAes256KeyBase64();
        string wrongKey = CryptoFunctions.GenerateAes256KeyBase64();
        byte[] envelope = Convert.FromBase64String(CryptoFunctions.AesGcmEncryptToBase64("secret", key));
        byte[] tamperedEnvelope = (byte[])envelope.Clone();
        tamperedEnvelope[^1] ^= 0x01;
        byte[] unsupportedEnvelope = (byte[])envelope.Clone();
        unsupportedEnvelope[0] = 2;

        Assert.Throws<ArgumentException>(() => CryptoFunctions.AesGcmEncryptToBase64("secret", Convert.ToBase64String(new byte[16])));
        Assert.ThrowsAny<CryptographicException>(() => CryptoFunctions.AesGcmDecryptFromBase64(Convert.ToBase64String(envelope), wrongKey));
        Assert.ThrowsAny<CryptographicException>(() => CryptoFunctions.AesGcmDecryptFromBase64(Convert.ToBase64String(tamperedEnvelope), key));
        Assert.Throws<FormatException>(() => CryptoFunctions.AesGcmDecryptFromBase64(Convert.ToBase64String(unsupportedEnvelope), key));
        Assert.Throws<FormatException>(() => CryptoFunctions.AesGcmDecryptFromBase64(Convert.ToBase64String(new byte[8]), key));
    }

    [Fact]
    public void WindowsDpapiProtectAndUnprotectRoundTripsOnlyOnWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Throws<PlatformNotSupportedException>(() => CryptoFunctions.ProtectTextForCurrentWindowsUser("secret"));
            Assert.Throws<PlatformNotSupportedException>(() => CryptoFunctions.UnprotectTextForCurrentWindowsUser("AA=="));
            return;
        }

        string protectedValue = CryptoFunctions.ProtectTextForCurrentWindowsUser("32-byte-demo-secret-key");
        Assert.NotEqual("32-byte-demo-secret-key", protectedValue);
        Assert.Equal("32-byte-demo-secret-key", CryptoFunctions.UnprotectTextForCurrentWindowsUser(protectedValue));
        Assert.Throws<CryptographicException>(() => CryptoFunctions.UnprotectTextForCurrentWindowsUser("AA=="));
    }

    [Fact]
    public void CryptoWorkbenchSampleLoadsAndTranspilesWithoutPersistingItsKey()
    {
        string sampleDirectory = Path.Combine(AppContext.BaseDirectory, "Samples", "CryptoWorkbench");
        EplProject project = ProjectManifestStore.Read(Path.Combine(sampleDirectory, "project.json"));
        Assert.Equal("MainForm", project.MainFormName);

        FormDefinition form = JsonSerializer.Deserialize<FormDefinition>(
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.json")))!;
        string source = File.ReadAllText(Path.Combine(sampleDirectory, "main.e")) + Environment.NewLine +
            File.ReadAllText(Path.Combine(sampleDirectory, "forms", "MainForm.e"));
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();
        string generated = new CSharpTranspiler().Transpile(program, form).CSharp;

        Assert.Contains("CryptoFunctions.GenerateAes256KeyBase64()", generated);
        Assert.Contains("CryptoFunctions.ProtectTextForCurrentWindowsUser(", generated);
        Assert.Contains("CryptoFunctions.UnprotectTextForCurrentWindowsUser(", generated);
        Assert.Contains("CryptoFunctions.AesGcmEncryptToBase64(", generated);
        Assert.Contains("CryptoFunctions.AesGcmDecryptFromBase64(", generated);
        Assert.Contains("CryptoFunctions.Sha256Hex(", generated);
        Assert.Contains("CryptoFunctions.Base64Encode(", generated);
        Assert.Contains("WriteText(", generated);
        Assert.DoesNotContain("AppendText(", generated);
    }

    [Fact]
    public void EplCryptoCommandsTranspileToRuntimeCryptoApis()
    {
        const string source = "文本 密钥 = 生成AES256密钥(); 文本 受保护 = 保护文本当前用户(密钥); 文本 已恢复 = 恢复保护文本当前用户(受保护); 文本 密文 = AESGCM加密(\"hello\", 密钥); 文本 明文 = AESGCM解密(密文, 密钥); 文本 摘要 = SHA256文本(明文); 文本 Base64 = Base64编码(明文); 文本 解码 = Base64解码(Base64); 字节集 数据 = 十六进制解码(\"00FF\"); 文本 Hex = 十六进制编码(数据);";
        ProgramNode program = new Parser(new Lexer(source).Tokenize()).ParseProgram();

        string generated = new CSharpTranspiler().Transpile(program).CSharp;

        Assert.Contains("CryptoFunctions.GenerateAes256KeyBase64()", generated);
        Assert.Contains("CryptoFunctions.ProtectTextForCurrentWindowsUser(", generated);
        Assert.Contains("CryptoFunctions.UnprotectTextForCurrentWindowsUser(", generated);
        Assert.Contains("CryptoFunctions.AesGcmEncryptToBase64(", generated);
        Assert.Contains("CryptoFunctions.AesGcmDecryptFromBase64(", generated);
        Assert.Contains("CryptoFunctions.Sha256Hex(", generated);
        Assert.Contains("CryptoFunctions.Base64Encode(", generated);
        Assert.Contains("CryptoFunctions.Base64Decode(", generated);
        Assert.Contains("CryptoFunctions.HexDecode(", generated);
        Assert.Contains("CryptoFunctions.HexEncode(", generated);
    }
}
