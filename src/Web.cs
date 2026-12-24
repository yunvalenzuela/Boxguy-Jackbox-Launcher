// Every download the launcher makes (v1.3) goes through one shared web client, so connections to Steam and GitHub are
// kept open and reused instead of made again for each file. It speaks HTTP/2, takes compressed answers (gzip, Brotli)
// and uses TLS 1.3 where the PC has it.

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;

namespace JackboxPartyLauncher
{
    static class Web
    {
        static readonly HttpClient client = Make();
        static HttpClient Make()
        {
            var h = new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectTimeout = TimeSpan.FromSeconds(8),
                AllowAutoRedirect = true,
            };
            return new HttpClient(h) { Timeout = TimeSpan.FromSeconds(20), DefaultRequestVersion = HttpVersion.Version20, DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower };
        }

        /// <summary>Sends a GET and returns the answer, its body not read yet (call from a background thread).</summary>
        public static HttpResponseMessage Get(string url, string userAgent, string accept = null)
        {
            using var rq = new HttpRequestMessage(HttpMethod.Get, url); // the answer keeps what it needs; the request is let go
            rq.Headers.TryAddWithoutValidation("User-Agent", string.IsNullOrEmpty(userAgent) ? "Boxguy-Launcher" : userAgent);
            if (accept != null) rq.Headers.TryAddWithoutValidation("Accept", accept);
            var rs = client.Send(rq, HttpCompletionOption.ResponseHeadersRead);
            if (!rs.IsSuccessStatusCode) { int code = (int)rs.StatusCode; rs.Dispose(); throw new WebException("The remote server returned an error: (" + code + ")."); }
            return rs;
        }
        public static Stream Body(HttpResponseMessage rs)
        {
            return rs.Content.ReadAsStream();
        }
        public static byte[] Bytes(string url, string userAgent = null, string accept = null)
        {
            using (var rs = Get(url, userAgent, accept))
            using (var s = Body(rs))
            using (var ms = new MemoryStream(rs.Content.Headers.ContentLength is long n && n > 0 && n < int.MaxValue ? (int)n : 0)) { s.CopyTo(ms); return ms.ToArray(); } // sized up front when the length is known
        }
        public static string Text(string url, string userAgent = null, string accept = null) { return Encoding.UTF8.GetString(Bytes(url, userAgent, accept)); }
    }

    /// <summary>Drop-in for the few places that used WebClient: same calls, but through the shared client.</summary>
    sealed class WebGet : IDisposable
    {
        public readonly WebHeaderCollection Headers = new WebHeaderCollection();
        public Encoding Encoding = Encoding.UTF8;
        string Ua { get { var u = Headers["User-Agent"]; return string.IsNullOrEmpty(u) ? "Mozilla/5.0" : u; } }
        public string DownloadString(string url) { return Encoding.GetString(Web.Bytes(url, Ua)); }
        public byte[] DownloadData(string url) { return Web.Bytes(url, Ua); }
        public void Dispose() { }
    }
}
