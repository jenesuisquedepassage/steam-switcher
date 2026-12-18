using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace SteamSwitcher
{
    // AES-256-GCM via l'API Windows CNG (bcrypt.dll) : .NET Framework n'a pas AesGcm.
    static class Gcm
    {
        [StructLayout(LayoutKind.Sequential)]
        struct AuthInfo
        {
            public int cbSize; public int dwInfoVersion;
            public IntPtr pbNonce; public int cbNonce;
            public IntPtr pbAuthData; public int cbAuthData;
            public IntPtr pbTag; public int cbTag;
            public IntPtr pbMacContext; public int cbMacContext;
            public int cbAAD; public long cbData; public int dwFlags;
        }

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] static extern int BCryptOpenAlgorithmProvider(out IntPtr ph, string alg, string impl, int flags);
        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)] static extern int BCryptSetProperty(IntPtr h, string prop, byte[] input, int cb, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptGenerateSymmetricKey(IntPtr hAlg, out IntPtr hKey, IntPtr obj, int cbObj, byte[] secret, int cbSecret, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptEncrypt(IntPtr hKey, byte[] input, int cbInput, ref AuthInfo pad, byte[] iv, int cbIv, byte[] output, int cbOutput, out int cbResult, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptDecrypt(IntPtr hKey, byte[] input, int cbInput, ref AuthInfo pad, byte[] iv, int cbIv, byte[] output, int cbOutput, out int cbResult, int flags);
        [DllImport("bcrypt.dll")] static extern int BCryptDestroyKey(IntPtr h);
        [DllImport("bcrypt.dll")] static extern int BCryptCloseAlgorithmProvider(IntPtr h, int flags);

        static void Check(int st)
        {
            if (st != 0) throw new CryptographicException("Erreur de chiffrement Windows 0x" + st.ToString("X8"));
        }

        public static byte[] Encrypt(byte[] key, byte[] nonce, byte[] aad, byte[] plain, byte[] tag)
        {
            return Run(true, key, nonce, aad, plain, tag);
        }

        public static byte[] Decrypt(byte[] key, byte[] nonce, byte[] aad, byte[] cipher, byte[] tag)
        {
            return Run(false, key, nonce, aad, cipher, tag);
        }

        static byte[] Run(bool enc, byte[] key, byte[] nonce, byte[] aad, byte[] input, byte[] tag)
        {
            IntPtr alg;
            Check(BCryptOpenAlgorithmProvider(out alg, "AES", null, 0));
            try
            {
                byte[] mode = Encoding.Unicode.GetBytes("ChainingModeGCM\0");
                Check(BCryptSetProperty(alg, "ChainingMode", mode, mode.Length, 0));
                IntPtr hk;
                Check(BCryptGenerateSymmetricKey(alg, out hk, IntPtr.Zero, 0, key, key.Length, 0));
                GCHandle hn = GCHandle.Alloc(nonce, GCHandleType.Pinned);
                GCHandle ht = GCHandle.Alloc(tag, GCHandleType.Pinned);
                GCHandle ha = GCHandle.Alloc(aad, GCHandleType.Pinned);
                try
                {
                    AuthInfo info = new AuthInfo();
                    info.cbSize = Marshal.SizeOf(typeof(AuthInfo));
                    info.dwInfoVersion = 1;
                    info.pbNonce = hn.AddrOfPinnedObject(); info.cbNonce = nonce.Length;
                    info.pbAuthData = ha.AddrOfPinnedObject(); info.cbAuthData = aad.Length;
                    info.pbTag = ht.AddrOfPinnedObject(); info.cbTag = tag.Length;
                    byte[] output = new byte[input.Length];
                    int n;
                    int st = enc
                        ? BCryptEncrypt(hk, input, input.Length, ref info, null, 0, output, output.Length, out n, 0)
                        : BCryptDecrypt(hk, input, input.Length, ref info, null, 0, output, output.Length, out n, 0);
                    if (!enc && st == unchecked((int)0xC000A002))
                        throw new CryptographicException("Mot de passe incorrect (ou fichier abîmé).");
                    Check(st);
                    return output;
                }
                finally
                {
                    hn.Free(); ht.Free(); ha.Free();
                    BCryptDestroyKey(hk);
                }
            }
            finally { BCryptCloseAlgorithmProvider(alg, 0); }
        }
    }

    // Format du coffre : "SSV1" | itérations (int32) | sel (16) | nonce (12) | tag (16) | données chiffrées.
    // Les 24 premiers octets (en-tête) sont authentifiés (AAD).
    static class Coffre
    {
        public const int Iterations = 600000;   // recommandation OWASP 2023 pour PBKDF2-HMAC-SHA256
        static readonly byte[] Magic = Encoding.ASCII.GetBytes("SSV1");

        public static byte[] NewSalt()
        {
            byte[] s = new byte[16];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(s);
            return s;
        }

        public static byte[] DeriveKey(string password, byte[] salt, int iter)
        {
            using (var k = new Rfc2898DeriveBytes(password, salt, iter, HashAlgorithmName.SHA256))
                return k.GetBytes(32);
        }

        static byte[] Header(byte[] salt, int iter)
        {
            byte[] h = new byte[24];
            Buffer.BlockCopy(Magic, 0, h, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(iter), 0, h, 4, 4);
            Buffer.BlockCopy(salt, 0, h, 8, 16);
            return h;
        }

        public static byte[] Seal(byte[] plain, byte[] key, byte[] salt, int iter)
        {
            byte[] header = Header(salt, iter);
            byte[] nonce = new byte[12];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(nonce);
            byte[] tag = new byte[16];
            byte[] ct = Gcm.Encrypt(key, nonce, header, plain, tag);
            using (var ms = new MemoryStream())
            {
                ms.Write(header, 0, header.Length);
                ms.Write(nonce, 0, 12);
                ms.Write(tag, 0, 16);
                ms.Write(ct, 0, ct.Length);
                return ms.ToArray();
            }
        }

        public static bool ReadHeader(byte[] file, out byte[] salt, out int iter)
        {
            salt = null; iter = 0;
            if (file == null || file.Length < 52) return false;
            for (int i = 0; i < 4; i++) if (file[i] != Magic[i]) return false;
            iter = BitConverter.ToInt32(file, 4);
            if (iter < 1000 || iter > 50000000) return false;
            salt = new byte[16];
            Buffer.BlockCopy(file, 8, salt, 0, 16);
            return true;
        }

        public static byte[] Open(byte[] file, byte[] key)
        {
            byte[] salt; int iter;
            if (!ReadHeader(file, out salt, out iter)) throw new InvalidDataException("Ce fichier n'est pas un coffre Steam Switcher.");
            byte[] header = new byte[24]; Buffer.BlockCopy(file, 0, header, 0, 24);
            byte[] nonce = new byte[12]; Buffer.BlockCopy(file, 24, nonce, 0, 12);
            byte[] tag = new byte[16]; Buffer.BlockCopy(file, 36, tag, 0, 16);
            byte[] ct = new byte[file.Length - 52]; Buffer.BlockCopy(file, 52, ct, 0, ct.Length);
            return Gcm.Decrypt(key, nonce, header, ct, tag);
        }
    }
}
