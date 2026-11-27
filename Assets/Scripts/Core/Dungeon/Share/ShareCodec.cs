using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace DBV.Core.Dungeon.Share
{
    /// <summary>
    /// 봉투 JSON ↔ 공유 코드 "DBV1:" + base64url(GZip(UTF-8)). 코드는 신뢰하지 않는 입력이다:
    /// 길이 한도, 문자 집합, 압축 해제 크기 한도(폭탄 방어)를 지키고 예외를 밖으로 내지 않는다.
    /// </summary>
    public static class ShareCodec
    {
        public static string Encode(string envelopeJson)
        {
            if (envelopeJson == null)
            {
                throw new ArgumentNullException("envelopeJson");
            }

            byte[] raw = new UTF8Encoding(false).GetBytes(envelopeJson);
            byte[] packed;
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, CompressionLevel.Optimal, true))
                {
                    gz.Write(raw, 0, raw.Length);
                }

                packed = ms.ToArray();
            }

            string b64 = Convert.ToBase64String(packed).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return ShareLimits.CodePrefix + b64;
        }

        /// <summary>코드를 봉투 JSON으로 푼다. 실패하면 TooLarge 또는 BadEncoding.</summary>
        public static ShareError TryDecode(string code, out string envelopeJson)
        {
            envelopeJson = null;
            if (code == null || !code.StartsWith(ShareLimits.CodePrefix, StringComparison.Ordinal))
            {
                return ShareError.BadEncoding;
            }

            if (code.Length > ShareLimits.MaxShareCodeChars)
            {
                return ShareError.TooLarge;
            }

            string body = code.Substring(ShareLimits.CodePrefix.Length);
            if (body.Length == 0 || body.Length % 4 == 1)
            {
                return ShareError.BadEncoding;
            }

            var sb = new StringBuilder(body.Length + 3);
            foreach (char c in body)
            {
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))
                {
                    sb.Append(c);
                }
                else if (c == '-')
                {
                    sb.Append('+');
                }
                else if (c == '_')
                {
                    sb.Append('/');
                }
                else
                {
                    return ShareError.BadEncoding;
                }
            }

            while (sb.Length % 4 != 0)
            {
                sb.Append('=');
            }

            byte[] packed;
            try
            {
                packed = Convert.FromBase64String(sb.ToString());
            }
            catch (FormatException)
            {
                return ShareError.BadEncoding;
            }

            byte[] raw;
            ShareError inflate = Inflate(packed, out raw);
            if (inflate != ShareError.None)
            {
                return inflate;
            }

            try
            {
                envelopeJson = new UTF8Encoding(false, true).GetString(raw);
            }
            catch (ArgumentException)
            {
                return ShareError.BadEncoding;
            }

            return ShareError.None;
        }

        /// <summary>출력이 MaxShareBytes를 넘는 즉시 멈춘다(최대 한도 + 청크 하나만 메모리에 만든다).</summary>
        private static ShareError Inflate(byte[] packed, out byte[] raw)
        {
            raw = null;
            try
            {
                using (var input = new MemoryStream(packed))
                using (var gz = new GZipStream(input, CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    var buffer = new byte[4096];
                    while (true)
                    {
                        int n = gz.Read(buffer, 0, buffer.Length);
                        if (n <= 0)
                        {
                            break;
                        }

                        if (output.Length + n > ShareLimits.MaxShareBytes)
                        {
                            return ShareError.TooLarge;
                        }

                        output.Write(buffer, 0, n);
                    }

                    raw = output.ToArray();
                    return ShareError.None;
                }
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is NotSupportedException)
            {
                return ShareError.BadEncoding;
            }
        }
    }
}
