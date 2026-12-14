using TUnit.Core;
using static EffectSystem.Analyzers.Tests.DisciplineAnalyzerTestHarness;

namespace EffectSystem.Analyzers.Tests.Diagnostics.Effsys001;

/// <summary>HTTP 通信として掲げた method 一覧の原始効果診断</summary>
public sealed class Effsys001HttpCatalogTests
{
    /// <summary>掲げた HttpContent、HttpClientJsonExtensions の全 method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_http_content_and_json_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            using System.Net.Http.Json;

            namespace Probe.Application;

            internal static class Contents
            {
                internal static void Use(
                    System.Net.Http.HttpContent content,
                    System.Net.Http.HttpClient client,
                    System.IO.Stream stream)
                {
                    content.CopyTo(stream, null, default);
                    _ = content.CopyToAsync(stream);
                    _ = content.LoadIntoBufferAsync();
                    _ = content.ReadAsByteArrayAsync();
                    _ = content.ReadAsStreamAsync();
                    _ = content.ReadAsStringAsync();
                    _ = client.DeleteFromJsonAsync<int>("https://example.test");
                    _ = client.GetFromJsonAsAsyncEnumerable<int>("https://example.test");
                    _ = client.GetFromJsonAsync<int>("https://example.test");
                    _ = client.PatchAsJsonAsync("https://example.test", 1);
                    _ = client.PostAsJsonAsync("https://example.test", 1);
                    _ = client.PutAsJsonAsync("https://example.test", 1);
                }
            }
            """
        );

        await AssertIds(diagnostics, Enumerable.Repeat("EFFSYS001", 6 + 6).ToArray());
    }

    /// <summary>掲げた WebRequest 派生、WebClient、NegotiateStream、HttpListener 系、SmtpClient の method への EFFSYS001 発火</summary>
    [Test]
    public async Task Effsys001_detects_every_listed_request_listener_and_mail_method()
    {
        var diagnostics = await RunAnalyzer(
            """
            namespace Probe.Application;

            internal static class Endpoints
            {
                internal static void Use(
                    System.Net.HttpWebRequest http,
                    System.Net.FtpWebRequest ftp,
                    System.Net.WebClient web,
                    System.Net.Security.NegotiateStream negotiate,
                    System.Net.HttpListener listener,
                    System.Net.HttpListenerContext context,
                    System.Net.HttpListenerResponse response,
                    System.Net.Mail.SmtpClient smtp,
                    System.Net.Mail.MailMessage message)
                {
                    _ = http.GetResponse();
                    _ = ftp.GetResponse();
                    _ = web.DownloadString("https://example.test");
                    _ = web.UploadString("https://example.test", "value");
                    negotiate.AuthenticateAsClient();
                    listener.Abort();
                    listener.Close();
                    _ = listener.GetContext();
                    _ = listener.GetContextAsync();
                    listener.Start();
                    listener.Stop();
                    _ = context.AcceptWebSocketAsync(null);
                    response.Abort();
                    response.Close();
                    response.Redirect("https://example.test");
                    smtp.Send(message);
                    smtp.SendAsync(message, null);
                    _ = smtp.SendMailAsync(message);
                }
            }
            """
        );

        await AssertIds(
            diagnostics,
            Enumerable.Repeat("EFFSYS001", 2 + 2 + 1 + 6 + 1 + 3 + 3).ToArray()
        );
    }
}
