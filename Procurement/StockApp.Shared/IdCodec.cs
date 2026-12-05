namespace StockApp.Shared
{
    /// <summary>
    /// Turns a database id into a short opaque code for page addresses (12 -> "k3x9a2pq") and back,
    /// so the real id is not visible or guessable in the URL.
    /// This hides ids in the address bar; it is NOT access control. The API still checks every request.
    /// To get different codes in your own copy of the app, change the three constants below.
    /// </summary>
    public static class IdCodec
    {
        private const uint Key = 0x5A3C9E71;
        private const uint Mul1 = 0x85EBCA6B;      // odd numbers: invertible modulo 2^32
        private const uint Mul2 = 0xC2B2AE35;

        private static readonly uint Mul1Inv = Inverse(Mul1);
        private static readonly uint Mul2Inv = Inverse(Mul2);

        private const string Alphabet = "0123456789abcdefghijklmnopqrstuvwxyz";
        private const int Digits = 7;              // 36^7 > 2^32

        public static string Encode(int id)
        {
            unchecked
            {
                var v = (uint)id ^ Key;
                v *= Mul1;
                v ^= v >> 16;
                v *= Mul2;
                v ^= v >> 15;

                var chars = new char[Digits + 1];
                var rest = v;
                var sum = 0;
                for (var i = Digits - 1; i >= 0; i--)
                {
                    var d = (int)(rest % 36);
                    rest /= 36;
                    chars[i] = Alphabet[d];
                    sum += (i + 1) * d;
                }
                chars[Digits] = Alphabet[sum % 36];      // check character: catches typos and random guesses
                return new string(chars);
            }
        }

        /// <summary>Returns null when the code is not valid (wrong length, wrong characters, wrong check character).</summary>
        public static int? Decode(string? code)
        {
            if (code is null || code.Length != Digits + 1) return null;

            unchecked
            {
                ulong v = 0;
                var sum = 0;
                for (var i = 0; i < Digits; i++)
                {
                    var d = Alphabet.IndexOf(char.ToLowerInvariant(code[i]));
                    if (d < 0) return null;
                    v = v * 36 + (ulong)d;
                    sum += (i + 1) * d;
                }

                if (Alphabet.IndexOf(char.ToLowerInvariant(code[Digits])) != sum % 36) return null;
                if (v > uint.MaxValue) return null;

                var x = (uint)v;
                x ^= (x >> 15) ^ (x >> 30);
                x *= Mul2Inv;
                x ^= x >> 16;
                x *= Mul1Inv;
                x ^= Key;

                var id = (int)x;
                return id > 0 ? id : null;
            }
        }

        private static uint Inverse(uint m)
        {
            unchecked
            {
                var inv = m;                              // Newton iteration for the inverse modulo 2^32
                for (var i = 0; i < 5; i++) inv *= 2 - m * inv;
                return inv;
            }
        }
    }
}