using System.Security.Cryptography;

namespace InventoryAPI.Security
{
    /// <summary>
    /// PBKDF2 password hasher with per-password salt.
    /// Format: PBKDF2$iterations$saltBase64$hashBase64
    ///
    /// IMPORTANT:
    /// Verify also accepts legacy plain-text passwords only so old seeded users
    /// can login once. AuthService will immediately upgrade them to PBKDF2.
    /// </summary>
    public static class PasswordHasher
    {
        private const int SaltSize = 16;
        private const int KeySize = 32;
        private const int Iterations = 210_000;
        private const string Prefix = "PBKDF2";

        public static string Hash(string password)
        {
            if (string.IsNullOrWhiteSpace(password))
                throw new ArgumentException("Password cannot be empty.", nameof(password));

            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                KeySize);

            return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
        }

        public static bool Verify(string password, string storedHash)
        {
            if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(storedHash))
                return false;

            // Legacy fallback for old database rows like "admin123".
            // AuthService should re-hash it after successful login.
            if (!storedHash.StartsWith(Prefix + "$", StringComparison.Ordinal))
                return string.Equals(password, storedHash, StringComparison.Ordinal);

            var parts = storedHash.Split('$');
            if (parts.Length != 4 || parts[0] != Prefix)
                return false;

            if (!int.TryParse(parts[1], out int iterations))
                return false;

            byte[] salt;
            byte[] expectedHash;

            try
            {
                salt = Convert.FromBase64String(parts[2]);
                expectedHash = Convert.FromBase64String(parts[3]);
            }
            catch
            {
                return false;
            }

            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }

        public static bool NeedsRehash(string storedHash)
        {
            if (string.IsNullOrWhiteSpace(storedHash))
                return true;

            if (!storedHash.StartsWith(Prefix + "$", StringComparison.Ordinal))
                return true;

            var parts = storedHash.Split('$');
            if (parts.Length != 4)
                return true;

            return !int.TryParse(parts[1], out var iterations) || iterations < Iterations;
        }
    }
}
