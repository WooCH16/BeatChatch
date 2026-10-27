using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BeatCatch.Persistence
{
    // Authentication covers the format marker, IV and ciphertext before AES decryption.
    internal static class GameSaveCodec
    {
        private static readonly byte[] Header = Encoding.ASCII.GetBytes("BCSAVE01");
        internal const int MaxBytes = 16 * 1024 * 1024;

        internal static byte[] Encrypt(string json, byte[] key)
        {
            RequireKey(key);
            byte[] encryptionKey = Part(key, 0, 32), authenticationKey = Part(key, 32, 32);
            byte[] plain = Encoding.UTF8.GetBytes(json);
            try
            {
                if (plain.Length > MaxBytes - 72) throw new InvalidDataException("Save exceeds size limit.");
                using (var aes = Aes.Create())
                {
                    aes.Key = encryptionKey; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7; aes.GenerateIV();
                    byte[] cipher;
                    using (var encryptor = aes.CreateEncryptor()) cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
                    var payload = new byte[Header.Length + 16 + cipher.Length];
                    Buffer.BlockCopy(Header, 0, payload, 0, Header.Length);
                    Buffer.BlockCopy(aes.IV, 0, payload, Header.Length, 16);
                    Buffer.BlockCopy(cipher, 0, payload, Header.Length + 16, cipher.Length);
                    byte[] tag;
                    using (var hmac = new HMACSHA256(authenticationKey)) tag = hmac.ComputeHash(payload);
                    var result = new byte[payload.Length + tag.Length];
                    Buffer.BlockCopy(payload, 0, result, 0, payload.Length);
                    Buffer.BlockCopy(tag, 0, result, payload.Length, tag.Length);
                    return result;
                }
            }
            finally { Array.Clear(encryptionKey, 0, encryptionKey.Length); Array.Clear(authenticationKey, 0, authenticationKey.Length); Array.Clear(plain, 0, plain.Length); }
        }

        internal static string Decrypt(byte[] data, byte[] key)
        {
            RequireKey(key);
            if (data == null || data.Length < 72 || data.Length > MaxBytes || (data.Length - 56) % 16 != 0)
                throw new InvalidDataException("Invalid encrypted save format.");
            byte[] encryptionKey = Part(key, 0, 32), authenticationKey = Part(key, 32, 32);
            try
            {
                byte[] tag;
                using (var hmac = new HMACSHA256(authenticationKey)) tag = hmac.ComputeHash(data, 0, data.Length - 32);
                int difference = 0;
                for (int i = 0; i < tag.Length; i++) difference |= tag[i] ^ data[data.Length - 32 + i];
                if (difference != 0) throw new InvalidDataException("Save authentication failed.");
                for (int i = 0; i < Header.Length; i++)
                    if (data[i] != Header[i]) throw new InvalidDataException("Unknown encrypted save version.");
                using (var aes = Aes.Create())
                {
                    aes.Key = encryptionKey; aes.IV = Part(data, Header.Length, 16);
                    aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                    byte[] plain;
                    using (var decryptor = aes.CreateDecryptor()) plain = decryptor.TransformFinalBlock(data, 24, data.Length - 56);
                    try { return new UTF8Encoding(false, true).GetString(plain); }
                    finally { Array.Clear(plain, 0, plain.Length); }
                }
            }
            finally { Array.Clear(encryptionKey, 0, encryptionKey.Length); Array.Clear(authenticationKey, 0, authenticationKey.Length); }
        }

        private static void RequireKey(byte[] key) { if (key == null || key.Length != 64) throw new InvalidDataException("Invalid local save key."); }
        private static byte[] Part(byte[] source, int offset, int length)
        { var result = new byte[length]; Buffer.BlockCopy(source, offset, result, 0, length); return result; }
    }
}
