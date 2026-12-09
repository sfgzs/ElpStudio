using System.Security.Cryptography;
using System.Text;

namespace EplStudio.Runtime;

public static class CryptoFunctions
{
    private const byte EnvelopeVersion = 1;
    private const int NonceLength = 12;
    private const int TagLength = 16;
    private static readonly byte[] AssociatedData = "EplStudio.AesGcm.v1"u8.ToArray();

    public static string Base64Encode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
    }

    public static string Base64Decode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
            .GetString(Convert.FromBase64String(value));
    }

    public static string HexEncode(byte[] value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Convert.ToHexString(value);
    }

    public static byte[] HexDecode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Convert.FromHexString(value);
    }

    public static string Sha256Hex(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }

    public static string GenerateAes256KeyBase64() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public static string ProtectTextForCurrentWindowsUser(string plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("受保护文本存储仅支持 Windows 当前用户作用域。");

        byte[] plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        try
        {
            byte[] protectedBytes = ProtectedData.Protect(plaintextBytes, AssociatedData, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(protectedBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
        }
    }

    public static string UnprotectTextForCurrentWindowsUser(string protectedBase64)
    {
        ArgumentNullException.ThrowIfNull(protectedBase64);
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("受保护文本存储仅支持 Windows 当前用户作用域。");

        byte[] protectedBytes = Convert.FromBase64String(protectedBase64);
        byte[] plaintextBytes = ProtectedData.Unprotect(protectedBytes, AssociatedData, DataProtectionScope.CurrentUser);
        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(plaintextBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedBytes);
            CryptographicOperations.ZeroMemory(plaintextBytes);
        }
    }

    public static string AesGcmEncryptToBase64(string plaintext, string keyBase64)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        byte[] key = DecodeAndValidateAes256Key(keyBase64);
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceLength);
        byte[] plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        try
        {
            byte[] ciphertext = new byte[plaintextBytes.Length];
            byte[] tag = new byte[TagLength];
            using (var aes = new AesGcm(key, TagLength))
                aes.Encrypt(nonce, plaintextBytes, ciphertext, tag, AssociatedData);

            byte[] envelope = new byte[1 + NonceLength + TagLength + ciphertext.Length];
            envelope[0] = EnvelopeVersion;
            nonce.CopyTo(envelope, 1);
            tag.CopyTo(envelope, 1 + NonceLength);
            ciphertext.CopyTo(envelope, 1 + NonceLength + TagLength);
            return Convert.ToBase64String(envelope);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public static string AesGcmDecryptFromBase64(string encryptedBase64, string keyBase64)
    {
        ArgumentNullException.ThrowIfNull(encryptedBase64);
        byte[] key = DecodeAndValidateAes256Key(keyBase64);
        byte[] plaintext = Array.Empty<byte>();
        try
        {
            byte[] envelope = Convert.FromBase64String(encryptedBase64);
            int minimumLength = 1 + NonceLength + TagLength;
            if (envelope.Length < minimumLength)
                throw new FormatException("AES-GCM 密文格式无效或已截断。");
            if (envelope[0] != EnvelopeVersion)
                throw new FormatException($"不支持的 AES-GCM 密文版本：{envelope[0]}。");

            ReadOnlySpan<byte> nonce = envelope.AsSpan(1, NonceLength);
            ReadOnlySpan<byte> tag = envelope.AsSpan(1 + NonceLength, TagLength);
            ReadOnlySpan<byte> ciphertext = envelope.AsSpan(minimumLength);
            plaintext = new byte[ciphertext.Length];
            using (var aes = new AesGcm(key, TagLength))
                aes.Decrypt(nonce, ciphertext, tag, plaintext, AssociatedData);
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(plaintext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static byte[] DecodeAndValidateAes256Key(string keyBase64)
    {
        ArgumentNullException.ThrowIfNull(keyBase64);
        byte[] key = Convert.FromBase64String(keyBase64);
        if (key.Length != 32)
            throw new ArgumentException("AES-256 密钥必须是 32 字节的 Base64 编码。", nameof(keyBase64));
        return key;
    }
}
