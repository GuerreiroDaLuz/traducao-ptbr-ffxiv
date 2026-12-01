using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;

namespace TraducaoFFXIV;

// Procura versão nova na página de releases do repositório. Só aceita baixar o Setup do próprio repositório
// (github.com/GuerreiroDaLuz/traducao-ptbr-ffxiv), por HTTPS.
public static class Atualizador
{
    public const string Repo = "GuerreiroDaLuz/traducao-ptbr-ffxiv";
    public const string PaginaReleases = "https://github.com/" + Repo + "/releases/latest";

    public record Novidade(Version Versao, string Tag, string Titulo, string UrlSetup, string NomeSetup, string Pagina);

    public static Version VersaoAtual()
    {
        var info = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? Application.ProductVersion;
        return Ler(info) ?? new Version(0, 0);
    }

    public static Version Ler(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim().TrimStart('v', 'V');
        int corte = s.IndexOfAny(new[] { '+', '-', ' ' });
        if (corte > 0) s = s[..corte];
        return Version.TryParse(s, out var v) ? v : null;
    }

    static HttpClient Cliente()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("TraducaoFFXIV", VersaoAtual().ToString()));
        c.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return c;
    }

    public static async Task<Novidade> Procurar()
    {
        using var c = Cliente();
        var json = await c.GetStringAsync("https://api.github.com/repos/" + Repo + "/releases/latest");
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        var tag = r.GetProperty("tag_name").GetString();
        var v = Ler(tag);
        if (v == null || v <= VersaoAtual()) return null;
        foreach (var a in r.GetProperty("assets").EnumerateArray())
        {
            var nome = a.GetProperty("name").GetString() ?? "";
            var url = a.GetProperty("browser_download_url").GetString() ?? "";
            if (nome.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && url.StartsWith("https://github.com/" + Repo + "/releases/download/", StringComparison.OrdinalIgnoreCase))
                return new Novidade(v, tag, r.TryGetProperty("name", out var n) ? n.GetString() : tag, url, nome, r.GetProperty("html_url").GetString());
        }
        return null;
    }

    public static async Task<string> Baixar(Novidade n, IProgress<int> progresso)
    {
        var pasta = Path.Combine(Path.GetTempPath(), "TraducaoFFXIV_atualizacao");
        Directory.CreateDirectory(pasta);
        var destino = Path.Combine(pasta, Path.GetFileName(n.NomeSetup));
        using var c = Cliente();
        c.Timeout = TimeSpan.FromMinutes(20);
        c.DefaultRequestHeaders.Accept.Clear();
        using var resp = await c.GetAsync(n.UrlSetup, HttpCompletionOption.ResponseHeadersRead);
        resp.EnsureSuccessStatusCode();
        long total = resp.Content.Headers.ContentLength ?? 0, lido = 0;
        await using (var s = await resp.Content.ReadAsStreamAsync())
        await using (var f = File.Create(destino))
        {
            var buf = new byte[1 << 16];
            int k;
            while ((k = await s.ReadAsync(buf)) > 0)
            {
                await f.WriteAsync(buf.AsMemory(0, k));
                lido += k;
                if (total > 0) progresso?.Report((int)(lido * 100 / total));
            }
        }
        if (total > 0 && new FileInfo(destino).Length != total) throw new IOException("Download incompleto.");
        return destino;
    }

    public static void Executar(string setup)
    {
        Process.Start(new ProcessStartInfo(setup) { UseShellExecute = true });
    }
}
