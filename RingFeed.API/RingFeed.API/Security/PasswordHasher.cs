using System.Security.Cryptography;

namespace RingFeed.API.Security
{
    // PBKDF2 (HMAC-SHA256) ile şifre hash'leme. Ek NuGet paketi gerektirmez.
    // Saklama formatı: "iterasyon.salt.hash" (salt ve hash Base64).
    public static class PasswordHasher
    {
        private const int SaltSize = 16;      // 128 bit
        private const int KeySize = 32;       // 256 bit
        private const int Iterations = 100_000;
        private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

        public static string Hash(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, Algorithm, KeySize);
            return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(key)}";
        }

        public static bool Verify(string password, string hashedPassword)
        {
            var parts = hashedPassword.Split('.', 3);
            if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations) || iterations <= 0)
                return false;

            byte[] salt, key;
            try
            {
                salt = Convert.FromBase64String(parts[1]);
                key = Convert.FromBase64String(parts[2]);
            }
            catch (FormatException)
            {
                return false;
            }

            var keyToCheck = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, Algorithm, key.Length);
            return CryptographicOperations.FixedTimeEquals(keyToCheck, key);
        }

        // Kullanıcı bulunamadığında da aynı süre harcansın diye (kullanıcı adı tahminini zorlaştırır)
        private static readonly string DummyHash = Hash(Guid.NewGuid().ToString());
        public static void SimulateVerify(string password) => Verify(password, DummyHash);
    }
}
