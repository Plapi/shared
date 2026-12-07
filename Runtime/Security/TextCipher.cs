using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace com.Plapamaru.Shared.Security
{
    public static class TextCipher
    {
        private const int IvSize = 16;
        private const int MacSize = 32;

        public static string Encrypt(string text, string passphrase)
        {
            var (aesKey, macKey) = DeriveKeys(passphrase);
            using var aes = Aes.Create();
            aes.Key = aesKey;
            aes.GenerateIV();

            byte[] cipher;
            using (var encryptor = aes.CreateEncryptor())
            {
                var plain = Compress(Encoding.UTF8.GetBytes(text ?? string.Empty));
                cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
            }

            var payload = new byte[IvSize + cipher.Length];
            Buffer.BlockCopy(aes.IV, 0, payload, 0, IvSize);
            Buffer.BlockCopy(cipher, 0, payload, IvSize, cipher.Length);

            using var hmac = new HMACSHA256(macKey);
            return Convert.ToBase64String(payload.Concat(hmac.ComputeHash(payload)).ToArray());
        }

        public static bool TryDecrypt(string encrypted, string passphrase, out string text)
        {
            text = null;
            byte[] data;
            try
            {
                data = Convert.FromBase64String(new string((encrypted ?? string.Empty).Where(c => !char.IsWhiteSpace(c)).ToArray()));
            }
            catch (FormatException)
            {
                return false;
            }
            if (data.Length < IvSize + MacSize + 16)
                return false;

            var (aesKey, macKey) = DeriveKeys(passphrase);
            var payloadLength = data.Length - MacSize;
            using (var hmac = new HMACSHA256(macKey))
            {
                var mac = hmac.ComputeHash(data, 0, payloadLength);
                var diff = 0;
                for (var i = 0; i < MacSize; i++)
                    diff |= mac[i] ^ data[payloadLength + i];
                if (diff != 0)
                    return false;
            }

            using var aes = Aes.Create();
            aes.Key = aesKey;
            aes.IV = data.Take(IvSize).ToArray();
            try
            {
                using var decryptor = aes.CreateDecryptor();
                var plain = decryptor.TransformFinalBlock(data, IvSize, payloadLength - IvSize);
                text = Encoding.UTF8.GetString(Decompress(plain));
                return true;
            }
            catch (Exception exception) when (exception is CryptographicException or InvalidDataException)
            {
                return false;
            }
        }

        private static (byte[] aes, byte[] mac) DeriveKeys(string passphrase)
        {
            using var sha = SHA256.Create();
            var seed = Encoding.UTF8.GetBytes(passphrase ?? string.Empty);
            return (sha.ComputeHash(seed.Append((byte)1).ToArray()), sha.ComputeHash(seed.Append((byte)2).ToArray()));
        }

        private static byte[] Compress(byte[] bytes)
        {
            using var output = new MemoryStream();
            using (var gzip = new GZipStream(output, CompressionMode.Compress))
                gzip.Write(bytes, 0, bytes.Length);
            return output.ToArray();
        }

        private static byte[] Decompress(byte[] bytes)
        {
            using var input = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress);
            using var output = new MemoryStream();
            input.CopyTo(output);
            return output.ToArray();
        }
    }
}
