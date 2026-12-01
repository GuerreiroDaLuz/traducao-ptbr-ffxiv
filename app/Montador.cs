using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Lumina;
using Lumina.Data;

namespace TraducaoFFXIV;

// Monta as planilhas traduzidas a partir dos arquivos do PRÓPRIO jogo (mesma lógica do Build do projeto):
// cada texto do jogo é lido e comparado com a impressão digital do inglês que foi traduzido; só onde bate entra o português.
public class Montador
{
    readonly GameData gd;
    public int Trocados, Ingles, Falhas;

    public Montador(string sqpack)
    {
        gd = new GameData(sqpack, new LuminaOptions { DefaultExcelLanguage = Language.English });
        foreach (var sn in gd.Excel.SheetNames) Tok.Sheets.Add(sn);
    }

    public static string Digital(string en, List<string> tags)
    {
        var h = SHA256.HashData(Encoding.UTF8.GetBytes(en + "\0" + string.Join("\u0001", tags)));
        return Convert.ToHexString(h, 0, 8).ToLowerInvariant();
    }

    static uint U32(byte[] b, int o) => BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(o));
    static ushort U16(byte[] b, int o) => BinaryPrimitives.ReadUInt16BigEndian(b.AsSpan(o));

    class Quadro { public int tipo, d = 1; public byte[] p0; public List<(bool str, byte[] b, int d)> partes = new(); public MemoryStream atual; public int dAtual = 1; }

    public static byte[] Compor(string text, List<string> tg)
    {
        var principal = new MemoryStream();
        var pilha = new List<Quadro>();
        Stream Saida() { if (pilha.Count == 0) return principal; var q = pilha[^1]; if (q.atual == null) throw new Exception("texto fora de ramo"); return q.atual; }
        void Fechar(Quadro q) { if (q.atual != null) { q.partes.Add((true, q.atual.ToArray(), q.dAtual)); q.atual = null; } }
        int i = 0;
        while (i < text.Length)
        {
            if (text[i] == '{')
            {
                int j = text.IndexOf('}', i);
                if (j > 0 && int.TryParse(text.AsSpan(i + 1, j - i - 1), out int n) && tg != null && n < tg.Count)
                {
                    var t = tg[n];
                    if (t.StartsWith("@M:"))
                    {
                        var pp = t.Split(':');
                        pilha.Add(new Quadro { tipo = Convert.ToInt32(pp[1], 16), p0 = pp.Length > 2 && pp[2].Length > 0 ? Convert.FromHexString(pp[2]) : Array.Empty<byte>(), d = pp.Length > 3 && pp[3] == "0" ? 0 : 1 });
                    }
                    else if (t == "@S" || t == "@S:0")
                    {
                        if (pilha.Count == 0) throw new Exception("ramo sem macro");
                        var q = pilha[^1]; Fechar(q); q.atual = new MemoryStream(); q.dAtual = t == "@S:0" ? 0 : 1;
                    }
                    else if (t.StartsWith("@P:"))
                    {
                        if (pilha.Count == 0) throw new Exception("bytes sem macro");
                        var q = pilha[^1]; Fechar(q); q.partes.Add((false, Convert.FromHexString(t.Substring(3)), 1));
                    }
                    else if (t == "@E")
                    {
                        if (pilha.Count == 0) throw new Exception("fechamento sem macro");
                        var q = pilha[^1]; Fechar(q); pilha.RemoveAt(pilha.Count - 1);
                        var pay = new List<byte>(); pay.AddRange(q.p0);
                        foreach (var (str, bb, dd) in q.partes) { if (str) { pay.Add(0xFF); Tok.EscreverTam(pay, bb.Length, dd); } pay.AddRange(bb); }
                        var o = new List<byte> { 0x02, (byte)q.tipo }; Tok.EscreverTam(o, pay.Count, q.d); o.AddRange(pay); o.Add(0x03);
                        Saida().Write(o.ToArray());
                    }
                    else Saida().Write(Convert.FromHexString(t));
                    i = j + 1; continue;
                }
            }
            int k = i; while (k < text.Length && text[k] != '{') k++;
            if (k == i) k++;
            Saida().Write(Encoding.UTF8.GetBytes(text.Substring(i, k - i)));
            i = k;
        }
        if (pilha.Count != 0) throw new Exception("macro nao fechada");
        return principal.ToArray();
    }

    /// <summary>Planilha com as traduções aplicadas: devolve (caminho do .exd no jogo, bytes) só das páginas que mudaram.</summary>
    public List<(string caminho, byte[] dados)> Montar(string sheet, Dictionary<(uint, int), (string dig, string pt)> trad)
    {
        var saida = new List<(string, byte[])>();
        string lower = sheet.ToLowerInvariant();
        var exhF = gd.GetFile<FileResource>($"exd/{lower}.exh");
        if (exhF == null) return saida;
        var exh = exhF.Data;
        int dataOffset = U16(exh, 6), colCount = U16(exh, 8), pageCount = U16(exh, 10);
        var strCols = new List<int>(); var colIdx = new List<int>();
        for (int i = 0; i < colCount; i++) { int o = 0x20 + i * 4; if (U16(exh, o) == 0) { strCols.Add(U16(exh, o + 2)); colIdx.Add(i); } }
        if (strCols.Count == 0) return saida;
        for (int p = 0; p < pageCount; p++)
        {
            uint start = U32(exh, 0x20 + colCount * 4 + p * 8);
            string path = $"exd/{lower}_{start}_en.exd";
            var f = gd.GetFile<FileResource>(path);
            if (f == null) continue;
            var d = f.Data;
            uint indexSize = U32(d, 8);
            int n = (int)(indexSize / 8);
            var rows = new List<(uint id, byte[] fx, List<byte[]> strs)>();
            for (int r = 0; r < n; r++)
            {
                uint id = U32(d, 0x20 + r * 8); int off = (int)U32(d, 0x20 + r * 8 + 4);
                int size = (int)U32(d, off);
                var payload = d.AsSpan(off + 6, size).ToArray();
                var fx = payload[..dataOffset];
                var strs = new List<byte[]>();
                foreach (int so in strCols)
                {
                    int sOff = dataOffset + (int)U32(fx, so);
                    int e = sOff; while (payload[e] != 0) e++;
                    strs.Add(payload[sOff..e]);
                }
                rows.Add((id, fx, strs));
            }
            int trocadosPagina = 0;
            using var ms = new MemoryStream();
            ms.Write(d, 0, 0x20);
            long idxPos = ms.Position; ms.Write(new byte[n * 8]);
            var offsets = new uint[n];
            for (int r = 0; r < n; r++)
            {
                var (id, fx0, strs0) = rows[r];
                var fx = (byte[])fx0.Clone();
                var sb = new MemoryStream();
                for (int c = 0; c < strCols.Count; c++)
                {
                    var bytes = strs0[c];
                    if (bytes.Length > 0 && trad.TryGetValue((id, colIdx[c]), out var tr))
                    {
                        var en = new StringBuilder(); var tags = new List<string>();
                        Tok.Tokenizar(bytes, 0, bytes.Length, en, tags);
                        if (Digital(en.ToString(), tags) == tr.dig)
                        {
                            try { bytes = Compor(tr.pt, tags); trocadosPagina++; }
                            catch { Falhas++; }
                        }
                        else Ingles++; // o texto do jogo mudou desde a tradução: fica o original
                    }
                    BinaryPrimitives.WriteUInt32BigEndian(fx.AsSpan(strCols[c]), (uint)sb.Length);
                    sb.Write(bytes); sb.WriteByte(0);
                }
                var payload = fx.Concat(sb.ToArray()).ToList();
                while ((payload.Count + 6) % 4 != 0) payload.Add(0);
                offsets[r] = (uint)ms.Position;
                var tam = new byte[4]; BinaryPrimitives.WriteUInt32BigEndian(tam, (uint)payload.Count);
                ms.Write(tam); ms.WriteByte(0); ms.WriteByte(1);
                ms.Write(payload.ToArray());
            }
            if (trocadosPagina == 0) continue;
            Trocados += trocadosPagina;
            var outb = ms.ToArray();
            for (int r = 0; r < n; r++)
            {
                BinaryPrimitives.WriteUInt32BigEndian(outb.AsSpan((int)idxPos + r * 8), rows[r].id);
                BinaryPrimitives.WriteUInt32BigEndian(outb.AsSpan((int)idxPos + r * 8 + 4), offsets[r]);
            }
            saida.Add((path, outb));
        }
        return saida;
    }
}
