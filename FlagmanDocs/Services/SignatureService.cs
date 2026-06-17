using System.Security.Cryptography;
using System.Text;

namespace FlagmanDocs.Services;

public interface ISignatureService
{
    /// <summary>
    /// Генерирует подпись на основе номера телефона сотрудника.
    /// Алгоритм: SHA-256( phone + ":" + documentId + ":" + salt )
    /// </summary>
    string GenerateSignature(string phone, int documentId);

    /// <summary>Генерирует 6-значный код подтверждения для отправки на email</summary>
    string GenerateConfirmationCode();

    bool VerifySignature(string phone, int documentId, string signatureHash);
}

public class SignatureService : ISignatureService
{
    private readonly IConfiguration _config;

    public SignatureService(IConfiguration config)
    {
        _config = config;
    }

    public string GenerateSignature(string phone, int documentId)
    {
        var salt = _config["Signature:Salt"] ?? "flagman-salt-2025";
        var raw = $"{phone}:{documentId}:{salt}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes).ToLower();
    }

    public string GenerateConfirmationCode()
    {
        // Генерируем крипто-безопасный 6-значный код
        var bytes = new byte[4];
        RandomNumberGenerator.Fill(bytes);
        var number = BitConverter.ToUInt32(bytes) % 1_000_000;
        return number.ToString("D6");
    }

    public bool VerifySignature(string phone, int documentId, string signatureHash)
    {
        var expected = GenerateSignature(phone, documentId);
        return string.Equals(expected, signatureHash, StringComparison.OrdinalIgnoreCase);
    }
}
