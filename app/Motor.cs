using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace TraducaoFFXIV;

public class Pacote
{
    public string Nome = "", Versao = "", JogoRef = "", Descricao = "", Patch = "";
    public Dictionary<string, Dictionary<(uint, int), (string dig, string pt)>> Planilhas = new();
    public int Textos;

    public static Pacote Carregar(string arquivo)
    {
        using var fs = File.OpenRead(arquivo);
        using var gz = new GZipStream(fs, CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        var r = doc.RootElement;
        var p = new Pacote
        {
            Nome = r.GetProperty("nome").GetString(), Versao = r.GetProperty("versao").GetString(),
            JogoRef = r.TryGetProperty("jogo_ref", out var j) ? j.GetString() : "",
            Descricao = r.TryGetProperty("descricao", out var de) ? de.GetString() : "",
            Patch = r.TryGetProperty("patch", out var pa) ? pa.GetString() : ""
        };
        foreach (var sh in r.GetProperty("planilhas").EnumerateObject())
        {
            var d = new Dictionary<(uint, int), (string, string)>();
            foreach (var e in sh.Value.EnumerateArray())
                d[((uint)e[0].GetInt64(), e[1].GetInt32())] = (e[2].GetString(), e[3].GetString());
            p.Planilhas[sh.Name] = d;
            p.Textos += d.Count;
        }
        return p;
    }
}

public enum Situacao { Original, Instalado, InstaladoAlterado, Desconhecido, SemJogo }

public class Motor
{
    const string Base = "0a0000.win32";
    const int DatNovo = 1;
    public static readonly string PastaEstado = Environment.GetEnvironmentVariable("TRADUCAOFFXIV_ESTADO") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TraducaoFFXIV");
    public string Jogo; // pasta "game" do FFXIV (contém sqpack e ffxivgame.ver)
    public Action<string> Log = _ => { };
    public Action<int, int> Progresso = (_, _) => { };

    public Motor(string jogo) { Jogo = jogo; }
    string Repo => Path.Combine(Jogo, "sqpack", "ffxiv");
    string Arq(string ext) => Path.Combine(Repo, Base + "." + ext);
    public string VersaoJogo => File.Exists(Path.Combine(Jogo, "ffxivgame.ver")) ? File.ReadAllText(Path.Combine(Jogo, "ffxivgame.ver")).Trim() : "?";

    // ---------------------------------------------------------------- localizar o jogo
    public static bool PastaValida(string p) => !string.IsNullOrEmpty(p) && File.Exists(Path.Combine(p, "sqpack", "ffxiv", Base + ".index"));

    public static string Normalizar(string p)
    {
        if (string.IsNullOrEmpty(p)) return null;
        foreach (var c in new[] { p, Path.Combine(p, "game") })
            if (PastaValida(c)) return c;
        return null;
    }

    public static List<string> Procurar()
    {
        var cands = new List<string>();
        void Add(string p) { var n = Normalizar(p); if (n != null && !cands.Contains(n, StringComparer.OrdinalIgnoreCase)) cands.Add(n); }
        try
        {
            foreach (var chave in new[] { @"SOFTWARE\WOW6432Node\Valve\Steam", @"SOFTWARE\Valve\Steam" })
            {
                var steam = Registry.LocalMachine.OpenSubKey(chave)?.GetValue("InstallPath") as string;
                if (steam == null) continue;
                var libs = new List<string> { steam };
                var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (var linha in File.ReadAllLines(vdf))
                    {
                        var t = linha.Trim();
                        if (t.StartsWith("\"path\"")) libs.Add(t.Split('"')[3].Replace(@"\\", @"\"));
                    }
                foreach (var l in libs) Add(Path.Combine(l, "steamapps", "common", "FINAL FANTASY XIV Online"));
            }
        }
        catch { }
        try
        {
            var un = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{2B41E132-07DF-4925-A3D3-F2D1765CCDFE}");
            Add(un?.GetValue("InstallLocation") as string);
        }
        catch { }
        Add(@"C:\Program Files (x86)\SquareEnix\FINAL FANTASY XIV - A Realm Reborn");
        Add(@"C:\Program Files (x86)\Steam\steamapps\common\FINAL FANTASY XIV Online");
        return cands;
    }

    // ---------------------------------------------------------------- estado
    string ArqEstado => Path.Combine(PastaEstado, "estado.json");
    public JsonObject Estado() => File.Exists(ArqEstado) ? JsonNode.Parse(File.ReadAllText(ArqEstado)) as JsonObject ?? new JsonObject() : new JsonObject();
    void SalvarEstado(JsonObject e) { Directory.CreateDirectory(PastaEstado); File.WriteAllText(ArqEstado, e.ToJsonString(new JsonSerializerOptions { WriteIndented = true })); }

    public static string Sha256(string p) { using var f = File.OpenRead(p); return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant(); }

    static bool DatEhNosso(string p)
    {
        try { using var f = File.OpenRead(p); f.Position = 0x200; var b = new byte[SqPack.Marca.Length]; f.ReadExactly(b); return b.SequenceEqual(SqPack.Marca); }
        catch { return false; }
    }

    public Situacao Situacao()
    {
        if (!PastaValida(Jogo)) return TraducaoFFXIV.Situacao.SemJogo;
        var idx = new Indice(Arq("index"), 1);
        var dat1 = Arq("dat" + DatNovo);
        var e = Estado();
        if (idx.Dats == 1 && !File.Exists(dat1)) return TraducaoFFXIV.Situacao.Original;
        if (File.Exists(dat1) && DatEhNosso(dat1) && (bool?)e["instalado"] == true && string.Equals((string)e["jogo"], Jogo, StringComparison.OrdinalIgnoreCase))
            return Sha256(Arq("index")) == (string)e["index_instalado"] ? TraducaoFFXIV.Situacao.Instalado : TraducaoFFXIV.Situacao.InstaladoAlterado;
        return TraducaoFFXIV.Situacao.Desconhecido;
    }

    public static bool JogoAberto() => Process.GetProcessesByName("ffxiv_dx11").Length > 0 || Process.GetProcessesByName("ffxiv").Length > 0;

    // ---------------------------------------------------------------- instalar
    public void Instalar(Pacote pac, bool checarJogoAberto = true)
    {
        if (checarJogoAberto && JogoAberto()) throw new Exception("Feche o jogo antes de instalar.");
        var sit = Situacao();
        if (sit == TraducaoFFXIV.Situacao.Instalado) { Log("Já havia uma instalação: restaurando os originais antes de instalar de novo."); Restaurar(checarJogoAberto); sit = Situacao(); }
        if (sit != TraducaoFFXIV.Situacao.Original)
            throw new Exception("Os arquivos do jogo não estão no estado original (" + sit + "). Use \"Reparar arquivos\" no launcher do jogo e tente de novo.");
        string h1 = Sha256(Arq("index")), h2 = Sha256(Arq("index2"));
        var bk = Path.Combine(PastaEstado, "originais_" + h1[..12]);
        Directory.CreateDirectory(bk);
        foreach (var (ext, h) in new[] { ("index", h1), ("index2", h2) })
        {
            var b = Path.Combine(bk, Base + "." + ext);
            if (!File.Exists(b)) File.Copy(Arq(ext), b);
            if (Sha256(b) != h) throw new Exception("A cópia de segurança dos índices não confere; nada foi alterado.");
        }
        Log("Cópia de segurança dos arquivos originais: ok.");
        Log("Lendo os textos do seu jogo e montando as planilhas traduzidas...");
        var mont = new Montador(Path.Combine(Jogo, "sqpack"));
        var idx1 = new Indice(Arq("index"), 1);
        var idx2 = new Indice(Arq("index2"), 2);
        var tmp = Arq("dat" + DatNovo + ".tmp");
        int feitas = 0, arquivos = 0;
        var dadosSha = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        var locais = new Dictionary<string, long>();
        try
        {
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.ReadWrite))
            {
                var cabSq = new byte[0x400];
                using (var f0 = File.OpenRead(Arq("dat0"))) f0.ReadExactly(cabSq);
                SqPack.Marca.CopyTo(cabSq, 0x200);
                SHA1.HashData(cabSq.AsSpan(0, 960)).CopyTo(cabSq, 0x3C0);
                f.Write(cabSq); f.Write(new byte[0x400]);
                foreach (var (sheet, trad) in pac.Planilhas)
                {
                    foreach (var (caminho, dados) in mont.Montar(sheet, trad))
                    {
                        if (idx1.Dado(caminho) == null || idx2.Dado(caminho) == null) continue;
                        var ent = SqPack.ComprimirPadrao(dados);
                        int pad = (256 - ent.Length % 256) % 256;
                        locais[caminho] = f.Position;
                        f.Write(ent); if (pad > 0) f.Write(new byte[pad]);
                        dadosSha.AppendData(ent); if (pad > 0) dadosSha.AppendData(new byte[pad]);
                        arquivos++;
                    }
                    Progresso(++feitas, pac.Planilhas.Count);
                }
                long fim = f.Position;
                var cabD = new byte[0x400];
                var s = cabD.AsSpan();
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(s[0..], 0x400);
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(s[8..], 16);
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(s[12..], (uint)((fim - 0x800) / 128));
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(s[16..], DatNovo + 1);
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(s[24..], 2000000000);
                dadosSha.GetHashAndReset().CopyTo(cabD, 0x20);
                SHA1.HashData(cabD.AsSpan(0, 960)).CopyTo(cabD, 0x3C0);
                f.Position = 0x400; f.Write(cabD);
            }
            foreach (var (c, off) in locais) { idx1.Apontar(c, DatNovo, off); idx2.Apontar(c, DatNovo, off); }
            byte[] n1 = idx1.Fechar(DatNovo + 1), n2 = idx2.Fechar(DatNovo + 1);
            File.Move(tmp, Arq("dat" + DatNovo), true);
            File.WriteAllBytes(Arq("index2") + ".tmp", n2); File.Move(Arq("index2") + ".tmp", Arq("index2"), true);
            File.WriteAllBytes(Arq("index") + ".tmp", n1); File.Move(Arq("index") + ".tmp", Arq("index"), true);
        }
        catch
        {
            foreach (var ext in new[] { "index", "index2" }) File.Copy(Path.Combine(bk, Base + "." + ext), Arq(ext), true);
            foreach (var x in new[] { tmp, Arq("dat" + DatNovo) }) if (File.Exists(x)) File.Delete(x);
            throw;
        }
        var est = new JsonObject
        {
            ["instalado"] = true, ["quando"] = DateTime.Now.ToString("dd/MM/yyyy HH:mm"), ["jogo"] = Jogo, ["versao_jogo"] = VersaoJogo,
            ["traducao"] = pac.Nome, ["traducao_versao"] = pac.Versao, ["originais"] = bk, ["index_original"] = h1,
            ["index_instalado"] = Sha256(Arq("index")), ["arquivos"] = arquivos, ["textos_traduzidos"] = mont.Trocados,
            ["textos_em_ingles_por_mudanca_do_jogo"] = mont.Ingles, ["falhas"] = mont.Falhas
        };
        SalvarEstado(est);
        Log($"Instalado: {mont.Trocados:N0} textos traduzidos em {arquivos:N0} arquivos do jogo.");
        if (mont.Ingles > 0) Log($"{mont.Ingles:N0} textos ficaram em inglês porque o jogo mudou depois da tradução.");
        Log(Conferir() ? "Conferência: tudo certo." : "Conferência: FALHOU. Use Restaurar.");
    }

    // ---------------------------------------------------------------- restaurar
    public void Restaurar(bool checarJogoAberto = true)
    {
        if (checarJogoAberto && JogoAberto()) throw new Exception("Feche o jogo antes de restaurar.");
        var sit = Situacao();
        if (sit == TraducaoFFXIV.Situacao.Original) { Log("Os arquivos já estão no estado original."); return; }
        if (sit == TraducaoFFXIV.Situacao.Desconhecido)
            throw new Exception("Há alterações nos arquivos que não são deste instalador. Use \"Reparar arquivos\" no launcher do jogo.");
        if (sit == TraducaoFFXIV.Situacao.InstaladoAlterado)
            throw new Exception("O jogo foi atualizado com a tradução instalada. Use \"Reparar arquivos\" no launcher do jogo; depois disso, instale de novo.");
        var e = Estado();
        var bk = (string)e["originais"];
        foreach (var ext in new[] { "index", "index2" })
        {
            File.Copy(Path.Combine(bk, Base + "." + ext), Arq(ext) + ".tmp", true);
            File.Move(Arq(ext) + ".tmp", Arq(ext), true);
        }
        if (File.Exists(Arq("dat" + DatNovo))) File.Delete(Arq("dat" + DatNovo));
        bool ok = Sha256(Arq("index")) == (string)e["index_original"];
        e["instalado"] = false; e["restaurado"] = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
        SalvarEstado(e);
        Log(ok ? "Arquivos originais restaurados." : "ATENÇÃO: o índice restaurado não confere com o original. Use \"Reparar arquivos\" no launcher.");
    }

    // ---------------------------------------------------------------- conferir
    public bool Conferir()
    {
        var sit = Situacao();
        if (sit != TraducaoFFXIV.Situacao.Instalado) return sit == TraducaoFFXIV.Situacao.Original;
        var idx1 = new Indice(Arq("index"), 1); var idx2 = new Indice(Arq("index2"), 2);
        var orig1 = new Indice(Path.Combine((string)Estado()["originais"], Base + ".index"), 1);
        int ruins = 0, nossos = 0;
        using var f = File.OpenRead(Arq("dat" + DatNovo));
        foreach (var (h, o) in DadosAlterados(idx1, orig1))
        {
            nossos++;
            var (dat, off) = Indice.Local(o);
            try { if (dat != DatNovo) ruins++; else SqPack.LerPadrao(f, off); }
            catch { ruins++; }
        }
        Log($"Arquivos traduzidos conferidos: {nossos:N0}; com problema: {ruins:N0}.");
        return ruins == 0 && nossos > 0;
    }

    static IEnumerable<(int pos, uint dado)> DadosAlterados(Indice atual, Indice orig)
    {
        int segOff = (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(atual.B.AsSpan(0x408));
        int segTam = (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(atual.B.AsSpan(0x40C));
        for (int o = segOff; o < segOff + segTam; o += 16)
        {
            uint a = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(atual.B.AsSpan(o + 8));
            uint b = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(orig.B.AsSpan(o + 8));
            if (a != b) yield return (o, a);
        }
    }

    // ---------------------------------------------------------------- pasta para o Penumbra
    public int GerarPenumbra(Pacote pac, string destino)
    {
        if (Situacao() != TraducaoFFXIV.Situacao.Original) throw new Exception("Restaure os arquivos originais antes de gerar a pasta do Penumbra.");
        var mont = new Montador(Path.Combine(Jogo, "sqpack"));
        int arquivos = 0, feitas = 0;
        var files = new JsonObject();
        foreach (var (sheet, trad) in pac.Planilhas)
        {
            foreach (var (caminho, dados) in mont.Montar(sheet, trad))
            {
                var alvo = Path.Combine(destino, caminho.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(alvo));
                File.WriteAllBytes(alvo, dados);
                files[caminho] = caminho.Replace('/', '\\');
                arquivos++;
            }
            Progresso(++feitas, pac.Planilhas.Count);
        }
        var meta = new JsonObject
        {
            ["FileVersion"] = 4, ["Identifier"] = Guid.NewGuid().ToString(), ["LastWrite"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ["Name"] = pac.Nome, ["Author"] = "Tradução PT-BR FFXIV", ["Description"] = pac.Descricao,
            ["Version"] = pac.Versao, ["DefaultData"] = new JsonObject { ["Files"] = files }
        };
        File.WriteAllText(Path.Combine(destino, "meta.json"), meta.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        Log($"Pasta do Penumbra criada: {arquivos:N0} arquivos ({mont.Trocados:N0} textos traduzidos).");
        return arquivos;
    }
}
