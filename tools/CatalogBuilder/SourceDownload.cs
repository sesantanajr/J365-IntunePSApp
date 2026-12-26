using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace J365.CatalogBuilder;

/// <summary>
/// Opens the source of the database. GitHub answers "429 Too Many Requests" now and then, and a server that is busy says
/// for how long: the answer is asked for again after that time, instead of leaving everyone with the database of the day before.
/// </summary>
internal static class SourceDownload
{
    /// <summary>How long each new attempt waits, unless the server asks for more.</summary>
    internal static readonly TimeSpan[] Waits = { TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(8) };
    /// <summary>The job of the workflow ends after an hour: a server that asks for more than this is asked before.</summary>
    internal static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(10);

    public static async Task<Stream> OpenAsync(HttpClient http, string url, Action<string> log, Func<TimeSpan, Task> wait = null)
    {
        for (int attempt = 1; ; attempt++)
        {
            string problem;
            TimeSpan? asked = null;
            bool passing = true;
            try
            {
                var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                if (response.IsSuccessStatusCode) return await response.Content.ReadAsStreamAsync();
                using (response)
                {
                    int status = (int)response.StatusCode;
                    problem = $"HTTP {status} {response.ReasonPhrase}".TrimEnd();
                    passing = status is 408 or 429 || status >= 500;
                    var after = response.Headers.RetryAfter;
                    asked = after?.Delta ?? after?.Date - DateTimeOffset.UtcNow;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException) { problem = ex.Message; }

            if (!passing || attempt > Waits.Length) throw new HttpRequestException($"{url}: {problem} (attempt {attempt}).");
            var pause = asked > Waits[attempt - 1] ? asked.Value : Waits[attempt - 1];
            if (pause > LongestWait) pause = LongestWait;
            log($"{problem} Attempt {attempt + 1} of {Waits.Length + 1} in {pause.TotalSeconds:0} s.");
            await (wait ?? Task.Delay)(pause);
        }
    }
}
